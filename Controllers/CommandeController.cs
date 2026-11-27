using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Internal;
using DataAccess;
using Models;
using Models.Dto;

namespace Controllers
{
    /// <summary>
    /// Gestion des commandes (Entity Framework).
    /// Enregistrer une commande = la valider : le stock est vérifié puis
    /// décrémenté dans la même transaction que l'insertion de la commande.
    /// </summary>
    public class CommandeController
    {
        /// <summary>
        /// Enregistre et valide une commande. Signature inchangée.
        /// </summary>
        /// <returns>Le numéro de la commande créée.</returns>
        /// <exception cref="StockInsuffisantException">Si un article manque de stock.</exception>
        public int Enregistrer(
            int codeClient,
            string adresseLivraison,
            List<LigneCommande> lignes)
        {
            // 1. Vérifier le client
            if (codeClient <= 0)
                throw new BusinessException("Veuillez sélectionner un client.");

            // 2. Vérifier l'adresse de livraison
            if (string.IsNullOrWhiteSpace(adresseLivraison))
                throw new BusinessException("Veuillez saisir une adresse de livraison.");

            string adresse = Verification.Requis(adresseLivraison, "L'adresse de livraison", 250);

            // 3. Vérifier les lignes de commande
            if (lignes == null || lignes.Count == 0)
                throw new BusinessException("Ajoutez au moins un article à la commande.");

            foreach (LigneCommande ligne in lignes)
            {
                if (ligne.CodeArticle <= 0)
                    throw new BusinessException("Un article est invalide.");

                if (ligne.Quantite <= 0)
                    throw new BusinessException("La quantité doit être supérieure à zéro.");
            }

            // Une seule ligne par article (la clé de LigneCommande est
            // NumeroCommande + CodeArticle).
            Dictionary<int, int> quantites = lignes
                .GroupBy(l => l.CodeArticle)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantite));

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                if (!ctx.Clients.Any(c => c.CodeClient == codeClient))
                    throw new BusinessException("Client introuvable.");

                List<int> codes = quantites.Keys.ToList();

                Dictionary<int, Article> articles = ctx.Articles
                    .AsNoTracking()
                    .Where(a => codes.Contains(a.CodeArticle))
                    .ToDictionary(a => a.CodeArticle);

                foreach (int code in codes)
                {
                    if (!articles.ContainsKey(code))
                        throw new BusinessException("L'article n° " + code + " n'existe plus.");
                }

                // 4. Contrôle du stock : on liste TOUS les articles en rupture.
                List<string> manquants = quantites
                    .Where(q => articles[q.Key].StockActuel < q.Value)
                    .Select(q => "- " + articles[q.Key].Designation +
                                 " : demandé " + q.Value +
                                 ", disponible " + articles[q.Key].StockActuel)
                    .ToList();

                if (manquants.Count > 0)
                    throw new StockInsuffisantException(
                        "Stock insuffisant, la commande ne peut pas être validée :\n" +
                        string.Join("\n", manquants));

                // 5. Insérer la commande et ses lignes (prix figé = prix actuel de l'article)
                var commande = new Commande
                {
                    CodeClient = codeClient,
                    DateCommande = DateTime.Now,
                    AdresseLivraison = adresse,
                    Statut = StatutCommande.Validee
                };

                foreach (var q in quantites)
                {
                    commande.LigneCommandes.Add(new LigneCommande
                    {
                        CodeArticle = q.Key,
                        Quantite = q.Value,
                        PrixUnitaire = articles[q.Key].PrixUnitaire
                    });
                }

                ctx.Commandes.Add(commande);
                ctx.Sauvegarder(); // NumeroCommande est maintenant connu

