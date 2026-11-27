using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Controllers.Exceptions;

namespace GestionCommande
{
    /// <summary>
    /// Écran d'accueil : identité de l'ERP + connexion (Login) et inscription (Register).
    /// L'inscription publique crée toujours un compte CLIENT : aucun choix de rôle.
    /// DialogResult.OK = utilisateur connecté (Controllers.Securite.Session ouverte).
    /// </summary>
    public class AccueilForm : Form
    {
        private readonly AuthController auth = new AuthController();

        private readonly Panel panneauConnexion = new Panel();
        private readonly Panel panneauInscription = new Panel();

        // Connexion
        private readonly TextBox txtEmail = new TextBox();
        private readonly TextBox txtMotDePasse = new TextBox();
        private readonly Label lblMessageConnexion = new Label();
        private Button btnConnexion;

        // Inscription
        private readonly TextBox txtNom = new TextBox();
        private readonly TextBox txtPrenom = new TextBox();
        private readonly TextBox txtEmailInscription = new TextBox();
        private readonly TextBox txtMdpInscription = new TextBox();
        private readonly TextBox txtConfirmation = new TextBox();
        private readonly Label lblMessageInscription = new Label();

        public AccueilForm()
        {
            Text = "GestionCommande ERP — Connexion";
            ClientSize = new Size(980, 620);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            Controls.Add(CreerPanneauMarque());
            ConstruireConnexion();
            ConstruireInscription();

            Controls.Add(panneauConnexion);
            Controls.Add(panneauInscription);
            AfficherConnexion(null);
        }

        // ------------------------------------------------------------------
        // Identité visuelle
        // ------------------------------------------------------------------

        private static Panel CreerPanneauMarque()
        {
            var panneau = new Panel { Dock = DockStyle.Left, Width = 420, BackColor = Theme.Barre };

            panneau.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

                // Logo : carré arrondi bleu avec initiales
                using (var pinceau = new SolidBrush(Theme.Primaire))
                    g.FillRectangle(pinceau, 48, 70, 52, 52);
                TextRenderer.DrawText(g, "GC", new Font("Segoe UI Semibold", 18f), new Rectangle(48, 70, 52, 52),
                    Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                TextRenderer.DrawText(g, "GestionCommande", new Font("Segoe UI Semibold", 22f), new Point(44, 150), Color.White);
                TextRenderer.DrawText(g, "ERP de gestion commerciale et opérationnelle",
                    new Font("Segoe UI", 11f), new Point(48, 192), Theme.BarreTexte);

                string[] points =
                {
                    "Commandes, validation et suivi",
                    "Stock, fournisseurs et réceptions",
                    "Livraisons et livreurs",
                    "Factures et paiements",
                    "Tableaux de bord par rôle"
                };

                int y = 270;
                foreach (string p in points)
                {
                    using (var pinceau = new SolidBrush(Theme.Primaire))
                        g.FillEllipse(pinceau, 50, y + 6, 8, 8);
                    TextRenderer.DrawText(g, p, new Font("Segoe UI", 10.5f), new Point(68, y), Color.White);
                    y += 34;
                }

                TextRenderer.DrawText(g, "© 2026 GestionCommande", Theme.PolicePetite, new Point(48, 570), Theme.BarreTexte);
            };

            return panneau;
        }

        // ------------------------------------------------------------------
        // Connexion
        // ------------------------------------------------------------------

