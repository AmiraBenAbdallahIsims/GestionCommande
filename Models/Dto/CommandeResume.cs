using System;

namespace Models.Dto
{
    /// <summary>
    /// Ligne de la liste des commandes (projection en lecture seule,
    /// ce n'est pas une entité).
    /// </summary>
    public class CommandeResume
    {
        public int NumeroCommande { get; set; }
        public DateTime DateCommande { get; set; }
        public int CodeClient { get; set; }
        public string Client { get; set; }
        public string AdresseLivraison { get; set; }
        public string Statut { get; set; }
        public string LibelleStatut => StatutCommande.Libelle(Statut);
        public int NombreArticles { get; set; }
        public decimal TotalHT { get; set; }
        public string CodeFacture { get; set; }
    }
}
