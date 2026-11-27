namespace Models
{
    /// <summary>
    /// Compléments de l'entité Client générée par Entity Framework.
    /// Ce fichier n'est jamais écrasé lors de la régénération du modèle.
    /// </summary>
    public partial class Client
    {
        /// <summary>Prénom + nom (propriété calculée, non stockée en base).</summary>
        public string NomComplet => (Prenom + " " + Nom).Trim();
    }
}
