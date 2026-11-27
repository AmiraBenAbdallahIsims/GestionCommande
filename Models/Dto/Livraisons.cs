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
    }
}
