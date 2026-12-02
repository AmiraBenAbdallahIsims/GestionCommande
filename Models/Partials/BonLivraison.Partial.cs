using System;

namespace Models
{
    /// <summary>
    /// Compléments de l'entité BonLivraison générée par Entity Framework.
    /// Les propriétés non mappées sont remplies par BonLivraisonController
    /// pour l'affichage et l'impression du document.
    /// </summary>
    public partial class BonLivraison
    {
        /// <summary>Numéro de la commande livrée (non mappé : lu depuis Livraison).</summary>
        public int NumeroCommande { get; set; }

        /// <summary>Prénom et nom du livreur (non mappé).</summary>
        public string NomLivreur { get; set; } = "";

        /// <summary>Date de livraison prévue (non mappé : lue depuis Livraison).</summary>
        public DateTime DatePlanifiee { get; set; }

        /// <summary>Statut actuel de la livraison (non mappé).</summary>
        public string StatutLivraison { get; set; } = "";

        public string LibelleStatut => StatutBonLivraison.Libelle(Statut);

        public string LibelleMode => ModeConfirmationBon.Libelle(ModeConfirmation);

        public bool EstReceptionne => Statut == StatutBonLivraison.Receptionne;
    }
}
