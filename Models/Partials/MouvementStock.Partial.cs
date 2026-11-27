namespace Models
{
    /// <summary>
    /// Compléments de l'entité MouvementStock générée par Entity Framework.
    /// </summary>
    public partial class MouvementStock
    {
        /// <summary>Désignation de l'article (si chargé avec Include).</summary>
        public string DesignationArticle => Article != null ? Article.Designation : "";
    }
}
