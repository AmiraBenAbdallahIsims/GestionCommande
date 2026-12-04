using Controllers;
using Models;
using System;
using System.Drawing;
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
            // Colonnes explicites : la génération automatique affichait aussi les
            // identifiants techniques et les objets liés (catégorie, fournisseur, lignes...).
            grille.AutoGenerateColumns = false;
            grille.AllowUserToAddRows = false;
            grille.RowHeadersVisible = false;
            Colonne("CodeArticle", "Code", 60);
            Colonne("Designation", "Désignation", 260);
            Colonne("NomCategorie", "Catégorie", 140);
            Colonne("PrixUnitaire", "Prix HT", 100, "N2", true);
            Colonne("StockActuel", "Stock", 80, "N0", true);

            // Disponibilité calculée depuis le stock : « Stock épuisé » en rouge, « Disponible » en vert.
            grille.Columns.Add(new DataGridViewTextBoxColumn { Name = "Disponibilite", HeaderText = "Disponibilité", Width = 110 });
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || grille.Columns[e.ColumnIndex].Name != "Disponibilite") return;
                if (!(grille.Rows[e.RowIndex].DataBoundItem is Article a)) return;
                bool epuise = a.StockActuel <= 0;
                e.Value = epuise ? "Stock épuisé" : "Disponible";
                e.CellStyle.ForeColor = epuise ? Color.FromArgb(0xB4, 0x23, 0x18) : Color.FromArgb(0x0A, 0x7D, 0x1C);
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
                e.FormattingApplied = true;
            };

            btnChoisir.Text = "Choisir cet article";
            btnChoisir.Dock = DockStyle.Bottom;
            btnChoisir.Height = 45;
            btnChoisir.Click += (s, e) => Choisir();

            grille.CellDoubleClick += (s, e) => Choisir();

            Controls.Add(grille);
            Controls.Add(btnChoisir);

            Load += ChargerArticles;
        }

        /// <summary>Colonne liée à une propriété ; aDroite pour les nombres (titre aligné comme la valeur).</summary>
        private void Colonne(string propriete, string titre, int largeur, string format = null, bool aDroite = false)
        {
            var c = new DataGridViewTextBoxColumn { DataPropertyName = propriete, Name = propriete, HeaderText = titre, Width = largeur };
            if (format != null) c.DefaultCellStyle.Format = format;
            if (aDroite)
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            grille.Columns.Add(c);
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