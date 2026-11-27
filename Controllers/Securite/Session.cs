namespace Controllers.Securite
{
    /// <summary>Informations de l'utilisateur connecté (sans données sensibles).</summary>
    public sealed class UtilisateurConnecte
    {
        public int IdUtilisateur { get; internal set; }
        public string Nom { get; internal set; }
        public string Prenom { get; internal set; }
        public string Email { get; internal set; }
        public string CodeRole { get; internal set; }
        public bool DoitChangerMotDePasse { get; internal set; }

        /// <summary>Fiche client liée (rôle CLIENT uniquement).</summary>
        public int? CodeClient { get; internal set; }

        public string NomComplet => (Prenom + " " + Nom).Trim();
    }

    /// <summary>
    /// Session de l'application de bureau : un seul utilisateur connecté à la fois.
    /// Ouverte uniquement par AuthController après vérification du mot de passe.
    /// </summary>
    public static class Session
    {
        public static UtilisateurConnecte Utilisateur { get; private set; }

        public static bool EstConnecte => Utilisateur != null;

        /// <summary>Identifiant de l'utilisateur connecté (null si aucun).</summary>
        public static int? IdUtilisateur => Utilisateur?.IdUtilisateur;

        internal static void Ouvrir(UtilisateurConnecte utilisateur)
        {
            Utilisateur = utilisateur;
        }

        public static void Fermer()
        {
            Utilisateur = null;
        }
    }
}
