
using GestionCommande.Controllers;
using Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Controllers
{
    public class ArticleController
    {
        public List<Article> GetAll()
        {
            List<Article> articles = new List<Article>();

            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"SELECT CodeArticle, Designation, PrixUnitaire,
                         CodeCategorie
                  FROM Article
                  ORDER BY CodeArticle DESC", cn))
            {
                cn.Open();

                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        articles.Add(new Article
                        {
                            CodeArticle = Convert.ToInt32(r["CodeArticle"]),
                            Designation = r["Designation"].ToString(),
                            PrixUnitaire = Convert.ToDecimal(r["PrixUnitaire"]),
                            CodeCategorie = Convert.ToInt32(r["CodeCategorie"])
                        });
                    }
                }
            }

            return articles;
        }

        public void Ajouter(Article a)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"INSERT INTO Article
                    (Designation, PrixUnitaire, CodeCategorie)
                  VALUES
                    (@Designation, @PrixUnitaire, @CodeCategorie)", cn))
            {
                AjouterParametres(cmd, a);
                cn.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public void Modifier(Article a)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"UPDATE Article
                  SET Designation=@Designation,
                      PrixUnitaire=@PrixUnitaire,
                      CodeCategorie=@CodeCategorie
                  WHERE CodeArticle=@CodeArticle", cn))
            {
                AjouterParametres(cmd, a);
                cmd.Parameters.Add("@CodeArticle", SqlDbType.Int).Value =
                    a.CodeArticle;

                cn.Open();

                if (cmd.ExecuteNonQuery() == 0)
                    throw new Exception("Article introuvable.");
            }
        }

        public void Supprimer(int codeArticle)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                "DELETE FROM Article WHERE CodeArticle=@CodeArticle", cn))
            {
                cmd.Parameters.Add("@CodeArticle", SqlDbType.Int).Value =
                    codeArticle;

                cn.Open();

                if (cmd.ExecuteNonQuery() == 0)
                    throw new Exception("Article introuvable.");
            }
        }

        private void AjouterParametres(SqlCommand cmd, Article a)
        {
            cmd.Parameters.Add("@Designation", SqlDbType.NVarChar, 150).Value =
                a.Designation;

            SqlParameter prix = cmd.Parameters.Add(
                "@PrixUnitaire", SqlDbType.Decimal);
            prix.Precision = 10;
            prix.Scale = 2;
            prix.Value = a.PrixUnitaire;

            cmd.Parameters.Add("@CodeCategorie", SqlDbType.Int).Value =
                a.CodeCategorie;
        }
    }
}
