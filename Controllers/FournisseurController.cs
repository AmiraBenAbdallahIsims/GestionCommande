using System;
using System.Collections.Generic;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// Module G — fiches fournisseurs (pas de compte, pas d'accès à l'ERP).
    /// CRUD réservé au RESPONSABLE_STOCK et à l'ADMIN. Aucune suppression physique :
    /// un fournisseur est désactivé (il n'est plus proposé pour de nouveaux achats,
    /// son historique est conservé).
    /// </summary>
    public class FournisseurController
    {
        /// <param name="texte">Recherche sur nom, email, téléphone (null = tous).</param>
        /// <param name="actif">null = tous, true = actifs, false = inactifs.</param>
        public List<Fournisseur> Rechercher(string texte, bool? actif)
        {
            Autorisation.ExigerUneDe(Permission.FournisseursConsulter, Permission.AchatsGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Fournisseur> requete = ctx.Fournisseurs.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(texte))
                {
                    string t = texte.Trim();
                    requete = requete.Where(f => f.Nom.Contains(t) || f.Email.Contains(t) || f.Telephone.Contains(t));
                }

                if (actif.HasValue)
                {
                    bool a = actif.Value;
                    requete = requete.Where(f => f.Actif == a);
                }

                return requete.OrderBy(f => f.Nom).ToList();
            }
        }

        /// <summary>Fournisseurs actifs (sélection pour un nouvel achat).</summary>
        public List<Fournisseur> GetActifs()
        {
            return Rechercher(null, true);
        }

        public int Ajouter(Fournisseur f)
        {
            Autorisation.Exiger(Permission.FournisseursGerer);
            var nouveau = new Fournisseur { Actif = true, DateCreation = DateTime.Now };

            using (var ctx = ContexteFactory.Creer())
            {
                CopierEtValider(ctx, f, nouveau, 0);
                ctx.Fournisseurs.Add(nouveau);
                ctx.Sauvegarder();
            }

            f.IdFournisseur = nouveau.IdFournisseur;
            return nouveau.IdFournisseur;
        }

        public void Modifier(Fournisseur f)
        {
            Autorisation.Exiger(Permission.FournisseursGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                Fournisseur existant = ctx.Fournisseurs.Find(f.IdFournisseur);
                if (existant == null)
                    throw new EntiteIntrouvableException("Fournisseur introuvable.");

                CopierEtValider(ctx, f, existant, f.IdFournisseur);
                ctx.Sauvegarder();
            }
        }

        /// <summary>Active ou désactive (jamais de suppression physique).</summary>
        public void DefinirActif(int idFournisseur, bool actif)
        {
            Autorisation.Exiger(Permission.FournisseursGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                Fournisseur existant = ctx.Fournisseurs.Find(idFournisseur);
                if (existant == null)
                    throw new EntiteIntrouvableException("Fournisseur introuvable.");

                existant.Actif = actif;
                ctx.Sauvegarder();
            }
        }

        private static void CopierEtValider(GestionCommandeEntities ctx, Fournisseur source, Fournisseur cible, int idActuel)
        {
            cible.Nom = Verification.Requis(source.Nom, "Le nom", 150);
            cible.Telephone = Verification.Facultatif(source.Telephone, "Le téléphone", 20);
            cible.Adresse = Verification.Facultatif(source.Adresse, "L'adresse", 250);

            string email = string.IsNullOrWhiteSpace(source.Email) ? null : AuthController.ValiderEmail(source.Email);

            if (email != null && ctx.Fournisseurs.Any(f => f.Email == email && f.IdFournisseur != idActuel))
                throw new DoublonException("Un fournisseur existe déjà avec cet email.");

            cible.Email = email;
        }
    }
}
