namespace DataAccess
{
    /// <summary>
    /// Point unique de création du DbContext.
    /// Règle d'utilisation : un contexte court par opération, dans un using :
    /// <code>
    /// using (var ctx = ContexteFactory.Creer()) { ... }
    /// </code>
    /// </summary>
    public static class ContexteFactory
    {
        public static GestionCommandeEntities Creer()
        {
            var ctx = new GestionCommandeEntities();

            // Le chargement paresseux est déjà désactivé dans le modèle (EDMX).
            // On désactive aussi les proxies dynamiques : les objets renvoyés aux
            // formulaires sont de vrais Client / Article..., utilisables après la
            // fermeture du contexte (DataGridView, sélection, etc.).
            ctx.Configuration.ProxyCreationEnabled = false;

            return ctx;
        }
    }
}