        private void ConstruireConnexion()
        {
            panneauConnexion.SetBounds(480, 0, 460, 620);
            int x = 20, y = 90;

            panneauConnexion.Controls.Add(Titre("Connexion", x, y));
            panneauConnexion.Controls.Add(SousTitre("Accédez à votre espace avec votre email professionnel ou client.", x, y + 42));

            y += 100;
            Champ(panneauConnexion, "Adresse email", txtEmail, x, ref y);
            Champ(panneauConnexion, "Mot de passe", txtMotDePasse, x, ref y);
            txtMotDePasse.UseSystemPasswordChar = true;
            panneauConnexion.Controls.Add(CaseAfficher(txtMotDePasse, x, y - 12));

            y += 22;
            btnConnexion = Bouton("Se connecter", x, y, true, (s, e) => Connecter());
            panneauConnexion.Controls.Add(btnConnexion);

            Message(lblMessageConnexion, x, y + 52);
            panneauConnexion.Controls.Add(lblMessageConnexion);

            var lien = Lien("Pas encore de compte ? Créer un compte client", x, y + 110);
            lien.LinkClicked += (s, e) => AfficherInscription();
            panneauConnexion.Controls.Add(lien);

            txtMotDePasse.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Connecter(); } };
            txtEmail.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; txtMotDePasse.Focus(); } };
        }

        private void Connecter()
        {
            Afficher(lblMessageConnexion, null, false);
            btnConnexion.Enabled = false;
            Cursor = Cursors.WaitCursor;

            try
            {
                auth.Connecter(txtEmail.Text, txtMotDePasse.Text);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (BusinessException ex)
            {
                Afficher(lblMessageConnexion, ex.Message, false);
                txtMotDePasse.SelectAll();
                txtMotDePasse.Focus();
            }
            catch (Exception ex)
            {
                Afficher(lblMessageConnexion, "Connexion à la base de données impossible : " + ex.Message, false);
            }
            finally
            {
                btnConnexion.Enabled = true;
                Cursor = Cursors.Default;
            }
        }

        // ------------------------------------------------------------------
        // Inscription
        // ------------------------------------------------------------------

        private void ConstruireInscription()
        {
            panneauInscription.SetBounds(480, 0, 460, 620);
            int x = 20, y = 34;

            panneauInscription.Controls.Add(Titre("Créer un compte client", x, y));
            panneauInscription.Controls.Add(SousTitre(
                "Suivez vos commandes, livraisons et factures. Les comptes du personnel sont créés par l'administrateur.",
                x, y + 42));

            y += 106;
            Champ(panneauInscription, "Nom", txtNom, x, ref y, 200);
            y -= 64;
            Champ(panneauInscription, "Prénom", txtPrenom, x + 220, ref y, 200);
            Champ(panneauInscription, "Adresse email", txtEmailInscription, x, ref y);
            Champ(panneauInscription, "Mot de passe (8 caractères min., lettres et chiffres)", txtMdpInscription, x, ref y);
            Champ(panneauInscription, "Confirmation du mot de passe", txtConfirmation, x, ref y);
            txtMdpInscription.UseSystemPasswordChar = true;
            txtConfirmation.UseSystemPasswordChar = true;
            var afficher = CaseAfficher(txtMdpInscription, x, y - 12);
            afficher.CheckedChanged += (s, e) => txtConfirmation.UseSystemPasswordChar = !afficher.Checked;
            panneauInscription.Controls.Add(afficher);

            y += 22;
            panneauInscription.Controls.Add(Bouton("Créer mon compte", x, y, true, (s, e) => Inscrire()));

            Message(lblMessageInscription, x, y + 52);
            panneauInscription.Controls.Add(lblMessageInscription);

            var lien = Lien("Déjà inscrit ? Se connecter", x, y + 104);
            lien.LinkClicked += (s, e) => AfficherConnexion(null);
            panneauInscription.Controls.Add(lien);
        }

        private void Inscrire()
        {
            Afficher(lblMessageInscription, null, false);

            try
            {
                string message = auth.Inscrire(txtNom.Text, txtPrenom.Text, txtEmailInscription.Text,
                                               txtMdpInscription.Text, txtConfirmation.Text);
                txtEmail.Text = txtEmailInscription.Text.Trim();
                foreach (var t in new[] { txtNom, txtPrenom, txtEmailInscription, txtMdpInscription, txtConfirmation })
                    t.Clear();
                AfficherConnexion(message);
            }
            catch (BusinessException ex)
            {
                Afficher(lblMessageInscription, ex.Message, false);
            }
            catch (Exception ex)
            {
                Afficher(lblMessageInscription, "Inscription impossible : " + ex.Message, false);
            }
        }

        // ------------------------------------------------------------------

        private void AfficherConnexion(string messageSucces)
        {
            panneauInscription.Visible = false;
            panneauConnexion.Visible = true;
            Afficher(lblMessageConnexion, messageSucces, true);
            ActiveControl = string.IsNullOrEmpty(txtEmail.Text) ? txtEmail : txtMotDePasse;
        }

        private void AfficherInscription()
        {
            panneauConnexion.Visible = false;
            panneauInscription.Visible = true;
            Afficher(lblMessageInscription, null, false);
            ActiveControl = txtNom;
        }

        private static void Afficher(Label label, string texte, bool succes)
        {
            label.Visible = !string.IsNullOrEmpty(texte);
            label.Text = texte ?? "";
            label.ForeColor = succes ? Theme.Succes : Theme.Danger;
            label.BackColor = succes ? Theme.FondSucces : Theme.FondDanger;
        }

        private static Label Titre(string texte, int x, int y) =>
            new Label { Text = texte, Font = Theme.PoliceTitre, ForeColor = Theme.Texte, Location = new Point(x, y), AutoSize = true };

        private static Label SousTitre(string texte, int x, int y) =>
            new Label { Text = texte, ForeColor = Theme.TexteSecondaire, Location = new Point(x, y), Size = new Size(420, 40) };

        private static void Champ(Panel parent, string libelle, TextBox zone, int x, ref int y, int largeur = 420)
        {
            parent.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(x, y), AutoSize = true });
            zone.SetBounds(x, y + 22, largeur, 30);
            zone.Font = new Font("Segoe UI", 11f);
            zone.BorderStyle = BorderStyle.FixedSingle;
            parent.Controls.Add(zone);
            y += 64;
        }

        private static CheckBox CaseAfficher(TextBox zone, int x, int y)
        {
            var c = new CheckBox { Text = "Afficher le mot de passe", Location = new Point(x, y), AutoSize = true, ForeColor = Theme.TexteSecondaire };
            c.CheckedChanged += (s, e) => zone.UseSystemPasswordChar = !c.Checked;
            return c;
        }

        private static Button Bouton(string texte, int x, int y, bool principal, EventHandler action)
        {
            var b = new Button { Text = texte, Location = new Point(x, y), Size = new Size(420, 42) };
            if (principal) Theme.BoutonPrimaire(b); else Theme.BoutonSecondaire(b);
            b.Click += action;
            return b;
        }

        private static void Message(Label label, int x, int y)
        {
            label.SetBounds(x, y, 420, 48);
            label.Padding = new Padding(8, 6, 8, 6);
            label.Visible = false;
        }

        private static LinkLabel Lien(string texte, int x, int y) =>
            new LinkLabel { Text = texte, Location = new Point(x, y), AutoSize = true, LinkColor = Theme.Primaire, ActiveLinkColor = Theme.PrimaireFonce };
    }
}
