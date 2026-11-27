namespace Models
{
    /// <summary>
    /// Compléments de l'entité Facture générée par Entity Framework.
    /// </summary>
    public partial class Facture
    {
        public string NomCompletClient => (PrenomClient + " " + NomClient).Trim();
    }
}
