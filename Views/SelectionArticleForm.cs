using Controllers;
using Models;
using System;
using System.Windows.Forms;

namespace Views
{
    public class SelectionArticleForm : Form
    {
        private readonly DataGridView grille =
            new DataGridView();

        private readonly Button btnChoisir =
            new Button();

        public Article ArticleSelectionne { get; private set; }

        public SelectionArticleForm()
        {
            Text = "Sélection d'un article";
            Width = 750;
            Height = 450;
            StartPosition = FormStartPosition.CenterParent;

            grille.Dock = DockStyle.Fill;
            grille.ReadOnly = true;
            grille.MultiSelect = false;
            grille.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = true;
            grille.AllowUserToAddRows = false;

            btnChoisir.Text = "Choisir cet article";
            btnChoisir.Dock = DockStyle.Bottom;
            btnChoisir.Height = 45;
            btnChoisir.Click += (s, e) => Choisir();

            grille.CellDoubleClick += (s, e) => Choisir();

            Controls.Add(grille);
            Controls.Add(btnChoisir);

            Load += ChargerArticles;
        }

        private void ChargerArticles(object sender, EventArgs e)
        {
            try
            {
                grille.DataSource =
                    new ArticleController().GetAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur de chargement des articles :\n" +
                    ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void Choisir()
        {
            if (grille.CurrentRow == null ||
                grille.CurrentRow.DataBoundItem == null)
            {
                MessageBox.Show("Sélectionne un article.");
                return;
            }

            Article article =
                grille.CurrentRow.DataBoundItem as Article;

            if (article == null)
            {
                MessageBox.Show(
                    "Impossible de récupérer l'article sélectionné.");
                return;
            }

            ArticleSelectionne = article;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}