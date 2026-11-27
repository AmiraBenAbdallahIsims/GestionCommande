using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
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
    /// Module H — achats et suivi financier des fournisseurs (version minimale).
    /// - Réception (RESPONSABLE_STOCK) : achat + lignes + entrées de stock, en UNE transaction.
    /// - Paiements (COMPTABLE) : lié à un achat (≤ reste à payer) ou avance (sans achat).
    /// - Solde = total des achats − total des paiements, toujours calculé, jamais stocké.
    /// - Montants non modifiables : annulation avec motif puis nouvelle saisie ;
    ///   les annulations restent visibles et sont exclues des calculs.
    /// </summary>
    public class AchatController
    {
        private static readonly CultureInfo Fr = new CultureInfo("fr-FR");

        // ==================================================================
        // Réceptions de marchandise
        // ==================================================================

        /// <summary>
        /// Enregistre une réception : chaque ligne (CodeArticle, Quantite, PrixAchatUnitaire)
        /// génère l'entrée de stock correspondante, liée à l'achat et au fournisseur.
        /// </summary>
        public int EnregistrerReception(int idFournisseur, string numeroBonLivraison, DateTime dateAchat,
                                        List<DetailAchat> lignes)
        {
            Autorisation.Exiger(Permission.AchatsGerer);

            string bon = Verification.Requis(numeroBonLivraison, "Le numéro du bon de livraison", 50);

            if (dateAchat.Date > DateTime.Today)
                throw new BusinessException("La date de réception ne peut pas être dans le futur.");

            if (lignes == null || lignes.Count == 0)
                throw new BusinessException("Ajoutez au moins un produit reçu.");

            foreach (DetailAchat l in lignes)
            {
                if (l.CodeArticle <= 0)
                    throw new BusinessException("Un produit est invalide.");
                if (l.Quantite <= 0)
                    throw new BusinessException("La quantité reçue doit être supérieure à zéro.");
                if (l.PrixAchatUnitaire <= 0)
                    throw new BusinessException("Le prix d'achat unitaire doit être supérieur à zéro.");
            }

            if (lignes.GroupBy(l => l.CodeArticle).Any(g => g.Count() > 1))
                throw new BusinessException("Un même produit apparaît sur plusieurs lignes : regroupez les quantités.");

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Fournisseur fournisseur = ctx.Fournisseurs.Find(idFournisseur);
                if (fournisseur == null)
                    throw new EntiteIntrouvableException("Fournisseur introuvable.");

                if (!fournisseur.Actif)
                    throw new BusinessException("Ce fournisseur est désactivé : il ne peut plus être utilisé pour un achat.");

                if (ctx.AchatFournisseurs.Any(a => a.IdFournisseur == idFournisseur &&
                                                   a.NumeroBonLivraison == bon && !a.Annule))
                    throw new DoublonException("Ce bon de livraison a déjà été enregistré pour ce fournisseur.");

                List<int> codes = lignes.Select(l => l.CodeArticle).ToList();
                if (ctx.Articles.Count(a => codes.Contains(a.CodeArticle)) != codes.Count)
                    throw new EntiteIntrouvableException("Un des produits n'existe plus.");

                var achat = new AchatFournisseur
                {
                    IdFournisseur = idFournisseur,
                    NumeroBonLivraison = bon,
                    DateAchat = dateAchat.Date == DateTime.Today ? DateTime.Now : dateAchat.Date,
                    Statut = StatutPaiementAchat.NonPaye,
                    CreeParUtilisateurId = Session.Utilisateur.IdUtilisateur
                };

                foreach (DetailAchat l in lignes)
                    achat.DetailAchats.Add(new DetailAchat
                    {
                        CodeArticle = l.CodeArticle,
                        Quantite = l.Quantite,
                        PrixAchatUnitaire = Arrondir(l.PrixAchatUnitaire)
                    });

                achat.MontantTotal = achat.DetailAchats.Sum(d => Arrondir(d.Quantite * d.PrixAchatUnitaire));

                ctx.AchatFournisseurs.Add(achat);
                ctx.Sauvegarder(); // IdAchat connu

                foreach (DetailAchat d in achat.DetailAchats)
                {
                    int? stockApres = StockOperations.AppliquerVariation(ctx, d.CodeArticle, d.Quantite);
                    StockOperations.Tracer(ctx, d.CodeArticle, TypeMouvementStock.Entree, d.Quantite,
                        stockApres.Value, null, "Réception bon n° " + bon, idFournisseur, achat.IdAchat);
                }

                ctx.Sauvegarder();
                transaction.Commit();
                return achat.IdAchat;
            }
        }

        /// <summary>
        /// Annule une réception (motif obligatoire) : le stock reçu est retiré.
        /// Refusé si des paiements non annulés y sont liés ou si le stock a déjà été consommé.
        /// </summary>
        public void AnnulerAchat(int idAchat, string motif)
        {
            Autorisation.Exiger(Permission.AchatsGerer);
            string m = Verification.Requis(motif, "Le motif d'annulation", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                AchatFournisseur achat = ctx.AchatFournisseurs.Include(a => a.DetailAchats)
                                            .FirstOrDefault(a => a.IdAchat == idAchat);
                if (achat == null)
                    throw new EntiteIntrouvableException("Achat introuvable.");

                if (achat.Annule)
                    throw new BusinessException("Cet achat est déjà annulé.");

                if (ctx.PaiementFournisseurs.Any(p => p.IdAchat == idAchat && !p.Annule))
                    throw new BusinessException(
                        "Des paiements sont liés à cet achat : le comptable doit d'abord les annuler.");

                foreach (DetailAchat d in achat.DetailAchats)
                {
                    int? stockApres = StockOperations.AppliquerVariation(ctx, d.CodeArticle, -d.Quantite);
                    if (stockApres == null)
                        throw new StockInsuffisantException(
                            "Annulation impossible : une partie du stock reçu (article n° " + d.CodeArticle +
                            ") a déjà été consommée. Faites un ajustement d'inventaire si nécessaire.");

                    StockOperations.Tracer(ctx, d.CodeArticle, TypeMouvementStock.Sortie, d.Quantite,
                        stockApres.Value, null, "Annulation réception bon n° " + achat.NumeroBonLivraison + " : " + m,
                        achat.IdFournisseur, achat.IdAchat);
                }

                achat.Annule = true;
                achat.MotifAnnulation = m;
                achat.DateAnnulation = DateTime.Now;
                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        public List<AchatResume> GetAchats(int? idFournisseur, DateTime du, DateTime au)
        {
            Autorisation.ExigerUneDe(Permission.AchatsConsulter, Permission.FinanceFournisseurConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<AchatFournisseur> requete = ctx.AchatFournisseurs.AsNoTracking()
                    .Where(a => a.DateAchat >= debut && a.DateAchat < fin);

                if (idFournisseur.HasValue)
                {
                    int id = idFournisseur.Value;
                    requete = requete.Where(a => a.IdFournisseur == id);
                }

                return requete.OrderByDescending(a => a.DateAchat).ThenByDescending(a => a.IdAchat)
                    .Select(a => new AchatResume
                    {
                        IdAchat = a.IdAchat,
                        IdFournisseur = a.IdFournisseur,
                        Fournisseur = a.Fournisseur.Nom,
                        NumeroBonLivraison = a.NumeroBonLivraison,
                        DateAchat = a.DateAchat,
                        MontantTotal = a.MontantTotal,
                        TotalPaye = a.PaiementFournisseurs.Where(p => !p.Annule).Sum(p => (decimal?)p.Montant) ?? 0m,
                        Statut = a.Statut,
                        Annule = a.Annule,
                        MotifAnnulation = a.MotifAnnulation,
                        NombreLignes = a.DetailAchats.Count()
                    })
                    .ToList();
            }
        }

        public List<DetailAchat> GetDetailAchat(int idAchat)
        {
            Autorisation.ExigerUneDe(Permission.AchatsConsulter, Permission.FinanceFournisseurConsulter);

            using (var ctx = ContexteFactory.Creer())
                return ctx.DetailAchats.Include(d => d.Article).AsNoTracking()
                          .Where(d => d.IdAchat == idAchat).OrderBy(d => d.IdDetailAchat).ToList();
        }

        // ==================================================================
        // Paiements fournisseur (COMPTABLE)
        // ==================================================================

        /// <param name="idAchat">Achat réglé, ou null pour une avance (montant libre).</param>
        public int EnregistrerPaiement(int idFournisseur, int? idAchat, decimal montant, string mode,
                                       string reference, DateTime datePaiement)
        {
            Autorisation.Exiger(Permission.PaiementsFournisseurGerer);

            if (montant <= 0)
                throw new BusinessException("Le montant doit être supérieur à zéro.");

            if (!ModePaiement.Fournisseurs.Contains(mode))
                throw new BusinessException("Mode de paiement invalide (espèces, virement ou chèque).");

            if (datePaiement.Date > DateTime.Today)
                throw new BusinessException("La date de paiement ne peut pas être dans le futur.");

            string refPaiement = Verification.Facultatif(reference, "La référence", 100);
            decimal m = Arrondir(montant);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                if (!ctx.Fournisseurs.Any(f => f.IdFournisseur == idFournisseur))
                    throw new EntiteIntrouvableException("Fournisseur introuvable.");

                AchatFournisseur achat = null;

                if (idAchat.HasValue)
                {
                    achat = ctx.AchatFournisseurs.Find(idAchat.Value);

                    if (achat == null || achat.IdFournisseur != idFournisseur)
                        throw new BusinessException("Cet achat n'appartient pas à ce fournisseur.");

                    if (achat.Annule)
                        throw new BusinessException("Cet achat est annulé : il ne peut pas être réglé.");

                    decimal reste = achat.MontantTotal - PayeSurAchat(ctx, achat.IdAchat);

                    if (reste <= 0)
                        throw new BusinessException("Cet achat est déjà entièrement payé.");

                    if (m > reste)
                        throw new BusinessException(
                            "Le montant dépasse le reste à payer de cet achat (" + reste.ToString("N3", Fr) +
                            " DT). Pour verser davantage, enregistrez une avance (sans achat).");
                }

                var paiement = new PaiementFournisseur
                {
                    IdFournisseur = idFournisseur,
                    IdAchat = idAchat,
                    Montant = m,
                    DatePaiement = datePaiement.Date == DateTime.Today ? DateTime.Now : datePaiement.Date,
                    Mode = mode,
                    Reference = refPaiement,
                    CreeParUtilisateurId = Session.Utilisateur.IdUtilisateur
                };

                ctx.PaiementFournisseurs.Add(paiement);
                ctx.Sauvegarder();

                if (achat != null)
                {
                    achat.Statut = CalculerStatut(achat.MontantTotal, PayeSurAchat(ctx, achat.IdAchat));
                    ctx.Sauvegarder();
                }

                transaction.Commit();
                return paiement.IdPaiementFournisseur;
            }
        }

        public void AnnulerPaiement(int idPaiement, string motif)
        {
            Autorisation.Exiger(Permission.PaiementsFournisseurGerer);
            string m = Verification.Requis(motif, "Le motif d'annulation", 250);

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                PaiementFournisseur paiement = ctx.PaiementFournisseurs.Find(idPaiement);
                if (paiement == null)
                    throw new EntiteIntrouvableException("Paiement introuvable.");

                if (paiement.Annule)
                    throw new BusinessException("Ce paiement est déjà annulé.");

                paiement.Annule = true;
                paiement.MotifAnnulation = m;
                paiement.DateAnnulation = DateTime.Now;
                ctx.Sauvegarder();

                if (paiement.IdAchat.HasValue)
                {
                    AchatFournisseur achat = ctx.AchatFournisseurs.Find(paiement.IdAchat.Value);
                    achat.Statut = CalculerStatut(achat.MontantTotal, PayeSurAchat(ctx, achat.IdAchat));
                    ctx.Sauvegarder();
                }

                transaction.Commit();
            }
        }

        public List<PaiementFournisseurResume> GetPaiements(int? idFournisseur, DateTime du, DateTime au)
        {
            Autorisation.ExigerUneDe(Permission.FinanceFournisseurConsulter, Permission.PaiementsFournisseurGerer);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<PaiementFournisseur> requete = ctx.PaiementFournisseurs.AsNoTracking()
                    .Where(p => p.DatePaiement >= debut && p.DatePaiement < fin);

                if (idFournisseur.HasValue)
                {
                    int id = idFournisseur.Value;
                    requete = requete.Where(p => p.IdFournisseur == id);
                }

                return requete.OrderByDescending(p => p.DatePaiement).ThenByDescending(p => p.IdPaiementFournisseur)
                    .Select(p => new PaiementFournisseurResume
                    {
                        IdPaiementFournisseur = p.IdPaiementFournisseur,
                        IdFournisseur = p.IdFournisseur,
                        Fournisseur = p.Fournisseur.Nom,
                        IdAchat = p.IdAchat,
                        NumeroBonLivraison = p.AchatFournisseur.NumeroBonLivraison,
                        Montant = p.Montant,
                        DatePaiement = p.DatePaiement,
                        Mode = p.Mode,
                        Reference = p.Reference,
                        Annule = p.Annule,
                        MotifAnnulation = p.MotifAnnulation
                    })
                    .ToList();
            }
        }

        // ==================================================================
        // Synthèse et indicateurs
        // ==================================================================

        public SyntheseFournisseur GetSynthese(int idFournisseur)
        {
            Autorisation.Exiger(Permission.FinanceFournisseurConsulter);

            using (var ctx = ContexteFactory.Creer())
            {
                SyntheseFournisseur s = Syntheses(ctx).FirstOrDefault(x => x.IdFournisseur == idFournisseur);
                if (s == null)
                    throw new EntiteIntrouvableException("Fournisseur introuvable.");
                return s;
            }
        }

        /// <summary>Synthèse de tous les fournisseurs, triée par reste à payer décroissant.</summary>
        public List<SyntheseFournisseur> GetSoldesFournisseurs()
        {
            Autorisation.ExigerUneDe(Permission.FinanceFournisseurConsulter, Permission.TableauFinancierConsulter);

            using (var ctx = ContexteFactory.Creer())
                return Syntheses(ctx).ToList().OrderByDescending(s => s.Solde).ToList();
        }

        /// <summary>Total des dettes fournisseurs (somme des soldes positifs).</summary>
        public decimal GetTotalDettes()
        {
            return GetSoldesFournisseurs().Where(s => s.Solde > 0).Sum(s => s.Solde);
        }

        /// <summary>Dépenses d'achat (réceptions non annulées) par mois.</summary>
        public List<DepensePeriode> GetDepensesParMois(DateTime du, DateTime au)
        {
            Autorisation.Exiger(Permission.TableauFinancierConsulter);

            DateTime debut = new DateTime(du.Year, du.Month, 1);
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                var donnees = ctx.AchatFournisseurs.AsNoTracking()
                    .Where(a => !a.Annule && a.DateAchat >= debut && a.DateAchat < fin)
                    .GroupBy(a => new { a.DateAchat.Year, a.DateAchat.Month })
                    .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(a => a.MontantTotal) })
                    .ToList();

                var resultat = new List<DepensePeriode>();
                for (DateTime p = debut; p < fin; p = p.AddMonths(1))
                {
                    var d = donnees.FirstOrDefault(x => x.Year == p.Year && x.Month == p.Month);
                    resultat.Add(new DepensePeriode
                    {
                        Debut = p,
                        Libelle = p.ToString("MMM yyyy", Fr),
                        MontantAchats = d != null ? d.Total : 0m
                    });
                }

                return resultat;
            }
        }

        // ==================================================================

        private static IQueryable<SyntheseFournisseur> Syntheses(GestionCommandeEntities ctx)
        {
            return ctx.Fournisseurs.AsNoTracking().Select(f => new SyntheseFournisseur
            {
                IdFournisseur = f.IdFournisseur,
                Nom = f.Nom,
                TotalAchats = f.AchatFournisseurs.Where(a => !a.Annule).Sum(a => (decimal?)a.MontantTotal) ?? 0m,
                TotalPaye = f.PaiementFournisseurs.Where(p => !p.Annule).Sum(p => (decimal?)p.Montant) ?? 0m,
                AvancesVersees = f.PaiementFournisseurs.Where(p => !p.Annule && p.IdAchat == null)
                                  .Sum(p => (decimal?)p.Montant) ?? 0m,
                DernierPaiement = f.PaiementFournisseurs.Where(p => !p.Annule)
                                   .Max(p => (DateTime?)p.DatePaiement)
            });
        }

        private static decimal PayeSurAchat(GestionCommandeEntities ctx, int idAchat)
        {
            return ctx.PaiementFournisseurs.Where(p => p.IdAchat == idAchat && !p.Annule)
                      .Sum(p => (decimal?)p.Montant) ?? 0m;
        }

        private static string CalculerStatut(decimal montant, decimal paye)
        {
            if (paye <= 0) return StatutPaiementAchat.NonPaye;
            return paye >= montant ? StatutPaiementAchat.Paye : StatutPaiementAchat.PartiellementPaye;
        }

        private static decimal Arrondir(decimal montant)
        {
            return Math.Round(montant, 3, MidpointRounding.AwayFromZero);
        }
    }
}
