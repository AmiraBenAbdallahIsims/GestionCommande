using System;
using System.Collections.Generic;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Gestion des comptes (ADMIN) : création des comptes internes, attribution
    /// des rôles, activation / désactivation, réinitialisation du mot de passe.
    /// </summary>
    public class UtilisateurController
    {
        public List<UtilisateurResume> GetAll()
        {
            Autorisation.Exiger(Permission.UtilisateursGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Utilisateurs
                    .AsNoTracking()
                    .OrderBy(u => u.Nom).ThenBy(u => u.Prenom)
                    .Select(u => new UtilisateurResume
                    {
                        IdUtilisateur = u.IdUtilisateur,
                        Nom = u.Nom,
                        Prenom = u.Prenom,
                        Email = u.Email,
                        CodeRole = u.CodeRole,
                        Actif = u.Actif,
                        DoitChangerMotDePasse = u.DoitChangerMotDePasse,
                        DateCreation = u.DateCreation,
                        DerniereConnexion = u.DerniereConnexion
                    })
                    .ToList();
            }
        }

        /// <summary>Crée un compte interne avec un mot de passe provisoire (à changer à la 1re connexion).</summary>
        public int CreerCompteInterne(string nom, string prenom, string email, string codeRole, string motDePasseProvisoire)
        {
            Autorisation.Exiger(Permission.UtilisateursGerer);

            string n = Verification.Requis(nom, "Le nom", 100);
            string p = Verification.Requis(prenom, "Le prénom", 100);
            string e = AuthController.ValiderEmail(email);
            VerifierRoleInterne(codeRole);

            string erreur = MotDePasse.Valider(motDePasseProvisoire);
            if (erreur != null)
                throw new BusinessException(erreur);

            using (var ctx = ContexteFactory.Creer())
            {
                if (ctx.Utilisateurs.Any(u => u.Email == e))
                    throw new DoublonException("Un compte existe déjà avec cet email.");

                MotDePasse.Empreinte empreinte = MotDePasse.Hacher(motDePasseProvisoire);

                var utilisateur = new Utilisateur
                {
                    Nom = n,
                    Prenom = p,
                    Email = e,
                    MotDePasseHash = empreinte.Hash,
                    MotDePasseSel = empreinte.Sel,
                    Iterations = empreinte.Iterations,
                    CodeRole = codeRole,
                    Actif = true,
                    DoitChangerMotDePasse = true,
                    DateCreation = DateTime.Now
                };

                ctx.Utilisateurs.Add(utilisateur);
                ctx.Sauvegarder();
                return utilisateur.IdUtilisateur;
            }
        }

        /// <summary>Modifie le rôle d'un compte interne.</summary>
        public void ModifierRole(int idUtilisateur, string codeRole)
        {
            Autorisation.Exiger(Permission.UtilisateursGerer);
            VerifierRoleInterne(codeRole);

            if (idUtilisateur == Session.IdUtilisateur)
                throw new BusinessException("Vous ne pouvez pas modifier votre propre rôle.");

            using (var ctx = ContexteFactory.Creer())
            {
                Utilisateur u = Trouver(ctx, idUtilisateur);

                if (u.CodeRole == CodesRole.Client)
                    throw new BusinessException(
                        "Un compte client ne peut pas recevoir un rôle interne. Créez un compte interne dédié.");

                if (u.CodeRole == CodesRole.Admin && codeRole != CodesRole.Admin && DernierAdminActif(ctx, u))
                    throw new BusinessException("Impossible : c'est le dernier administrateur actif.");

                u.CodeRole = codeRole;
                ctx.Sauvegarder();
            }
        }

        public void DefinirActif(int idUtilisateur, bool actif)
        {
            Autorisation.Exiger(Permission.UtilisateursGerer);

            if (!actif && idUtilisateur == Session.IdUtilisateur)
                throw new BusinessException("Vous ne pouvez pas désactiver votre propre compte.");

            using (var ctx = ContexteFactory.Creer())
            {
                Utilisateur u = Trouver(ctx, idUtilisateur);

                if (!actif && u.CodeRole == CodesRole.Admin && DernierAdminActif(ctx, u))
                    throw new BusinessException("Impossible : c'est le dernier administrateur actif.");

                u.Actif = actif;
                ctx.Sauvegarder();
            }
        }

        public void ReinitialiserMotDePasse(int idUtilisateur, string motDePasseProvisoire)
        {
            Autorisation.Exiger(Permission.UtilisateursGerer);

            string erreur = MotDePasse.Valider(motDePasseProvisoire);
            if (erreur != null)
                throw new BusinessException(erreur);

            using (var ctx = ContexteFactory.Creer())
            {
                Utilisateur u = Trouver(ctx, idUtilisateur);
                MotDePasse.Empreinte empreinte = MotDePasse.Hacher(motDePasseProvisoire);
                u.MotDePasseHash = empreinte.Hash;
                u.MotDePasseSel = empreinte.Sel;
                u.Iterations = empreinte.Iterations;
                u.DoitChangerMotDePasse = true;
                ctx.Sauvegarder();
            }
        }

        private static Utilisateur Trouver(GestionCommandeEntities ctx, int id)
        {
            Utilisateur u = ctx.Utilisateurs.Find(id);
            if (u == null)
                throw new EntiteIntrouvableException("Utilisateur introuvable.");
            return u;
        }

        private static bool DernierAdminActif(GestionCommandeEntities ctx, Utilisateur u)
        {
            return u.Actif && !ctx.Utilisateurs.Any(x => x.CodeRole == CodesRole.Admin && x.Actif &&
                                                         x.IdUtilisateur != u.IdUtilisateur);
        }

        private static void VerifierRoleInterne(string codeRole)
        {
            if (!CodesRole.Internes.Contains(codeRole))
                throw new BusinessException("Rôle invalide.");
        }
    }
}
