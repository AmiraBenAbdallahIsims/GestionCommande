using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// Module H : réceptions de marchandise (achats fournisseur). Le RESPONSABLE_STOCK
    /// enregistre une réception (en-tête + lignes) : le stock est mis à jour dans la même
    /// transaction. Annulation avec motif (stock retiré, si non consommé et non payé).
    /// </summary>
    public class AchatsForm : Form
    {
        private readonly AchatController controller = new AchatController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly DataGridView detail = Ui.CreerGrille();
        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();

        public AchatsForm()
        {
            Text = "Réceptions";
            BackColor = Theme.Fond;

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "DateAchat", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(grille, "Fournisseur", "Fournisseur", 200);
            Ui.Colonne(grille, "NumeroBonLivraison", "Bon de livraison", 140);
            Ui.Colonne(grille, "NombreLignes", "Lignes", 60, "N0", true);
            Ui.Colonne(grille, "MontantTotal", "Montant", 120, "N3", true);
            Ui.Colonne(grille, "LibelleStatut", "Paiement", 140);
            Ui.Colonne(grille, "MotifAnnulation", "Annulation", 220);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is AchatResume a)) return;
                if (a.Annule) e.CellStyle.ForeColor = Theme.Neutre;
                else if (grille.Columns[e.ColumnIndex].Name == "LibelleStatut") e.CellStyle.ForeColor = Theme.CouleurPaiement(a.Statut);
            };
            grille.SelectionChanged += (s, e) => AfficherDetail();
            Composants.EtatVide(grille, "Aucune réception sur la période.");

            detail.Dock = DockStyle.Bottom;
            detail.Height = 170;
            Ui.Colonne(detail, "CodeArticle", "Code", 70);
            Ui.Colonne(detail, "Designation", "Produit", 300);
            Ui.Colonne(detail, "Quantite", "Quantité", 90, "N0", true);
            Ui.Colonne(detail, "PrixAchatUnitaire", "Prix d'achat unitaire", 160, "N3", true);
            detail.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && detail.Columns[e.ColumnIndex].Name == "Designation" &&
                    detail.Rows[e.RowIndex].DataBoundItem is DetailAchat d)
                { e.Value = d.Article?.Designation; e.FormattingApplied = true; }
            };

            dtpDu.Format = dtpAu.Format = DateTimePickerFormat.Short;
            dtpDu.Width = dtpAu.Width = 110;
            dtpDu.Value = DateTime.Today.AddMonths(-3);
            dtpDu.ValueChanged += (s, e) => Charger();
            dtpAu.ValueChanged += (s, e) => Charger();

            var boutons = new List<Button>();
            if (Autorisation.Peut(Permission.AchatsGerer))
            {
                boutons.Add(Composants.Bouton("Nouvelle réception…", (s, e) => Nouvelle(), 170));
                var annuler = Composants.Bouton("Annuler la réception…", (s, e) => Annuler(), 180);
                Theme.BoutonDanger(annuler);
                boutons.Add(annuler);
            }
            boutons.Add(Composants.Bouton("Actualiser", (s, e) => Charger(), 110));
            var actions = Composants.BarreActions(boutons.ToArray());
            actions.Controls.Add(new Label { Text = "Du", AutoSize = true, Margin = new Padding(16, 10, 4, 0) });
            actions.Controls.Add(dtpDu);
            actions.Controls.Add(new Label { Text = "au", AutoSize = true, Margin = new Padding(8, 10, 4, 0) });
            actions.Controls.Add(dtpAu);

            Controls.Add(grille);
            Controls.Add(actions);
            Controls.Add(new Label { Text = "Produits reçus", Font = Theme.PoliceSousTitre, Dock = DockStyle.Bottom, Height = 32, TextAlign = ContentAlignment.BottomLeft });
            Controls.Add(detail);
            Load += (s, e) => Charger();
        }

        private AchatResume Selection => grille.CurrentRow?.DataBoundItem as AchatResume;

        private void Charger()
        {
            try { grille.DataSource = controller.GetAchats(null, dtpDu.Value, dtpAu.Value); AfficherDetail(); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void AfficherDetail()
        {
            AchatResume a = Selection;
            if (a == null) { detail.DataSource = null; return; }
            try { detail.DataSource = controller.GetDetailAchat(a.IdAchat); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Nouvelle()
        {
            using (var f = new ReceptionForm())
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    if (dtpAu.Value.Date < DateTime.Today) dtpAu.Value = DateTime.Today;
                    Charger();
                }
            }
        }

        private void Annuler()
        {
            AchatResume a = Selection;
            if (a == null || a.Annule) return;
            string motif = Composants.DemanderTexte(this, "Annuler la réception " + a.NumeroBonLivraison,
                "Les quantités reçues seront retirées du stock. L'achat restera visible (annulé). Motif (obligatoire) :", true);
            if (motif == null) return;
            try
            {
                controller.AnnulerAchat(a.IdAchat, motif);
                Ui.Info(this, "Réception annulée, stock corrigé.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Charger();
        }
    }

    /// <summary>
    /// Saisie d'une réception : en-tête (fournisseur, n° de bon, date) puis une grille
    /// simple produit / quantité / prix d'achat. Total calculé en direct.
    /// </summary>
    internal class ReceptionForm : Form
    {
        private sealed class LigneSaisie
        {
            public int CodeArticle { get; set; }
            public int Quantite { get; set; } = 1;
            public decimal PrixAchatUnitaire { get; set; }
            public decimal Montant => Quantite * PrixAchatUnitaire;
        }

        private readonly ComboBox cmbFournisseur = new ComboBox();
        private readonly TextBox txtBon = new TextBox();
        private readonly DateTimePicker dtpDate = new DateTimePicker();
        private readonly DataGridView grille = new DataGridView();
        private readonly Label lblTotal = new Label();
        private readonly BindingList<LigneSaisie> lignes = new BindingList<LigneSaisie>();

        public ReceptionForm()
        {
            Text = "Nouvelle réception de marchandise";
            Size = new Size(860, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;
            Font = Theme.Police;
            Padding = new Padding(16);

            var entete = Theme.Carte();
            entete.Dock = DockStyle.Top;
            entete.Height = 86;
            entete.Controls.Add(new Label { Text = "Fournisseur *", Location = new Point(14, 10), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            cmbFournisseur.SetBounds(14, 32, 300, 28);
            cmbFournisseur.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbFournisseur.DisplayMember = "Nom";
            cmbFournisseur.ValueMember = "IdFournisseur";
            entete.Controls.Add(cmbFournisseur);
            entete.Controls.Add(new Label { Text = "N° du bon de livraison *", Location = new Point(330, 10), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            txtBon.SetBounds(330, 32, 200, 28);
            txtBon.MaxLength = 50;
            entete.Controls.Add(txtBon);
            entete.Controls.Add(new Label { Text = "Date de réception", Location = new Point(546, 10), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            dtpDate.SetBounds(546, 32, 140, 28);
            dtpDate.Format = DateTimePickerFormat.Short;
            dtpDate.MaxDate = DateTime.Today;
            entete.Controls.Add(dtpDate);

            List<Article> produits = new ArticleController().GetAll().OrderBy(a => a.Designation).ToList();
            grille.Dock = DockStyle.Fill;
            grille.AutoGenerateColumns = false;
            grille.AllowUserToAddRows = true;
            grille.DataError += (s, e) => e.Cancel = true;
            grille.Columns.Add(new DataGridViewComboBoxColumn
            {
                DataPropertyName = "CodeArticle", HeaderText = "Produit", Width = 340,
                DataSource = produits, DisplayMember = "Designation", ValueMember = "CodeArticle",
                DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton
            });
            grille.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Quantite", HeaderText = "Quantité reçue", Width = 120 });
            grille.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "PrixAchatUnitaire", HeaderText = "Prix d'achat unitaire (DT)", Width = 180, DefaultCellStyle = { Format = "N3" } });
            grille.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Montant", HeaderText = "Montant", Width = 130, ReadOnly = true, DefaultCellStyle = { Format = "N3" } });
            grille.DataSource = lignes;
            grille.CellEndEdit += (s, e) => { grille.Refresh(); ActualiserTotal(); };
            lignes.ListChanged += (s, e) => ActualiserTotal();
            Theme.Grille(grille);

            var aide = new Label
            {
                Text = "Saisissez une ligne par produit reçu (prix d'achat, distinct du prix de vente). La dernière ligne vide permet d'en ajouter.",
                Dock = DockStyle.Top, Height = 34, ForeColor = Theme.TexteSecondaire, TextAlign = ContentAlignment.MiddleLeft
            };

            lblTotal.Dock = DockStyle.Bottom;
            lblTotal.Height = 36;
            lblTotal.Font = Theme.PoliceSousTitre;
            lblTotal.TextAlign = ContentAlignment.MiddleLeft;

            var boutons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft };
            var annuler = new Button { Text = "Annuler", Size = new Size(110, 36), DialogResult = DialogResult.Cancel };
            var enregistrer = new Button { Text = "Enregistrer la réception", Size = new Size(200, 36) };
            Theme.BoutonSecondaire(annuler);
            Theme.BoutonPrimaire(enregistrer);
            enregistrer.Click += (s, e) => Enregistrer();
            boutons.Controls.Add(annuler);
            boutons.Controls.Add(enregistrer);
            CancelButton = annuler;

            Controls.Add(grille);
            Controls.Add(aide);
            Controls.Add(entete);
            Controls.Add(lblTotal);
            Controls.Add(boutons);

            Load += (s, e) =>
            {
                try { cmbFournisseur.DataSource = new FournisseurController().GetActifs(); }
                catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
                ActualiserTotal();
            };
        }

        private void ActualiserTotal()
        {
            lblTotal.Text = "Montant total : " + Ui.Montant(lignes.Where(l => l.CodeArticle > 0).Sum(l => l.Montant));
        }

        private void Enregistrer()
        {
            if (!grille.EndEdit()) return;

            if (cmbFournisseur.SelectedValue == null)
            {
                MessageBox.Show(this, "Choisissez un fournisseur actif (créez-le dans « Fournisseurs » si besoin).");
                return;
            }

            var saisies = lignes.Where(l => l.CodeArticle > 0).ToList();
            decimal total = saisies.Sum(l => l.Montant);

            if (!Ui.Confirmer(this, "Enregistrer la réception du bon « " + txtBon.Text.Trim() + " » ?\n" +
                                    saisies.Count + " produit(s), montant " + Ui.Montant(total) + ".\nLe stock sera mis à jour."))
                return;

            try
            {
                new AchatController().EnregistrerReception((int)cmbFournisseur.SelectedValue, txtBon.Text, dtpDate.Value,
                    saisies.Select(l => new DetailAchat
                    {
                        CodeArticle = l.CodeArticle, Quantite = l.Quantite, PrixAchatUnitaire = l.PrixAchatUnitaire
                    }).ToList());
                Ui.Info(this, "Réception enregistrée : le stock est à jour.");
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { Ui.Erreur(this, "Enregistrement impossible", ex); }
        }
    }
}
