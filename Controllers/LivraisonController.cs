using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using Controllers.Securite;
using Controllers.Workflow;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Module Livraisons.
    /// - RESPONSABLE_LOGISTIQUE : planifie (commande PRETE → EN_COURS_LIVRAISON),
    ///   réaffecte, traite les retours.
    /// - LIVREUR : ne voit et ne met à jour QUE ses livraisons (EN_COURS, LIVREE, ECHEC).
    /// Échec : la commande redevient PRETE (replanification possible).
    /// Retour : stock réintégré, commande ANNULEE.
    /// Bon de livraison : émis automatiquement à la planification (même transaction),
    /// réceptionné à la confirmation, clos (NON_LIVRE) en cas d'échec.
    /// </summary>
    public class LivraisonController
    {
        /// <summary>Transitions autorisées pour une livraison.</summary>
        private static readonly Dictionary<string, string[]> Transitions = new Dictionary<string, string[]>
        {
            // Une livraison planifiée peut être confirmée directement (moins de clics pour le livreur).
            [StatutLivraison.Planifiee] = new[] { StatutLivraison.EnCours, StatutLivraison.Livree, StatutLivraison.Echec },
            [StatutLivraison.EnCours] = new[] { StatutLivraison.Livree, StatutLivraison.Echec },
            [StatutLivraison.Echec] = new[] { StatutLivraison.Retournee },
            [StatutLivraison.Livree] = new string[0],
            [StatutLivraison.Retournee] = new string[0]
        };

        // ==================================================================
        // Logistique
        // ==================================================================

        public List<CommandeResume> GetCommandesPretes()
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);
            // Une commande dont l'annulation est demandée ou acceptée ne part pas en livraison.
            return new CommandeController().GetCommandes(null, null, StatutCommande.Prete)
                .Where(c => !StatutAnnulation.Bloquante(c.AnnulationStatut))
                .ToList();
        }

        public List<UtilisateurResume> GetLivreurs()
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Utilisateurs.AsNoTracking()
                    .Where(u => u.CodeRole == CodesRole.Livreur && u.Actif)
                    .OrderBy(u => u.Prenom).ThenBy(u => u.Nom)
                    .Select(u => new UtilisateurResume
                    {
                        IdUtilisateur = u.IdUtilisateur, Nom = u.Nom, Prenom = u.Prenom,
                        Email = u.Email, CodeRole = u.CodeRole, Actif = u.Actif
                    })
                    .ToList();
            }
        }

        /// <summary>Planifie la livraison d'une commande prête et l'affecte à un livreur.</summary>
        public int Planifier(int numeroCommande, int idLivreur, DateTime datePlanifiee, string adresse = null)
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);

            if (datePlanifiee.Date < DateTime.Today)
                throw new BusinessException("La date planifiée ne peut pas être dans le passé.");

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes.FirstOrDefault(c => c.NumeroCommande == numeroCommande);
                if (commande == null)
                    throw new EntiteIntrouvableException("Commande introuvable.");

                if (commande.Statut != StatutCommande.Prete)
                    throw new BusinessException(
                        "Seule une commande prête peut être planifiée (statut actuel : « " +
                        StatutCommande.Libelle(commande.Statut) + " »).");

                if (StatutAnnulation.Bloquante(commande.AnnulationStatut))
                    throw new BusinessException(
                        "Livraison impossible : " + StatutAnnulation.Libelle(commande.AnnulationStatut).ToLower() + ".");

                VerifierLivreur(ctx, idLivreur);

                string adresseFinale = string.IsNullOrWhiteSpace(adresse)
                    ? commande.AdresseLivraison
                    : Verification.Requis(adresse, "L'adresse de livraison", 250);

                var livraison = new Livraison
                {
                    NumeroCommande = numeroCommande,
                    IdLivreur = idLivreur,
                    AdresseLivraison = adresseFinale,
                    DatePlanifiee = datePlanifiee.Date,
                    Statut = StatutLivraison.Planifiee,
                    DateCreation = DateTime.Now,
                    CreeParUtilisateurId = Session.Utilisateur.IdUtilisateur
                };

                Tracer(livraison, null, StatutLivraison.Planifiee, "Livraison planifiée");
                ctx.Livraisons.Add(livraison);

                WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.EnCoursLivraison,
                    "Livraison planifiée le " + datePlanifiee.ToString("dd/MM/yyyy"));

                // Bon de livraison émis dans la même transaction : pas de livraison sans bon.
                BonLivraisonOperations.Emettre(ctx, livraison);

                ctx.Sauvegarder();
                transaction.Commit();
                return livraison.IdLivraison;
            }
        }

        /// <summary>Change de livreur ou de date (livraison encore planifiée).</summary>
        public void Reaffecter(int idLivraison, int idLivreur, DateTime datePlanifiee)
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);

            if (datePlanifiee.Date < DateTime.Today)
                throw new BusinessException("La date planifiée ne peut pas être dans le passé.");

            using (var ctx = ContexteFactory.Creer())
            {
                Livraison livraison = Charger(ctx, idLivraison);

                if (livraison.Statut != StatutLivraison.Planifiee)
                    throw new BusinessException("Seule une livraison planifiée peut être réaffectée.");

                VerifierLivreur(ctx, idLivreur);
                livraison.IdLivreur = idLivreur;
                livraison.DatePlanifiee = datePlanifiee.Date;
                Tracer(livraison, livraison.Statut, livraison.Statut, "Réaffectation / changement de date");
                ctx.Sauvegarder();
            }
        }

        /// <summary>
        /// Retour définitif d'une livraison en échec : stock réintégré, commande annulée.
        /// Une commande déjà facturée ne peut pas être retournée ici (avoir hors périmètre).
        /// </summary>
        public void EnregistrerRetour(int idLivraison, string motif)
        {
            Autorisation.Exiger(Permission.LivraisonsPlanifier);
            string m = Verification.Requis(motif, "Le motif du retour", 500);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Livraison livraison = Charger(ctx, idLivraison);
                ChangerStatutLivraison(livraison, StatutLivraison.Retournee, m);

                Commande commande = ctx.Commandes.Include(c => c.LigneCommandes)
                                       .First(c => c.NumeroCommande == livraison.NumeroCommande);

                if (CommandeController.EstFacturee(ctx, commande.NumeroCommande))
                    throw new BusinessException(
                        "Cette commande est facturée : le retour doit être traité par la comptabilité (avoir).");

                foreach (LigneCommande ligne in commande.LigneCommandes)
                    StockOperations.MouvementCommande(ctx, ligne.CodeArticle, -ligne.Quantite,
                        commande.NumeroCommande, "Retour de livraison n° " + idLivraison);

                WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Annulee, "Marchandise retournée : " + m);

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        // ==================================================================
        // Livreur (uniquement ses livraisons)
        // ==================================================================

        public void Demarrer(int idLivraison)
        {
            MettreAJourParLivreur(idLivraison, StatutLivraison.EnCours, null);
        }

        /// <summary>
        /// Confirmation sans saisie de réception : possible seulement si la livraison n'a pas
        /// de bon (livraisons antérieures) ou si le client a déjà confirmé électroniquement.
        /// </summary>
        public void Confirmer(int idLivraison, string commentaire)
        {
            MettreAJourParLivreur(idLivraison, StatutLivraison.Livree, commentaire);
        }

        /// <summary>
        /// Confirmation avec le bon papier signé : enregistre le réceptionnaire, la date
        /// et les quantités livrées (réception complète), puis passe la livraison et la
        /// commande en LIVREE, le tout dans une transaction.
        /// </summary>
        public void ConfirmerAvecReception(int idLivraison, string nomRecepteur, string commentaire)
        {
            string nom = Verification.Requis(nomRecepteur, "Le nom du réceptionnaire", 150);
            MettreAJourParLivreur(idLivraison, StatutLivraison.Livree, commentaire, nom);
        }

        /// <summary>Échec de livraison : commentaire obligatoire, la commande redevient prête.</summary>
        public void SignalerEchec(int idLivraison, string commentaire)
        {
            Verification.Requis(commentaire, "Le commentaire (raison de l'échec)", 500);
            MettreAJourParLivreur(idLivraison, StatutLivraison.Echec, commentaire);
        }

        private void MettreAJourParLivreur(int idLivraison, string nouveau, string commentaire,
                                           string nomRecepteur = null)
        {
            Autorisation.Exiger(Permission.LivraisonsEffectuer);
            string c = Verification.Facultatif(commentaire, "Le commentaire", 500);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Livraison livraison = Charger(ctx, idLivraison);

                if (livraison.IdLivreur != Session.Utilisateur.IdUtilisateur)
                    throw new AccesRefuseException("Cette livraison ne vous est pas affectée.");

                ChangerStatutLivraison(livraison, nouveau, c);

                if (c != null)
                    livraison.Commentaire = c;

                Commande commande = ctx.Commandes.First(x => x.NumeroCommande == livraison.NumeroCommande);

                if (nouveau == StatutLivraison.Livree)
                {
                    EnregistrerReceptionBon(ctx, livraison, nomRecepteur, c);
                    livraison.DateLivraison = DateTime.Now;
                    WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Livree, "Livraison confirmée");
                }
                else if (nouveau == StatutLivraison.Echec)
                {
                    BonLivraisonOperations.MarquerNonLivre(ctx, livraison.IdLivraison);
                    WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Prete, "Échec de livraison : " + c);
                }

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        // ==================================================================
        // Consultation
        // ==================================================================

        /// <summary>
        /// Livraisons filtrées. Un LIVREUR ne voit que les siennes (quel que soit le filtre).
        /// </summary>
        public List<LivraisonResume> GetLivraisons(DateTime? du, DateTime? au, string statut)
        {
            Autorisation.ExigerUneDe(Permission.LivraisonsConsulter, Permission.LivraisonsEffectuer);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Livraison> requete = ctx.Livraisons.AsNoTracking();

                if (!Autorisation.Peut(Permission.LivraisonsConsulter))
                {
                    int moi = Session.Utilisateur.IdUtilisateur;
                    requete = requete.Where(l => l.IdLivreur == moi);
                }

                if (du.HasValue)
                {
                    DateTime d = du.Value.Date;
                    requete = requete.Where(l => l.DatePlanifiee >= d);
                }

                if (au.HasValue)
                {
                    DateTime f = au.Value.Date;
                    requete = requete.Where(l => l.DatePlanifiee <= f);
                }

                if (!string.IsNullOrEmpty(statut))
                    requete = requete.Where(l => l.Statut == statut);

                return requete
                    .OrderBy(l => l.DatePlanifiee).ThenBy(l => l.IdLivraison)
                    .Select(l => new LivraisonResume
                    {
                        IdLivraison = l.IdLivraison,
                        NumeroCommande = l.NumeroCommande,
                        Client = l.Commande.Client.Prenom + " " + l.Commande.Client.Nom,
                        TelephoneClient = l.Commande.Client.Telephone,
                        AdresseLivraison = l.AdresseLivraison,
                        DatePlanifiee = l.DatePlanifiee,
                        IdLivreur = l.IdLivreur,
                        Livreur = l.Livreur.Prenom + " " + l.Livreur.Nom,
                        Statut = l.Statut,
                        Commentaire = l.Commentaire,
                        DateLivraison = l.DateLivraison,
                        NombreArticles = l.Commande.LigneCommandes.Sum(x => (int?)x.Quantite) ?? 0,
                        NumeroBon = l.BonLivraisons.Select(b => b.NumeroBon).FirstOrDefault(),
                        IdBonLivraison = l.BonLivraisons.Select(b => (int?)b.IdBonLivraison).FirstOrDefault()
                    })
                    .ToList();
            }
        }

        /// <summary>Lignes à livrer (désignation, quantité) pour une livraison accessible.</summary>
        public List<LigneCommande> GetArticlesALivrer(int idLivraison)
        {
            Autorisation.ExigerUneDe(Permission.LivraisonsConsulter, Permission.LivraisonsEffectuer);

            using (var ctx = ContexteFactory.Creer())
            {
                Livraison livraison = Charger(ctx, idLivraison);

                if (!Autorisation.Peut(Permission.LivraisonsConsulter) &&
                    livraison.IdLivreur != Session.Utilisateur.IdUtilisateur)
                    throw new AccesRefuseException("Cette livraison ne vous est pas affectée.");

                List<LigneCommande> lignes = ctx.LigneCommandes.Include(l => l.Article).AsNoTracking()
                    .Where(l => l.NumeroCommande == livraison.NumeroCommande).ToList();

                foreach (LigneCommande l in lignes)
                    l.Designation = l.Article.Designation;

                return lignes;
            }
        }

        public List<HistoriqueLivraison> GetHistorique(int idLivraison)
        {
            GetArticlesALivrer(idLivraison); // droits

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.HistoriqueLivraisons.Include(h => h.Utilisateur).AsNoTracking()
                    .Where(h => h.IdLivraison == idLivraison)
                    .OrderBy(h => h.DateChangement).ThenBy(h => h.IdHistorique).ToList();
            }
        }

        // ==================================================================

        private static Livraison Charger(GestionCommandeEntities ctx, int idLivraison)
        {
            Livraison livraison = ctx.Livraisons.Find(idLivraison);
            if (livraison == null)
                throw new EntiteIntrouvableException("Livraison introuvable.");
            return livraison;
        }

        private static void VerifierLivreur(GestionCommandeEntities ctx, int idLivreur)
        {
            if (!ctx.Utilisateurs.Any(u => u.IdUtilisateur == idLivreur && u.CodeRole == CodesRole.Livreur && u.Actif))
                throw new BusinessException("Sélectionnez un livreur actif.");
        }

        private static void ChangerStatutLivraison(Livraison livraison, string nouveau, string commentaire)
        {
            if (!Transitions.TryGetValue(livraison.Statut, out string[] suivants) || !suivants.Contains(nouveau))
                throw new BusinessException(
                    "Changement impossible : livraison « " + StatutLivraison.Libelle(livraison.Statut) +
                    " » → « " + StatutLivraison.Libelle(nouveau) + " ».");

            string ancien = livraison.Statut;
            livraison.Statut = nouveau;
            Tracer(livraison, ancien, nouveau, commentaire);
        }

        /// <summary>
        /// Réception du bon à la confirmation : le réceptionnaire est obligatoire, sauf si le
        /// client a déjà confirmé électroniquement ou si la livraison n'a pas de bon.
        /// </summary>
        private static void EnregistrerReceptionBon(GestionCommandeEntities ctx, Livraison livraison,
                                                    string nomRecepteur, string commentaire)
        {
            BonLivraison bon = ctx.BonLivraisons.Include(b => b.LigneBonLivraisons)
                .FirstOrDefault(b => b.IdLivraison == livraison.IdLivraison);

            if (bon == null || bon.Statut == StatutBonLivraison.Receptionne)
                return;

            if (nomRecepteur == null)
                throw new BusinessException(
                    "Indiquez le nom de la personne qui a réceptionné la marchandise et signé le bon " +
                    bon.NumeroBon + ".");

            BonLivraisonOperations.ConfirmerReception(bon, nomRecepteur, commentaire, ModeConfirmationBon.Signature);
            Tracer(livraison, livraison.Statut, livraison.Statut,
                "Bon " + bon.NumeroBon + " signé par " + nomRecepteur);
        }

        /// <summary>Ajoute une ligne à l'historique de la livraison (aussi utilisé pour les bons).</summary>
        internal static void Tracer(Livraison livraison, string ancien, string nouveau, string commentaire)
        {
            livraison.HistoriqueLivraisons.Add(new HistoriqueLivraison
            {
                AncienStatut = ancien,
                NouveauStatut = nouveau,
                DateChangement = DateTime.Now,
                IdUtilisateur = Session.Utilisateur.IdUtilisateur,
                Commentaire = commentaire
            });
        }
    }
}