                // 6. Décrémenter le stock (atomique) et tracer les sorties
                foreach (var q in quantites)
                {
                    int? stockApres = StockOperations.AppliquerVariation(ctx, q.Key, -q.Value);

                    // Cas rare : un autre poste a consommé le stock entre-temps.
                    if (stockApres == null)
                        throw new StockInsuffisantException(
                            "Stock insuffisant pour « " + articles[q.Key].Designation +
                            " » (modifié par un autre utilisateur). Veuillez réessayer.");

                    StockOperations.Tracer(ctx, q.Key, TypeMouvementStock.Sortie, q.Value,
                        stockApres.Value, commande.NumeroCommande,
                        "Commande n° " + commande.NumeroCommande);
                }

                ctx.Sauvegarder();

                // 7. Valider la transaction (en cas d'exception, le Dispose annule tout)
                transaction.Commit();

                return commande.NumeroCommande;
            }
        }

        /// <summary>
        /// Liste des commandes, filtrable par période et statut.
        /// </summary>
        public List<CommandeResume> GetCommandes(DateTime? du, DateTime? au, string statut)
        {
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

                return requete
                    .OrderByDescending(c => c.NumeroCommande)
                    .Select(c => new CommandeResume
                    {
                        NumeroCommande = c.NumeroCommande,
                        DateCommande = c.DateCommande,
                        CodeClient = c.CodeClient,
                        Client = c.Client.Prenom + " " + c.Client.Nom,
                        AdresseLivraison = c.AdresseLivraison,
                        Statut = c.Statut,
                        NombreArticles = c.LigneCommandes.Sum(l => (int?)l.Quantite) ?? 0,
                        TotalHT = c.LigneCommandes.Sum(l => (decimal?)(l.PrixUnitaire * l.Quantite)) ?? 0m,
                        CodeFacture = c.Factures.Select(f => f.CodeFacture).FirstOrDefault()
                    })
                    .ToList();
            }
        }

        /// <summary>
        /// Commande complète (client + lignes + articles).
        /// LigneCommande.Designation est renseignée pour l'affichage.
        /// </summary>
        public Commande GetDetail(int numeroCommande)
        {
            using (var ctx = ContexteFactory.Creer())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.Client)
                    .Include(c => c.LigneCommandes.Select(l => l.Article))
                    .AsNoTracking()
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new BusinessException("Commande introuvable.");

                foreach (LigneCommande ligne in commande.LigneCommandes)
                    ligne.Designation = ligne.Article != null ? ligne.Article.Designation : "";

                return commande;
            }
        }

        /// <summary>
        /// Modifie une commande validée : client, adresse de livraison et lignes
        /// (quantités modifiées, lignes supprimées, articles ajoutés).
        /// Le stock est ajusté selon l'ÉCART de quantité par article :
        ///  - écart positif : sortie de stock (vérifiée, atomique) ;
        ///  - écart négatif : réintégration en stock.
        /// Les lignes conservées gardent leur prix figé ; un article ajouté prend
        /// le prix actuel. Tout ou rien : une seule transaction.
        /// </summary>
        /// <param name="lignes">Lignes souhaitées après modification (CodeArticle + Quantite).</param>
        /// <exception cref="StockInsuffisantException">Si un écart positif dépasse le stock.</exception>
        public void ModifierCommande(
            int numeroCommande,
            int codeClient,
            string adresseLivraison,
            List<LigneCommande> lignes)
        {
            if (codeClient <= 0)
                throw new BusinessException("Veuillez sélectionner un client.");

            string adresse = Verification.Requis(adresseLivraison, "L'adresse de livraison", 250);

            if (lignes == null || lignes.Count == 0)
                throw new BusinessException(
                    "La commande doit contenir au moins un article. " +
                    "Pour la supprimer, utilisez « Annuler la commande ».");

            foreach (LigneCommande ligne in lignes)
            {
                if (ligne.CodeArticle <= 0)
                    throw new BusinessException("Un article est invalide.");

                if (ligne.Quantite <= 0)
                    throw new BusinessException("La quantité doit être supérieure à zéro.");
            }

            Dictionary<int, int> nouvelles = lignes
                .GroupBy(l => l.CodeArticle)
                .ToDictionary(g => g.Key, g => g.Sum(l => l.Quantite));

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.LigneCommandes)
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new BusinessException("Commande introuvable.");

                if (commande.Statut == StatutCommande.Facturee)
                    throw new BusinessException("Une commande facturée ne peut plus être modifiée.");

                if (commande.Statut == StatutCommande.Annulee)
                    throw new BusinessException("Une commande annulée ne peut plus être modifiée.");

                if (!ctx.Clients.Any(c => c.CodeClient == codeClient))
                    throw new BusinessException("Client introuvable.");

                Dictionary<int, int> anciennes = commande.LigneCommandes
                    .ToDictionary(l => l.CodeArticle, l => l.Quantite);

                // Écart par article (nouvelle quantité - ancienne), 0 exclu.
                Dictionary<int, int> ecarts = nouvelles.Keys.Union(anciennes.Keys)
                    .Select(code => new
                    {
                        Code = code,
                        Ecart = (nouvelles.ContainsKey(code) ? nouvelles[code] : 0) -
                                (anciennes.ContainsKey(code) ? anciennes[code] : 0)
                    })
                    .Where(x => x.Ecart != 0)
                    .ToDictionary(x => x.Code, x => x.Ecart);

                List<int> codes = nouvelles.Keys.Union(anciennes.Keys).ToList();

                Dictionary<int, Article> articles = ctx.Articles
                    .AsNoTracking()
                    .Where(a => codes.Contains(a.CodeArticle))
                    .ToDictionary(a => a.CodeArticle);

                foreach (int code in nouvelles.Keys)
                {
                    if (!articles.ContainsKey(code))
                        throw new BusinessException("L'article n° " + code + " n'existe plus.");
                }

                // Contrôle préalable : on liste TOUS les articles en rupture.
                List<string> manquants = ecarts
                    .Where(e => e.Value > 0 && articles[e.Key].StockActuel < e.Value)
                    .Select(e => "- " + articles[e.Key].Designation +
                                 " : supplément demandé " + e.Value +
                                 ", disponible " + articles[e.Key].StockActuel)
                    .ToList();

                if (manquants.Count > 0)
                    throw new StockInsuffisantException(
                        "Stock insuffisant, la modification ne peut pas être enregistrée :\n" +
                        string.Join("\n", manquants));

                string motif = "Modification de la commande n° " + numeroCommande;

                // 1. Ajuster le stock et tracer chaque écart.
                foreach (var e in ecarts)
                {
                    int? stockApres = StockOperations.AppliquerVariation(ctx, e.Key, -e.Value);

                    if (stockApres == null)
                        throw new StockInsuffisantException(
                            "Stock insuffisant pour « " + articles[e.Key].Designation +
                            " » (modifié par un autre utilisateur). Veuillez réessayer.");

                    StockOperations.Tracer(ctx, e.Key,
                        e.Value > 0 ? TypeMouvementStock.Sortie : TypeMouvementStock.Entree,
                        Math.Abs(e.Value), stockApres.Value, numeroCommande, motif);
                }

                // 2. Mettre à jour les lignes.
                foreach (LigneCommande existante in commande.LigneCommandes.ToList())
                {
                    if (nouvelles.ContainsKey(existante.CodeArticle))
                        existante.Quantite = nouvelles[existante.CodeArticle]; // prix figé conservé
                    else
                        ctx.LigneCommandes.Remove(existante);
                }

                foreach (var n in nouvelles.Where(n => !anciennes.ContainsKey(n.Key)))
                {
                    commande.LigneCommandes.Add(new LigneCommande
                    {
                        NumeroCommande = numeroCommande,
                        CodeArticle = n.Key,
                        Quantite = n.Value,
                        PrixUnitaire = articles[n.Key].PrixUnitaire
                    });
                }

                // 3. En-tête.
                commande.CodeClient = codeClient;
                commande.AdresseLivraison = adresse;

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        /// <summary>
        /// Ajoute un article à une commande existante (statut « Validée » uniquement).
        /// - Le stock est vérifié puis décrémenté (atomique) et la sortie est tracée.
        /// - Si l'article figure déjà dans la commande, sa quantité est augmentée et
        ///   le prix déjà figé sur la ligne est conservé (une ligne par article).
        /// - Sinon une nouvelle ligne est créée au prix actuel de l'article.
        /// </summary>
        /// <exception cref="StockInsuffisantException">Si le stock ne suffit pas.</exception>
        public void AjouterLigne(int numeroCommande, int codeArticle, int quantite)
        {
            Verification.StrictementPositif(quantite, "La quantité");

            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.LigneCommandes)
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new BusinessException("Commande introuvable.");

                if (commande.Statut == StatutCommande.Facturee)
                    throw new BusinessException(
                        "Une commande facturée ne peut plus être modifiée.");

                if (commande.Statut == StatutCommande.Annulee)
                    throw new BusinessException(
                        "Une commande annulée ne peut plus être modifiée.");

                Article article = ctx.Articles
                    .AsNoTracking()
                    .FirstOrDefault(a => a.CodeArticle == codeArticle);

                if (article == null)
                    throw new BusinessException("Article introuvable.");

                if (article.StockActuel < quantite)
                    throw new StockInsuffisantException(
                        "Stock insuffisant pour « " + article.Designation + " » : demandé " +
                        quantite + ", disponible " + article.StockActuel + ".");

                // Décrément atomique (protège contre une validation simultanée sur un autre poste).
                int? stockApres = StockOperations.AppliquerVariation(ctx, codeArticle, -quantite);

                if (stockApres == null)
                    throw new StockInsuffisantException(
                        "Stock insuffisant pour « " + article.Designation +
                        " » (modifié par un autre utilisateur). Veuillez réessayer.");

                LigneCommande existante = commande.LigneCommandes
                    .FirstOrDefault(l => l.CodeArticle == codeArticle);

                if (existante != null)
                {
                    existante.Quantite += quantite;
                }
                else
                {
                    commande.LigneCommandes.Add(new LigneCommande
                    {
                        NumeroCommande = numeroCommande,
                        CodeArticle = codeArticle,
                        Quantite = quantite,
                        PrixUnitaire = article.PrixUnitaire
                    });
                }

                StockOperations.Tracer(ctx, codeArticle, TypeMouvementStock.Sortie,
                    quantite, stockApres.Value, numeroCommande,
                    "Ajout à la commande n° " + numeroCommande);

                ctx.Sauvegarder();
                transaction.Commit();
            }
        }

        /// <summary>
        /// Annule une commande validée (non facturée) et réintègre le stock.
        /// </summary>
        public void Annuler(int numeroCommande)
        {
            using (var ctx = ContexteFactory.Creer())
            using (var transaction = ctx.Database.BeginTransaction())
            {
                Commande commande = ctx.Commandes
                    .Include(c => c.LigneCommandes)
                    .FirstOrDefault(c => c.NumeroCommande == numeroCommande);

                if (commande == null)
                    throw new BusinessException("Commande introuvable.");

                if (commande.Statut == StatutCommande.Annulee)
                    throw new BusinessException("Cette commande est déjà annulée.");

                if (commande.Statut == StatutCommande.Facturee)
                    throw new BusinessException("Une commande facturée ne peut pas être annulée.");

                foreach (LigneCommande ligne in commande.LigneCommandes)
                {
                    int? stockApres = StockOperations.AppliquerVariation(
                        ctx, ligne.CodeArticle, ligne.Quantite);

                    if (stockApres == null)
                        throw new BusinessException(
                            "Article n° " + ligne.CodeArticle + " introuvable.");

                    StockOperations.Tracer(ctx, ligne.CodeArticle, TypeMouvementStock.Entree,
                        ligne.Quantite, stockApres.Value, numeroCommande,
                        "Annulation de la commande n° " + numeroCommande);
                }

                commande.Statut = StatutCommande.Annulee;
                ctx.Sauvegarder();
                transaction.Commit();
            }
        }
    }
}
