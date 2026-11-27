using System;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;
using Controllers;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// ADMIN : comptes utilisateurs. Création des comptes internes (mot de passe provisoire
    /// à changer à la première connexion), changement de rôle, activation / désactivation,
    /// réinitialisation du mot de passe. Les comptes CLIENT viennent de l'inscription publique.
    /// </summary>
    public class UtilisateursForm : Form
    {
        private readonly UtilisateurController controller = new UtilisateurController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly TextBox txtRecherche = new TextBox();
        private readonly ComboBox cmbRole = new ComboBox();

        public UtilisateursForm()
        {
            Text = "Utilisateurs";
            BackColor = Theme.Fond;

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NomComplet", "Nom", 190);
            Ui.Colonne(grille, "Email", "Email", 230);
            Ui.Colonne(grille, "LibelleRole", "Rôle", 160);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 90);
            Ui.Colonne(grille, "DerniereConnexion", "Dernière connexion", 140, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "DateCreation", "Créé le", 100, "dd/MM/yyyy");
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "LibelleStatut" &&
                    grille.Rows[e.RowIndex].DataBoundItem is UtilisateurResume u)
                    e.CellStyle.ForeColor = u.Actif ? Theme.Succes : Theme.Danger;
            };

            txtRecherche.Width = 220;
            txtRecherche.Margin = new Padding(16, 6, 0, 0);
            txtRecherche.TextChanged += (s, e) => Filtrer();
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbRole.Width = 170;
            cmbRole.Margin = new Padding(8, 6, 0, 0);
            cmbRole.Items.Add("Tous les rôles");
            foreach (string r in CodesRole.Internes.Concat(new[] { CodesRole.Client })) cmbRole.Items.Add(CodesRole.Libelle(r));
            cmbRole.SelectedIndex = 0;
            cmbRole.SelectedIndexChanged += (s, e) => Filtrer();

            var desactiver = Composants.Bouton("Activer / désactiver", (s, e) => BasculerActif(), 160);
            var actions = Composants.BarreActions(
                Composants.Bouton("Nouveau compte interne…", (s, e) => Creer(), 200),
                Composants.Bouton("Changer le rôle…", (s, e) => ChangerRole(), 150),
                desactiver,
                Composants.Bouton("Réinitialiser le mot de passe", (s, e) => Reinitialiser(), 220));
            actions.Controls.Add(new Label { Text = "Rechercher :", AutoSize = true, Margin = new Padding(16, 10, 0, 0) });
            actions.Controls.Add(txtRecherche);
            actions.Controls.Add(cmbRole);

            Controls.Add(grille);
            Controls.Add(actions);
            Load += (s, e) => Filtrer();
        }

        private UtilisateurResume Selection => grille.CurrentRow?.DataBoundItem as UtilisateurResume;

        private void Filtrer()
        {
            try
            {
                var liste = controller.GetAll().AsEnumerable();
                string t = txtRecherche.Text.Trim().ToLowerInvariant();
                if (t.Length > 0)
                    liste = liste.Where(u => u.NomComplet.ToLowerInvariant().Contains(t) || u.Email.Contains(t));
                if (cmbRole.SelectedIndex > 0)
                {
                    string role = CodesRole.Internes.Concat(new[] { CodesRole.Client }).ElementAt(cmbRole.SelectedIndex - 1);
                    liste = liste.Where(u => u.CodeRole == role);
                }
                grille.DataSource = liste.ToList();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Creer()
        {
            using (var d = new CompteInterneDialog())
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                Filtrer();
            }
        }

        private void ChangerRole()
        {
            UtilisateurResume u = Selection;
            if (u == null) return;

            using (var d = new Form())
            {
                d.Text = "Rôle de " + u.NomComplet;
                d.ClientSize = new Size(360, 150);
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.BackColor = Theme.Surface;
                d.Font = Theme.Police;
                var cmb = new ComboBox { Location = new Point(16, 24), Width = 328, DropDownStyle = ComboBoxStyle.DropDownList };
                foreach (string r in CodesRole.Internes) cmb.Items.Add(CodesRole.Libelle(r));
                cmb.SelectedIndex = Math.Max(0, Array.IndexOf(CodesRole.Internes, u.CodeRole));
                d.Controls.Add(cmb);
                var ok = new Button { Text = "Enregistrer", Location = new Point(132, 96), Size = new Size(104, 34) };
                var annuler = new Button { Text = "Annuler", Location = new Point(240, 96), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
                Theme.BoutonPrimaire(ok);
                Theme.BoutonSecondaire(annuler);
                ok.Click += (s, e) =>
                {
                    try
                    {
                        controller.ModifierRole(u.IdUtilisateur, CodesRole.Internes[cmb.SelectedIndex]);
                        d.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex) { Ui.Erreur(d, "Modification impossible", ex); }
                };
                d.Controls.Add(ok);
                d.Controls.Add(annuler);
                if (d.ShowDialog(this) == DialogResult.OK) Filtrer();
            }
        }

        private void BasculerActif()
        {
            UtilisateurResume u = Selection;
            if (u == null) return;
            string action = u.Actif ? "Désactiver" : "Activer";
            if (!Ui.Confirmer(this, action + " le compte de " + u.NomComplet + " ?" +
                                    (u.Actif ? "\nIl ne pourra plus se connecter (son historique est conservé)." : "")))
                return;

            try { controller.DefinirActif(u.IdUtilisateur, !u.Actif); }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Filtrer();
        }

        private void Reinitialiser()
        {
            UtilisateurResume u = Selection;
            if (u == null) return;
            if (!Ui.Confirmer(this, "Générer un nouveau mot de passe provisoire pour " + u.NomComplet + " ?"))
                return;

            try
            {
                string provisoire = CompteInterneDialog.GenererMotDePasse();
                controller.ReinitialiserMotDePasse(u.IdUtilisateur, provisoire);
                Clipboard.SetText(provisoire);
                Ui.Info(this, "Mot de passe provisoire : " + provisoire +
                              "\n(copié dans le presse-papiers ; à changer à la première connexion)");
            }
            catch (Exception ex) { Ui.Erreur(this, "Réinitialisation impossible", ex); }
            Filtrer();
        }
    }

    /// <summary>Création d'un compte interne (rôle choisi par l'ADMIN, jamais CLIENT).</summary>
    internal class CompteInterneDialog : Form
    {
        private readonly TextBox txtNom = new TextBox();
        private readonly TextBox txtPrenom = new TextBox();
        private readonly TextBox txtEmail = new TextBox();
        private readonly ComboBox cmbRole = new ComboBox();
        private readonly TextBox txtMotDePasse = new TextBox();

        public CompteInterneDialog()
        {
            Text = "Nouveau compte interne";
            ClientSize = new Size(440, 360);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            int y = 14;
            void Champ(string libelle, Control c)
            {
                Controls.Add(new Label { Text = libelle, Location = new Point(16, y), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                c.SetBounds(16, y + 20, 408, 28);
                Controls.Add(c);
                y += 56;
            }

            Champ("Nom", txtNom);
            Champ("Prénom", txtPrenom);
            Champ("Email", txtEmail);
            cmbRole.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string r in CodesRole.Internes) cmbRole.Items.Add(CodesRole.Libelle(r));
            cmbRole.SelectedIndex = 1;
            Champ("Rôle", cmbRole);
            txtMotDePasse.Text = GenererMotDePasse();
            Champ("Mot de passe provisoire (à communiquer, changement obligatoire)", txtMotDePasse);

            var ok = new Button { Text = "Créer le compte", Location = new Point(196, y + 4), Size = new Size(124, 34) };
            var annuler = new Button { Text = "Annuler", Location = new Point(324, y + 4), Size = new Size(100, 34), DialogResult = DialogResult.Cancel };
            Theme.BoutonPrimaire(ok);
            Theme.BoutonSecondaire(annuler);
            ok.Click += (s, e) =>
            {
                try
                {
                    new UtilisateurController().CreerCompteInterne(txtNom.Text, txtPrenom.Text, txtEmail.Text,
                        CodesRole.Internes[cmbRole.SelectedIndex], txtMotDePasse.Text);
                    Clipboard.SetText(txtMotDePasse.Text);
                    Ui.Info(this, "Compte créé. Mot de passe provisoire copié dans le presse-papiers.");
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { Ui.Erreur(this, "Création impossible", ex); }
            };
            Controls.Add(ok);
            Controls.Add(annuler);
            CancelButton = annuler;
        }

        /// <summary>Mot de passe provisoire aléatoire (lettres + chiffres, 10 caractères).</summary>
        internal static string GenererMotDePasse()
        {
            const string lettres = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ";
            const string chiffres = "23456789";
            byte[] octets = new byte[10];
            using (var rng = RandomNumberGenerator.Create())
                rng.GetBytes(octets);

            char[] resultat = new char[10];
            for (int i = 0; i < 10; i++)
                resultat[i] = i < 7 ? lettres[octets[i] % lettres.Length] : chiffres[octets[i] % chiffres.Length];
            return new string(resultat);
        }
    }
}
