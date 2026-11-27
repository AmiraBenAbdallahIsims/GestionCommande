namespace Models
{
    /// <summary>
    /// Compléments de l'entité LigneCommande générée par Entity Framework.
    /// </summary>
    public partial class LigneCommande
    {
        /// <summary>
        /// Désignation de l'article, utilisée pour l'affichage dans le formulaire
        /// de commande. Propriété NON mappée : la désignation n'est pas stockée
        /// dans LigneCommande (elle est lue depuis Article).
        /// </summary>
        public string Designation { get; set; } = "";

        /// <summary>Prix unitaire HT x quantité.</summary>
        public decimal SousTotal => PrixUnitaire * Quantite;
    }
}
