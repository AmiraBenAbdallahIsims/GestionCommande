using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Profil de l'utilisateur connecté : en-tête (avatar, nom, e-mail, rôle),
    /// informations du compte et sécurité (changement de mot de passe).
    /// Les informations du compte sont gérées par l'administrateur : la page ne
    /// propose que le changement de mot de passe (AuthController.ChangerMotDePasse).
    /// </summary>
    public class ProfilForm : Form
    {
        private const int Marge = 20;
        private const int LargeurMax = 980;
        private const int LargeurDeuxColonnes = 760;

        private readonly Panel defilement = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Panel carteEnTete;
        private readonly Panel carteInfos;
        private readonly Panel carteSecurite;
        private readonly Label lblConfirmation;

        public ProfilForm()
        {
            Text = "Mon profil";
            BackColor = Theme.Fond;
            UtilisateurConnecte u = Session.Utilisateur;

            carteEnTete = ConstruireEnTete(u);
            carteInfos = ConstruireInformations(u);
            carteSecurite = ConstruireSecurite(out lblConfirmation);

            defilement.Controls.Add(carteEnTete);
            defilement.Controls.Add(carteInfos);
            defilement.Controls.Add(carteSecurite);
            defilement.Resize += (s, e) => Disposer();
            Controls.Add(defilement);
            Load += (s, e) => Disposer();
        }

        // ------------------------------------------------------------------ en-tête

        private static Panel ConstruireEnTete(UtilisateurConnecte u)
        {
            var carte = Theme.Carte();
            carte.Height = 124;

            string initiales = (Initiale(u.Prenom) + Initiale(u.Nom)).ToUpperInvariant();
            var avatar = new Panel { Size = new Size(76, 76), Location = new Point(24, 24), BackColor = Color.Transparent };
            var policeAvatar = new Font("Segoe UI Semibold", 22f);
            avatar.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var fond = new SolidBrush(Theme.Primaire))
                    e.Graphics.FillEllipse(fond, 0, 0, avatar.Width - 1, avatar.Height - 1);
                TextRenderer.DrawText(e.Graphics, initiales, policeAvatar, new Rectangle(0, 0, avatar.Width, avatar.Height),
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            avatar.Disposed += (s, e) => policeAvatar.Dispose();
            carte.Controls.Add(avatar);

            carte.Controls.Add(new Label
            {
                Text = u.NomComplet, Font = new Font("Segoe UI Semibold", 14.5f), ForeColor = Theme.Texte,
                Location = new Point(120, 22), AutoSize = true
            });
            carte.Controls.Add(new Label
            {
                Text = u.Email, ForeColor = Theme.TexteSecondaire, Location = new Point(122, 56), AutoSize = true
            });

            var role = Composants.Pastille(CodesRole.Libelle(u.CodeRole), Theme.PrimaireFonce);
            role.Location = new Point(122, 82);
            carte.Controls.Add(role);

            var connecte = Composants.Pastille("Session active", Theme.Succes);
            connecte.Location = new Point(role.Right + 8, 82);
            carte.Controls.Add(connecte);
            return carte;
        }

        private static string Initiale(string texte)
        {
            return string.IsNullOrWhiteSpace(texte) ? "" : texte.Trim().Substring(0, 1);
        }

        // ------------------------------------------------------------------ informations

        private static Panel ConstruireInformations(UtilisateurConnecte u)
        {
            var carte = Theme.Carte("Informations du compte");

            int y = 50;
            void Ligne(string glyphe, string libelle, string valeur)
            {
                var icone = Composants.Icone(glyphe, Theme.Primaire, 34);
                icone.Location = new Point(16, y);
                carte.Controls.Add(icone);
                carte.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Font = Theme.PolicePetite, Location = new Point(62, y - 1), AutoSize = true });
                carte.Controls.Add(new Label
                {
                    Text = string.IsNullOrWhiteSpace(valeur) ? "—" : valeur, Font = Theme.PoliceGras, ForeColor = Theme.Texte,
                    Location = new Point(62, y + 15), AutoSize = true
                });
                y += 50;
            }

            Ligne(Composants.Glyphe.Personne, "Nom", u.Nom);
            Ligne(Composants.Glyphe.Personne, "Prénom", u.Prenom);
            Ligne(Composants.Glyphe.Email, "Adresse e-mail", u.Email);
            Ligne(Composants.Glyphe.Role, "Rôle", CodesRole.Libelle(u.CodeRole));
            if (u.CodeClient.HasValue)
                Ligne(Composants.Glyphe.Fiche, "Fiche client", "n° " + u.CodeClient.Value);

            // Pas de modification ici : le compte est géré par l'administrateur.
            var note = new Label
            {
                Text = "Ces informations sont gérées par l'administrateur. Contactez-le pour toute modification.",
                ForeColor = Theme.TexteSecondaire, Font = Theme.PolicePetite,
                Location = new Point(16, y + 6), AutoSize = false, Height = 34,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            carte.Controls.Add(note);
            carte.Height = y + 50;
            carte.Resize += (s, e) => note.Width = carte.Width - 32;
            return carte;
        }

        // ------------------------------------------------------------------ sécurité

        private Panel ConstruireSecurite(out Label confirmation)
        {
            var carte = Theme.Carte("Sécurité");
            carte.Height = 272;

            var icone = Composants.Icone(Composants.Glyphe.Cadenas, Theme.Primaire, 34);
            icone.Location = new Point(16, 50);
            carte.Controls.Add(icone);
            carte.Controls.Add(new Label { Text = "Mot de passe", ForeColor = Theme.TexteSecondaire, Font = Theme.PolicePetite, Location = new Point(62, 49), AutoSize = true });
            carte.Controls.Add(new Label { Text = "••••••••••", Font = Theme.PoliceGras, Location = new Point(62, 65), AutoSize = true });

            var conseil = new Label
            {
                Text = "Choisissez un mot de passe personnel que vous n'utilisez sur aucun autre site. " +
                       "Il vous sera demandé à chaque connexion.",
                ForeColor = Theme.TexteSecondaire, Location = new Point(16, 102), AutoSize = false, Height = 58,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            carte.Controls.Add(conseil);

            var changer = new Button { Text = "Changer mon mot de passe", Location = new Point(16, 168), Size = new Size(220, 36) };
            Theme.BoutonPrimaire(changer);
            changer.Tag = "style-fixe";
            carte.Controls.Add(changer);

            var lbl = new Label
            {
                Location = new Point(16, 218), AutoSize = false, Height = 34, Visible = false,
                ForeColor = Theme.Succes, BackColor = Theme.FondSucces, Padding = new Padding(10, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            carte.Controls.Add(lbl);
            carte.Resize += (s, e) => { conseil.Width = carte.Width - 32; lbl.Width = carte.Width - 32; };

            changer.Click += (s, e) =>
            {
                using (var f = new ChangerMotDePasseForm(false))
                {
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        lbl.Text = "✓  Votre mot de passe a été modifié le " + DateTime.Now.ToString("dd/MM/yyyy à HH:mm") + ".";
                        lbl.Visible = true;
                    }
                }
            };

            confirmation = lbl;
            return carte;
        }

        // ------------------------------------------------------------------ disposition

        /// <summary>Deux colonnes si la place le permet, sinon les cartes s'empilent.</summary>
        private bool enDisposition;

        private void Disposer()
        {
            // Le placement redimensionne la zone de défilement, ce qui relance Resize : pas de ré-entrée.
            if (enDisposition) return;
            enDisposition = true;
            try
            {
                DisposerCartes();
                if (ReinitialiserDefilement())
                    DisposerCartes();
            }
            finally { enDisposition = false; }
        }

        private void DisposerCartes()
        {
            int largeur = Math.Min(LargeurMax, defilement.ClientSize.Width - 2 * Marge);
            if (largeur < 300) largeur = 300;
            defilement.SuspendLayout(); // la zone de défilement est recalculée une fois, après placement
            int x = Marge - defilement.HorizontalScroll.Value;
            int y = Marge - defilement.VerticalScroll.Value;

            carteEnTete.SetBounds(x, y, largeur, carteEnTete.Height);
            y = carteEnTete.Bottom + 16;

            if (largeur >= LargeurDeuxColonnes)
            {
                int gauche = (largeur - 16) * 55 / 100;
                carteInfos.SetBounds(x, y, gauche, carteInfos.Height);
                carteSecurite.SetBounds(x + gauche + 16, y, largeur - gauche - 16, carteSecurite.Height);
            }
            else
            {
                carteInfos.SetBounds(x, y, largeur, carteInfos.Height);
                carteSecurite.SetBounds(x, carteInfos.Bottom + 16, largeur, carteSecurite.Height);
            }
            defilement.ResumeLayout(true);
        }

        private bool ReinitialiserDefilement()
        {
            int bas = Math.Max(carteInfos.Bottom, carteSecurite.Bottom) + defilement.VerticalScroll.Value + Marge;
            return Composants.AjusterDefilement(defilement, bas);
        }
    }
}
