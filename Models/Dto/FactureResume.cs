using System;

namespace Models.Dto
{
    /// <summary>Ligne de la liste des factures, avec montant payé et reste à payer.</summary>
    public class FactureResume
    {
        public int NumeroFacture { get; set; }
        public string CodeFacture { get; set; }
        public DateTime DateFacture { get; set; }
        public int NumeroCommande { get; set; }
        public string Client { get; set; }
        public decimal TotalHT { get; set; }
        public decimal TotalTVA { get; set; }
        public decimal TimbreFiscal { get; set; }
        public decimal TotalTTC { get; set; }
        public decimal TotalPaye { get; set; }
        public decimal ResteAPayer => TotalTTC - TotalPaye;
        public string StatutPaiement { get; set; }
        public string LibelleStatutPaiement => StatutPaiementFacture.Libelle(StatutPaiement);
    }
}
