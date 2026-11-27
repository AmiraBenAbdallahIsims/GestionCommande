using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// L'enregistrement demandé (commande, facture, fournisseur, livraison...) n'existe pas
    /// ou plus : supprimé entre-temps ou identifiant invalide.
    /// </summary>
    public class EntiteIntrouvableException : BusinessException
    {
        public EntiteIntrouvableException(string message) : base(message) { }
    }
}
