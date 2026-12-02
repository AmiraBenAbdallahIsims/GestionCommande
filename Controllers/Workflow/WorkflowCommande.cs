using System;
using System.Collections.Generic;
using System.Linq;
using Controllers.Exceptions;
using Controllers.Securite;
using DataAccess;
using Models;

namespace Controllers.Workflow
{
    /// <summary>
    /// Transitions de statut autorisées pour une commande (point UNIQUE de définition).
    /// Toute modification de Commande.Statut passe par ChangerStatut, qui vérifie la
    /// transition et écrit l'historique (qui, quand, ancien, nouveau, motif).
    /// </summary>
    public static class WorkflowCommande
    {
        /// <summary>(ancien, nouveau) → permissions dont au moins une est requise.</summary>
        private static readonly Dictionary<Tuple<string, string>, Permission[]> Transitions =
            new Dictionary<Tuple<string, string>, Permission[]>
            {
                // Validation manuelle (cas exceptionnels)
                [T(StatutCommande.EnAttenteValidation, StatutCommande.Validee)] = P(Permission.CommandesValider),
                [T(StatutCommande.EnAttenteValidation, StatutCommande.Refusee)] = P(Permission.CommandesValider),

                // Préparation (RESPONSABLE_STOCK)
                [T(StatutCommande.Validee, StatutCommande.EnPreparation)] = P(Permission.CommandesPreparer),
                [T(StatutCommande.EnPreparation, StatutCommande.Prete)] = P(Permission.CommandesPreparer),

                // Livraison
                [T(StatutCommande.Prete, StatutCommande.EnCoursLivraison)] = P(Permission.LivraisonsPlanifier),
                [T(StatutCommande.EnCoursLivraison, StatutCommande.Livree)] = P(Permission.LivraisonsEffectuer),
                // Échec de livraison : la commande redevient prête (replanification possible)
                [T(StatutCommande.EnCoursLivraison, StatutCommande.Prete)] =
                    P(Permission.LivraisonsEffectuer, Permission.LivraisonsPlanifier),
                // Retour définitif de la marchandise (logistique), ou annulation demandée par le
                // client et acceptée, après remise en rayon confirmée (responsable stock)
                [T(StatutCommande.Prete, StatutCommande.Annulee)] =
                    P(Permission.LivraisonsPlanifier, Permission.CommandesPreparer),
                [T(StatutCommande.EnPreparation, StatutCommande.Annulee)] = P(Permission.CommandesPreparer),

                // Annulation (commercial, ou client pour sa propre commande)
                [T(StatutCommande.EnAttenteValidation, StatutCommande.Annulee)] =
                    P(Permission.CommandesAnnuler, Permission.EspaceClient),
                [T(StatutCommande.Validee, StatutCommande.Annulee)] =
                    P(Permission.CommandesAnnuler, Permission.EspaceClient),

                // Modification d'une commande (commercial, ou client pour sa propre commande) :
                // nouveau contrôle automatique
                [T(StatutCommande.Validee, StatutCommande.EnAttenteValidation)] =
                    P(Permission.CommandesModifier, Permission.EspaceClient),
            };

        public static bool EstAutorisee(string ancien, string nouveau)
        {
            return Transitions.ContainsKey(T(ancien, nouveau));
        }

        /// <summary>Statuts atteignables depuis un statut (pour l'affichage des actions).</summary>
        public static IEnumerable<string> Suivants(string statut)
        {
            return Transitions.Keys.Where(k => k.Item1 == statut).Select(k => k.Item2);
        }

        /// <summary>
        /// Change le statut (après contrôle de la transition et des droits) et trace
        /// l'historique. L'enregistrement est fait par le SaveChanges de l'appelant.
        /// </summary>
        /// <param name="parSysteme">Vrai pour une action automatique (aucun droit exigé, utilisateur NULL).</param>
        internal static void ChangerStatut(
            GestionCommandeEntities ctx, Commande commande, string nouveau, string motif, bool parSysteme = false)
        {
            string ancien = commande.Statut;

            if (!Transitions.TryGetValue(T(ancien, nouveau), out Permission[] permissions))
                throw new TransitionInvalideException(
                    "Changement de statut impossible : « " + StatutCommande.Libelle(ancien) +
                    " » → « " + StatutCommande.Libelle(nouveau) + " ».");

            if (!parSysteme)
                Autorisation.ExigerUneDe(permissions);

            commande.Statut = nouveau;
            Tracer(commande, ancien, nouveau, motif, parSysteme);
        }

        /// <summary>Trace la création d'une commande (aucun ancien statut).</summary>
        internal static void TracerCreation(Commande commande, string motif)
        {
            Tracer(commande, null, commande.Statut, motif, false);
        }

        /// <summary>
        /// Trace un événement sans changement de statut (ex. demande d'annulation déposée ou refusée) :
        /// ancien et nouveau statut identiques, motif explicite.
        /// </summary>
        internal static void TracerEvenement(Commande commande, string motif)
        {
            Tracer(commande, commande.Statut, commande.Statut, motif, false);
        }

        /// <summary>
        /// Ajoute la ligne d'historique à la commande (valable aussi pour une commande
        /// pas encore enregistrée : EF renseigne le numéro au SaveChanges).
        /// </summary>
        private static void Tracer(Commande commande, string ancien, string nouveau, string motif, bool parSysteme)
        {
            commande.HistoriqueStatutCommandes.Add(new HistoriqueStatutCommande
            {
                AncienStatut = ancien,
                NouveauStatut = nouveau,
                DateChangement = DateTime.Now,
                IdUtilisateur = parSysteme ? null : Session.IdUtilisateur,
                Motif = motif == null ? null : (motif.Length > 250 ? motif.Substring(0, 250) : motif)
            });
        }

        private static Tuple<string, string> T(string a, string b) => Tuple.Create(a, b);

        private static Permission[] P(params Permission[] p) => p;
    }
}
