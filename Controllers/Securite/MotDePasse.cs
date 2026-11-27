using System;
using System.Security.Cryptography;

namespace Controllers.Securite
{
    /// <summary>
    /// Hachage des mots de passe : PBKDF2-HMAC-SHA256, sel aléatoire de 16 octets,
    /// 100 000 itérations, empreinte de 32 octets. Aucun mot de passe n'est stocké
    /// en clair ; la vérification se fait en temps constant.
    /// </summary>
    public static class MotDePasse
    {
        public const int IterationsParDefaut = 100000;
        private const int TailleSel = 16;
        private const int TailleHash = 32;
        public const int LongueurMinimale = 8;

        /// <summary>Résultat du hachage, à stocker dans la table Utilisateur.</summary>
        public sealed class Empreinte
        {
            public string Hash { get; set; }
            public string Sel { get; set; }
            public int Iterations { get; set; }
        }

        public static Empreinte Hacher(string motDePasse)
        {
            byte[] sel = new byte[TailleSel];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(sel);

            return new Empreinte
            {
                Hash = Convert.ToBase64String(Calculer(motDePasse, sel, IterationsParDefaut)),
                Sel = Convert.ToBase64String(sel),
                Iterations = IterationsParDefaut
            };
        }

        public static bool Verifier(string motDePasse, string hashBase64, string selBase64, int iterations)
        {
            if (motDePasse == null || string.IsNullOrEmpty(hashBase64) || string.IsNullOrEmpty(selBase64))
                return false;

            byte[] attendu = Convert.FromBase64String(hashBase64);
            byte[] calcule = Calculer(motDePasse, Convert.FromBase64String(selBase64), iterations);
            return ComparerTempsConstant(attendu, calcule);
        }

        /// <summary>Règles minimales : 8 caractères, au moins une lettre et un chiffre.</summary>
        public static string Valider(string motDePasse)
        {
            if (string.IsNullOrEmpty(motDePasse) || motDePasse.Length < LongueurMinimale)
                return "Le mot de passe doit contenir au moins " + LongueurMinimale + " caractères.";

            bool lettre = false, chiffre = false;
            foreach (char c in motDePasse)
            {
                if (char.IsLetter(c)) lettre = true;
                if (char.IsDigit(c)) chiffre = true;
            }

            return lettre && chiffre ? null : "Le mot de passe doit contenir au moins une lettre et un chiffre.";
        }

        private static byte[] Calculer(string motDePasse, byte[] sel, int iterations)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(motDePasse, sel, iterations, HashAlgorithmName.SHA256))
                return pbkdf2.GetBytes(TailleHash);
        }

        private static bool ComparerTempsConstant(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            int difference = 0;
            for (int i = 0; i < a.Length; i++)
                difference |= a[i] ^ b[i];

            return difference == 0;
        }
    }
}
