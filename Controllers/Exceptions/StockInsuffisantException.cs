using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Stock insuffisant pour valider une commande ou enregistrer une sortie de stock.
    /// </summary>
    public class StockInsuffisantException : BusinessException
    {
        public StockInsuffisantException(string message) : base(message) { }
    }
}
