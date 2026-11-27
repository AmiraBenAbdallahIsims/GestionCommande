using System.Drawing;
using System.Windows.Forms;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    /// <summary>Profil de l'utilisateur connecté : informations et changement de mot de passe.</summary>
    public class ProfilForm : Form
    {
        public ProfilForm()
        {
            Text = "Mon profil";
            BackColor = Theme.Fond;
            UtilisateurConnecte u = Session.Utilisateur;

            var carte = Theme.Carte("Informations du compte");
            carte.SetBounds(0, 0, 520, 290);

            int y = 52;
            void Ligne(string libelle, string valeur)
            {
                carte.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(16, y), AutoSize = true });
                carte.Controls.Add(new Label { Text = valeur, Font = Theme.PoliceGras, Location = new Point(170, y), AutoSize = true });
                y += 32;
            }

            Ligne("Nom", u.Nom);
            Ligne("Prénom", u.Prenom);
            Ligne("Email", u.Email);
            Ligne("Rôle", CodesRole.Libelle(u.CodeRole));
            if (u.CodeClient.HasValue)
                Ligne("Fiche client", "n° " + u.CodeClient.Value);

            var changer = new Button { Text = "Changer mon mot de passe", Location = new Point(16, 236), Size = new Size(210, 36) };
            Theme.BoutonPrimaire(changer);
            changer.Click += (s, e) =>
            {
                using (var f = new ChangerMotDePasseForm(false))
                    f.ShowDialog(this);
            };
            carte.Controls.Add(changer);

            Controls.Add(carte);
        }
    }
}
