using System.Collections.Generic;
using System.Linq;
using Controllers.Exceptions;
using Models;

namespace Controllers.Securite
{
    /// <summary>Actions protégées de l'ERP.</summary>
    public enum Permission
    {
        // Clients
        ClientsConsulter,
        ClientsGerer,

        // Commandes
        CommandesConsulter,
        CommandesCreer,
        CommandesModifier,
        CommandesValider,
        CommandesAnnuler,
        CommandesPreparer,

        // Produits et stock
        ProduitsConsulter,
        ProduitsGerer,
        ProduitsModifierPrix,
        StockConsulter,
        StockGerer,

        // Fournisseurs et achats
        FournisseursConsulter,
        FournisseursGerer,
        AchatsConsulter,
        AchatsGerer,
        PaiementsFournisseurGerer,
        FinanceFournisseurConsulter,

        // Factures et paiements clients
        FacturesConsulter,
        FacturesGerer,
        PaiementsClientsGerer,

        // Livraisons
        LivraisonsConsulter,
        LivraisonsPlanifier,
        LivraisonsEffectuer,
        /// <summary>Consultation de tous les bons de livraison (lecture seule).</summary>
        BonsLivraisonConsulter,

        // Pilotage et administration
        StatistiquesConsulter,
        TableauFinancierConsulter,
        UtilisateursGerer,
        ParametresGerer,

        // Rôle externe
        EspaceClient
    }

    /// <summary>
    /// Matrice rôle → permissions (point UNIQUE de définition des droits).
    /// Chaque méthode métier appelle Exiger(...) : les droits ne reposent pas
    /// seulement sur le masquage des boutons. Les règles fines portant sur les
    /// données (commercial créateur, livreur affecté, client propriétaire) sont
    /// vérifiées dans les contrôleurs concernés.
    /// </summary>
    public static class Autorisation
    {
        private static readonly Dictionary<string, HashSet<Permission>> Matrice =
            new Dictionary<string, HashSet<Permission>>
            {
                [CodesRole.Admin] = new HashSet<Permission>
                {
                    Permission.UtilisateursGerer, Permission.ParametresGerer,
                    Permission.StatistiquesConsulter, Permission.TableauFinancierConsulter,
                    Permission.FournisseursConsulter, Permission.FournisseursGerer,
                    Permission.FinanceFournisseurConsulter, Permission.AchatsConsulter,
                    // Validation exceptionnelle (commande créée par le commercial lui-même)
                    Permission.CommandesConsulter, Permission.CommandesValider,
                    Permission.ClientsConsulter, Permission.ProduitsConsulter, Permission.StockConsulter,
                    // Paramétrage du catalogue : seul rôle autorisé à modifier les prix de vente
                    Permission.ProduitsModifierPrix,
                    Permission.LivraisonsConsulter, Permission.FacturesConsulter,
                    Permission.BonsLivraisonConsulter
                },
                [CodesRole.Commercial] = new HashSet<Permission>
                {
                    Permission.ClientsConsulter, Permission.ClientsGerer,
                    Permission.CommandesConsulter, Permission.CommandesCreer, Permission.CommandesModifier,
                    Permission.CommandesValider, Permission.CommandesAnnuler,
                    Permission.ProduitsConsulter, Permission.StockConsulter,
                    Permission.LivraisonsConsulter, Permission.StatistiquesConsulter,
                    Permission.BonsLivraisonConsulter // lecture seule
                },
                [CodesRole.ResponsableStock] = new HashSet<Permission>
                {
                    Permission.ProduitsConsulter, Permission.ProduitsGerer,
                    Permission.StockConsulter, Permission.StockGerer,
                    Permission.FournisseursConsulter, Permission.FournisseursGerer,
                    Permission.AchatsConsulter, Permission.AchatsGerer,
                    Permission.CommandesConsulter, Permission.CommandesPreparer,
                    Permission.BonsLivraisonConsulter
                },
                [CodesRole.ResponsableLogistique] = new HashSet<Permission>
                {
                    Permission.CommandesConsulter, Permission.LivraisonsConsulter, Permission.LivraisonsPlanifier,
                    Permission.BonsLivraisonConsulter
                },
                [CodesRole.Livreur] = new HashSet<Permission>
                {
                    Permission.LivraisonsEffectuer
                },
                [CodesRole.Comptable] = new HashSet<Permission>
                {
                    Permission.CommandesConsulter, Permission.ClientsConsulter,
                    Permission.FacturesConsulter, Permission.FacturesGerer, Permission.PaiementsClientsGerer,
                    Permission.FournisseursConsulter, Permission.AchatsConsulter,
                    Permission.PaiementsFournisseurGerer, Permission.FinanceFournisseurConsulter,
                    Permission.TableauFinancierConsulter,
                    Permission.BonsLivraisonConsulter // justificatifs de livraison
                },
                [CodesRole.Client] = new HashSet<Permission>
                {
                    Permission.EspaceClient
                }
            };

        /// <summary>Le rôle donné possède-t-il la permission ?</summary>
        public static bool RoleAutorise(string codeRole, Permission permission)
        {
            return codeRole != null &&
                   Matrice.TryGetValue(codeRole, out HashSet<Permission> droits) &&
                   droits.Contains(permission);
        }

        /// <summary>L'utilisateur connecté possède-t-il la permission ? (affichage des menus)</summary>
        public static bool Peut(Permission permission)
        {
            return Session.EstConnecte && RoleAutorise(Session.Utilisateur.CodeRole, permission);
        }

        /// <summary>L'utilisateur connecté possède-t-il au moins une des permissions ?</summary>
        public static bool PeutUneDe(params Permission[] permissions)
        {
            return permissions.Any(Peut);
        }

        /// <summary>
        /// Vérification obligatoire au début de chaque opération métier.
        /// </summary>
        /// <exception cref="AccesRefuseException">Non connecté ou droit absent.</exception>
        public static void Exiger(Permission permission)
        {
            if (!Session.EstConnecte)
                throw new AccesRefuseException("Vous devez être connecté pour effectuer cette opération.");

            if (!RoleAutorise(Session.Utilisateur.CodeRole, permission))
                throw new AccesRefuseException(
                    "Accès refusé : votre rôle (" + CodesRole.Libelle(Session.Utilisateur.CodeRole) +
                    ") ne permet pas cette opération.");
        }

        /// <summary>Exige au moins une des permissions.</summary>
        public static void ExigerUneDe(params Permission[] permissions)
        {
            if (!Session.EstConnecte)
                throw new AccesRefuseException("Vous devez être connecté pour effectuer cette opération.");

            if (!permissions.Any(p => RoleAutorise(Session.Utilisateur.CodeRole, p)))
                throw new AccesRefuseException(
                    "Accès refusé : votre rôle (" + CodesRole.Libelle(Session.Utilisateur.CodeRole) +
                    ") ne permet pas cette opération.");
        }
    }
}
