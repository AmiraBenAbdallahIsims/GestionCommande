using System;

namespace Models.Dto
{
    /// <summary>Découpage temporel des statistiques.</summary>
    public enum Granularite
    {
        Jour,
        Mois,
        Annee
    }

    /// <summary>Indicateurs clés du tableau de bord pour une période.</summary>
    public class IndicateursCles
    {
        /// <summary>Toutes les commandes créées sur la période.</summary>
        public int NombreCommandes { get; set; }
        public int CommandesEnAttente { get; set; }

        /// <summary>Validées, en préparation, prêtes ou en cours de livraison.</summary>
        public int CommandesEnCours { get; set; }

        /// <summary>Commandes livrées.</summary>
        public int CommandesTerminees { get; set; }
        public int NombreCommandesAnnulees { get; set; }
        public int CommandesRefusees { get; set; }
        public int LivraisonsEffectuees { get; set; }

        /// <summary>Livraisons en échec ou retournées.</summary>
        public int LivraisonsEchouees { get; set; }

        /// <summary>CA HT des commandes validées et suivantes (prix figés, remise déduite).</summary>
        public decimal ChiffreAffairesHT { get; set; }

        /// <summary>Total TTC des factures émises sur la période.</summary>
        public decimal ChiffreAffairesFactureTTC { get; set; }

        public decimal PanierMoyenHT { get; set; }
        public int NombreClientsActifs { get; set; }

        /// <summary>Indépendant de la période : situation actuelle du stock.</summary>
        public int NombreArticlesSousSeuil { get; set; }
    }

    /// <summary>Commandes et CA pour un intervalle (jour, mois ou année).</summary>
    public class StatPeriode
    {
        public DateTime Debut { get; set; }
        public string Libelle { get; set; }
        public int NombreCommandes { get; set; }
        public decimal ChiffreAffairesHT { get; set; }
    }

    /// <summary>Répartition des commandes par statut.</summary>
    public class StatStatut
    {
        public string Statut { get; set; }
        public string Libelle { get; set; }
        public int NombreCommandes { get; set; }
        public decimal MontantHT { get; set; }
    }

    /// <summary>Article classé par quantité vendue.</summary>
    public class TopArticle
    {
        public int CodeArticle { get; set; }
        public string Designation { get; set; }
        public int QuantiteVendue { get; set; }
        public decimal ChiffreAffairesHT { get; set; }
    }

    /// <summary>Client classé par chiffre d'affaires.</summary>
    public class TopClient
    {
        public int CodeClient { get; set; }
        public string NomComplet { get; set; }
        public int NombreCommandes { get; set; }
        public decimal ChiffreAffairesHT { get; set; }
    }
}
