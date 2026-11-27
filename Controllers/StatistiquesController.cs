using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using Controllers.Securite;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Module Analytics (lecture seule, ADMIN et COMMERCIAL) — données réelles SQL Server.
    /// Définitions :
    ///  - chiffre d'affaires HT = commandes validées et suivantes (stock retiré),
    ///    prix figés x quantités, remise de la commande déduite ;
    ///  - CA facturé TTC = total TTC des factures émises sur la période ;
    ///  - bornes de dates inclusives.
    /// </summary>
    public class StatistiquesController
    {
        private static readonly CultureInfo Fr = new CultureInfo("fr-FR");

        /// <summary>Statuts comptés dans le chiffre d'affaires.</summary>
        private static readonly string[] StatutsCA = StatutCommande.AvecStockRetire;

        private static readonly string[] StatutsEnCours =
        {
            StatutCommande.Validee, StatutCommande.EnPreparation, StatutCommande.Prete, StatutCommande.EnCoursLivraison
        };

        public IndicateursCles GetIndicateurs(DateTime du, DateTime au)
        {
            Autorisation.Exiger(Permission.StatistiquesConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Commande> periode = Periode(ctx, debut, fin);
                IQueryable<Commande> ca = periode.Where(c => StatutsCA.Contains(c.Statut));

                int nombreCA = ca.Count();
                decimal montant = ca.SelectMany(c => c.LigneCommandes)
                    .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite * (1 - l.Commande.RemisePourcent / 100m))) ?? 0m;

                IQueryable<Livraison> livraisons = ctx.Livraisons
                    .Where(l => l.DateCreation >= debut && l.DateCreation < fin);

                return new IndicateursCles
                {
                    NombreCommandes = periode.Count(),
                    CommandesEnAttente = periode.Count(c => c.Statut == StatutCommande.EnAttenteValidation),
                    CommandesEnCours = periode.Count(c => StatutsEnCours.Contains(c.Statut)),
                    CommandesTerminees = periode.Count(c => c.Statut == StatutCommande.Livree),
                    NombreCommandesAnnulees = periode.Count(c => c.Statut == StatutCommande.Annulee),
                    CommandesRefusees = periode.Count(c => c.Statut == StatutCommande.Refusee),
                    ChiffreAffairesHT = Math.Round(montant, 3),
                    ChiffreAffairesFactureTTC = ctx.Factures
                        .Where(f => f.DateFacture >= debut && f.DateFacture < fin)
                        .Sum(f => (decimal?)f.TotalTTC) ?? 0m,
                    PanierMoyenHT = nombreCA == 0 ? 0m : Math.Round(montant / nombreCA, 3),
                    NombreClientsActifs = ca.Select(c => c.CodeClient).Distinct().Count(),
                    NombreArticlesSousSeuil = ctx.Articles.Count(a => a.StockActuel < a.SeuilMinimum),
                    LivraisonsEffectuees = livraisons.Count(l => l.Statut == StatutLivraison.Livree),
                    LivraisonsEchouees = livraisons.Count(l => l.Statut == StatutLivraison.Echec ||
                                                               l.Statut == StatutLivraison.Retournee)
                };
            }
        }

        /// <summary>
        /// Nombre de commandes (comptées dans le CA) et CA HT par jour, mois ou année.
        /// Les périodes sans commande sont présentes avec 0 (courbes continues).
        /// </summary>
        public List<StatPeriode> GetCommandesParPeriode(DateTime du, DateTime au, Granularite granularite)
        {
            Autorisation.Exiger(Permission.StatistiquesConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);
            var parJour = new List<KeyValuePair<DateTime, StatPeriode>>();

            using (var ctx = ContexteFactory.Creer())
            {
                var donnees = Periode(ctx, debut, fin)
                    .Where(c => StatutsCA.Contains(c.Statut))
                    .GroupBy(c => DbFunctions.TruncateTime(c.DateCommande))
                    .Select(g => new
                    {
                        Jour = g.Key,
                        Nombre = g.Count(),
                        CA = g.SelectMany(c => c.LigneCommandes)
                              .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite * (1 - l.Commande.RemisePourcent / 100m))) ?? 0m
                    })
                    .ToList();

                foreach (var d in donnees)
                    parJour.Add(new KeyValuePair<DateTime, StatPeriode>(d.Jour.Value,
                        new StatPeriode { NombreCommandes = d.Nombre, ChiffreAffairesHT = Math.Round(d.CA, 3) }));
            }

            var resultat = new List<StatPeriode>();

            for (DateTime p = DebutPeriode(debut, granularite); p < fin; p = Suivante(p, granularite))
            {
                DateTime pSuivante = Suivante(p, granularite);
                var jours = parJour.Where(j => j.Key >= p && j.Key < pSuivante).ToList();

                resultat.Add(new StatPeriode
                {
                    Debut = p,
                    Libelle = Libelle(p, granularite),
                    NombreCommandes = jours.Sum(j => j.Value.NombreCommandes),
                    ChiffreAffairesHT = jours.Sum(j => j.Value.ChiffreAffairesHT)
                });
            }

            return resultat;
        }

        /// <summary>Répartition des commandes de la période par statut (tous statuts présents).</summary>
        public List<StatStatut> GetCommandesParStatut(DateTime du, DateTime au)
        {
            Autorisation.Exiger(Permission.StatistiquesConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                var donnees = Periode(ctx, debut, fin)
                    .GroupBy(c => c.Statut)
                    .Select(g => new
                    {
                        Statut = g.Key,
                        Nombre = g.Count(),
                        Montant = g.SelectMany(c => c.LigneCommandes)
                                   .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite * (1 - l.Commande.RemisePourcent / 100m))) ?? 0m
                    })
                    .ToList();

                return StatutCommande.Tous
                    .Select(s =>
                    {
                        var d = donnees.FirstOrDefault(x => x.Statut == s);
                        return new StatStatut
                        {
                            Statut = s,
                            Libelle = StatutCommande.Libelle(s),
                            NombreCommandes = d != null ? d.Nombre : 0,
                            MontantHT = d != null ? Math.Round(d.Montant, 3) : 0m
                        };
                    })
                    .ToList();
            }
        }

        /// <summary>Articles les plus vendus (en quantité) sur la période.</summary>
        public List<TopArticle> GetTopArticles(DateTime du, DateTime au, int nombre)
        {
            Autorisation.Exiger(Permission.StatistiquesConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                return Periode(ctx, debut, fin)
                    .Where(c => StatutsCA.Contains(c.Statut))
                    .SelectMany(c => c.LigneCommandes)
                    .GroupBy(l => new { l.CodeArticle, l.Article.Designation })
                    .Select(g => new TopArticle
                    {
                        CodeArticle = g.Key.CodeArticle,
                        Designation = g.Key.Designation,
                        QuantiteVendue = g.Sum(l => l.Quantite),
                        ChiffreAffairesHT = g.Sum(l => l.PrixUnitaire * l.Quantite * (1 - l.Commande.RemisePourcent / 100m))
                    })
                    .OrderByDescending(t => t.QuantiteVendue)
                    .ThenByDescending(t => t.ChiffreAffairesHT)
                    .Take(nombre)
                    .ToList();
            }
        }

        /// <summary>Meilleurs clients (par CA HT) sur la période.</summary>
        public List<TopClient> GetTopClients(DateTime du, DateTime au, int nombre)
        {
            Autorisation.Exiger(Permission.StatistiquesConsulter);

            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                return Periode(ctx, debut, fin)
                    .Where(c => StatutsCA.Contains(c.Statut))
                    .GroupBy(c => new { c.CodeClient, c.Client.Prenom, c.Client.Nom })
                    .Select(g => new TopClient
                    {
                        CodeClient = g.Key.CodeClient,
                        NomComplet = g.Key.Prenom + " " + g.Key.Nom,
                        NombreCommandes = g.Count(),
                        ChiffreAffairesHT = g.SelectMany(c => c.LigneCommandes)
                            .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite * (1 - l.Commande.RemisePourcent / 100m))) ?? 0m
                    })
                    .OrderByDescending(t => t.ChiffreAffairesHT)
                    .ThenByDescending(t => t.NombreCommandes)
                    .Take(nombre)
                    .ToList();
            }
        }

        // ------------------------------------------------------------------

        private static IQueryable<Commande> Periode(GestionCommandeEntities ctx, DateTime debut, DateTime fin)
        {
            return ctx.Commandes.AsNoTracking().Where(c => c.DateCommande >= debut && c.DateCommande < fin);
        }

        private static DateTime DebutPeriode(DateTime date, Granularite g)
        {
            switch (g)
            {
                case Granularite.Mois: return new DateTime(date.Year, date.Month, 1);
                case Granularite.Annee: return new DateTime(date.Year, 1, 1);
                default: return date.Date;
            }
        }

        private static DateTime Suivante(DateTime date, Granularite g)
        {
            switch (g)
            {
                case Granularite.Mois: return date.AddMonths(1);
                case Granularite.Annee: return date.AddYears(1);
                default: return date.AddDays(1);
            }
        }

        private static string Libelle(DateTime date, Granularite g)
        {
            switch (g)
            {
                case Granularite.Mois: return date.ToString("MMM yyyy", Fr);
                case Granularite.Annee: return date.ToString("yyyy", Fr);
                default: return date.ToString("dd/MM", Fr);
            }
        }
    }
}
