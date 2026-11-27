using GestionCommande.Controllers;
using Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;

namespace Controllers
{
    public class CommandeController
    {
        public int Enregistrer(
            int codeClient,
            string adresseLivraison,
            List<LigneCommande> lignes)
        {
            // 1. Vérifier le client
            if (codeClient <= 0)
            {
                throw new Exception("Veuillez sélectionner un client.");
            }

            // 2. Vérifier l'adresse de livraison
            if (string.IsNullOrWhiteSpace(adresseLivraison))
            {
                throw new Exception(
                    "Veuillez saisir une adresse de livraison.");
            }

            // 3. Vérifier les lignes de commande
            if (lignes == null || lignes.Count == 0)
            {
                throw new Exception(
                    "Ajoutez au moins un article à la commande.");
            }

            foreach (LigneCommande ligne in lignes)
            {
                if (ligne.CodeArticle <= 0)
                {
                    throw new Exception("Un article est invalide.");
                }

                if (ligne.Quantite <= 0)
                {
                    throw new Exception(
                        "La quantité doit être supérieure à zéro.");
                }
            }

            using (SqlConnection cn = Connexion.GetConnection())
            {
                cn.Open();

                using (SqlTransaction transaction = cn.BeginTransaction())
                {
                    try
                    {
                        // Étape 1 : insérer la commande
                        string sqlCommande = @"
                            INSERT INTO [Commande]
                                (CodeClient, DateCommande, AdresseLivraison)
                            OUTPUT INSERTED.NumeroCommande
                            VALUES
                                (@client, SYSDATETIME(), @adresse);";

                        int numeroCommande;

                        using (SqlCommand cmd = new SqlCommand(
                            sqlCommande, cn, transaction))
                        {
                            cmd.Parameters.Add(
                                "@client", SqlDbType.Int).Value = codeClient;

                            cmd.Parameters.Add(
                                "@adresse", SqlDbType.NVarChar, 250).Value =
                                adresseLivraison.Trim();

                            numeroCommande = Convert.ToInt32(
                                cmd.ExecuteScalar());
                        }

                        // Étape 2 : insérer les lignes de commande
                        string sqlLigne = @"
                            INSERT INTO LigneCommande
                                (NumeroCommande, CodeArticle, Quantite)
                            VALUES
                                (@numero, @article, @quantite);";

                        foreach (LigneCommande ligne in lignes)
                        {
                            using (SqlCommand cmdLigne = new SqlCommand(
                                sqlLigne, cn, transaction))
                            {
                                cmdLigne.Parameters.Add(
                                    "@numero", SqlDbType.Int).Value =
                                    numeroCommande;

                                cmdLigne.Parameters.Add(
                                    "@article", SqlDbType.Int).Value =
                                    ligne.CodeArticle;

                                cmdLigne.Parameters.Add(
                                    "@quantite", SqlDbType.Int).Value =
                                    ligne.Quantite;

                                cmdLigne.ExecuteNonQuery();
                            }
                        }

                        // Étape 3 : valider la transaction
                        transaction.Commit();

                        return numeroCommande;
                    }
                    catch
                    {
                        // Annuler les insertions si une erreur survient
                        try
                        {
                            transaction.Rollback();
                        }
                        catch
                        {
                            // Ne pas masquer l'erreur initiale
                        }

                        throw;
                    }
                }
            }
        }
    }
}