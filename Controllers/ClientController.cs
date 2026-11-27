using System.Collections.Generic;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// CRUD des clients (Entity Framework).
    /// Les signatures publiques sont identiques à la version ADO.NET.
    /// </summary>
    public class ClientController
    {
        public List<Client> GetAll()
        {
            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Clients
                    .AsNoTracking()
                    .OrderByDescending(c => c.CodeClient)
                    .ToList();
            }
        }

        public void Ajouter(Client c)
        {
            var nouveau = new Client();
            CopierEtValider(c, nouveau);

            using (var ctx = ContexteFactory.Creer())
            {
                ctx.Clients.Add(nouveau);
                ctx.Sauvegarder();
            }

            c.CodeClient = nouveau.CodeClient;
        }

        public void Modifier(Client c)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Client existant = ctx.Clients.Find(c.CodeClient);

                if (existant == null)
                    throw new BusinessException("Client introuvable.");

                CopierEtValider(c, existant);
                ctx.Sauvegarder();
            }
        }

        public void Supprimer(int codeClient)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Client existant = ctx.Clients.Find(codeClient);

                if (existant == null)
                    throw new BusinessException("Client introuvable.");

                if (ctx.Commandes.Any(cmd => cmd.CodeClient == codeClient))
                    throw new BusinessException(
                        "Ce client est lié à une ou plusieurs commandes : suppression impossible.");

                ctx.Clients.Remove(existant);
                ctx.Sauvegarder();
            }
        }

        /// <summary>Valide les champs (longueurs = colonnes SQL) et les copie.</summary>
        private static void CopierEtValider(Client source, Client cible)
        {
            cible.Nom = Verification.Requis(source.Nom, "Le nom", 100);
            cible.Prenom = Verification.Requis(source.Prenom, "Le prénom", 100);
            cible.Adresse = Verification.Requis(source.Adresse, "L'adresse", 250);
            cible.Telephone = Verification.Requis(source.Telephone, "Le téléphone", 20);
            cible.Email = Verification.Requis(source.Email, "L'email", 150);
        }
    }
}
