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
    /// Factures clients et paiements clients.
    /// Règles :
    ///  - une facture par commande, possible dès que la commande est validée
    ///    (ni en attente, ni refusée, ni annulée) ; elle verrouille la commande ;
    ///  - prix HT = prix figé des lignes ; TVA = taux de l'article ; remise de la commande ;
    ///  - montants au millime ; TTC = HT net + TVA + timbre fiscal ;
    ///  - client et désignations copiés (la facture ne change plus) ;
    ///  - paiements : jamais au-delà du reste à payer ; annulation avec motif ;
    ///    statut NON_PAYEE / PARTIELLEMENT_PAYEE / PAYEE recalculé à chaque opération.
    /// </summary>
    public class FactureController
    {
        // ==================================================================
        // Factures
        // ==================================================================

        public Facture GenererDepuisCommande(int numeroCommande)
        {
            Autorisation.Exiger(Permission.FacturesGerer);
            int numeroFacture;

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.Client)
                    .Include(c => c.LigneCommandes.Select(l => l.Article))
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new EntiteIntrouvableException("Commande introuvable.");

                if (!StatutCommande.AvecStockRetire.Contains(commande.Statut))
                    throw new BusinessException(
                        "Cette commande ne peut pas être facturée : elle est « " +
                        StatutCommande.Libelle(commande.Statut) + " ».");

                string codeExistant = ctx.Factures.Where(f => f.NumeroCommande == numeroCommande)
                                         .Select(f => f.CodeFacture).FirstOrDefault();
                if (codeExistant != null)
                    throw new BusinessException("Cette commande est déjà facturée (" + codeExistant + ").");

                if (commande.LigneCommandes.Count == 0)
                    throw new BusinessException("La commande ne contient aucune ligne.");

                Facture facture = Construire(commande);
                ctx.Factures.Add(facture);
                ctx.Sauvegarder();
                transaction.Commit();
                numeroFacture = facture.NumeroFacture;
            }

            return GetFacture(numeroFacture);
        }

        private static Facture Construire(Commande commande)
        {
            Client client = commande.Client;
            decimal taux = commande.RemisePourcent / 100m;

            var facture = new Facture
            {
                DateFacture = DateTime.Now,
                NumeroCommande = commande.NumeroCommande,
                DateCommande = commande.DateCommande,
                CodeClient = client.CodeClient,
                NomClient = client.Nom,
                PrenomClient = client.Prenom,
                AdresseClient = client.Adresse ?? "",
                TelephoneClient = client.Telephone ?? "",
                EmailClient = client.Email ?? "",
                AdresseLivraison = commande.AdresseLivraison,
                TimbreFiscal = ParametresApplication.TimbreFiscal,
                RemisePourcent = commande.RemisePourcent,
                StatutPaiement = StatutPaiementFacture.NonPayee
            };

            foreach (LigneCommande ligne in commande.LigneCommandes.OrderBy(l => l.CodeArticle))
            {
                decimal montantHT = Arrondir(ligne.PrixUnitaire * ligne.Quantite);   // brut
                decimal netHT = Arrondir(montantHT * (1 - taux));                     // après remise
                decimal tva = Arrondir(netHT * ligne.Article.TauxTVA / 100m);

                facture.LigneFactures.Add(new LigneFacture
                {
                    CodeArticle = ligne.CodeArticle,
                    Designation = ligne.Article.Designation,
                    PrixUnitaireHT = ligne.PrixUnitaire,
                    Quantite = ligne.Quantite,
                    TauxTVA = ligne.Article.TauxTVA,
                    MontantHT = montantHT,
                    MontantTVA = tva,
                    MontantTTC = netHT + tva
                });
            }

            decimal brut = facture.LigneFactures.Sum(l => l.MontantHT);
            facture.MontantRemise = Arrondir(brut * taux);
            facture.TotalHT = brut - facture.MontantRemise;
            facture.TotalTVA = facture.LigneFactures.Sum(l => l.MontantTVA);
            facture.TotalTTC = facture.TotalHT + facture.TotalTVA + facture.TimbreFiscal;
            return facture;
        }

        public Facture GetFacture(int numeroFacture)
        {
            Autorisation.ExigerUneDe(Permission.FacturesConsulter, Permission.EspaceClient);

            using (var ctx = ContexteFactory.Creer())
            {
                Facture facture = ctx.Factures
                    .Include(f => f.LigneFactures)
                    .AsNoTracking()
                    .FirstOrDefault(f => f.NumeroFacture == numeroFacture);

                if (facture == null)
                    throw new EntiteIntrouvableException("Facture introuvable.");

                VerifierProprietaire(facture.CodeClient);
                return facture;
            }
        }

        public int? GetNumeroFactureDeCommande(int numeroCommande)
        {
            Autorisation.ExigerUneDe(Permission.FacturesConsulter, Permission.CommandesConsulter, Permission.EspaceClient);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Factures.Where(f => f.NumeroCommande == numeroCommande)
                          .Select(f => (int?)f.NumeroFacture).FirstOrDefault();
            }
        }

        /// <summary>Factures d'une période avec montant payé et reste à payer.</summary>
        public List<FactureResume> GetFactures(DateTime du, DateTime au, string statutPaiement = null)
        {
            Autorisation.ExigerUneDe(Permission.FacturesConsulter, Permission.EspaceClient);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Facture> requete = ctx.Factures.AsNoTracking()
                    .Where(f => f.DateFacture >= debut && f.DateFacture < fin);

                if (Session.Utilisateur.CodeRole == CodesRole.Client)
                {
                    int code = Session.Utilisateur.CodeClient ?? -1;
                    requete = requete.Where(f => f.CodeClient == code);
                }

                if (!string.IsNullOrEmpty(statutPaiement))
                    requete = requete.Where(f => f.StatutPaiement == statutPaiement);

                return requete
                    .OrderByDescending(f => f.NumeroFacture)
                    .Select(f => new FactureResume
                    {
                        NumeroFacture = f.NumeroFacture,
                        CodeFacture = f.CodeFacture,
                        DateFacture = f.DateFacture,
                        NumeroCommande = f.NumeroCommande,
                        Client = f.PrenomClient + " " + f.NomClient,
                        TotalHT = f.TotalHT,
                        TotalTVA = f.TotalTVA,
                        TimbreFiscal = f.TimbreFiscal,
                        TotalTTC = f.TotalTTC,
                        TotalPaye = f.Paiements.Where(p => !p.Annule).Sum(p => (decimal?)p.Montant) ?? 0m,
                        StatutPaiement = f.StatutPaiement
                    })
                    .ToList();
            }
        }

        // ==================================================================
        // Paiements clients
        // ==================================================================

        public List<Paiement> GetPaiements(int numeroFacture)
        {
            GetFacture(numeroFacture); // droits + propriété

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Paiements.Include(p => p.CreePar).AsNoTracking()
                          .Where(p => p.NumeroFacture == numeroFacture)
                          .OrderBy(p => p.DatePaiement).ToList();
            }
        }

        /// <summary>Enregistre un paiement (jamais au-delà du reste à payer).</summary>
        /// <returns>Le nouveau statut de paiement de la facture.</returns>
        public string EnregistrerPaiement(int numeroFacture, decimal montant, string mode, string reference)
        {
            Autorisation.Exiger(Permission.PaiementsClientsGerer);

            if (montant <= 0)
                throw new BusinessException("Le montant doit être supérieur à zéro.");

            if (!ModePaiement.Clients.Contains(mode))
                throw new BusinessException("Mode de paiement invalide.");

            string refPaiement = Verification.Facultatif(reference, "La référence", 100);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Facture facture = ctx.Factures.Find(numeroFacture);
                if (facture == null)
                    throw new EntiteIntrouvableException("Facture introuvable.");

                decimal reste = facture.TotalTTC - TotalPaye(ctx, numeroFacture);

                if (reste <= 0)
                    throw new BusinessException("Cette facture est déjà entièrement payée.");

                if (montant > reste)
                    throw new BusinessException(
                        "Le montant dépasse le reste à payer (" + reste.ToString("N3") + " DT).");

                ctx.Paiements.Add(new Paiement
                {
                    NumeroFacture = numeroFacture,
                    Montant = Arrondir(montant),
                    DatePaiement = DateTime.Now,
                    Mode = mode,
                    Reference = refPaiement,
                    CreeParUtilisateurId = Session.Utilisateur.IdUtilisateur
                });
                ctx.Sauvegarder();

                facture.StatutPaiement = CalculerStatut(facture.TotalTTC, TotalPaye(ctx, numeroFacture));
                ctx.Sauvegarder();
                transaction.Commit();
                return facture.StatutPaiement;
            }
        }

        /// <summary>Annule un paiement (motif obligatoire) ; il reste visible dans l'historique.</summary>
        public void AnnulerPaiement(int idPaiement, string motif)
        {
            Autorisation.Exiger(Permission.PaiementsClientsGerer);
            string m = Verification.Requis(motif, "Le motif d'annulation", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Paiement paiement = ctx.Paiements.Find(idPaiement);
                if (paiement == null)
                    throw new EntiteIntrouvableException("Paiement introuvable.");

                if (paiement.Annule)
                    throw new BusinessException("Ce paiement est déjà annulé.");

                paiement.Annule = true;
                paiement.MotifAnnulation = m;
                ctx.Sauvegarder();

                Facture facture = ctx.Factures.Find(paiement.NumeroFacture);
                facture.StatutPaiement = CalculerStatut(facture.TotalTTC, TotalPaye(ctx, facture.NumeroFacture));
                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        // ==================================================================

        private static decimal TotalPaye(GestionCommandeEntities ctx, int numeroFacture)
        {
            return ctx.Paiements.Where(p => p.NumeroFacture == numeroFacture && !p.Annule)
                      .Sum(p => (decimal?)p.Montant) ?? 0m;
        }

        internal static string CalculerStatut(decimal totalTTC, decimal paye)
        {
            if (paye <= 0) return StatutPaiementFacture.NonPayee;
            return paye >= totalTTC ? StatutPaiementFacture.Payee : StatutPaiementFacture.PartiellementPayee;
        }

        private static void VerifierProprietaire(int codeClient)
        {
            if (Session.Utilisateur.CodeRole == CodesRole.Client && Session.Utilisateur.CodeClient != codeClient)
                throw new AccesRefuseException("Cette facture ne vous appartient pas.");
        }

        /// <summary>Arrondi au millime (3 décimales), règle commerciale.</summary>
        private static decimal Arrondir(decimal montant)
        {
            return Math.Round(montant, 3, MidpointRounding.AwayFromZero);
        }
    }
}
