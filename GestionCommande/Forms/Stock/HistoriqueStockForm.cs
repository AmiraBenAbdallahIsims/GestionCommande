using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Historique des mouvements de stock, filtrable par article, type et période.
    /// </summary>
    public class HistoriqueStockForm : Form
    {
        private readonly StockController stockController = new StockController();

        private readonly ComboBox cmbArticle = new ComboBox();
        private readonly ComboBox cmbType = new ComboBox();
        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly Label lblResume = new Label();

        private readonly int? articleInitial;

        /// <param name="codeArticle">Article présélectionné (null = tous).</param>
        public HistoriqueStockForm(int? codeArticle = null)
        {
            articleInitial = codeArticle;

            Text = "Historique des mouvements de stock";
            Size = new Size(1320, 620);
            MinimumSize = new Size(900, 500);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerTitre("HISTORIQUE DES MOUVEMENTS"));

            Controls.Add(Ui.CreerLabel("Article :", 20, 65));
            // Filtres resserrés : la ligne tient dans la page même en petite fenêtre (le bouton
            // Rechercher sortait de l'écran). La liste déroulante reste large à l'ouverture.
            cmbArticle.SetBounds(85, 65, 180, 25);
            cmbArticle.DropDownWidth = 320;
            cmbArticle.DropDownStyle = ComboBoxStyle.DropDownList;
            Controls.Add(cmbArticle);

            Controls.Add(Ui.CreerLabel("Type :", 280, 65));
            cmbType.SetBounds(325, 65, 120, 25);
            cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbType.Items.AddRange(new object[] { "Tous", "Entrée", "Sortie", "Ajustement" });
            cmbType.SelectedIndex = 0;
            Controls.Add(cmbType);

            Controls.Add(Ui.CreerLabel("Du :", 460, 65));
            dtpDu.SetBounds(495, 65, 110, 25);
            dtpDu.Format = DateTimePickerFormat.Short;
            dtpDu.Value = DateTime.Today.AddDays(-30);
            Controls.Add(dtpDu);

            Controls.Add(Ui.CreerLabel("Au :", 615, 65));
            dtpAu.SetBounds(650, 65, 110, 25);
            dtpAu.Format = DateTimePickerFormat.Short;
            Controls.Add(dtpAu);

            Controls.Add(Ui.CreerBouton("Rechercher", 775, 62, 110, (s, e) => Rechercher()));

            // Largeur calculée sur la fenêtre (et non fixée à 990) : avec l'ancrage, la grille
            // garde ensuite la même marge à droite quelle que soit la taille de la fenêtre.
            grille.SetBounds(20, 105, ClientSize.Width - 40, ClientSize.Height - 105 - 60);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Ui.Colonne(grille, "DateMouvement", "Date", 140, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "DesignationArticle", "Article", 230);
            Ui.Colonne(grille, "TypeMouvement", "Type", 100);
            Ui.Colonne(grille, "Quantite", "Quantité", 90, null, true);
            Ui.Colonne(grille, "StockApres", "Stock après", 90, "N0", true);
            Ui.Colonne(grille, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(grille, "Motif", "Motif", 220);
            Ui.Colonne(grille, "IdUtilisateur", "Par", 130).Name = "Par";
            Ui.Colonne(grille, "FournisseurId", "Fournisseur", 140).Name = "Fournisseur";
            grille.CellFormatting += Grille_CellFormatting;
            Controls.Add(grille);

            lblResume.SetBounds(20, ClientSize.Height - 45, 700, 20);
            lblResume.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(lblResume);

            var btnFermer = Ui.CreerBouton("Fermer", ClientSize.Width - 140, ClientSize.Height - 50, 120, (s, e) => Close());
            btnFermer.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(btnFermer);

            Load += (s, e) => { ChargerArticles(); Rechercher(); };
        }

        private void ChargerArticles()
        {
            try
            {
                var liste = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(0, "(Tous les articles)") };
                liste.AddRange(new ArticleController().GetAll()
                    .OrderBy(a => a.Designation)
                    .Select(a => new KeyValuePair<int, string>(a.CodeArticle, a.Designation)));

                cmbArticle.DisplayMember = "Value";
                cmbArticle.ValueMember = "Key";
                cmbArticle.DataSource = liste;
                cmbArticle.SelectedValue = articleInitial ?? 0;
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement des articles", ex);
            }
        }

        private void Rechercher()
        {
            if (dtpDu.Value.Date > dtpAu.Value.Date)
            {
                MessageBox.Show(this, "La date de début doit précéder la date de fin.");
                return;
            }

            try
            {
                int code = cmbArticle.SelectedValue is int c ? c : 0;
                string[] types = { null, TypeMouvementStock.Entree, TypeMouvementStock.Sortie, TypeMouvementStock.Ajustement };

                List<MouvementStock> mouvements = stockController.GetHistorique(
                    code == 0 ? (int?)null : code, dtpDu.Value, dtpAu.Value, types[cmbType.SelectedIndex]);

                grille.DataSource = mouvements;

                lblResume.Text = mouvements.Count + " mouvement(s)   —   entrées : " +
                    mouvements.Where(m => m.TypeMouvement == TypeMouvementStock.Entree).Sum(m => m.Quantite) +
                    "   sorties : " +
                    mouvements.Where(m => m.TypeMouvement == TypeMouvementStock.Sortie).Sum(m => m.Quantite) +
                    "   ajustements : " +
                    mouvements.Where(m => m.TypeMouvement == TypeMouvementStock.Ajustement).Sum(m => m.Quantite).ToString("+0;-0;0");
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement de l'historique", ex);
            }
        }

        /// <summary>Quantité signée et colorée selon le sens du mouvement.</summary>
        private void Grille_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is MouvementStock m))
                return;

            string colonne = grille.Columns[e.ColumnIndex].Name;

            if (colonne == "Par")
            {
                e.Value = m.Utilisateur == null ? "" : m.Utilisateur.Prenom + " " + m.Utilisateur.Nom;
                e.FormattingApplied = true;
            }
            else if (colonne == "Fournisseur")
            {
                e.Value = m.Fournisseur == null ? "" : m.Fournisseur.Nom;
                e.FormattingApplied = true;
            }
            else if (colonne == "Quantite")
            {
                int signe = m.TypeMouvement == TypeMouvementStock.Sortie ? -m.Quantite : m.Quantite;
                e.Value = signe.ToString("+#,0;-#,0;0", Ui.Fr);
                e.CellStyle.ForeColor = signe < 0 ? Ui.TexteAlerte : Ui.TexteSucces;
                e.FormattingApplied = true;
            }
            else if (colonne == "TypeMouvement")
            {
                e.Value = m.TypeMouvement == TypeMouvementStock.Entree ? "Entrée"
                        : m.TypeMouvement == TypeMouvementStock.Sortie ? "Sortie"
                        : "Ajustement";
                e.FormattingApplied = true;
            }
        }
    }
}
