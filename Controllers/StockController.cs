using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// Module Gestion des stocks : entrées, sorties, inventaire, alertes, historique.
    /// Chaque opération met à jour Article.StockActuel ET écrit une ligne dans
    /// MouvementStock, dans une même transaction.
    /// </summary>
    public class StockController
    {
        /// <summary>Entrée en stock (réception fournisseur, retour...).</summary>
        /// <returns>Le nouveau stock.</returns>
        public int EnregistrerEntree(int codeArticle, int quantite, string motif)
        {
            Autorisation.Exiger(Permission.StockGerer);
            Verification.StrictementPositif(quantite, "La quantité");
            // Les réceptions fournisseur passent par AchatController ; une entrée
            // manuelle est une correction : motif obligatoire.
            string m = Verification.Requis(motif, "Le motif", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                int? stockApres = StockOperations.AppliquerVariation(ctx, codeArticle, quantite);

                if (stockApres == null)
                    throw new EntiteIntrouvableException("Article introuvable.");

                StockOperations.Tracer(ctx, codeArticle, TypeMouvementStock.Entree,
                    quantite, stockApres.Value, null, m);

                ctx.Sauvegarder();
                transaction.Commit();
                return stockApres.Value;
            }
        }

        /// <summary>Sortie manuelle (casse, perte, usage interne...).</summary>
        /// <returns>Le nouveau stock.</returns>
        public int EnregistrerSortie(int codeArticle, int quantite, string motif)
        {
            Autorisation.Exiger(Permission.StockGerer);
            Verification.StrictementPositif(quantite, "La quantité");
            string m = Verification.Requis(motif, "Le motif", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                int? stockApres = StockOperations.AppliquerVariation(ctx, codeArticle, -quantite);

                if (stockApres == null)
                {
                    Article article = ctx.Articles.AsNoTracking()
                        .FirstOrDefault(a => a.CodeArticle == codeArticle);

                    if (article == null)
                        throw new EntiteIntrouvableException("Article introuvable.");

                    throw new StockInsuffisantException(
                        "Stock insuffisant pour « " + article.Designation + " » : disponible " +
                        article.StockActuel + ", demandé " + quantite + ".");
                }

                StockOperations.Tracer(ctx, codeArticle, TypeMouvementStock.Sortie,
                    quantite, stockApres.Value, null, m);

                ctx.Sauvegarder();
                transaction.Commit();
                return stockApres.Value;
            }
        }

        /// <summary>
        /// Ajustement d'inventaire : fixe le stock à la quantité comptée.
        /// Le mouvement enregistre l'écart (nouveau - ancien).
        /// </summary>
        public void Ajuster(int codeArticle, int stockCompte, string motif)
        {
            Autorisation.Exiger(Permission.StockGerer);

            if (stockCompte < 0)
                throw new BusinessException("Le stock compté ne peut pas être négatif.");

            string m = Verification.Requis(motif, "Le motif", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                int? ancienStock = StockOperations.DefinirStock(ctx, codeArticle, stockCompte);

                if (ancienStock == null)
                    throw new EntiteIntrouvableException("Article introuvable.");

                int ecart = stockCompte - ancienStock.Value;

                if (ecart == 0)
                    throw new BusinessException(
                        "Le stock compté est égal au stock actuel : aucun ajustement nécessaire.");

                StockOperations.Tracer(ctx, codeArticle, TypeMouvementStock.Ajustement,
                    ecart, stockCompte, null, m);

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        /// <summary>Articles dont le stock est inférieur au seuil minimum.</summary>
        public List<Article> GetArticlesSousSeuil()
        {
            Autorisation.ExigerUneDe(Permission.StockConsulter, Permission.StatistiquesConsulter);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Articles
                    .Include(a => a.Categorie)
                    .AsNoTracking()
                    .Where(a => a.StockActuel < a.SeuilMinimum)
                    .OrderBy(a => a.StockActuel - a.SeuilMinimum)
                    .ThenBy(a => a.Designation)
                    .ToList();
            }
        }

        /// <summary>
        /// Historique des mouvements, du plus récent au plus ancien.
        /// </summary>
        /// <param name="codeArticle">null = tous les articles.</param>
        /// <param name="typeMouvement">null = tous les types (voir TypeMouvementStock).</param>
        public List<MouvementStock> GetHistorique(
            int? codeArticle, DateTime du, DateTime au, string typeMouvement)
        {
            Autorisation.Exiger(Permission.StockConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<MouvementStock> requete = ctx.MouvementStocks
                    .Include(m => m.Article)
                    .Include(m => m.Utilisateur)
                    .Include(m => m.Fournisseur)
                    .AsNoTracking()
                    .Where(m => m.DateMouvement >= debut && m.DateMouvement < fin);

                if (codeArticle.HasValue)
                {
                    int code = codeArticle.Value;
                    requete = requete.Where(m => m.CodeArticle == code);
                }

                if (!string.IsNullOrEmpty(typeMouvement))
                    requete = requete.Where(m => m.TypeMouvement == typeMouvement);

                return requete
                    .OrderByDescending(m => m.DateMouvement)
                    .ThenByDescending(m => m.IdMouvement)
                    .ToList();
            }
        }
    }
}
