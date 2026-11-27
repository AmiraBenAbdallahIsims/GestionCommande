namespace Models
{
    /// <summary>
    /// Valeurs possibles de Commande.Statut
    /// (identiques à la contrainte CK_Commande_Statut en base).
    /// </summary>
    public static class StatutCommande
    {
        /// <summary>Commande enregistrée : stock déjà décrémenté.</summary>
        public const string Validee = "Validee";

        /// <summary>Une facture a été générée pour la commande.</summary>
        public const string Facturee = "Facturee";

        /// <summary>Commande annulée : le stock a été réintégré.</summary>
        public const string Annulee = "Annulee";

        public static readonly string[] Tous = { Validee, Facturee, Annulee };

        /// <summary>Libellé lisible pour l'affichage.</summary>
        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case Validee: return "Validée";
                case Facturee: return "Facturée";
                case Annulee: return "Annulée";
                default: return statut;
            }
        }
    }

    /// <summary>
    /// Valeurs possibles de MouvementStock.TypeMouvement
    /// (identiques à la contrainte CK_MouvementStock_Type en base).
    /// </summary>
    public static class TypeMouvementStock
    {
        public const string Entree = "ENTREE";
        public const string Sortie = "SORTIE";

        /// <summary>Correction d'inventaire : Quantite = écart signé.</summary>
        public const string Ajustement = "AJUSTEMENT";
    }
}
