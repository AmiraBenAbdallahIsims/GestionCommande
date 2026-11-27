
using System.Data.SqlClient;

namespace GestionCommande.Controllers
{
    public static class Connexion
    {
        private static readonly string chaine =
            @"Server=AmiraPc\MSSQLSERVER01;Database=GestionCommande;Integrated Security=True;TrustServerCertificate=True;";

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(chaine);
        }
    }
}
+++++