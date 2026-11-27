using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using DataAccess;
using Models;

namespace Controllers
{
    /// <summary>
    /// Module Facturation.
    /// Règles :
    ///  - une seule facture par commande (contrainte UQ_Facture_Commande) ;
    ///  - une commande annulée ne peut pas être facturée ;
    ///  - prix unitaire HT = prix figé sur la ligne de commande ;
    ///  - TVA = taux de l'article au moment de la facturation ;
    ///  - montants arrondis au millime (3 décimales) ;
    ///  - TTC = HT + TVA + timbre fiscal (App.config : Facture.TimbreFiscal) ;
    ///  - client et désignations COPIÉS dans la facture : elle ne change plus
    ///    même si le client ou l'article est modifié ensuite.
    /// </summary>
    public class FactureController
    {
        /// <summary>Génère la facture d'une commande et passe la commande à « Facturée ».</summary>
        /// <returns>La facture complète (avec ses lignes et son CodeFacture).</returns>
        public Facture GenererDepuisCommande(int numeroCommande)
        {
            int numeroFacture;

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.Client)
                    .Include(c => c.LigneCommandes.Select(l => l.Article))
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new BusinessException("Commande introuvable.");

                if (commande.Statut == StatutCommande.Annulee)
                    throw new BusinessException("Une commande annulée ne peut pas être facturée.");

                string codeExistant = ctx.Factures
                    .Where(f => f.NumeroCommande == numeroCommande)
                    .Select(f => f.CodeFacture)
                    .FirstOrDefault();

                if (codeExistant != null)
                    throw new BusinessException(
                        "Cette commande est déjà facturée (" + codeExistant + ").");

                if (commande.LigneCommandes.Count == 0)
                    throw new BusinessException("La commande ne contient aucune ligne.");

                Client client = commande.Client;

                var facture = new Facture
                {
                    DateFacture = DateTime.Now,
                    NumeroCommande = commande.NumeroCommande,
                    DateCommande = commande.DateCommande,
                    CodeClient = client.CodeClient,
                    NomClient = client.Nom,
                    PrenomClient = client.Prenom,
                    AdresseClient = client.Adresse,
                    TelephoneClient = client.Telephone,
                    EmailClient = client.Email,
                    AdresseLivraison = commande.AdresseLivraison,
                    TimbreFiscal = ParametresApplication.TimbreFiscal
                };

                foreach (LigneCommande ligne in commande.LigneCommandes.OrderBy(l => l.CodeArticle))
                {
                    decimal montantHT = Arrondir(ligne.PrixUnitaire * ligne.Quantite);
                    decimal taux = ligne.Article.TauxTVA;
                    decimal montantTVA = Arrondir(montantHT * taux / 100m);

                    facture.LigneFactures.Add(new LigneFacture
                    {
                        CodeArticle = ligne.CodeArticle,
                        Designation = ligne.Article.Designation,
                        PrixUnitaireHT = ligne.PrixUnitaire,
                        Quantite = ligne.Quantite,
                        TauxTVA = taux,
                        MontantHT = montantHT,
                        MontantTVA = montantTVA,
                        MontantTTC = montantHT + montantTVA
                    });
                }

                facture.TotalHT = facture.LigneFactures.Sum(l => l.MontantHT);
                facture.TotalTVA = facture.LigneFactures.Sum(l => l.MontantTVA);
                facture.TotalTTC = facture.TotalHT + facture.TotalTVA + facture.TimbreFiscal;

                ctx.Factures.Add(facture);
                commande.Statut = StatutCommande.Facturee;

                ctx.Sauvegarder();
                transaction.Commit();

                numeroFacture = facture.NumeroFacture;
            }

            return GetFacture(numeroFacture);
        }

        /// <summary>Facture complète avec ses lignes.</summary>
        public Facture GetFacture(int numeroFacture)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Facture facture = ctx.Factures
                    .Include(f => f.LigneFactures)
                    .AsNoTracking()
                    .FirstOrDefault(f => f.NumeroFacture == numeroFacture);

                if (facture == null)
                    throw new BusinessException("Facture introuvable.");

                return facture;
            }
        }

        /// <summary>Numéro de la facture d'une commande, ou null si non facturée.</summary>
        public int? GetNumeroFactureDeCommande(int numeroCommande)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Factures
                    .Where(f => f.NumeroCommande == numeroCommande)
                    .Select(f => (int?)f.NumeroFacture)
                    .FirstOrDefault();
            }
        }

        /// <summary>Liste des factures d'une période (sans les lignes).</summary>
        public List<Facture> GetFactures(DateTime du, DateTime au)
        {
            DateTime debut = du.Date;
            DateTime fin = au.Date.AddDays(1);

            using (var ctx = ContexteFactory.Creer())
            {
                return ctx.Factures
                    .AsNoTracking()
                    .Where(f => f.DateFacture >= debut && f.DateFacture < fin)
                    .OrderByDescending(f => f.NumeroFacture)
                    .ToList();
            }
        }

        /// <summary>Arrondi au millime (3 décimales), règle commerciale.</summary>
        private static decimal Arrondir(decimal montant)
        {
            return Math.Round(montant, 3, MidpointRounding.AwayFromZero);
        }
    }
}
