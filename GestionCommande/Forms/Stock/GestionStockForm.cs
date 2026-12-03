using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Module Stock : état du stock, alertes sous le seuil minimum,
    /// enregistrement des entrées / sorties / inventaires.
    /// </summary>
    public class GestionStockForm : Form
    {
        private readonly ArticleController articleController = new ArticleController();
        private readonly StockController stockController = new StockController();

        private readonly ComboBox cmbArticle = new ComboBox();
        private readonly RadioButton rbEntree = new RadioButton();
        private readonly RadioButton rbSortie = new RadioButton();
        private readonly RadioButton rbInventaire = new RadioButton();
        private readonly Label lblQuantite = new Label();
        private readonly NumericUpDown numQuantite = new NumericUpDown();
        private readonly TextBox txtMotif = new TextBox();
        private readonly Label lblStockActuel = new Label();

        private readonly CheckBox chkSousSeuil = new CheckBox();
        private readonly Label lblAlertes = new Label();
        private readonly DataGridView grille = Ui.CreerGrille();

        private List<Article> articles = new List<Article>();

        public GestionStockForm()
        {
            Text = "Gestion des stocks";
            Size = new Size(1000, 680);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerTitre("GESTION DES STOCKS"));

            ConstruireZoneMouvement();
            ConstruireListe();

            Load += (s, e) => ChargerArticles();
        }

        private void ConstruireZoneMouvement()
        {
            var groupe = new GroupBox
            {
                Text = "Mouvement de stock",
                Location = new Point(20, 60),
                Size = new Size(945, 150),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };

            groupe.Controls.Add(Ui.CreerLabel("Article :", 15, 28));
            cmbArticle.SetBounds(110, 28, 330, 25);
            cmbArticle.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbArticle.SelectedIndexChanged += (s, e) => AfficherStockSelectionne();
            groupe.Controls.Add(cmbArticle);

            lblStockActuel.SetBounds(455, 32, 300, 20);
            lblStockActuel.Font = new Font(Font, FontStyle.Bold);
            groupe.Controls.Add(lblStockActuel);

            groupe.Controls.Add(Ui.CreerLabel("Type :", 15, 65));
            rbEntree.Text = "Entrée";
            rbEntree.SetBounds(110, 65, 80, 25);
            rbEntree.Checked = true;
            rbSortie.Text = "Sortie";
            rbSortie.SetBounds(195, 65, 80, 25);
            rbInventaire.Text = "Inventaire (stock compté)";
            rbInventaire.SetBounds(280, 65, 200, 25);

            foreach (var rb in new[] { rbEntree, rbSortie, rbInventaire })
            {
                rb.CheckedChanged += (s, e) => MettreAJourLibelleQuantite();
                groupe.Controls.Add(rb);
            }

            lblQuantite.SetBounds(500, 69, 100, 20);
            groupe.Controls.Add(lblQuantite);
            numQuantite.SetBounds(605, 65, 100, 25);
            numQuantite.Maximum = 1000000;
            numQuantite.ThousandsSeparator = true;
            groupe.Controls.Add(numQuantite);

            groupe.Controls.Add(Ui.CreerLabel("Motif * :", 15, 102));
            txtMotif.SetBounds(110, 102, 595, 25);
            txtMotif.MaxLength = 250;
            // Motif et bouton suivent la largeur du cadre : le bouton n'est plus coupé en petite fenêtre.
            txtMotif.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            groupe.Controls.Add(txtMotif);

            var btnEnregistrer = Ui.CreerBouton("Enregistrer le mouvement", 725, 98, 200, EnregistrerMouvement);
            btnEnregistrer.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            groupe.Controls.Add(btnEnregistrer);

            // Mouvements manuels : RESPONSABLE_STOCK uniquement (contrôlé aussi côté métier).
            groupe.Enabled = Autorisation.Peut(Permission.StockGerer);
            if (!groupe.Enabled)
                groupe.Text = "Mouvement de stock (réservé au responsable stock)";

            Controls.Add(groupe);
            MettreAJourLibelleQuantite();
        }

        private void ConstruireListe()
        {
            chkSousSeuil.Text = "Afficher uniquement les articles sous le seuil minimum";
            chkSousSeuil.SetBounds(20, 222, 380, 25);
            chkSousSeuil.CheckedChanged += (s, e) => AfficherArticles();
            Controls.Add(chkSousSeuil);

            lblAlertes.SetBounds(410, 226, 300, 20);
            lblAlertes.ForeColor = Ui.TexteAlerte;
            lblAlertes.Font = new Font(Font, FontStyle.Bold);
            Controls.Add(lblAlertes);

            var btnHistorique = Ui.CreerBouton("Historique des mouvements...", 720, 218, 245, OuvrirHistorique);
            btnHistorique.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Controls.Add(btnHistorique);

            grille.SetBounds(20, 258, 945, 320);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Ui.Colonne(grille, "CodeArticle", "Code", 60);
            Ui.Colonne(grille, "Designation", "Désignation", 300);
            Ui.Colonne(grille, "NomCategorie", "Catégorie", 160);
            Ui.Colonne(grille, "StockActuel", "Stock", 90, "N0", true);
            Ui.Colonne(grille, "SeuilMinimum", "Seuil min.", 90, "N0", true);
            Ui.Colonne(grille, "PrixUnitaire", "Prix HT", 110, "N2", true);
            var alerte = Ui.Colonne(grille, "", "Alerte", 120);
            alerte.Name = "Alerte";
            grille.CellFormatting += Grille_CellFormatting;
            grille.SelectionChanged += (s, e) => SelectionnerDepuisGrille();
            Controls.Add(grille);

            var btnActualiser = Ui.CreerBouton("Actualiser", 20, 590, 120, (s, e) => ChargerArticles());
            btnActualiser.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(btnActualiser);

            var btnFermer = Ui.CreerBouton("Fermer", 845, 590, 120, (s, e) => Close());
            btnFermer.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(btnFermer);
        }

        private void ChargerArticles()
        {
            try
            {
                int? selection = cmbArticle.SelectedValue as int?;

                articles = articleController.GetAll().OrderBy(a => a.Designation).ToList();

                cmbArticle.DataSource = null;
                cmbArticle.DisplayMember = "Designation";
                cmbArticle.ValueMember = "CodeArticle";
                cmbArticle.DataSource = articles.ToList();

                if (selection.HasValue && articles.Any(a => a.CodeArticle == selection.Value))
                    cmbArticle.SelectedValue = selection.Value;

                AfficherArticles();
                AfficherStockSelectionne();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement des articles", ex);
            }
        }

        private void AfficherArticles()
        {
            List<Article> affiches = chkSousSeuil.Checked
                ? articles.Where(a => a.EstSousSeuil).ToList()
                : articles;

            grille.DataSource = null;
            grille.DataSource = affiches;
            grille.ClearSelection();

            int nb = articles.Count(a => a.EstSousSeuil);
            lblAlertes.Text = nb == 0 ? "" : "⚠ " + nb + " article(s) sous le seuil minimum";
        }

        private void Grille_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is Article a))
                return;

            if (grille.Columns[e.ColumnIndex].Name == "Alerte")
            {
                e.Value = a.EstSousSeuil ? "Sous le seuil" : "";
                e.FormattingApplied = true;
            }

            if (a.EstSousSeuil)
            {
                e.CellStyle.BackColor = Ui.FondAlerte;
                e.CellStyle.ForeColor = Ui.TexteAlerte;
            }
        }

        private void SelectionnerDepuisGrille()
        {
            if (grille.CurrentRow?.DataBoundItem is Article a && grille.Focused)
                cmbArticle.SelectedValue = a.CodeArticle;
        }

        private void AfficherStockSelectionne()
        {
            if (cmbArticle.SelectedItem is Article a)
            {
                lblStockActuel.Text = "Stock actuel : " + a.StockActuel +
                                      "   (seuil : " + a.SeuilMinimum + ")";
                lblStockActuel.ForeColor = a.EstSousSeuil ? Ui.TexteAlerte : Ui.TexteSucces;
            }
            else
            {
                lblStockActuel.Text = "";
            }
        }

        private void MettreAJourLibelleQuantite()
        {
            lblQuantite.Text = rbInventaire.Checked ? "Stock compté :" : "Quantité :";
            numQuantite.Minimum = rbInventaire.Checked ? 0 : 1;
        }

        private void EnregistrerMouvement(object sender, EventArgs e)
        {
            if (!(cmbArticle.SelectedItem is Article article))
            {
                MessageBox.Show(this, "Sélectionne un article.");
                return;
            }

            int quantite = (int)numQuantite.Value;
            string motif = txtMotif.Text;

            try
            {
                if (rbEntree.Checked)
                {
                    int stock = stockController.EnregistrerEntree(article.CodeArticle, quantite, motif);
                    Ui.Info(this, "Entrée enregistrée. Nouveau stock : " + stock);
                }
                else if (rbSortie.Checked)
                {
                    int stock = stockController.EnregistrerSortie(article.CodeArticle, quantite, motif);
                    Ui.Info(this, "Sortie enregistrée. Nouveau stock : " + stock);
                }
                else
                {
                    if (!Ui.Confirmer(this, "Fixer le stock de « " + article.Designation + " » à " +
                                            quantite + " (stock actuel : " + article.StockActuel + ") ?"))
                        return;

                    stockController.Ajuster(article.CodeArticle, quantite, motif);
                    Ui.Info(this, "Inventaire enregistré. Nouveau stock : " + quantite);
                }

                txtMotif.Clear();
                numQuantite.Value = numQuantite.Minimum;
                ChargerArticles();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur lors de l'enregistrement du mouvement", ex);
                ChargerArticles();
            }
        }

        private void OuvrirHistorique(object sender, EventArgs e)
        {
            int? code = (cmbArticle.SelectedItem as Article)?.CodeArticle;

            using (var form = new HistoriqueStockForm(code))
            {
                form.ShowDialog(this);
            }
        }
    }
}
