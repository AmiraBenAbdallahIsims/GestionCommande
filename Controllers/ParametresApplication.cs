using System.Configuration;
using System.Globalization;

namespace Controllers
{
    /// <summary>
    /// Paramètres lus dans l'App.config de l'application (section appSettings).
    /// </summary>
    public static class ParametresApplication
    {
        /// <summary>Timbre fiscal ajouté à chaque facture (DT). Défaut : 1,000.</summary>
        public static decimal TimbreFiscal
        {
            get
            {
                string valeur = ConfigurationManager.AppSettings["Facture.TimbreFiscal"];

                decimal timbre;
                if (decimal.TryParse(valeur, NumberStyles.Number,
                                     CultureInfo.InvariantCulture, out timbre) && timbre >= 0)
                    return timbre;

                return 1.000m;
            }
        }

        public static string SocieteNom => Lire("Societe.Nom", "Ma Société");
        public static string SocieteAdresse => Lire("Societe.Adresse", "");
        public static string SocieteTelephone => Lire("Societe.Telephone", "");
        public static string SocieteEmail => Lire("Societe.Email", "");
        public static string SocieteMatriculeFiscal => Lire("Societe.MatriculeFiscal", "");

        /// <summary>
        /// Chemin du logo imprimé sur les documents (bons de livraison). Facultatif :
        /// chemin absolu, ou relatif au dossier de l'application. Vide = pas de logo.
        /// </summary>
        public static string SocieteLogo => Lire("Societe.Logo", "");

        private static string Lire(string cle, string defaut)
        {
            string valeur = ConfigurationManager.AppSettings[cle];
            return string.IsNullOrWhiteSpace(valeur) ? defaut : valeur;
        }
    }
}
