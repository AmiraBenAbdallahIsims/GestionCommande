
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using Controllers;
using Controllers.Exceptions;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    public class GestionArticleForm : Form
    {
        private readonly ArticleController controller = new ArticleController();
        private readonly CategorieController categorieController =
            new CategorieController();

        private readonly DataGridView grille = new DataGridView();
        private readonly TextBox txtDesignation = new TextBox();
        private readonly NumericUpDown numPrix = new NumericUpDown();
        private readonly ComboBox cmbCategorie = new ComboBox();
        private readonly NumericUpDown numTauxTVA = new NumericUpDown();
        private readonly NumericUpDown numSeuil = new NumericUpDown();
        private readonly Label lblStock = new Label();
        private readonly ComboBox cmbFournisseur = new ComboBox();

        // Droits (vérifiés aussi par ArticleController)
        private readonly bool peutGerer = Autorisation.Peut(Permission.ProduitsGerer);
        private readonly bool peutModifierPrix = Autorisation.Peut(Permission.ProduitsModifierPrix);

        private int codeSelectionne = 0;

        public GestionArticleForm()
        {
            Text = "Gestion des articles";
            Size = new Size(850, 570);
            StartPosition = FormStartPosition.CenterParent;

            AjouterLabel("Désignation :", 20, 25);
            txtDesignation.SetBounds(150, 22, 280, 25);
            Controls.Add(txtDesignation);

            AjouterLabel("Prix unitaire :", 20, 65);
            numPrix.SetBounds(150, 62, 280, 25);
            numPrix.DecimalPlaces = 2;
            numPrix.Minimum = 0;
            numPrix.Maximum = 99999999;
            numPrix.ThousandsSeparator = true;
            Controls.Add(numPrix);

            AjouterLabel("Catégorie :", 20, 105);
            cmbCategorie.SetBounds(150, 102, 280, 25);
            cmbCategorie.DropDownStyle = ComboBoxStyle.DropDownList;
            Controls.Add(cmbCategorie);

            // Taux de TVA (%) : 19 par défaut ; taux tunisiens usuels 7, 13, 19.
            AjouterLabel("Taux TVA (%) :", 470, 25);
            numTauxTVA.SetBounds(600, 22, 120, 25);
            numTauxTVA.DecimalPlaces = 2;
            numTauxTVA.Minimum = 0;
            numTauxTVA.Maximum = 100;
            numTauxTVA.Value = 19;
            Controls.Add(numTauxTVA);

            AjouterLabel("Seuil minimum :", 470, 65);
            numSeuil.SetBounds(600, 62, 120, 25);
            numSeuil.Minimum = 0;
            numSeuil.Maximum = 1000000;
            Controls.Add(numSeuil);

            // Le stock n'est pas saisi ici : il évolue par les mouvements de stock.
            AjouterLabel("Stock actuel :", 470, 105);
            lblStock.SetBounds(600, 105, 200, 20);
            lblStock.Font = new Font(Font, FontStyle.Bold);
            lblStock.Text = "—";
            Controls.Add(lblStock);

            // Fournisseur principal (facultatif)
            AjouterLabel("Fournisseur :", 470, 145);
            cmbFournisseur.SetBounds(600, 142, 200, 25);
            cmbFournisseur.DropDownStyle = ComboBoxStyle.DropDownList;
            Controls.Add(cmbFournisseur);

            // Boutons sur leur propre ligne, sous les champs (ils masquaient « Fournisseur »),
            // placés côte à côte : seuls ceux autorisés pour le rôle sont créés.
            int xBouton = 20;
            void Action(string texte, EventHandler action, bool autorise)
            {
                if (!autorise) return;
                AjouterBouton(texte, xBouton, 188, action);
                xBouton += 122;
            }
            Action("Ajouter", AjouterArticle, peutGerer);
            Action("Modifier", ModifierArticle, peutGerer || peutModifierPrix);
            Action("Supprimer", SupprimerArticle, peutGerer);
            Action("Vider", (s, e) => ViderChamps(), peutGerer || peutModifierPrix);

            // Champs modifiables selon le rôle : le prix de vente n'est fixé qu'à la
            // création (ProduitsGerer) ou modifié par l'administrateur (ProduitsModifierPrix).
            foreach (Control c in new Control[] { txtDesignation, cmbCategorie, numTauxTVA, numSeuil, cmbFournisseur })
                c.Enabled = peutGerer;
            numPrix.Enabled = peutGerer || peutModifierPrix;

            grille.SetBounds(20, 236, 790, 264);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                            AnchorStyles.Left | AnchorStyles.Right;
            grille.ReadOnly = true;
            grille.AllowUserToAddRows = false;
            grille.MultiSelect = false;
            grille.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = false;
            grille.RowHeadersVisible = false;
            Ui.Colonne(grille, "CodeArticle", "Code", 60);
            Ui.Colonne(grille, "Designation", "Désignation", 220);
            Ui.Colonne(grille, "NomCategorie", "Catégorie", 130);
            Ui.Colonne(grille, "PrixUnitaire", "Prix de vente HT", 120, "N2", true);
            Ui.Colonne(grille, "TauxTVA", "TVA %", 70, "0.##", true);
            Ui.Colonne(grille, "StockActuel", "Stock", 70, "N0", true);
            Ui.Colonne(grille, "SeuilMinimum", "Seuil", 70, "N0", true);
            Ui.Colonne(grille, "NomFournisseur", "Fournisseur", 160);
            grille.CellClick += Grille_CellClick;
            Controls.Add(grille);

            ChargerCategories();
            ChargerFournisseurs();
            ChargerArticles();
        }

        private void ChargerFournisseurs()
        {
            try
            {
                var liste = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(0, "(aucun)") };
                if (Autorisation.PeutUneDe(Permission.FournisseursConsulter, Permission.AchatsGerer))
                    liste.AddRange(new FournisseurController().Rechercher(null, null)
                        .Select(f => new KeyValuePair<int, string>(f.IdFournisseur, f.Nom + (f.Actif ? "" : " (inactif)"))));
                cmbFournisseur.DisplayMember = "Value";
                cmbFournisseur.ValueMember = "Key";
                cmbFournisseur.DataSource = liste;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de chargement des fournisseurs : " + ex.Message);
            }
        }

        private void AjouterLabel(string texte, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = texte,
                Location = new Point(x, y),
                AutoSize = true
            });
        }

        private Button AjouterBouton(
            string texte, int x, int y, EventHandler action)
        {
            Button b = new Button
            {
                Text = texte,
                Location = new Point(x, y),
                Size = new Size(110, 32)
            };

            b.Click += action;
            Controls.Add(b);
            return b;
        }

        private void ChargerCategories()
        {
            try
            {
                cmbCategorie.DataSource = categorieController.GetAll();
                cmbCategorie.DisplayMember = "Designation";
                cmbCategorie.ValueMember = "CodeCategorie";

                if (cmbCategorie.Items.Count > 0)
                    cmbCategorie.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de chargement des catégories : " +
                                ex.Message);
            }
        }

        private void ChargerArticles()
        {
            try
            {
                grille.DataSource = null;
                grille.DataSource = controller.GetAll();
                grille.ClearSelection();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de chargement des articles : " +
                                ex.Message);
            }
        }

        private void Grille_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            Article a = grille.Rows[e.RowIndex].DataBoundItem as Article;

            if (a == null)
                return;

            codeSelectionne = a.CodeArticle;
            txtDesignation.Text = a.Designation;
            numPrix.Value = a.PrixUnitaire;

            cmbCategorie.SelectedValue = a.CodeCategorie;
            numTauxTVA.Value = a.TauxTVA;
            numSeuil.Value = a.SeuilMinimum;
            lblStock.Text = a.StockActuel.ToString() +
                            (a.EstSousSeuil ? "  (sous le seuil)" : "");
            lblStock.ForeColor = a.EstSousSeuil ? Color.Firebrick : Color.DarkGreen;
            cmbFournisseur.SelectedValue = a.FournisseurId ?? 0;

            // Le prix d'un produit existant n'est modifiable que par l'administrateur.
            numPrix.Enabled = peutModifierPrix;
        }

        private Article LireArticle()
        {
            if (string.IsNullOrWhiteSpace(txtDesignation.Text))
                throw new DonneeInvalideException("La désignation est obligatoire.");

            if (cmbCategorie.SelectedValue == null)
                throw new DonneeInvalideException("Sélectionne une catégorie.");

            return new Article
            {
                CodeArticle = codeSelectionne,
                Designation = txtDesignation.Text.Trim(),
                PrixUnitaire = numPrix.Value,
                CodeCategorie = Convert.ToInt32(cmbCategorie.SelectedValue),
                TauxTVA = numTauxTVA.Value,
                SeuilMinimum = (int)numSeuil.Value,
                FournisseurId = cmbFournisseur.SelectedValue is int f && f > 0 ? f : (int?)null
            };
        }

        private void AjouterArticle(object sender, EventArgs e)
        {
            try
            {
                controller.Ajouter(LireArticle());

                MessageBox.Show("Article ajouté avec succès.");
                ViderChamps();
                ChargerArticles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur d'ajout : " + ex.Message);
            }
        }

        private void ModifierArticle(object sender, EventArgs e)
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un article dans le tableau.");
                return;
            }

            try
            {
                controller.Modifier(LireArticle());

                MessageBox.Show("Article modifié avec succès.");
                ViderChamps();
                ChargerArticles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de modification : " + ex.Message);
            }
        }

        private void SupprimerArticle(object sender, EventArgs e)
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un article dans le tableau.");
                return;
            }

            DialogResult resultat = MessageBox.Show(
                "Voulez-vous vraiment supprimer cet article ?",
                "Confirmation",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (resultat != DialogResult.Yes)
                return;

            try
            {
                controller.Supprimer(codeSelectionne);

                MessageBox.Show("Article supprimé avec succès.");
                ViderChamps();
                ChargerArticles();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Impossible de supprimer cet article. Il est peut-être utilisé dans une commande.\n" +
                    ex.Message);
            }
        }

        private void ViderChamps()
        {
            codeSelectionne = 0;
            txtDesignation.Clear();
            numPrix.Value = 0;
            numTauxTVA.Value = 19;
            numSeuil.Value = 0;
            lblStock.Text = "—";
            lblStock.ForeColor = SystemColors.ControlText;

            if (cmbCategorie.Items.Count > 0)
                cmbCategorie.SelectedIndex = 0;

            if (cmbFournisseur.Items.Count > 0)
                cmbFournisseur.SelectedIndex = 0;

            numPrix.Enabled = peutGerer || peutModifierPrix;
            grille.ClearSelection();
        }
    }
}
