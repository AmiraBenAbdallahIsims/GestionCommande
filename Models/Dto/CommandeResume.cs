using System;
using System.Collections.Generic;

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
        public string Origine { get; set; }
        public int? CreeParUtilisateurId { get; set; }
        public string CreePar { get; set; }
        public string CreeParRole { get; set; }
        public decimal RemisePourcent { get; set; }
        public int NombreArticles { get; set; }

        /// <summary>Total HT après remise.</summary>
        public decimal TotalHT { get; set; }

        public string CodeFacture { get; set; }
        public string StatutLivraison { get; set; }
        public string LibelleLivraison => StatutLivraison == null ? "" : Models.StatutLivraison.Libelle(StatutLivraison);

        /// <summary>Demande d'annulation (null = aucune).</summary>
        public string AnnulationStatut { get; set; }
        public string AnnulationMotif { get; set; }
        public string AnnulationReponse { get; set; }
        public string LibelleAnnulation => StatutAnnulation.Libelle(AnnulationStatut);
    }

    /// <summary>Résultat de la création (ou modification) d'une commande.</summary>
    public class ResultatCommande
    {
        public int NumeroCommande { get; set; }
        public string Statut { get; set; }

        /// <summary>Raisons du passage en validation manuelle (vide si validation automatique).</summary>
        public List<string> MotifsValidation { get; set; } = new List<string>();

        public bool ValideeAutomatiquement => Statut == StatutCommande.Validee;
    }
}
