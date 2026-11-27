using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// CRUD des articles (Entity Framework).
    /// Le stock (StockActuel) n'est JAMAIS modifié ici : il évolue uniquement
    /// par des mouvements de stock (StockController, validation de commande).
    /// </summary>
    public class ArticleController
    {
        public List<Article> GetAll()
        {
            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Articles
                    .Include(a => a.Categorie)
                    .AsNoTracking()
                    .OrderByDescending(a => a.CodeArticle)
                    .ToList();
            }
        }

        public void Ajouter(Article a)
        {
            var nouveau = new Article { StockActuel = 0 };

            using (var ctx = ContexteFactory.Creer())
            {
                CopierEtValider(ctx, a, nouveau);
                ctx.Articles.Add(nouveau);
                ctx.Sauvegarder();
            }

            a.CodeArticle = nouveau.CodeArticle;
        }

        public void Modifier(Article a)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Article existant = ctx.Articles.Find(a.CodeArticle);

                if (existant == null)
                    throw new BusinessException("Article introuvable.");

                CopierEtValider(ctx, a, existant);
                ctx.Sauvegarder();
            }
        }

        public void Supprimer(int codeArticle)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Article existant = ctx.Articles.Find(codeArticle);

                if (existant == null)
                    throw new BusinessException("Article introuvable.");

                bool utilise =
                    ctx.LigneCommandes.Any(l => l.CodeArticle == codeArticle) ||
                    ctx.MouvementStocks.Any(m => m.CodeArticle == codeArticle);

                if (utilise)
                    throw new BusinessException(
                        "Cet article est utilisé dans des commandes ou des mouvements " +
                        "de stock : suppression impossible.");

                ctx.Articles.Remove(existant);
                ctx.Sauvegarder();
            }
        }

        private static void CopierEtValider(
            GestionCommandeEntities ctx, Article source, Article cible)
        {
            cible.Designation = Verification.Requis(source.Designation, "La désignation", 150);

            if (source.PrixUnitaire < 0)
                throw new BusinessException("Le prix unitaire ne peut pas être négatif.");

            if (source.TauxTVA < 0 || source.TauxTVA > 100)
                throw new BusinessException("Le taux de TVA doit être compris entre 0 et 100 %.");

            if (source.SeuilMinimum < 0)
                throw new BusinessException("Le seuil minimum ne peut pas être négatif.");

            if (!ctx.Categories.Any(c => c.CodeCategorie == source.CodeCategorie))
                throw new BusinessException("Sélectionne une catégorie valide.");

            cible.PrixUnitaire = source.PrixUnitaire;
            cible.CodeCategorie = source.CodeCategorie;
            cible.TauxTVA = source.TauxTVA;
            cible.SeuilMinimum = source.SeuilMinimum;
        }
    }
}
