using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Module Analytics : indicateurs et statistiques du tableau de bord.
    /// Définitions :
    ///  - commandes « actives » = non annulées (Validée + Facturée) ;
    ///  - chiffre d'affaires HT = somme (prix figé x quantité) des lignes des
    ///    commandes actives ;
    ///  - CA facturé TTC = total TTC des factures émises sur la période.
    /// Les bornes de dates sont inclusives (du 00:00 au soir du dernier jour).
    /// </summary>
    public class StatistiquesController
    {
        private static readonly CultureInfo Fr = new CultureInfo("fr-FR");

        public IndicateursCles GetIndicateurs(DateTime du, DateTime au)
        {
            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                IQueryable<Commande> periode = Periode(ctx, debut, fin);
                IQueryable<Commande> actives = periode.Where(c => c.Statut != StatutCommande.Annulee);

                int nombre = actives.Count();

                decimal ca = actives
                    .SelectMany(c => c.LigneCommandes)
                    .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m;

                return new IndicateursCles
                {
                    NombreCommandes = nombre,
                    NombreCommandesAnnulees = periode.Count(c => c.Statut == StatutCommande.Annulee),
                    ChiffreAffairesHT = ca,
                    ChiffreAffairesFactureTTC = ctx.Factures
                        .Where(f => f.DateFacture >= debut && f.DateFacture < fin)
                        .Sum(f => (decimal?)f.TotalTTC) ?? 0m,
                    PanierMoyenHT = nombre == 0 ? 0m : Math.Round(ca / nombre, 3),
                    NombreClientsActifs = actives.Select(c => c.CodeClient).Distinct().Count(),
                    NombreArticlesSousSeuil = ctx.Articles.Count(a => a.StockActuel < a.SeuilMinimum)
                };
            }
        }

        /// <summary>
        /// Nombre de commandes actives et CA HT par jour, mois ou année.
        /// Les périodes sans commande sont présentes avec 0 (courbes continues).
        /// </summary>
        public List<StatPeriode> GetCommandesParPeriode(DateTime du, DateTime au, Granularite granularite)
        {
            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            // Agrégation par jour côté SQL Server...
            var parJour = new List<KeyValuePair<DateTime, StatPeriode>>();

            using (var ctx = ContexteFactory.Creer())
            {
                var donnees = Periode(ctx, debut, fin)
                    .Where(c => c.Statut != StatutCommande.Annulee)
                    .GroupBy(c => DbFunctions.TruncateTime(c.DateCommande))
                    .Select(g => new
                    {
                        Jour = g.Key,
                        Nombre = g.Count(),
                        CA = g.SelectMany(c => c.LigneCommandes)
                              .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m
                    })
                    .ToList();

                foreach (var d in donnees)
                {
                    parJour.Add(new KeyValuePair<DateTime, StatPeriode>(
                        d.Jour.Value,
                        new StatPeriode { NombreCommandes = d.Nombre, ChiffreAffairesHT = d.CA }));
                }
            }

            // ... puis regroupement en mémoire selon la granularité choisie.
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
                                   .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m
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
                            MontantHT = d != null ? d.Montant : 0m
                        };
                    })
                    .ToList();
            }
        }

        /// <summary>Articles les plus vendus (en quantité) sur la période.</summary>
        public List<TopArticle> GetTopArticles(DateTime du, DateTime au, int nombre)
        {
            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                return Periode(ctx, debut, fin)
                    .Where(c => c.Statut != StatutCommande.Annulee)
                    .SelectMany(c => c.LigneCommandes)
                    .GroupBy(l => new { l.CodeArticle, l.Article.Designation })
                    .Select(g => new TopArticle
                    {
                        CodeArticle = g.Key.CodeArticle,
                        Designation = g.Key.Designation,
                        QuantiteVendue = g.Sum(l => l.Quantite),
                        ChiffreAffairesHT = g.Sum(l => l.PrixUnitaire * l.Quantite)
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
            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                return Periode(ctx, debut, fin)
                    .Where(c => c.Statut != StatutCommande.Annulee)
                    .GroupBy(c => new { c.CodeClient, c.Client.Prenom, c.Client.Nom })
                    .Select(g => new TopClient
                    {
                        CodeClient = g.Key.CodeClient,
                        NomComplet = g.Key.Prenom + " " + g.Key.Nom,
                        NombreCommandes = g.Count(),
                        ChiffreAffairesHT = g.SelectMany(c => c.LigneCommandes)
                                             .Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m
                    })
                    .OrderByDescending(t => t.ChiffreAffairesHT)
                    .ThenByDescending(t => t.NombreCommandes)
                    .Take(nombre)
                    .ToList();
            }
        }

        // ------------------------------------------------------------------

        private static IQueryable<Commande> Periode(
            GestionCommandeEntities ctx, DateTime debut, DateTime fin)
        {
            return ctx.Commandes
                .AsNoTracking()
                .Where(c => c.DateCommande >= debut && c.DateCommande < fin);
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
