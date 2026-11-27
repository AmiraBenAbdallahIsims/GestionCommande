using System;

namespace Models.Dto
{
    /// <summary>
    /// Synthèse financière d'un fournisseur. Le solde est calculé, jamais stocké :
    /// solde &gt; 0 = reste à payer ; 0 = tout est réglé ; &lt; 0 = avance versée.
    /// </summary>
    public class SyntheseFournisseur
    {
        public int IdFournisseur { get; set; }
        public string Nom { get; set; }
        public decimal TotalAchats { get; set; }

        /// <summary>Tous les paiements non annulés (avances comprises).</summary>
        public decimal TotalPaye { get; set; }

        /// <summary>Paiements non annulés sans achat lié.</summary>
        public decimal AvancesVersees { get; set; }

        public decimal Solde => TotalAchats - TotalPaye;
        public decimal ResteAPayer => Solde > 0 ? Solde : 0m;
        public DateTime? DernierPaiement { get; set; }
    }

    /// <summary>Ligne de la liste des achats (réceptions de marchandise).</summary>
    public class AchatResume
    {
        public int IdAchat { get; set; }
        public int IdFournisseur { get; set; }
        public string Fournisseur { get; set; }
        public string NumeroBonLivraison { get; set; }
        public DateTime DateAchat { get; set; }
        public decimal MontantTotal { get; set; }
        public decimal TotalPaye { get; set; }
        public decimal ResteAPayer => Annule ? 0m : MontantTotal - TotalPaye;
        public string Statut { get; set; }
        public string LibelleStatut => Annule ? "Annulé" : StatutPaiementAchat.Libelle(Statut);
        public bool Annule { get; set; }
        public string MotifAnnulation { get; set; }
        public int NombreLignes { get; set; }
    }

    /// <summary>Ligne de la liste des paiements fournisseur.</summary>
    public class PaiementFournisseurResume
    {
        public int IdPaiementFournisseur { get; set; }
        public int IdFournisseur { get; set; }
        public string Fournisseur { get; set; }
        public int? IdAchat { get; set; }
        public string NumeroBonLivraison { get; set; }
        public decimal Montant { get; set; }
        public DateTime DatePaiement { get; set; }
        public string Mode { get; set; }
        public string LibelleMode => ModePaiement.Libelle(Mode);
        public string Reference { get; set; }
        public bool Annule { get; set; }
        public string MotifAnnulation { get; set; }
        public string Nature => IdAchat == null ? "Avance" : "Règlement achat";
    }

    /// <summary>Dépenses d'achat par période (tableau de bord financier).</summary>
    public class DepensePeriode
    {
        public DateTime Debut { get; set; }
        public string Libelle { get; set; }
        public decimal MontantAchats { get; set; }
    }
}
