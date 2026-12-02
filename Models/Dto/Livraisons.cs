using System;

namespace Models.Dto
{
    /// <summary>Livraison avec les informations utiles au logisticien et au livreur.</summary>
    public class LivraisonResume
    {
        public int IdLivraison { get; set; }
        public int NumeroCommande { get; set; }
        public string Client { get; set; }
        public string TelephoneClient { get; set; }
        public string AdresseLivraison { get; set; }
        public DateTime DatePlanifiee { get; set; }
        public int IdLivreur { get; set; }
        public string Livreur { get; set; }
        public string Statut { get; set; }
        public string LibelleStatut => StatutLivraison.Libelle(Statut);
        public string Commentaire { get; set; }
        public DateTime? DateLivraison { get; set; }
        public int NombreArticles { get; set; }

        /// <summary>Numéro du bon de livraison (null si aucun bon n'a été émis).</summary>
        public string NumeroBon { get; set; }
        public int? IdBonLivraison { get; set; }
    }

    /// <summary>Ligne de la liste des bons de livraison (recherche, filtres).</summary>
    public class BonLivraisonResume
    {
        public int IdBonLivraison { get; set; }
        public string NumeroBon { get; set; }
        public DateTime DateEmission { get; set; }
        public int IdLivraison { get; set; }
        public int NumeroCommande { get; set; }
        public string NomClient { get; set; }
        public string AdresseLivraison { get; set; }
        public int IdLivreur { get; set; }
        public string Livreur { get; set; }
        public DateTime DatePlanifiee { get; set; }
        public string StatutLivraison { get; set; }
        public string LibelleStatutLivraison => Models.StatutLivraison.Libelle(StatutLivraison);
        public string Statut { get; set; }
        public string LibelleStatut => StatutBonLivraison.Libelle(Statut);
        public DateTime? DateReception { get; set; }
        public string NomRecepteur { get; set; }
        public string ModeConfirmation { get; set; }
        public string LibelleMode => ModeConfirmationBon.Libelle(ModeConfirmation);
        public int NombreArticles { get; set; }
    }
}
