using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Module Bons de livraison (documents remis au client).
    /// - Émission automatique : LivraisonController.Planifier (même transaction).
    /// - Émission manuelle (livraisons planifiées avant cette évolution) : RESPONSABLE_LOGISTIQUE.
    /// - Consultation : ADMIN, COMMERCIAL (lecture seule), RESPONSABLE_STOCK,
    ///   RESPONSABLE_LOGISTIQUE, COMPTABLE (permission BonsLivraisonConsulter) ;
    ///   LIVREUR : uniquement les bons de SES livraisons ; CLIENT : uniquement ceux de SES commandes.
    /// - Réception : signée sur papier et saisie par le livreur (LivraisonController.ConfirmerAvecReception)
    ///   ou confirmée électroniquement par le client (ConfirmerReceptionClient).
    /// </summary>
    public class BonLivraisonController
    {
        // ==================================================================
        // Émission
        // ==================================================================

        /// <summary>
        /// Émet le bon d'une livraison planifiée ou en cours qui n'en a pas encore.
        /// </summary>
        /// <returns>Identifiant du bon créé.</returns>
        public int Generer(int idLivraison)
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Livraison livraison = ctx.Livraisons.Find(idLivraison);
                if (livraison == null)
                    throw new EntiteIntrouvableException("Livraison introuvable.");

                if (livraison.Statut != StatutLivraison.Planifiee && livraison.Statut != StatutLivraison.EnCours)
                    throw new BusinessException(
                        "Un bon ne peut être émis que pour une livraison planifiée ou en cours (statut actuel : « " +
                        StatutLivraison.Libelle(livraison.Statut) + " »).");

                BonLivraison bon = BonLivraisonOperations.Emettre(ctx, livraison);
                ctx.Sauvegarder();
                transaction.Commit();
                return bon.IdBonLivraison;
            }
        }

        // ==================================================================
        // Confirmation électronique par le client
        // ==================================================================

        /// <summary>
        /// Le client connecté confirme avoir reçu la marchandise d'un bon de SA commande.
        /// La livraison reste à confirmer par le livreur (sans nouvelle saisie).
        /// </summary>
        public void ConfirmerReceptionClient(int idBonLivraison, string commentaire)
        {
            Autorisation.Exiger(Permission.EspaceClient);
            string c = Verification.Facultatif(commentaire, "Le commentaire", 500);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                BonLivraison bon = ctx.BonLivraisons
                    .Include(b => b.LigneBonLivraisons)
                    .Include(b => b.Livraison.Commande)
                    .FirstOrDefault(b => b.IdBonLivraison == idBonLivraison);

                if (bon == null)
                    throw new EntiteIntrouvableException("Bon de livraison introuvable.");

                if (bon.Livraison.Commande.CodeClient != Session.Utilisateur.CodeClient)
                    throw new AccesRefuseException("Ce bon de livraison ne vous appartient pas.");

                if (bon.Livraison.Statut != StatutLivraison.Planifiee && bon.Livraison.Statut != StatutLivraison.EnCours)
                    throw new BusinessException(
                        "La réception ne peut être confirmée que pour une livraison en cours (statut actuel : « " +
                        StatutLivraison.Libelle(bon.Livraison.Statut) + " »).");

                BonLivraisonOperations.ConfirmerReception(bon, Session.Utilisateur.NomComplet, c,
                    ModeConfirmationBon.Electronique);
                LivraisonController.Tracer(bon.Livraison, bon.Livraison.Statut, bon.Livraison.Statut,
                    "Réception du bon " + bon.NumeroBon + " confirmée électroniquement par le client");

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        // ==================================================================
        // Consultation
        // ==================================================================

        /// <summary>Bon complet (en-tête + lignes) pour le détail et l'impression.</summary>
        public BonLivraison GetParId(int idBonLivraison)
        {
            ExigerConsultation();

            using (var ctx = ContexteFactory.Creer())
            {
                BonLivraison bon = Filtrer(ctx)
                    .Include(b => b.LigneBonLivraisons)
                    .Include(b => b.Livraison.Livreur)
                    .FirstOrDefault(b => b.IdBonLivraison == idBonLivraison);

                if (bon == null)
                {
                    if (ctx.BonLivraisons.Any(b => b.IdBonLivraison == idBonLivraison))
                        throw new AccesRefuseException("Vous n'avez pas accès à ce bon de livraison.");
                    throw new EntiteIntrouvableException("Bon de livraison introuvable.");
                }

                bon.NumeroCommande = bon.Livraison.NumeroCommande;
                bon.DatePlanifiee = bon.Livraison.DatePlanifiee;
                bon.StatutLivraison = bon.Livraison.Statut;
                bon.NomLivreur = (bon.Livraison.Livreur.Prenom + " " + bon.Livraison.Livreur.Nom).Trim();
                return bon;
            }
        }

        /// <summary>Bon par son numéro (BL-AAAA-NNNNN).</summary>
        public BonLivraison GetParNumero(string numeroBon)
        {
            ExigerConsultation();
            string numero = (numeroBon ?? "").Trim().ToUpperInvariant();

            using (var ctx = ContexteFactory.Creer())
            {
                int? id = ctx.BonLivraisons.Where(b => b.NumeroBon == numero)
                             .Select(b => (int?)b.IdBonLivraison).FirstOrDefault();
                if (id == null)
                    throw new EntiteIntrouvableException("Aucun bon de livraison ne porte le numéro « " + numero + " ».");
                return GetParId(id.Value);
            }
        }

        /// <summary>Identifiant du bon d'une livraison, ou null s'il n'a pas encore été émis.</summary>
        public int? GetIdParLivraison(int idLivraison)
        {
            ExigerConsultation();

            using (var ctx = ContexteFactory.Creer())
            {
                return Filtrer(ctx).Where(b => b.IdLivraison == idLivraison)
                                   .Select(b => (int?)b.IdBonLivraison).FirstOrDefault();
            }
        }

        /// <summary>Bons d'une commande (plusieurs en cas d'échec puis de replanification).</summary>
        public List<BonLivraisonResume> GetParCommande(int numeroCommande)
        {
            return Rechercher(null, numeroCommande, null, null, null, null, null);
        }

        /// <summary>Bons des livraisons d'un livreur (un livreur n'obtient que les siens).</summary>
        public List<BonLivraisonResume> GetParLivreur(int idLivreur)
        {
            return Rechercher(null, null, null, idLivreur, null, null, null);
        }

        /// <summary>
        /// Recherche multicritère (tous les critères sont facultatifs) : numéro de bon (partiel),
        /// commande, client (partiel), livreur, statut du bon, période d'émission.
        /// </summary>
        public List<BonLivraisonResume> Rechercher(string numeroBon, int? numeroCommande, string client,
                                                   int? idLivreur, string statut, DateTime? du, DateTime? au)
        {
            ExigerConsultation();

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<BonLivraison> requete = Filtrer(ctx).AsNoTracking();

                if (!string.IsNullOrWhiteSpace(numeroBon))
                {
                    string n = numeroBon.Trim();
                    requete = requete.Where(b => b.NumeroBon.Contains(n));
                }

                if (numeroCommande.HasValue)
                {
                    int nc = numeroCommande.Value;
                    requete = requete.Where(b => b.Livraison.NumeroCommande == nc);
                }

                if (!string.IsNullOrWhiteSpace(client))
                {
                    string cl = client.Trim();
                    requete = requete.Where(b => b.NomClient.Contains(cl));
                }

                if (idLivreur.HasValue)
                {
                    int lv = idLivreur.Value;
                    requete = requete.Where(b => b.Livraison.IdLivreur == lv);
                }

                if (!string.IsNullOrEmpty(statut))
                    requete = requete.Where(b => b.Statut == statut);

                if (du.HasValue)
                {
                    DateTime d = du.Value.Date;
                    requete = requete.Where(b => b.DateEmission >= d);
                }

                if (au.HasValue)
                {
                    DateTime f = au.Value.Date.AddDays(1);
                    requete = requete.Where(b => b.DateEmission < f);
                }

                return requete
                    .OrderByDescending(b => b.IdBonLivraison)
                    .Select(b => new BonLivraisonResume
                    {
                        IdBonLivraison = b.IdBonLivraison,
                        NumeroBon = b.NumeroBon,
                        DateEmission = b.DateEmission,
                        IdLivraison = b.IdLivraison,
                        NumeroCommande = b.Livraison.NumeroCommande,
                        NomClient = b.NomClient,
                        AdresseLivraison = b.AdresseLivraison,
                        IdLivreur = b.Livraison.IdLivreur,
                        Livreur = b.Livraison.Livreur.Prenom + " " + b.Livraison.Livreur.Nom,
                        DatePlanifiee = b.Livraison.DatePlanifiee,
                        StatutLivraison = b.Livraison.Statut,
                        Statut = b.Statut,
                        DateReception = b.DateReception,
                        NomRecepteur = b.NomRecepteur,
                        ModeConfirmation = b.ModeConfirmation,
                        NombreArticles = b.LigneBonLivraisons.Sum(l => (int?)l.QuantitePrevue) ?? 0
                    })
                    .ToList();
            }
        }

        /// <summary>Livreurs présents sur les bons visibles par l'utilisateur (filtre de recherche).</summary>
        public List<UtilisateurResume> GetLivreurs()
        {
            ExigerConsultation();

            using (var ctx = ContexteFactory.Creer())
            {
                return Filtrer(ctx).AsNoTracking()
                    .Select(b => new { b.Livraison.Livreur.IdUtilisateur, b.Livraison.Livreur.Nom, b.Livraison.Livreur.Prenom })
                    .Distinct()
                    .OrderBy(u => u.Prenom).ThenBy(u => u.Nom)
                    .ToList()
                    .Select(u => new UtilisateurResume { IdUtilisateur = u.IdUtilisateur, Nom = u.Nom, Prenom = u.Prenom })
                    .ToList();
            }
        }

        // ==================================================================

        private static void ExigerConsultation()
        {
            Autorisation.ExigerUneDe(Permission.BonsLivraisonConsulter, Permission.LivraisonsEffectuer,
                                     Permission.EspaceClient);
        }

        /// <summary>
        /// Périmètre de l'utilisateur connecté, appliqué DANS la requête :
        /// consultation complète, ou ses livraisons (livreur), ou ses commandes (client).
        /// </summary>
        private static IQueryable<BonLivraison> Filtrer(GestionCommandeEntities ctx)
        {
            IQueryable<BonLivraison> requete = ctx.BonLivraisons;

            if (Autorisation.Peut(Permission.BonsLivraisonConsulter))
                return requete;

            if (Autorisation.Peut(Permission.LivraisonsEffectuer))
            {
                int moi = Session.Utilisateur.IdUtilisateur;
                return requete.Where(b => b.Livraison.IdLivreur == moi);
            }

            if (Autorisation.Peut(Permission.EspaceClient))
            {
                int client = Session.Utilisateur.CodeClient ?? -1;
                return requete.Where(b => b.Livraison.Commande.CodeClient == client);
            }

            throw new AccesRefuseException("Vous n'avez pas accès aux bons de livraison.");
        }
    }
}
