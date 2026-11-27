using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Saisie invalide : champ obligatoire manquant, longueur dépassée, montant ou
    /// quantité hors limites, format incorrect (email...).
    /// </summary>
    public class DonneeInvalideException : BusinessException
    {
        public DonneeInvalideException(string message) : base(message) { }

        public DonneeInvalideException(string message, Exception inner) : base(message, inner) { }
    }
}
