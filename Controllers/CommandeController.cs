using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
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
    /// Gestion des commandes et de leur workflow.
    /// Règle de stock : le stock est retiré au passage à VALIDEE (automatique ou
    /// manuel), de façon atomique ; il est réintégré si une commande validée est
    /// annulée. En attente de validation, rien n'est retiré.
    /// </summary>
    public class CommandeController
    {
        private static readonly CultureInfo Fr = new CultureInfo("fr-FR");

        // ==================================================================
        // Création
        // ==================================================================

        /// <summary>Compatibilité : crée la commande et renvoie son numéro.</summary>
        public int Enregistrer(int codeClient, string adresseLivraison, List<LigneCommande> lignes)
        {
            return Creer(codeClient, adresseLivraison, lignes, 0m).NumeroCommande;
        }

        /// <summary>
        /// Crée une commande puis applique le contrôle automatique :
        /// aucun seuil dépassé et stock suffisant → VALIDEE (stock retiré) ;
        /// sinon → EN_ATTENTE_VALIDATION (motifs tracés dans l'historique).
        /// </summary>
        public ResultatCommande Creer(int codeClient, string adresseLivraison,
                                      List<LigneCommande> lignes, decimal remisePourcent)
        {
            string origine = VerifierDroitCreation(codeClient, remisePourcent);
            string adresse = Verification.Requis(adresseLivraison, "L'adresse de livraison", 250);
            Dictionary<int, int> quantites = ValiderLignes(lignes);
            ValiderRemise(remisePourcent);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                if (!ctx.Clients.Any(c => c.CodeClient == codeClient))
                    throw new EntiteIntrouvableException("Client introuvable.");

                Dictionary<int, Article> articles = ChargerArticles(ctx, quantites.Keys);
                List<string> motifs = ControleAutomatique(ctx, articles, quantites,
                    articles.ToDictionary(a => a.Key, a => a.Value.StockActuel), remisePourcent);

                var commande = new Commande
                {
                    CodeClient = codeClient,
                    DateCommande = DateTime.Now,
                    AdresseLivraison = adresse,
                    Statut = StatutCommande.EnAttenteValidation,
                    Origine = origine,
                    CreeParUtilisateurId = Session.IdUtilisateur,
                    RemisePourcent = remisePourcent
                };

                foreach (var q in quantites)
                    commande.LigneCommandes.Add(new LigneCommande
                    {
                        CodeArticle = q.Key,
                        Quantite = q.Value,
                        PrixUnitaire = articles[q.Key].PrixUnitaire // prix figé
                    });

                WorkflowCommande.TracerCreation(commande, motifs.Count == 0
                    ? "Création de la commande"
                    : "Validation manuelle requise : " + string.Join(" ; ", motifs));

                ctx.Commandes.Add(commande);
                ctx.Sauvegarder(); // NumeroCommande connu

                if (motifs.Count == 0)
                    ValiderEtRetirerStock(ctx, commande, quantites, articles,
                        "Validation automatique (aucun seuil dépassé, stock suffisant)", parSysteme: true);

                ctx.Sauvegarder();
                transaction.Commit();

                return new ResultatCommande
                {
                    NumeroCommande = commande.NumeroCommande,
                    Statut = commande.Statut,
                    MotifsValidation = motifs
                };
            }
        }

        // ==================================================================
        // Validation / refus (cas exceptionnels)
        // ==================================================================

        public void Valider(int numeroCommande)
        {
            Autorisation.Exiger(Permission.CommandesValider);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ChargerCommande(ctx, numeroCommande, avecLignes: true);
                VerifierDroitDecision(ctx, commande);
                ExigerStatut(commande, StatutCommande.EnAttenteValidation, "validée");

                Dictionary<int, int> quantites = commande.LigneCommandes.ToDictionary(l => l.CodeArticle, l => l.Quantite);
                Dictionary<int, Article> articles = ChargerArticles(ctx, quantites.Keys);

                List<string> manquants = Manquants(articles, quantites,
                    articles.ToDictionary(a => a.Key, a => a.Value.StockActuel));

                if (manquants.Count > 0)
                    throw new StockInsuffisantException(
                        "La commande ne peut pas être validée, stock insuffisant :\n" +
                        string.Join("\n", manquants) +
                        "\nRéapprovisionnez le stock ou modifiez la commande.");

                ValiderEtRetirerStock(ctx, commande, quantites, articles, "Validation manuelle", parSysteme: false);
                commande.ValideParUtilisateurId = Session.IdUtilisateur;

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        public void Refuser(int numeroCommande, string motif)
        {
            Autorisation.Exiger(Permission.CommandesValider);
            string m = Verification.Requis(motif, "Le motif du refus", 250);

            using (var ctx = ContexteFactory.Creer())
            {
                Commande commande = ChargerCommande(ctx, numeroCommande, avecLignes: false);
                VerifierDroitDecision(ctx, commande);
                ExigerStatut(commande, StatutCommande.EnAttenteValidation, "refusée");

                WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Refusee, m);
                commande.MotifRefus = m;
                commande.ValideParUtilisateurId = Session.IdUtilisateur;
                commande.DateValidation = DateTime.Now;
                ctx.Sauvegarder();
            }
        }

        // ==================================================================
        // Annulation
        // ==================================================================

        /// <summary>
        /// Annule une commande en attente ou validée (pas encore en préparation, non facturée).
        /// Le stock retiré à la validation est réintégré.
        /// </summary>
        public void Annuler(int numeroCommande, string motif = null)
        {
            Autorisation.ExigerUneDe(Permission.CommandesAnnuler, Permission.EspaceClient);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ChargerCommande(ctx, numeroCommande, avecLignes: true);
                VerifierProprietaireClient(commande);

                if (commande.Statut == StatutCommande.Annulee)
                    throw new BusinessException("Cette commande est déjà annulée.");

                if (commande.Statut != StatutCommande.EnAttenteValidation && commande.Statut != StatutCommande.Validee)
                    throw new BusinessException(
                        "Annulation impossible : la commande est « " + StatutCommande.Libelle(commande.Statut) +
                        " ». Une commande peut être annulée tant qu'elle n'est pas en préparation.");

                if (EstFacturee(ctx, numeroCommande))
                    throw new BusinessException("Une commande facturée ne peut pas être annulée.");

                if (commande.Statut == StatutCommande.Validee)
                    ReintegrerStock(ctx, commande, "Annulation de la commande n° " + numeroCommande);

                WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Annulee,
                    string.IsNullOrWhiteSpace(motif) ? "Annulation" : motif.Trim());

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        // ==================================================================
        // Préparation (RESPONSABLE_STOCK)
        // ==================================================================

        public void DemarrerPreparation(int numeroCommande)
        {
            ChangerStatutSimple(numeroCommande, StatutCommande.EnPreparation, "Préparation démarrée");
        }

        public void TerminerPreparation(int numeroCommande)
        {
            ChangerStatutSimple(numeroCommande, StatutCommande.Prete, "Commande prête à être livrée");
        }

        private void ChangerStatutSimple(int numeroCommande, string nouveau, string motif)
        {
            Autorisation.Exiger(Permission.CommandesPreparer);

            using (var ctx = ContexteFactory.Creer())
            {
                Commande commande = ChargerCommande(ctx, numeroCommande, avecLignes: false);
                WorkflowCommande.ChangerStatut(ctx, commande, nouveau, motif);
                ctx.Sauvegarder();
            }
        }

        // ==================================================================
        // Modification (en attente ou validée, non facturée)
        // ==================================================================

        /// <summary>
        /// Modifie client, adresse, remise et lignes, puis REFAIT le contrôle automatique :
        /// la commande devient VALIDEE (stock retiré selon les écarts) ou repasse
        /// EN_ATTENTE_VALIDATION (stock éventuellement retiré réintégré).
        /// Les lignes conservées gardent leur prix figé.
        /// </summary>
        public ResultatCommande ModifierCommande(int numeroCommande, int codeClient, string adresseLivraison,
                                                 List<LigneCommande> lignes, decimal? remisePourcent = null)
        {
            Autorisation.Exiger(Permission.CommandesModifier);

            if (codeClient <= 0)
                throw new BusinessException("Veuillez sélectionner un client.");

            string adresse = Verification.Requis(adresseLivraison, "L'adresse de livraison", 250);

            if (lignes == null || lignes.Count == 0)
                throw new BusinessException(
                    "La commande doit contenir au moins un article. " +
                    "Pour la supprimer, utilisez « Annuler la commande ».");

            Dictionary<int, int> nouvelles = ValiderLignes(lignes);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ChargerCommande(ctx, numeroCommande, avecLignes: true);

                if (commande.Statut != StatutCommande.EnAttenteValidation && commande.Statut != StatutCommande.Validee)
                    throw new BusinessException(
                        "Modification impossible : la commande est « " + StatutCommande.Libelle(commande.Statut) + " ».");

                if (EstFacturee(ctx, numeroCommande))
                    throw new BusinessException("Une commande facturée ne peut plus être modifiée.");

                if (!ctx.Clients.Any(c => c.CodeClient == codeClient))
                    throw new EntiteIntrouvableException("Client introuvable.");

                decimal remise = remisePourcent ?? commande.RemisePourcent;
                ValiderRemise(remise);

                bool etaitValidee = commande.Statut == StatutCommande.Validee;
                Dictionary<int, int> anciennes = commande.LigneCommandes.ToDictionary(l => l.CodeArticle, l => l.Quantite);
                Dictionary<int, Article> articles = ChargerArticles(ctx, nouvelles.Keys.Union(anciennes.Keys));

                // Disponible = stock actuel + ce que la commande a déjà retiré.
                Dictionary<int, int> disponible = articles.ToDictionary(a => a.Key, a => a.Value.StockActuel +
                    (etaitValidee && anciennes.ContainsKey(a.Key) ? anciennes[a.Key] : 0));

                List<string> motifs = ControleAutomatique(ctx, articles, nouvelles, disponible, remise,
                    prixFiges: commande.LigneCommandes.ToDictionary(l => l.CodeArticle, l => l.PrixUnitaire));
                bool seraValidee = motifs.Count == 0;
                string motifMouvement = "Modification de la commande n° " + numeroCommande;

                // 1. Stock : écart entre ce qui est retenu avant et après.
                foreach (int code in articles.Keys)
                {
                    int avant = etaitValidee && anciennes.ContainsKey(code) ? anciennes[code] : 0;
                    int apres = seraValidee && nouvelles.ContainsKey(code) ? nouvelles[code] : 0;

                    if (!StockOperations.MouvementCommande(ctx, code, apres - avant, numeroCommande, motifMouvement))
                        throw new StockInsuffisantException(
                            "Stock insuffisant pour « " + articles[code].Designation +
                            " » (modifié par un autre utilisateur). Veuillez réessayer.");
                }

                // 2. Lignes (prix figé conservé, nouveaux articles au prix actuel).
                foreach (LigneCommande existante in commande.LigneCommandes.ToList())
                {
                    if (nouvelles.ContainsKey(existante.CodeArticle))
                        existante.Quantite = nouvelles[existante.CodeArticle];
                    else
                        ctx.LigneCommandes.Remove(existante);
                }

                foreach (var n in nouvelles.Where(n => !anciennes.ContainsKey(n.Key)))
                    commande.LigneCommandes.Add(new LigneCommande
                    {
                        NumeroCommande = numeroCommande,
                        CodeArticle = n.Key,
                        Quantite = n.Value,
                        PrixUnitaire = articles[n.Key].PrixUnitaire
                    });

                // 3. En-tête.
                commande.CodeClient = codeClient;
                commande.AdresseLivraison = adresse;
                commande.RemisePourcent = remise;

                // 4. Statut.
                if (!etaitValidee && seraValidee)
                {
                    WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Validee,
                        "Validation automatique après modification", parSysteme: true);
                    commande.DateValidation = DateTime.Now;
                    commande.ValideParUtilisateurId = null;
                }
                else if (etaitValidee && !seraValidee)
                {
                    WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.EnAttenteValidation,
                        "Validation manuelle requise après modification : " + string.Join(" ; ", motifs));
                    commande.DateValidation = null;
                    commande.ValideParUtilisateurId = null;
                }

                ctx.Sauvegarder();
                transaction.Commit();

                return new ResultatCommande
                {
                    NumeroCommande = numeroCommande,
                    Statut = commande.Statut,
                    MotifsValidation = motifs
                };
            }
        }

        // ==================================================================
        // Consultation
        // ==================================================================

        /// <summary>Liste filtrable. Un CLIENT ne voit que ses propres commandes.</summary>
        public List<CommandeResume> GetCommandes(DateTime? du, DateTime? au, string statut, int? codeClient = null)
        {
            Autorisation.ExigerUneDe(Permission.CommandesConsulter, Permission.EspaceClient);

            if (Session.Utilisateur.CodeRole == CodesRole.Client)
                codeClient = Session.Utilisateur.CodeClient ?? -1;

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Commande> requete = ctx.Commandes.AsNoTracking();

                if (du.HasValue)
                {
                    DateTime debut = du.Value.Date;
                    requete = requete.Where(c => c.DateCommande >= debut);
                }

                if (au.HasValue)
                {
                    DateTime fin = au.Value.Date.AddDays(1);
                    requete = requete.Where(c => c.DateCommande < fin);
                }

                if (!string.IsNullOrEmpty(statut))
                    requete = requete.Where(c => c.Statut == statut);

                if (codeClient.HasValue)
                {
                    int code = codeClient.Value;
                    requete = requete.Where(c => c.CodeClient == code);
                }

                return Projeter(requete.OrderByDescending(c => c.NumeroCommande)).ToList();
            }
        }

        /// <summary>
        /// File « Commandes à valider » de l'utilisateur connecté :
        /// COMMERCIAL → commandes en attente qu'il n'a pas créées ;
        /// ADMIN → commandes en attente créées par un commercial (ou toutes s'il n'y a aucun commercial actif).
        /// </summary>
        public List<CommandeResume> GetCommandesAValider()
        {
            Autorisation.Exiger(Permission.CommandesValider);

            using (var ctx = ContexteFactory.Creer())
            {
                List<CommandeResume> enAttente = Projeter(ctx.Commandes.AsNoTracking()
                    .Where(c => c.Statut == StatutCommande.EnAttenteValidation)
                    .OrderBy(c => c.NumeroCommande)).ToList();

                int moi = Session.Utilisateur.IdUtilisateur;

                if (Session.Utilisateur.CodeRole == CodesRole.Admin)
                {
                    bool aucunCommercial = !ctx.Utilisateurs.Any(u => u.CodeRole == CodesRole.Commercial && u.Actif);
                    return enAttente.Where(c => aucunCommercial || c.CreeParRole == CodesRole.Commercial).ToList();
                }

                return enAttente.Where(c => c.CreeParUtilisateurId != moi).ToList();
            }
        }

        /// <summary>Commande complète (client, lignes, articles, créateur, validateur).</summary>
        public Commande GetDetail(int numeroCommande)
        {
            Autorisation.ExigerUneDe(Permission.CommandesConsulter, Permission.EspaceClient);

            using (var ctx = ContexteFactory.Creer())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.Client)
                    .Include(c => c.LigneCommandes.Select(l => l.Article))
                    .Include(c => c.CreePar)
                    .Include(c => c.ValidePar)
                    .AsNoTracking()
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new EntiteIntrouvableException("Commande introuvable.");

                VerifierProprietaireClient(commande);

                foreach (LigneCommande ligne in commande.LigneCommandes)
                    ligne.Designation = ligne.Article != null ? ligne.Article.Designation : "";

                return commande;
            }
        }

        /// <summary>Historique des changements de statut (du plus ancien au plus récent).</summary>
        public List<HistoriqueStatutCommande> GetHistorique(int numeroCommande)
        {
            GetDetail(numeroCommande); // contrôle des droits et de la propriété

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.HistoriqueStatutCommandes
                    .Include(h => h.Utilisateur)
                    .AsNoTracking()
                    .Where(h => h.NumeroCommande == numeroCommande)
                    .OrderBy(h => h.DateChangement).ThenBy(h => h.IdHistorique)
                    .ToList();
            }
        }

        // ==================================================================
        // Règles internes
        // ==================================================================

        /// <summary>Droit de créer + origine. Un CLIENT ne commande que pour lui-même, sans remise.</summary>
        private static string VerifierDroitCreation(int codeClient, decimal remise)
        {
            if (codeClient <= 0)
                throw new BusinessException("Veuillez sélectionner un client.");

            if (Session.EstConnecte && Session.Utilisateur.CodeRole == CodesRole.Client)
            {
                Autorisation.Exiger(Permission.EspaceClient);

                if (Session.Utilisateur.CodeClient != codeClient)
                    throw new AccesRefuseException("Vous ne pouvez commander que pour votre propre compte.");

                if (remise != 0)
                    throw new AccesRefuseException("Un client ne peut pas appliquer de remise.");

                return OrigineCommande.Client;
            }

            Autorisation.Exiger(Permission.CommandesCreer);
            return OrigineCommande.Commercial;
        }

        /// <summary>
        /// Qui peut valider/refuser : un COMMERCIAL, sauf pour ses propres commandes ;
        /// l'ADMIN uniquement pour les commandes créées par un commercial
        /// (ou si aucun commercial n'est actif).
        /// </summary>
        private static void VerifierDroitDecision(GestionCommandeEntities ctx, Commande commande)
        {
            string role = Session.Utilisateur.CodeRole;

            if (role == CodesRole.Commercial && commande.CreeParUtilisateurId == Session.Utilisateur.IdUtilisateur)
                throw new AccesRefuseException(
                    "Vous ne pouvez pas valider ou refuser une commande que vous avez créée : " +
                    "elle doit être traitée par l'administrateur.");

            if (role == CodesRole.Admin)
            {
                string roleCreateur = commande.CreeParUtilisateurId == null ? null
                    : ctx.Utilisateurs.Where(u => u.IdUtilisateur == commande.CreeParUtilisateurId)
                                      .Select(u => u.CodeRole).FirstOrDefault();

                bool aucunCommercial = !ctx.Utilisateurs.Any(u => u.CodeRole == CodesRole.Commercial && u.Actif);

                if (roleCreateur != CodesRole.Commercial && !aucunCommercial)
                    throw new AccesRefuseException(
                        "Cette commande doit être traitée par un commercial. L'administrateur n'intervient " +
                        "que pour les commandes créées par un commercial (ou en l'absence de commercial).");
            }
        }

        /// <summary>Un CLIENT n'accède qu'à ses propres commandes.</summary>
        private static void VerifierProprietaireClient(Commande commande)
        {
            if (Session.Utilisateur.CodeRole == CodesRole.Client &&
                commande.CodeClient != Session.Utilisateur.CodeClient)
                throw new AccesRefuseException("Cette commande ne vous appartient pas.");
        }

        private static void ExigerStatut(Commande commande, string attendu, string action)
        {
            if (commande.Statut != attendu)
                throw new BusinessException(
                    "La commande ne peut pas être " + action + " : elle est « " +
                    StatutCommande.Libelle(commande.Statut) + " ».");
        }

        /// <summary>
        /// Contrôle automatique : renvoie la liste des motifs de validation manuelle
        /// (vide = commande normale). Seuils lus dans ParametreValidation.
        /// </summary>
        private static List<string> ControleAutomatique(
            GestionCommandeEntities ctx, Dictionary<int, Article> articles, Dictionary<int, int> quantites,
            Dictionary<int, int> disponible, decimal remise, Dictionary<int, decimal> prixFiges = null)
        {
            decimal seuilMontant = ParametreController.Lire(ctx, ParametreController.CleSeuilMontant, 5000m);
            decimal seuilRemise = ParametreController.Lire(ctx, ParametreController.CleSeuilRemise, 10m);

            decimal brut = quantites.Sum(q =>
                (prixFiges != null && prixFiges.ContainsKey(q.Key) ? prixFiges[q.Key] : articles[q.Key].PrixUnitaire) * q.Value);
            decimal net = Math.Round(brut * (1 - remise / 100m), 3);

            var motifs = new List<string>();

            if (net > seuilMontant)
                motifs.Add("montant HT " + net.ToString("N3", Fr) + " DT supérieur au seuil de " +
                           seuilMontant.ToString("N3", Fr) + " DT");

            if (remise > seuilRemise)
                motifs.Add("remise de " + remise.ToString("0.##", Fr) + " % supérieure au seuil de " +
                           seuilRemise.ToString("0.##", Fr) + " %");

            List<string> manquants = Manquants(articles, quantites, disponible);
            if (manquants.Count > 0)
                motifs.Add("stock insuffisant (" + string.Join(", ", manquants.Select(m => m.TrimStart('-', ' '))) + ")");

            return motifs;
        }

        private static List<string> Manquants(Dictionary<int, Article> articles, Dictionary<int, int> quantites,
                                              Dictionary<int, int> disponible)
        {
            return quantites
                .Where(q => disponible[q.Key] < q.Value)
                .Select(q => "- " + articles[q.Key].Designation + " : demandé " + q.Value +
                             ", disponible " + disponible[q.Key])
                .ToList();
        }

        /// <summary>Retire le stock de chaque ligne (atomique) puis passe la commande à VALIDEE.</summary>
        private static void ValiderEtRetirerStock(GestionCommandeEntities ctx, Commande commande,
            Dictionary<int, int> quantites, Dictionary<int, Article> articles, string motif, bool parSysteme)
        {
            foreach (var q in quantites)
            {
                if (!StockOperations.MouvementCommande(ctx, q.Key, q.Value, commande.NumeroCommande,
                        "Commande n° " + commande.NumeroCommande))
                    throw new StockInsuffisantException(
                        "Stock insuffisant pour « " + articles[q.Key].Designation +
                        " » (modifié par un autre utilisateur). Veuillez réessayer.");
            }

            WorkflowCommande.ChangerStatut(ctx, commande, StatutCommande.Validee, motif, parSysteme);
            commande.DateValidation = DateTime.Now;
        }

        private static void ReintegrerStock(GestionCommandeEntities ctx, Commande commande, string motif)
        {
            foreach (LigneCommande ligne in commande.LigneCommandes)
            {
                if (!StockOperations.MouvementCommande(ctx, ligne.CodeArticle, -ligne.Quantite,
                        commande.NumeroCommande, motif))
                    throw new EntiteIntrouvableException("Article n° " + ligne.CodeArticle + " introuvable.");
            }
        }

        internal static bool EstFacturee(GestionCommandeEntities ctx, int numeroCommande)
        {
            return ctx.Factures.Any(f => f.NumeroCommande == numeroCommande);
        }

        private static Commande ChargerCommande(GestionCommandeEntities ctx, int numero, bool avecLignes)
        {
            IQueryable<Commande> requete = ctx.Commandes;
            if (avecLignes)
                requete = requete.Include(c => c.LigneCommandes);

            Commande commande = requete.FirstOrDefault(c => c.NumeroCommande == numero);
            if (commande == null)
                throw new EntiteIntrouvableException("Commande introuvable.");

            return commande;
        }

        private static Dictionary<int, Article> ChargerArticles(GestionCommandeEntities ctx, IEnumerable<int> codes)
        {
            List<int> liste = codes.Distinct().ToList();
            Dictionary<int, Article> articles = ctx.Articles.AsNoTracking()
                .Where(a => liste.Contains(a.CodeArticle))
                .ToDictionary(a => a.CodeArticle);

            foreach (int code in liste)
                if (!articles.ContainsKey(code))
                    throw new EntiteIntrouvableException("L'article n° " + code + " n'existe plus.");

            return articles;
        }

        private static Dictionary<int, int> ValiderLignes(List<LigneCommande> lignes)
        {
            if (lignes == null || lignes.Count == 0)
                throw new BusinessException("Ajoutez au moins un article à la commande.");

            foreach (LigneCommande ligne in lignes)
            {
                if (ligne.CodeArticle <= 0)
                    throw new BusinessException("Un article est invalide.");

                if (ligne.Quantite <= 0)
                    throw new BusinessException("La quantité doit être supérieure à zéro.");
            }

            // Une seule ligne par article (clé NumeroCommande + CodeArticle).
            return lignes.GroupBy(l => l.CodeArticle).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantite));
        }

        private static void ValiderRemise(decimal remise)
        {
            if (remise < 0 || remise > 100)
                throw new BusinessException("La remise doit être comprise entre 0 et 100 %.");
        }

        private static IQueryable<CommandeResume> Projeter(IQueryable<Commande> requete)
        {
            return requete.Select(c => new CommandeResume
            {
                NumeroCommande = c.NumeroCommande,
                DateCommande = c.DateCommande,
                CodeClient = c.CodeClient,
                Client = c.Client.Prenom + " " + c.Client.Nom,
                AdresseLivraison = c.AdresseLivraison,
                Statut = c.Statut,
                Origine = c.Origine,
                CreeParUtilisateurId = c.CreeParUtilisateurId,
                CreePar = c.CreePar.Prenom + " " + c.CreePar.Nom,
                CreeParRole = c.CreePar.CodeRole,
                RemisePourcent = c.RemisePourcent,
                NombreArticles = c.LigneCommandes.Sum(l => (int?)l.Quantite) ?? 0,
                TotalHT = (c.LigneCommandes.Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m)
                          * (1 - c.RemisePourcent / 100m),
                CodeFacture = c.Factures.Select(f => f.CodeFacture).FirstOrDefault(),
                StatutLivraison = c.Livraisons.OrderByDescending(l => l.IdLivraison)
                                   .Select(l => l.Statut).FirstOrDefault()
            });
        }
    }
}
