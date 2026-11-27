
using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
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

            AjouterBouton("Ajouter", 20, 150, AjouterArticle);
            AjouterBouton("Modifier", 145, 150, ModifierArticle);
            AjouterBouton("Supprimer", 270, 150, SupprimerArticle);
            AjouterBouton("Vider", 395, 150, (s, e) => ViderChamps());

            grille.SetBounds(20, 200, 790, 300);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                            AnchorStyles.Left | AnchorStyles.Right;
            grille.ReadOnly = true;
            grille.AllowUserToAddRows = false;
            grille.MultiSelect = false;
            grille.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = true;
            grille.CellClick += Grille_CellClick;
            Controls.Add(grille);

            ChargerCategories();
            ChargerArticles();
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

        private void AjouterBouton(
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
        }

        private Article LireArticle()
        {
            if (string.IsNullOrWhiteSpace(txtDesignation.Text))
                throw new Exception("La désignation est obligatoire.");

            if (cmbCategorie.SelectedValue == null)
                throw new Exception("Sélectionne une catégorie.");

            return new Article
            {
                CodeArticle = codeSelectionne,
                Designation = txtDesignation.Text.Trim(),
                PrixUnitaire = numPrix.Value,
                CodeCategorie = Convert.ToInt32(cmbCategorie.SelectedValue)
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

            if (cmbCategorie.Items.Count > 0)
                cmbCategorie.SelectedIndex = 0;

            grille.ClearSelection();
        }
    }
}
