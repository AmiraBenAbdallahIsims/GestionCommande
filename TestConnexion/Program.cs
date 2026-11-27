using System;
using GestionCommande.Controllers;

namespace TestConnexion
{
    class Program
    {
        static void Main(string[] args)
        {
            try
            {
                using (var cn = Connexion.GetConnection())
                {
                    Console.WriteLine("Connexion en cours...");
                    cn.Open();

                    Console.WriteLine("Connexion réussie !");
                    Console.WriteLine("Serveur : " + cn.DataSource);
                    Console.WriteLine("Base de données : " + cn.Database);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("Échec de la connexion !");
                Console.WriteLine(ex.Message);
            }

            Console.WriteLine("\nAppuie sur une touche pour fermer...");
            Console.ReadKey();
        }
    }
}