using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Erreur métier : règle de gestion non respectée (donnée invalide,
    /// opération interdite...). Le message est destiné à l'utilisateur.
    /// Hérite d'Exception : les formulaires existants (catch Exception)
    /// continuent d'afficher ex.Message sans modification.
    /// </summary>
    public class BusinessException : Exception
    {
        public BusinessException(string message) : base(message) { }

        public BusinessException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Stock insuffisant pour valider une commande ou une sortie de stock.
    /// </summary>
    public class StockInsuffisantException : BusinessException
    {
        public StockInsuffisantException(string message) : base(message) { }
    }
}
