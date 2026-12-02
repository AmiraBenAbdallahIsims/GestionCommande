using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers.Internal
{
    /// <summary>
    /// Règles du bon de livraison partagées par LivraisonController (émission automatique
    /// à la planification, réception à la confirmation, clôture en cas d'échec) et
    /// BonLivraisonController (émission manuelle, confirmation électronique du client).
    /// Les droits sont vérifiés par l'appelant ; ces méthodes travaillent dans SA transaction.
    /// </summary>
    internal static class BonLivraisonOperations
    {
        /// <summary>
        /// Émet le bon d'une livraison : copie figée du client, de l'adresse et des articles,
        /// quantités prévues = quantité commandée − quantités déjà réceptionnées sur les bons
        /// précédents de la même commande. Enregistre (pour obtenir le numéro BL-...) et
        /// trace l'émission dans l'historique de la livraison.
        /// </summary>
        /// <exception cref="DoublonException">Un bon existe déjà pour cette livraison.</exception>
        internal static BonLivraison Emettre(GestionCommandeEntities ctx, Livraison livraison)
        {
            if (livraison.IdLivraison != 0 &&
                ctx.BonLivraisons.Any(b => b.IdLivraison == livraison.IdLivraison))
                throw new DoublonException("Un bon de livraison a déjà été émis pour cette livraison.");

            int numeroCommande = livraison.NumeroCommande;

            Client client = ctx.Commandes.Where(c => c.NumeroCommande == numeroCommande)
                                         .Select(c => c.Client).First();

            List<LigneCommande> lignes = ctx.LigneCommandes.Include(l => l.Article)
                .Where(l => l.NumeroCommande == numeroCommande)
                .OrderBy(l => l.CodeArticle).ToList();

            // Quantités déjà livrées (bons réceptionnés) : prépare les livraisons partielles.
            Dictionary<int, int> dejaLivre = ctx.LigneBonLivraisons
                .Where(l => l.NumeroCommande == numeroCommande &&
                            l.BonLivraison.Statut == StatutBonLivraison.Receptionne)
                .GroupBy(l => l.CodeArticle)
                .Select(g => new { g.Key, Total = g.Sum(x => x.QuantiteLivree ?? 0) })
                .ToDictionary(x => x.Key, x => x.Total);

            var bon = new BonLivraison
            {
                Livraison = livraison,
                DateEmission = DateTime.Now,
                NomClient = Tronquer((client.Prenom + " " + client.Nom).Trim(), 201),
                TelephoneClient = client.Telephone,
                AdresseLivraison = livraison.AdresseLivraison,
                Statut = StatutBonLivraison.Emis,
                EmisParUtilisateurId = Session.Utilisateur.IdUtilisateur
            };

            foreach (LigneCommande l in lignes)
            {
                dejaLivre.TryGetValue(l.CodeArticle, out int livre);
                int reste = l.Quantite - livre;
                if (reste <= 0)
                    continue;

                bon.LigneBonLivraisons.Add(new LigneBonLivraison
                {
                    NumeroCommande = numeroCommande,
                    CodeArticle = l.CodeArticle,
                    Designation = Tronquer(l.Article.Designation, 150),
                    QuantitePrevue = reste
                });
            }

            if (bon.LigneBonLivraisons.Count == 0)
                throw new BusinessException(
                    "Tous les articles de la commande n° " + numeroCommande + " ont déjà été livrés : " +
                    "aucun bon de livraison à émettre.");

            ctx.BonLivraisons.Add(bon);
            ctx.Sauvegarder(); // NumeroBon est calculé par SQL Server et relu après l'insertion

            LivraisonController.Tracer(livraison, livraison.Statut, livraison.Statut,
                "Bon de livraison " + bon.NumeroBon + " émis");
            return bon;
        }

        /// <summary>
        /// Enregistre la réception complète : chaque quantité livrée = quantité prévue
        /// (réception partielle non gérée dans cette version).
        /// </summary>
        internal static void ConfirmerReception(BonLivraison bon, string nomRecepteur,
                                                string commentaire, string mode)
        {
            if (bon.Statut != StatutBonLivraison.Emis)
                throw new BusinessException(
                    "La réception du bon " + bon.NumeroBon + " ne peut plus être confirmée (statut : « " +
                    StatutBonLivraison.Libelle(bon.Statut) + " »).");

            foreach (LigneBonLivraison ligne in bon.LigneBonLivraisons)
                ligne.QuantiteLivree = ligne.QuantitePrevue;

            bon.Statut = StatutBonLivraison.Receptionne;
            bon.DateReception = DateTime.Now;
            bon.NomRecepteur = nomRecepteur;
            bon.CommentaireReception = commentaire;
            bon.ModeConfirmation = mode;
            bon.ConfirmeParUtilisateurId = Session.Utilisateur.IdUtilisateur;
        }

        /// <summary>Livraison en échec : le bon émis est clos (un nouveau bon suivra la replanification).</summary>
        internal static void MarquerNonLivre(GestionCommandeEntities ctx, int idLivraison)
        {
            BonLivraison bon = ctx.BonLivraisons.FirstOrDefault(b => b.IdLivraison == idLivraison);
            if (bon != null && bon.Statut == StatutBonLivraison.Emis)
                bon.Statut = StatutBonLivraison.NonLivre;
        }

        private static string Tronquer(string texte, int longueur)
        {
            texte = texte ?? "";
            return texte.Length <= longueur ? texte : texte.Substring(0, longueur);
        }
    }
}
