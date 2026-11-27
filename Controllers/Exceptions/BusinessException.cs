using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Classe de base des erreurs métier de l'application : règle de gestion non respectée.
    /// Le message est rédigé pour l'utilisateur final (affiché tel quel par l'interface).
    /// Toutes les exceptions de ce dossier en héritent : un seul « catch (BusinessException) »
    /// suffit pour distinguer une erreur métier attendue d'une panne technique.
    /// </summary>
    public class BusinessException : Exception
    {
        public BusinessException(string message) : base(message) { }

        public BusinessException(string message, Exception inner) : base(message, inner) { }
    }
}
