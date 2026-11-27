using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// Liste des commandes : consultation, détail, facturation et annulation.
    /// </summary>
    public class ListeCommandesForm : Form
    {
        private readonly CommandeController commandeController = new CommandeController();
        private readonly FactureController factureController = new FactureController();

        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();
        private readonly ComboBox cmbStatut = new ComboBox();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly DataGridView grilleLignes = Ui.CreerGrille();
        private readonly Label lblDetail = new Label();

        private readonly Button btnModifier;
        private readonly Button btnFacturer;
        private readonly Button btnVoirFacture;
        private readonly Button btnAnnuler;

        public ListeCommandesForm()
        {
            Text = "Liste des commandes";
            Size = new Size(1100, 720);
            MinimumSize = new Size(950, 600);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerTitre("COMMANDES"));

            // Filtres
            Controls.Add(Ui.CreerLabel("Du :", 20, 65));
            dtpDu.SetBounds(55, 65, 120, 25);
            dtpDu.Format = DateTimePickerFormat.Short;
            dtpDu.Value = DateTime.Today.AddMonths(-3);
            Controls.Add(dtpDu);

            Controls.Add(Ui.CreerLabel("Au :", 190, 65));
            dtpAu.SetBounds(225, 65, 120, 25);
            dtpAu.Format = DateTimePickerFormat.Short;
            Controls.Add(dtpAu);

            Controls.Add(Ui.CreerLabel("Statut :", 360, 65));
            cmbStatut.SetBounds(415, 65, 130, 25);
            cmbStatut.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatut.Items.Add("Tous");
            foreach (string s in StatutCommande.Tous)
                cmbStatut.Items.Add(StatutCommande.Libelle(s));
            cmbStatut.SelectedIndex = 0;
            Controls.Add(cmbStatut);

            Controls.Add(Ui.CreerBouton("Rechercher", 560, 62, 120, (s, e) => Rechercher()));

            // Liste des commandes
            grille.SetBounds(20, 105, 1040, 300);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Ui.Colonne(grille, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(grille, "DateCommande", "Date", 130, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "Client", "Client", 220);
            Ui.Colonne(grille, "AdresseLivraison", "Adresse de livraison", 230);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 90);
            Ui.Colonne(grille, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(grille, "TotalHT", "Total HT", 110, "N3", true);
            Ui.Colonne(grille, "CodeFacture", "Facture", 120);
            grille.CellFormatting += Grille_CellFormatting;
            grille.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && Selection?.Statut == StatutCommande.Validee)
                    Modifier(s, e);
            };
            grille.SelectionChanged += (s, e) => AfficherDetail();
            Controls.Add(grille);

            // Détail
            lblDetail.SetBounds(20, 415, 1000, 20);
            lblDetail.Font = new Font(Font, FontStyle.Bold);
            lblDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Controls.Add(lblDetail);

            grilleLignes.SetBounds(20, 440, 1040, 175);
            grilleLignes.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Ui.Colonne(grilleLignes, "CodeArticle", "Code", 70);
            Ui.Colonne(grilleLignes, "Designation", "Désignation", 380);
            Ui.Colonne(grilleLignes, "PrixUnitaire", "Prix unitaire HT", 140, "N3", true);
            Ui.Colonne(grilleLignes, "Quantite", "Quantité", 90, "N0", true);
            Ui.Colonne(grilleLignes, "SousTotal", "Sous-total HT", 140, "N3", true);
            Controls.Add(grilleLignes);

            // Actions
            var btnNouvelle = Ui.CreerBouton("Nouvelle commande", 20, 628, 160, NouvelleCommande);
            btnModifier = Ui.CreerBouton("Modifier la commande", 190, 628, 160, Modifier);
            btnFacturer = Ui.CreerBouton("Générer la facture", 450, 628, 160, Facturer);
            btnVoirFacture = Ui.CreerBouton("Voir la facture", 620, 628, 140, VoirFacture);
            btnAnnuler = Ui.CreerBouton("Annuler la commande", 770, 628, 160, Annuler);
            var btnFermer = Ui.CreerBouton("Fermer", 940, 628, 120, (s, e) => Close());

            btnNouvelle.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnModifier.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            foreach (var b in new[] { btnFacturer, btnVoirFacture, btnAnnuler, btnFermer })
                b.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            Controls.AddRange(new Control[] { btnNouvelle, btnModifier, btnFacturer, btnVoirFacture, btnAnnuler, btnFermer });

            Load += (s, e) => Rechercher();
        }

        private CommandeResume Selection => grille.CurrentRow?.DataBoundItem as CommandeResume;

        private void Rechercher()
        {
            try
            {
                int? numeroSelectionne = Selection?.NumeroCommande;
                string statut = cmbStatut.SelectedIndex == 0 ? null : StatutCommande.Tous[cmbStatut.SelectedIndex - 1];

                List<CommandeResume> liste = commandeController.GetCommandes(dtpDu.Value, dtpAu.Value, statut);
                grille.DataSource = liste;

                if (numeroSelectionne.HasValue)
                {
                    foreach (DataGridViewRow ligne in grille.Rows)
                    {
                        if (((CommandeResume)ligne.DataBoundItem).NumeroCommande == numeroSelectionne.Value)
                        {
                            grille.CurrentCell = ligne.Cells[0];
                            break;
                        }
                    }
                }

                AfficherDetail();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement des commandes", ex);
            }
        }

        private void AfficherDetail()
        {
            CommandeResume c = Selection;

            // Seule une commande validée (ni facturée, ni annulée) est modifiable.
            btnModifier.Enabled = c != null && c.Statut == StatutCommande.Validee;
            btnFacturer.Enabled = c != null && c.Statut == StatutCommande.Validee;
            btnAnnuler.Enabled = c != null && c.Statut == StatutCommande.Validee;
            btnVoirFacture.Enabled = c != null && c.CodeFacture != null;

            if (c == null)
            {
                lblDetail.Text = "";
                grilleLignes.DataSource = null;
                return;
            }

            try
            {
                Commande detail = commandeController.GetDetail(c.NumeroCommande);
                grilleLignes.DataSource = detail.LigneCommandes.OrderBy(l => l.CodeArticle).ToList();
                lblDetail.Text = "Détail de la commande n° " + c.NumeroCommande + " — " + c.Client +
                                 " — Total HT : " + Ui.Montant(c.TotalHT);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement du détail", ex);
            }
        }

        private void Grille_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is CommandeResume c))
                return;

            if (c.Statut == StatutCommande.Annulee)
                e.CellStyle.ForeColor = Color.Gray;
            else if (c.Statut == StatutCommande.Facturee && grille.Columns[e.ColumnIndex].Name == "LibelleStatut")
                e.CellStyle.ForeColor = Ui.TexteSucces;
        }

        private void NouvelleCommande(object sender, EventArgs e)
        {
            using (var form = new CommandeForm())
                form.ShowDialog(this);

            Rechercher();
        }

        /// <summary>Modification de l'en-tête et des lignes (commande validée uniquement).</summary>
        private void Modifier(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null || c.Statut != StatutCommande.Validee)
                return;

            using (var form = new ModifierCommandeForm(c.NumeroCommande))
                form.ShowDialog(this);

            Rechercher(); // rafraîchit la liste (client, total) et le détail
        }

        private void Facturer(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null)
                return;

            if (!Ui.Confirmer(this, "Générer la facture de la commande n° " + c.NumeroCommande + " ?\n" +
                                    "La commande ne pourra plus être annulée."))
                return;

            try
            {
                Facture facture = factureController.GenererDepuisCommande(c.NumeroCommande);
                Rechercher();

                using (var impression = new FactureImpression(facture))
                    impression.Apercu(this);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur lors de la facturation", ex);
                Rechercher();
            }
        }

        private void VoirFacture(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null)
                return;

            try
            {
                int? numero = factureController.GetNumeroFactureDeCommande(c.NumeroCommande);
                if (numero == null)
                    return;

                using (var impression = new FactureImpression(factureController.GetFacture(numero.Value)))
                    impression.Apercu(this);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur d'affichage de la facture", ex);
            }
        }

        private void Annuler(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null)
                return;

            if (!Ui.Confirmer(this, "Annuler la commande n° " + c.NumeroCommande + " ?\n" +
                                    "Les quantités seront réintégrées au stock."))
                return;

            try
            {
                commandeController.Annuler(c.NumeroCommande);
                Ui.Info(this, "Commande annulée, stock réintégré.");
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur lors de l'annulation", ex);
            }

            Rechercher();
        }
    }
}
