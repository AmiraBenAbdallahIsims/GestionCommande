using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Valeur qui doit être unique déjà utilisée (email, n° de bon de livraison...),
    /// détectée par le contrôleur ou par un index unique de la base.
    /// </summary>
    public class DoublonException : BusinessException
    {
        public DoublonException(string message) : base(message) { }

        public DoublonException(string message, Exception inner) : base(message, inner) { }
    }
}
