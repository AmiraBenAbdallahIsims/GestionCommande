using System;

namespace Models.Dto
{
    /// <summary>Compte utilisateur pour l'écran d'administration (sans hash ni sel).</summary>
    public class UtilisateurResume
    {
        public int IdUtilisateur { get; set; }
        public string Nom { get; set; }
        public string Prenom { get; set; }
        public string Email { get; set; }
        public string CodeRole { get; set; }
        public bool Actif { get; set; }
        public bool DoitChangerMotDePasse { get; set; }
        public DateTime DateCreation { get; set; }
        public DateTime? DerniereConnexion { get; set; }

        public string NomComplet => (Prenom + " " + Nom).Trim();
        public string LibelleRole => CodesRole.Libelle(CodeRole);
        public string LibelleStatut => Actif ? "Actif" : "Désactivé";
    }
}
