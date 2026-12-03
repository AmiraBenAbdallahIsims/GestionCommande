using System;
using System.Drawing;
using System.Windows.Forms;
using Models;
using Views;

namespace GestionCommande
{
    /// <summary>
    /// Petite fenêtre de saisie : choix d'un article et d'une quantité à ajouter
    /// à une commande existante. L'enregistrement est fait par l'appelant
    /// (CommandeController.AjouterLigne), qui revérifie le stock.
    /// </summary>
    public class AjoutLigneCommandeForm : Form
    {
        private readonly TextBox txtArticle = new TextBox();
        private readonly Label lblStock = new Label();
        private readonly NumericUpDown numQuantite = new NumericUpDown();
        private readonly Button btnValider;

        private Article articleChoisi;

        /// <summary>Article choisi (valide après DialogResult.OK).</summary>
        public int CodeArticle => articleChoisi?.CodeArticle ?? 0;

        /// <summary>Article choisi complet (désignation, prix, stock).</summary>
        public Article ArticleChoisi => articleChoisi;

        /// <summary>Quantité saisie (valide après DialogResult.OK).</summary>
        public int Quantite => (int)numQuantite.Value;

        public AjoutLigneCommandeForm(int numeroCommande)
        {
            Text = "Ajouter une ligne à la commande n° " + numeroCommande;
            Size = new Size(560, 250);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerLabel("Article :", 20, 25));
            txtArticle.SetBounds(110, 25, 260, 25);
            txtArticle.ReadOnly = true;
            Controls.Add(txtArticle);
            Controls.Add(Ui.CreerBouton("Choisir un article", 385, 22, 140, ChoisirArticle));

            lblStock.SetBounds(110, 58, 400, 20);
            Controls.Add(lblStock);

            Controls.Add(Ui.CreerLabel("Quantité :", 20, 90));
            numQuantite.SetBounds(110, 90, 100, 25);
            numQuantite.Minimum = 1;
            numQuantite.Maximum = 100000;
            Controls.Add(numQuantite);

            btnValider = Ui.CreerBouton("Ajouter", 295, 150, 110, Valider);
            btnValider.Enabled = false;
            Controls.Add(btnValider);

            var btnAnnuler = Ui.CreerBouton("Annuler", 415, 150, 110, (s, e) => Close());
            btnAnnuler.DialogResult = DialogResult.Cancel;
            Controls.Add(btnAnnuler);

            AcceptButton = btnValider;
            CancelButton = btnAnnuler;
        }

        private void ChoisirArticle(object sender, EventArgs e)
        {
            using (var form = new SelectionArticleForm())
            {
                Theme.Appliquer(form); // même style que le reste de l'ERP
                if (form.ShowDialog(this) != DialogResult.OK || form.ArticleSelectionne == null)
                    return;

                articleChoisi = form.ArticleSelectionne;
            }

            txtArticle.Text = articleChoisi.Designation;
            lblStock.Text = "Stock disponible : " + articleChoisi.StockActuel +
                            "   —   prix unitaire HT : " + articleChoisi.PrixUnitaire.ToString("N2", Ui.Fr);
            lblStock.ForeColor = articleChoisi.StockActuel > 0 ? Ui.TexteSucces : Ui.TexteAlerte;
            btnValider.Enabled = true;
        }

        private void Valider(object sender, EventArgs e)
        {
            if (articleChoisi == null)
                return;

            if (Quantite > articleChoisi.StockActuel)
            {
                MessageBox.Show(this,
                    "Stock insuffisant pour « " + articleChoisi.Designation + " ».\n" +
                    "Disponible : " + articleChoisi.StockActuel,
                    "Stock insuffisant", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
