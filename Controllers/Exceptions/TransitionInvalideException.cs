using System;

namespace Controllers.Exceptions
{
    /// <summary>
    /// Changement de statut non autorisé par le workflow (ex. livrer une commande refusée,
    /// modifier une commande déjà facturée). Levée par Workflow/WorkflowCommande.
    /// </summary>
    public class TransitionInvalideException : BusinessException
    {
        public TransitionInvalideException(string message) : base(message) { }
    }
}
