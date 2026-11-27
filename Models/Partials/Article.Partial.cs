namespace Models
{
    /// <summary>
    /// Compléments de l'entité Article générée par Entity Framework.
    /// </summary>
    public partial class Article
    {
        /// <summary>
        /// Désignation de la catégorie (disponible si la catégorie a été chargée
        /// avec Include). Propriété non mappée, utile pour l'affichage.
        /// </summary>
        public string NomCategorie => Categorie != null ? Categorie.Designation : "";

        /// <summary>Nom du fournisseur principal (si chargé avec Include).</summary>
        public string NomFournisseur => Fournisseur != null ? Fournisseur.Nom : "";

        /// <summary>Vrai si le stock est inférieur au seuil minimum.</summary>
        public bool EstSousSeuil => StockActuel < SeuilMinimum;
    }
}
