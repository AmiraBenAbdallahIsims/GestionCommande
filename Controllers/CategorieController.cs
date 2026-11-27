
using GestionCommande.Controllers;
using Models;
using System;
using System.Collections.Generic;
using System.Data.SqlClient;

namespace Controllers
{
    public class CategorieController
    {
        public List<Categorie> GetAll()
        {
            List<Categorie> categories = new List<Categorie>();

            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                "SELECT CodeCategorie, Designation FROM Categorie ORDER BY Designation",
                cn))
            {
                cn.Open();

                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        categories.Add(new Categorie
                        {
                            CodeCategorie = Convert.ToInt32(r["CodeCategorie"]),
                            Designation = r["Designation"].ToString()
                        });
                    }
                }
            }

            return categories;
        }
    }
}
