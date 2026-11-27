
using GestionCommande.Controllers;
using Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Controllers
{
    public class ClientController
    {
        public List<Client> GetAll()
        {
            List<Client> clients = new List<Client>();

            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"SELECT CodeClient, Nom, Prenom, Adresse,
                         Telephone, Email
                  FROM Client
                  ORDER BY CodeClient DESC", cn))
            {
                cn.Open();

                using (SqlDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        clients.Add(new Client
                        {
                            CodeClient = Convert.ToInt32(r["CodeClient"]),
                            Nom = r["Nom"].ToString(),
                            Prenom = r["Prenom"].ToString(),
                            Adresse = r["Adresse"].ToString(),
                            Telephone = r["Telephone"].ToString(),
                            Email = r["Email"].ToString()
                        });
                    }
                }
            }

            return clients;
        }

        public void Ajouter(Client c)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"INSERT INTO Client
                    (Nom, Prenom, Adresse, Telephone, Email)
                  VALUES
                    (@Nom, @Prenom, @Adresse, @Telephone, @Email)", cn))
            {
                AjouterParametres(cmd, c);
                cn.Open();
                cmd.ExecuteNonQuery();
            }
        }

        public void Modifier(Client c)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                @"UPDATE Client
                  SET Nom=@Nom, Prenom=@Prenom, Adresse=@Adresse,
                      Telephone=@Telephone, Email=@Email
                  WHERE CodeClient=@CodeClient", cn))
            {
                AjouterParametres(cmd, c);
                cmd.Parameters.Add("@CodeClient", SqlDbType.Int).Value =
                    c.CodeClient;

                cn.Open();

                if (cmd.ExecuteNonQuery() == 0)
                    throw new Exception("Client introuvable.");
            }
        }

        public void Supprimer(int codeClient)
        {
            using (SqlConnection cn = Connexion.GetConnection())
            using (SqlCommand cmd = new SqlCommand(
                "DELETE FROM Client WHERE CodeClient=@CodeClient", cn))
            {
                cmd.Parameters.Add("@CodeClient", SqlDbType.Int).Value =
                    codeClient;

                cn.Open();

                if (cmd.ExecuteNonQuery() == 0)
                    throw new Exception("Client introuvable.");
            }
        }

        private void AjouterParametres(SqlCommand cmd, Client c)
        {
            cmd.Parameters.Add("@Nom", SqlDbType.NVarChar, 100).Value = c.Nom;
            cmd.Parameters.Add("@Prenom", SqlDbType.NVarChar, 100).Value = c.Prenom;
            cmd.Parameters.Add("@Adresse", SqlDbType.NVarChar, 250).Value = c.Adresse;
            cmd.Parameters.Add("@Telephone", SqlDbType.NVarChar, 20).Value = c.Telephone;
            cmd.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = c.Email;
        }
    }
}
