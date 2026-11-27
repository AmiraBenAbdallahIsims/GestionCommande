using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Opération refusée : utilisateur non connecté ou rôle sans la permission requise
    /// (levée par Securite/Autorisation et par les contrôles de propriété : un client,
    /// un livreur ou un commercial qui agit hors de son périmètre).
    /// </summary>
    public class AccesRefuseException : BusinessException
    {
        public AccesRefuseException(string message) : base(message) { }
    }
}
