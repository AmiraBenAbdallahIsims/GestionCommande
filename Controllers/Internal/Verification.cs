using Controllers.Exceptions;

namespace Controllers.Internal
{
    /// <summary>
    /// Petites règles de validation réutilisées par les contrôleurs.
    /// Les longueurs maximales correspondent aux colonnes SQL Server.
    /// </summary>
    internal static class Verification
    {
        /// <summary>Champ texte obligatoire : renvoie la valeur nettoyée (Trim).</summary>
        internal static string Requis(string valeur, string libelle, int longueurMax)
        {
            string v = (valeur ?? "").Trim();

            if (v.Length == 0)
                throw new DonneeInvalideException(libelle + " est obligatoire.");

            if (v.Length > longueurMax)
                throw new DonneeInvalideException(
                    libelle + " ne doit pas dépasser " + longueurMax + " caractères.");

            return v;
        }

        /// <summary>Champ texte facultatif : renvoie null si vide.</summary>
        internal static string Facultatif(string valeur, string libelle, int longueurMax)
        {
            string v = (valeur ?? "").Trim();

            if (v.Length == 0)
                return null;

            if (v.Length > longueurMax)
                throw new DonneeInvalideException(
                    libelle + " ne doit pas dépasser " + longueurMax + " caractères.");

            return v;
        }

        internal static void StrictementPositif(int valeur, string libelle)
        {
            if (valeur <= 0)
                throw new DonneeInvalideException(libelle + " doit être supérieur(e) à zéro.");
        }
    }
}
