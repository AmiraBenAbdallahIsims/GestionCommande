using System;
using System.Data.Entity;
using System.Linq;
using DataAccess;

namespace TestConnexion
{
    /// <summary>
    /// Test de connexion et de validation du modèle Entity Framework.
    /// Une requête est exécutée sur chaque table : si le modèle EDMX ne
    /// correspond pas à la base, EF lève une exception explicite.
    /// </summary>
    class Program
    {
        static int Main(string[] args)
        {
            bool interactif = !args.Contains("--no-pause");
            int code = 0;

            try
            {
                using (var ctx = ContexteFactory.Creer())
                {
                    Console.WriteLine("Connexion en cours...");

                    if (!ctx.Database.Exists())
                        throw new Exception("La base de données est introuvable.");

                    Console.WriteLine("Connexion réussie !");
                    Console.WriteLine("Serveur : " + ctx.Database.Connection.DataSource);
                    Console.WriteLine("Base de données : " + ctx.Database.Connection.Database);
                    Console.WriteLine();
                    Console.WriteLine("Validation du modèle Entity Framework :");

                    Afficher("Categories", ctx.Categories.Count());
                    Afficher("Articles", ctx.Articles.Count());
                    Afficher("Clients", ctx.Clients.Count());
                    Afficher("Commandes", ctx.Commandes.Count());
                    Afficher("LigneCommandes", ctx.LigneCommandes.Count());
                    Afficher("MouvementStocks", ctx.MouvementStocks.Count());
                    Afficher("Factures", ctx.Factures.Count());
                    Afficher("LigneFactures", ctx.LigneFactures.Count());

                    // Chargement complet d'un graphe (vérifie les associations).
                    var commande = ctx.Commandes
                        .Include(c => c.Client)
                        .Include(c => c.LigneCommandes.Select(l => l.Article.Categorie))
                        .AsNoTracking()
                        .OrderBy(c => c.NumeroCommande)
                        .FirstOrDefault();

                    if (commande != null)
                    {
                        Console.WriteLine();
                        Console.WriteLine("Commande n° {0} - {1} - {2} ligne(s) - statut {3}",
                            commande.NumeroCommande,
                            commande.Client.NomComplet,
                            commande.LigneCommandes.Count,
                            commande.Statut);
                    }
                }

                Console.WriteLine();
                Console.WriteLine("Modèle EF valide.");
            }
            catch (Exception ex)
            {
                code = 1;
                Console.WriteLine("Échec !");

                for (Exception e = ex; e != null; e = e.InnerException)
                    Console.WriteLine(" - " + e.GetType().Name + " : " + e.Message);
            }

            if (interactif)
            {
                Console.WriteLine("\nAppuie sur une touche pour fermer...");
                Console.ReadKey();
            }

            return code;
        }

        private static void Afficher(string table, int nombre)
        {
            Console.WriteLine("  {0,-16} {1,5} ligne(s)", table, nombre);
        }
    }
}
