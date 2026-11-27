using System;
using System.Linq;
using DataAccess;
using Models;

namespace Controllers.Internal
{
    /// <summary>
    /// Opérations de stock de bas niveau, partagées par StockController et
    /// CommandeController. Elles s'exécutent dans la transaction du contexte
    /// appelant (ctx.Database.BeginTransaction()).
    /// </summary>
    internal static class StockOperations
    {
        /// <summary>
        /// Ajoute <paramref name="variation"/> (positive ou négative) au stock,
        /// de façon ATOMIQUE : la mise à jour n'a lieu que si le stock reste
        /// positif. Aucun risque de survente si deux postes valident en même temps.
        /// </summary>
        /// <returns>Le nouveau stock, ou null si article introuvable ou stock insuffisant.</returns>
        internal static int? AppliquerVariation(
            GestionCommandeEntities ctx, int codeArticle, int variation)
        {
            var resultat = ctx.Database.SqlQuery<int>(
                @"UPDATE dbo.Article
                  SET StockActuel = StockActuel + @p0
                  OUTPUT INSERTED.StockActuel
                  WHERE CodeArticle = @p1 AND StockActuel + @p0 >= 0",
                variation, codeArticle).ToList();

            return resultat.Count == 0 ? (int?)null : resultat[0];
        }

        /// <summary>
        /// Remplace le stock par une valeur fixe (inventaire).
        /// </summary>
        /// <returns>L'ancien stock, ou null si l'article est introuvable.</returns>
        internal static int? DefinirStock(
            GestionCommandeEntities ctx, int codeArticle, int nouveauStock)
        {
            var resultat = ctx.Database.SqlQuery<int>(
                @"UPDATE dbo.Article
                  SET StockActuel = @p0
                  OUTPUT DELETED.StockActuel
                  WHERE CodeArticle = @p1",
                nouveauStock, codeArticle).ToList();

            return resultat.Count == 0 ? (int?)null : resultat[0];
        }

        /// <summary>
        /// Ajoute une ligne d'historique (enregistrée au prochain SaveChanges).
        /// L'utilisateur connecté est enregistré automatiquement.
        /// </summary>
        internal static MouvementStock Tracer(
            GestionCommandeEntities ctx,
            int codeArticle,
            string typeMouvement,
            int quantite,
            int stockApres,
            int? numeroCommande,
            string motif,
            int? fournisseurId = null,
            int? achatId = null)
        {
            var mouvement = new MouvementStock
            {
                CodeArticle = codeArticle,
                DateMouvement = DateTime.Now,
                TypeMouvement = typeMouvement,
                Quantite = quantite,
                StockApres = stockApres,
                NumeroCommande = numeroCommande,
                Motif = motif,
                IdUtilisateur = Securite.Session.IdUtilisateur,
                FournisseurId = fournisseurId,
                AchatId = achatId
            };

            ctx.MouvementStocks.Add(mouvement);
            return mouvement;
        }

        /// <summary>
        /// Retire (quantite &gt; 0) ou réintègre (quantite &lt; 0) le stock d'un article
        /// pour une commande, et trace le mouvement.
        /// </summary>
        /// <returns>Faux si le stock est insuffisant (rien n'est modifié pour cet article).</returns>
        internal static bool MouvementCommande(
            GestionCommandeEntities ctx, int codeArticle, int quantite, int numeroCommande, string motif)
        {
            if (quantite == 0)
                return true;

            int? stockApres = AppliquerVariation(ctx, codeArticle, -quantite);
            if (stockApres == null)
                return false;

            Tracer(ctx, codeArticle,
                quantite > 0 ? TypeMouvementStock.Sortie : TypeMouvementStock.Entree,
                Math.Abs(quantite), stockApres.Value, numeroCommande, motif);
            return true;
        }
    }
}
