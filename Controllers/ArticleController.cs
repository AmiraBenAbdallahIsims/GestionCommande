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
    /// CRUD des produits (table Article).
    /// - Le stock n'est JAMAIS modifié ici : uniquement par des mouvements.
    /// - Le prix de vente est fixé à la création ; sa modification ultérieure
    ///   exige la permission ProduitsModifierPrix (ADMIN). Le RESPONSABLE_STOCK
    ///   gère les autres informations mais ne change jamais un prix.
    /// </summary>
    public class ArticleController
    {
        public List<Article> GetAll()
        {
            Autorisation.ExigerUneDe(Permission.ProduitsConsulter, Permission.CommandesCreer, Permission.EspaceClient);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Articles
                    .Include(a => a.Categorie)
                    .Include(a => a.Fournisseur)
                    .AsNoTracking()
                    .OrderByDescending(a => a.CodeArticle)
                    .ToList();
            }
        }

        public void Ajouter(Article a)
        {
            Autorisation.Exiger(Permission.ProduitsGerer);
            var nouveau = new Article { StockActuel = 0 };

            using (var ctx = ContexteFactory.Creer())
            {
                ValiderInformations(ctx, a);
                CopierInformations(a, nouveau);
                nouveau.PrixUnitaire = ValiderPrix(a.PrixUnitaire);
                ctx.Articles.Add(nouveau);
                ctx.Sauvegarder();
            }

            a.CodeArticle = nouveau.CodeArticle;
        }

        public void Modifier(Article a)
        {
            Autorisation.ExigerUneDe(Permission.ProduitsGerer, Permission.ProduitsModifierPrix);

            using (var ctx = ContexteFactory.Creer())
            {
                Article existant = ctx.Articles.Find(a.CodeArticle);

                if (existant == null)
                    throw new EntiteIntrouvableException("Article introuvable.");

                bool prixModifie = existant.PrixUnitaire != a.PrixUnitaire;
                bool infosModifiees =
                    existant.Designation != (a.Designation ?? "").Trim() ||
                    existant.CodeCategorie != a.CodeCategorie ||
                    existant.TauxTVA != a.TauxTVA ||
                    existant.SeuilMinimum != a.SeuilMinimum ||
                    existant.FournisseurId != a.FournisseurId;

                if (prixModifie && !Autorisation.Peut(Permission.ProduitsModifierPrix))
                    throw new AccesRefuseException("Vous n'êtes pas autorisé à modifier le prix de vente.");

                if (infosModifiees && !Autorisation.Peut(Permission.ProduitsGerer))
                    throw new AccesRefuseException("Vous ne pouvez modifier que le prix de vente de ce produit.");

                if (infosModifiees)
                {
                    ValiderInformations(ctx, a);
                    CopierInformations(a, existant);
                }

                if (prixModifie)
                    existant.PrixUnitaire = ValiderPrix(a.PrixUnitaire);

                ctx.Sauvegarder();
            }
        }

        public void Supprimer(int codeArticle)
        {
            Autorisation.Exiger(Permission.ProduitsGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                Article existant = ctx.Articles.Find(codeArticle);

                if (existant == null)
                    throw new EntiteIntrouvableException("Article introuvable.");

                bool utilise =
                    ctx.LigneCommandes.Any(l => l.CodeArticle == codeArticle) ||
                    ctx.MouvementStocks.Any(m => m.CodeArticle == codeArticle) ||
                    ctx.DetailAchats.Any(d => d.CodeArticle == codeArticle);

                if (utilise)
                    throw new BusinessException(
                        "Cet article est utilisé (commandes, mouvements de stock ou achats) : suppression impossible.");

                ctx.Articles.Remove(existant);
                ctx.Sauvegarder();
            }
        }

        private static void ValiderInformations(GestionCommandeEntities ctx, Article source)
        {
            Verification.Requis(source.Designation, "La désignation", 150);

            if (source.TauxTVA < 0 || source.TauxTVA > 100)
                throw new BusinessException("Le taux de TVA doit être compris entre 0 et 100 %.");

            if (source.SeuilMinimum < 0)
                throw new BusinessException("Le seuil minimum ne peut pas être négatif.");

            if (!ctx.Categories.Any(c => c.CodeCategorie == source.CodeCategorie))
                throw new BusinessException("Sélectionne une catégorie valide.");

            if (source.FournisseurId.HasValue &&
                !ctx.Fournisseurs.Any(f => f.IdFournisseur == source.FournisseurId.Value))
                throw new EntiteIntrouvableException("Fournisseur introuvable.");
        }

        private static void CopierInformations(Article source, Article cible)
        {
            cible.Designation = source.Designation.Trim();
            cible.CodeCategorie = source.CodeCategorie;
            cible.TauxTVA = source.TauxTVA;
            cible.SeuilMinimum = source.SeuilMinimum;
            cible.FournisseurId = source.FournisseurId;
        }

        private static decimal ValiderPrix(decimal prix)
        {
            if (prix < 0)
                throw new BusinessException("Le prix unitaire ne peut pas être négatif.");
            return prix;
        }
    }
}
