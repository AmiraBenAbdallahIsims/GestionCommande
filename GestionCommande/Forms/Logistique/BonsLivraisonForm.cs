using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// Liste des bons de livraison avec recherche (numéro, commande, client, livreur) et
    /// filtres (statut, période d'émission). Lecture seule : ADMIN, COMMERCIAL,
    /// RESPONSABLE_STOCK, RESPONSABLE_LOGISTIQUE, COMPTABLE (permission BonsLivraisonConsulter).
    /// </summary>
    public class BonsLivraisonForm : Form
    {
        private readonly BonLivraisonController controller = new BonLivraisonController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly TextBox txtNumero = new TextBox();
        private readonly TextBox txtCommande = new TextBox();
        private readonly TextBox txtClient = new TextBox();
        private readonly ComboBox cmbLivreur = new ComboBox();
        private readonly ComboBox cmbStatut = new ComboBox();
        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();

        public BonsLivraisonForm()
        {
            Text = "Bons de livraison";
            BackColor = Theme.Fond;

            // --- Filtres
            var filtres = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, WrapContents = true, Padding = new Padding(0, 4, 0, 0) };
            Control Champ(string libelle, Control c, int largeur)
            {
                var p = new Panel { Width = largeur + 6, Height = 54, Margin = new Padding(0, 0, 10, 0) };
                p.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(0, 0), AutoSize = true });
                c.SetBounds(0, 22, largeur, 26);
                p.Controls.Add(c);
                return p;
            }

            cmbLivreur.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLivreur.DisplayMember = "NomComplet";
            cmbLivreur.ValueMember = "IdUtilisateur";

            cmbStatut.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatut.Items.Add("Tous");
            foreach (string st in StatutBonLivraison.Tous) cmbStatut.Items.Add(StatutBonLivraison.Libelle(st));
            cmbStatut.SelectedIndex = 0;

            dtpDu.Format = dtpAu.Format = DateTimePickerFormat.Short;
            dtpDu.ShowCheckBox = dtpAu.ShowCheckBox = true;
            dtpDu.Value = DateTime.Today.AddMonths(-1);
            dtpDu.Checked = dtpAu.Checked = false;

            txtNumero.KeyDown += Entree;
            txtCommande.KeyDown += Entree;
            txtClient.KeyDown += Entree;

            filtres.Controls.Add(Champ("N° du bon", txtNumero, 130));
            filtres.Controls.Add(Champ("Commande", txtCommande, 80));
            filtres.Controls.Add(Champ("Client", txtClient, 150));
            filtres.Controls.Add(Champ("Livreur", cmbLivreur, 150));
            filtres.Controls.Add(Champ("Statut", cmbStatut, 120));
            filtres.Controls.Add(Champ("Émis du", dtpDu, 120));
            filtres.Controls.Add(Champ("au", dtpAu, 120));

            // --- Grille
            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NumeroBon", "N° du bon", 120);
            Ui.Colonne(grille, "DateEmission", "Émis le", 120, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "NumeroCommande", "Commande", 80, null, true);
            Ui.Colonne(grille, "NomClient", "Client", 160);
            Ui.Colonne(grille, "Livreur", "Livreur", 140);
            Ui.Colonne(grille, "DatePlanifiee", "Date prévue", 95, "dd/MM/yyyy");
            Ui.Colonne(grille, "LibelleStatut", "Statut du bon", 105);
            Ui.Colonne(grille, "LibelleStatutLivraison", "Livraison", 90);
            Ui.Colonne(grille, "DateReception", "Reçu le", 120, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "NomRecepteur", "Réceptionnaire", 140);
            Ui.Colonne(grille, "NombreArticles", "Articles", 65, "N0", true);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "LibelleStatut" &&
                    grille.Rows[e.RowIndex].DataBoundItem is BonLivraisonResume b)
                    e.CellStyle.ForeColor = BonLivraisonDetailForm.CouleurBon(b.Statut);
            };
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Detail(); };
            Composants.EtatVide(grille, "Aucun bon de livraison ne correspond aux critères.");

            var actions = Composants.BarreActions(
                Composants.Bouton("Rechercher", (s, e) => Charger(), 110),
                Composants.Bouton("Réinitialiser", (s, e) => Reinitialiser(), 120),
                Composants.Bouton("Détail / imprimer", (s, e) => Detail(), 150));
            Theme.BoutonPrimaire((Button)actions.Controls[0]);

            Controls.Add(grille);
            Controls.Add(actions);
            Controls.Add(filtres);
            Load += (s, e) => { ChargerLivreurs(); Charger(); };
        }

        private void Entree(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Charger();
        }

        private void ChargerLivreurs()
        {
            try
            {
                var livreurs = new System.Collections.Generic.List<UtilisateurResume>
                {
                    new UtilisateurResume { IdUtilisateur = 0, Prenom = "Tous", Nom = "" }
                };
                livreurs.AddRange(controller.GetLivreurs());
                cmbLivreur.DataSource = livreurs;
                cmbLivreur.Enabled = livreurs.Count > 1;
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement des livreurs impossible", ex); }
        }

        private void Charger()
        {
            int? commande = null;
            if (!string.IsNullOrWhiteSpace(txtCommande.Text))
            {
                if (!int.TryParse(txtCommande.Text.Trim(), out int n))
                {
                    MessageBox.Show(this, "Le numéro de commande doit être un nombre.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                commande = n;
            }

            int? livreur = cmbLivreur.SelectedValue is int id && id > 0 ? id : (int?)null;
            string statut = cmbStatut.SelectedIndex <= 0 ? null : StatutBonLivraison.Tous[cmbStatut.SelectedIndex - 1];

            try
            {
                grille.DataSource = controller.Rechercher(txtNumero.Text, commande, txtClient.Text, livreur, statut,
                    dtpDu.Checked ? dtpDu.Value.Date : (DateTime?)null,
                    dtpAu.Checked ? dtpAu.Value.Date : (DateTime?)null);
            }
            catch (Exception ex) { Ui.Erreur(this, "Recherche impossible", ex); }
        }

        private void Reinitialiser()
        {
            txtNumero.Clear(); txtCommande.Clear(); txtClient.Clear();
            if (cmbLivreur.Items.Count > 0) cmbLivreur.SelectedIndex = 0;
            cmbStatut.SelectedIndex = 0;
            dtpDu.Checked = dtpAu.Checked = false;
            Charger();
        }

        private void Detail()
        {
            if (!(grille.CurrentRow?.DataBoundItem is BonLivraisonResume b)) return;
            BonLivraisonDetailForm.Ouvrir(this, b.IdBonLivraison);
            Charger();
        }
    }
}
