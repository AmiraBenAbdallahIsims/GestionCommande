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
    /// CRUD des clients (Entity Framework). Les signatures historiques sont conservées.
    /// Doublons évités : l'email client est unique.
    /// </summary>
    public class ClientController
    {
        public List<Client> GetAll()
        {
            return Rechercher(null);
        }

        /// <summary>Recherche sur nom, prénom, email ou téléphone (null = tous).</summary>
        public List<Client> Rechercher(string texte)
        {
            Autorisation.Exiger(Permission.ClientsConsulter);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Client> requete = ctx.Clients.AsNoTracking();

                if (!string.IsNullOrWhiteSpace(texte))
                {
                    string t = texte.Trim();
                    requete = requete.Where(c => c.Nom.Contains(t) || c.Prenom.Contains(t) ||
                                                 c.Email.Contains(t) || c.Telephone.Contains(t));
                }

                return requete.OrderByDescending(c => c.CodeClient).ToList();
            }
        }

        /// <summary>Fiche client du CLIENT connecté (null si son compte n'est pas encore relié à une fiche).</summary>
        public Client GetMaFiche()
        {
            Autorisation.Exiger(Permission.EspaceClient);

            int? code = Session.Utilisateur.CodeClient;
            if (code == null)
                return null;

            using (var ctx = ContexteFactory.Creer())
                return ctx.Clients.AsNoTracking().FirstOrDefault(c => c.CodeClient == code.Value);
        }

        public void Ajouter(Client c)
        {
            Autorisation.Exiger(Permission.ClientsGerer);
            var nouveau = new Client();

            using (var ctx = ContexteFactory.Creer())
            {
                CopierEtValider(ctx, c, nouveau, 0);
                ctx.Clients.Add(nouveau);
                ctx.Sauvegarder();
            }

            c.CodeClient = nouveau.CodeClient;
        }

        public void Modifier(Client c)
        {
            Autorisation.Exiger(Permission.ClientsGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                Client existant = ctx.Clients.Find(c.CodeClient);

                if (existant == null)
                    throw new EntiteIntrouvableException("Client introuvable.");

                CopierEtValider(ctx, c, existant, c.CodeClient);
                ctx.Sauvegarder();
            }
        }

        public void Supprimer(int codeClient)
        {
            Autorisation.Exiger(Permission.ClientsGerer);

            using (var ctx = ContexteFactory.Creer())
            {
                Client existant = ctx.Clients.Find(codeClient);

                if (existant == null)
                    throw new EntiteIntrouvableException("Client introuvable.");

                if (ctx.Commandes.Any(cmd => cmd.CodeClient == codeClient))
                    throw new BusinessException(
                        "Ce client est lié à une ou plusieurs commandes : suppression impossible.");

                if (existant.UtilisateurId != null)
                    throw new BusinessException(
                        "Ce client possède un compte utilisateur : désactivez le compte plutôt que de supprimer la fiche.");

                ctx.Clients.Remove(existant);
                ctx.Sauvegarder();
            }
        }

        /// <summary>
        /// Relie une fiche client à un compte CLIENT inscrit (après vérification par le commercial).
        /// </summary>
        public void LierCompte(int codeClient, string emailCompte)
        {
            Autorisation.Exiger(Permission.ClientsGerer);
            string email = AuthController.NormaliserEmail(emailCompte);

            using (var ctx = ContexteFactory.Creer())
            {
                Client client = ctx.Clients.Find(codeClient);
                if (client == null)
                    throw new EntiteIntrouvableException("Client introuvable.");

                Utilisateur compte = ctx.Utilisateurs.FirstOrDefault(u => u.Email == email);
                if (compte == null || compte.CodeRole != CodesRole.Client)
                    throw new BusinessException("Aucun compte client inscrit avec cet email.");

                if (ctx.Clients.Any(c => c.UtilisateurId == compte.IdUtilisateur && c.CodeClient != codeClient))
                    throw new DoublonException("Ce compte est déjà relié à une autre fiche client.");

                client.UtilisateurId = compte.IdUtilisateur;
                ctx.Sauvegarder();
            }
        }

        /// <summary>Valide les champs (longueurs = colonnes SQL), l'unicité de l'email, et les copie.</summary>
        private static void CopierEtValider(GestionCommandeEntities ctx, Client source, Client cible, int codeActuel)
        {
            cible.Nom = Verification.Requis(source.Nom, "Le nom", 100);
            cible.Prenom = Verification.Requis(source.Prenom, "Le prénom", 100);
            cible.Adresse = Verification.Requis(source.Adresse, "L'adresse", 250);
            cible.Telephone = Verification.Requis(source.Telephone, "Le téléphone", 20);
            string email = AuthController.ValiderEmail(source.Email);

            if (ctx.Clients.Any(c => c.Email == email && c.CodeClient != codeActuel))
                throw new DoublonException("Un client existe déjà avec cet email.");

            cible.Email = email;
        }
    }
}
