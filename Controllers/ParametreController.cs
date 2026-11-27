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
    /// Seuils de validation des commandes (table ParametreValidation).
    /// Lecture : contrôle automatique des commandes. Modification : ADMIN uniquement.
    /// </summary>
    public class ParametreController
    {
        public const string CleSeuilMontant = "SEUIL_MONTANT";
        public const string CleSeuilRemise = "SEUIL_REMISE";

        public List<ParametreValidation> GetAll()
        {
            Autorisation.Exiger(Permission.ParametresGerer);

            using (var ctx = ContexteFactory.Creer())
                return ctx.ParametreValidations.AsNoTracking().OrderBy(p => p.Cle).ToList();
        }

        public void Modifier(string cle, decimal valeur)
        {
            Autorisation.Exiger(Permission.ParametresGerer);

            if (valeur < 0)
                throw new BusinessException("La valeur ne peut pas être négative.");

            if (cle == CleSeuilRemise && valeur > 100)
                throw new BusinessException("Le seuil de remise doit être compris entre 0 et 100 %.");

            using (var ctx = ContexteFactory.Creer())
            {
                ParametreValidation p = ctx.ParametreValidations.Find(cle);
                if (p == null)
                    throw new EntiteIntrouvableException("Paramètre introuvable.");

                p.Valeur = valeur;
                p.DateModification = DateTime.Now;
                p.ModifieParUtilisateurId = Session.IdUtilisateur;
                ctx.Sauvegarder();
            }
        }

        /// <summary>Lecture interne d'un seuil (sans contrôle de droit : usage métier).</summary>
        internal static decimal Lire(GestionCommandeEntities ctx, string cle, decimal defaut)
        {
            return ctx.ParametreValidations.Where(p => p.Cle == cle)
                      .Select(p => (decimal?)p.Valeur).FirstOrDefault() ?? defaut;
        }
    }
}
