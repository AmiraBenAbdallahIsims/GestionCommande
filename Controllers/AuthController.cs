using System;
using System.Linq;
using System.Net.Mail;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// Connexion, inscription publique (rôle CLIENT imposé), déconnexion et
    /// changement de mot de passe. Les identifiants sont vérifiés ici, côté métier.
    /// </summary>
    public class AuthController
    {
        /// <summary>Message unique : ne révèle pas si l'email existe.</summary>
        private const string IdentifiantsIncorrects = "Email ou mot de passe incorrect.";

        public UtilisateurConnecte Connecter(string email, string motDePasse)
        {
            string e = NormaliserEmail(email);

            if (e.Length == 0 || string.IsNullOrEmpty(motDePasse))
                throw new BusinessException("Saisissez votre email et votre mot de passe.");

            using (var ctx = ContexteFactory.Creer())
            {
                Utilisateur u = ctx.Utilisateurs.FirstOrDefault(x => x.Email == e);

                if (u == null || !MotDePasse.Verifier(motDePasse, u.MotDePasseHash, u.MotDePasseSel, u.Iterations))
                    throw new BusinessException(IdentifiantsIncorrects);

                if (!u.Actif)
                    throw new BusinessException(
                        "Votre compte est désactivé. Contactez l'administrateur.");

                u.DerniereConnexion = DateTime.Now;
                ctx.Sauvegarder();

                int? codeClient = null;
                if (u.CodeRole == CodesRole.Client)
                    codeClient = ctx.Clients.Where(c => c.UtilisateurId == u.IdUtilisateur)
                                            .Select(c => (int?)c.CodeClient).FirstOrDefault();

                var connecte = new UtilisateurConnecte
                {
                    IdUtilisateur = u.IdUtilisateur,
                    Nom = u.Nom,
                    Prenom = u.Prenom,
                    Email = u.Email,
                    CodeRole = u.CodeRole,
                    DoitChangerMotDePasse = u.DoitChangerMotDePasse,
                    CodeClient = codeClient
                };

                Session.Ouvrir(connecte);
                return connecte;
            }
        }

        public void Deconnecter()
        {
            Session.Fermer();
        }

        /// <summary>
        /// Inscription publique. Le rôle est TOUJOURS CLIENT (aucun choix possible).
        /// Une fiche client est créée et liée au compte. Si une fiche existe déjà avec
        /// cet email, elle n'est PAS liée automatiquement (l'email n'est pas vérifié) :
        /// le service commercial la reliera après contrôle.
        /// </summary>
        /// <returns>Message de confirmation à afficher.</returns>
        public string Inscrire(string nom, string prenom, string email, string motDePasse, string confirmation)
        {
            string n = Verification.Requis(nom, "Le nom", 100);
            string p = Verification.Requis(prenom, "Le prénom", 100);
            string e = ValiderEmail(email);

            string erreur = MotDePasse.Valider(motDePasse);
            if (erreur != null)
                throw new BusinessException(erreur);

            if (motDePasse != confirmation)
                throw new BusinessException("La confirmation ne correspond pas au mot de passe.");

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                if (ctx.Utilisateurs.Any(u => u.Email == e))
                    throw new DoublonException("Un compte existe déjà avec cet email.");

                MotDePasse.Empreinte empreinte = MotDePasse.Hacher(motDePasse);

                var utilisateur = new Utilisateur
                {
                    Nom = n,
                    Prenom = p,
                    Email = e,
                    MotDePasseHash = empreinte.Hash,
                    MotDePasseSel = empreinte.Sel,
                    Iterations = empreinte.Iterations,
                    CodeRole = CodesRole.Client,      // imposé : jamais choisi par l'utilisateur
                    Actif = true,
                    DoitChangerMotDePasse = false,
                    DateCreation = DateTime.Now
                };

                ctx.Utilisateurs.Add(utilisateur);
                ctx.Sauvegarder();

                string message;
                if (ctx.Clients.Any(c => c.Email == e))
                {
                    message = "Votre compte est créé. Une fiche client existe déjà avec cet email : " +
                              "notre service commercial la reliera à votre compte après vérification.";
                }
                else
                {
                    ctx.Clients.Add(new Client
                    {
                        Nom = n,
                        Prenom = p,
                        Email = e,
                        Adresse = "",
                        Telephone = "",
                        UtilisateurId = utilisateur.IdUtilisateur
                    });
                    ctx.Sauvegarder();
                    message = "Votre compte client est créé. Vous pouvez vous connecter.";
                }

                transaction.Commit();
                return message;
            }
        }

        /// <summary>Changement du mot de passe de l'utilisateur connecté.</summary>
        public void ChangerMotDePasse(string ancien, string nouveau, string confirmation)
        {
            if (!Session.EstConnecte)
                throw new AccesRefuseException("Vous devez être connecté.");

            string erreur = MotDePasse.Valider(nouveau);
            if (erreur != null)
                throw new BusinessException(erreur);

            if (nouveau != confirmation)
                throw new BusinessException("La confirmation ne correspond pas au nouveau mot de passe.");

            if (nouveau == ancien)
                throw new BusinessException("Le nouveau mot de passe doit être différent de l'ancien.");

            using (var ctx = ContexteFactory.Creer())
            {
                Utilisateur u = ctx.Utilisateurs.Find(Session.Utilisateur.IdUtilisateur);

                if (u == null || !MotDePasse.Verifier(ancien, u.MotDePasseHash, u.MotDePasseSel, u.Iterations))
                    throw new BusinessException("Le mot de passe actuel est incorrect.");

                MotDePasse.Empreinte empreinte = MotDePasse.Hacher(nouveau);
                u.MotDePasseHash = empreinte.Hash;
                u.MotDePasseSel = empreinte.Sel;
                u.Iterations = empreinte.Iterations;
                u.DoitChangerMotDePasse = false;
                ctx.Sauvegarder();
            }

            Session.Utilisateur.DoitChangerMotDePasse = false;
        }

        internal static string NormaliserEmail(string email)
        {
            return (email ?? "").Trim().ToLowerInvariant();
        }

        /// <summary>Email obligatoire, format valide, 150 caractères maximum.</summary>
        internal static string ValiderEmail(string email)
        {
            string e = NormaliserEmail(email);

            if (e.Length == 0)
                throw new DonneeInvalideException("L'email est obligatoire.");

            if (e.Length > 150)
                throw new DonneeInvalideException("L'email ne doit pas dépasser 150 caractères.");

            try
            {
                var adresse = new MailAddress(e);
                if (adresse.Address != e || !e.Contains("."))
                    throw new FormatException();
            }
            catch (FormatException)
            {
                throw new DonneeInvalideException("Le format de l'email est invalide.");
            }

            return e;
        }
    }
}
