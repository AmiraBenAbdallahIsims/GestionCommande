using System;
using System.Collections.Generic;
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
    /// Liste des commandes : filtres, détail, historique, et actions selon le rôle
    /// (créer, modifier, valider / refuser, annuler, facturer). Chaque action est
    /// revérifiée par la logique métier.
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

        private Button btnModifier, btnValider, btnRefuser, btnAnnuler, btnFacturer, btnVoirFacture;

        public ListeCommandesForm()
        {
            Text = "Commandes";
            Size = new Size(1150, 720);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;

            // Filtres
            dtpDu.Format = dtpAu.Format = DateTimePickerFormat.Short;
            dtpDu.Width = dtpAu.Width = 110;
            dtpDu.Value = DateTime.Today.AddMonths(-3);
            cmbStatut.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatut.Width = 190;
            cmbStatut.Items.Add("Tous les statuts");
            foreach (string s in StatutCommande.Tous) cmbStatut.Items.Add(StatutCommande.Libelle(s));
            cmbStatut.SelectedIndex = 0;

            var filtres = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42 };
            filtres.Controls.Add(new Label { Text = "Du", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
            filtres.Controls.Add(dtpDu);
            filtres.Controls.Add(new Label { Text = "au", AutoSize = true, Margin = new Padding(8, 9, 4, 0) });
            filtres.Controls.Add(dtpAu);
            filtres.Controls.Add(new Label { Text = "Statut", AutoSize = true, Margin = new Padding(16, 9, 4, 0) });
            filtres.Controls.Add(cmbStatut);
            var rechercher = Composants.Bouton("Rechercher", (s, e) => Rechercher(), 110);
            rechercher.Margin = new Padding(12, 2, 0, 0);
            filtres.Controls.Add(rechercher);

            // Liste
            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NumeroCommande", "N°", 55, null, true);
            Ui.Colonne(grille, "DateCommande", "Date", 120, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "Client", "Client", 170);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 160);
            Ui.Colonne(grille, "LibelleLivraison", "Livraison", 95);
            Ui.Colonne(grille, "Origine", "Origine", 95);
            Ui.Colonne(grille, "CreePar", "Créée par", 130);
            Ui.Colonne(grille, "TotalHT", "Total HT", 110, "N3", true);
            Ui.Colonne(grille, "CodeFacture", "Facture", 120);
            grille.CellFormatting += Grille_CellFormatting;
            grille.SelectionChanged += (s, e) => AfficherDetail();
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Detail(); };
            Composants.EtatVide(grille, "Aucune commande sur la période.");

            // Détail
            lblDetail.Dock = DockStyle.Bottom;
            lblDetail.Height = 30;
            lblDetail.Font = Theme.PoliceGras;
            lblDetail.TextAlign = ContentAlignment.BottomLeft;

            grilleLignes.Dock = DockStyle.Bottom;
            grilleLignes.Height = 150;
            Ui.Colonne(grilleLignes, "CodeArticle", "Code", 70);
            Ui.Colonne(grilleLignes, "Designation", "Désignation", 360);
            Ui.Colonne(grilleLignes, "PrixUnitaire", "Prix unitaire HT", 140, "N3", true);
            Ui.Colonne(grilleLignes, "Quantite", "Quantité", 90, "N0", true);
            Ui.Colonne(grilleLignes, "SousTotal", "Sous-total HT", 140, "N3", true);

            Controls.Add(grille);
            Controls.Add(ConstruireActions());
            Controls.Add(filtres);
            Controls.Add(lblDetail);
            Controls.Add(grilleLignes);

            Load += (s, e) => Rechercher();
        }

        /// <summary>Seules les actions autorisées pour le rôle sont affichées.</summary>
        private FlowLayoutPanel ConstruireActions()
        {
            var boutons = new List<Button>();

            if (Autorisation.Peut(Permission.CommandesCreer))
                boutons.Add(Composants.Bouton("Nouvelle commande", NouvelleCommande, 160));
            if (Autorisation.Peut(Permission.CommandesModifier))
                boutons.Add(btnModifier = Composants.Bouton("Modifier", Modifier, 100));
            if (Autorisation.Peut(Permission.CommandesValider))
            {
                boutons.Add(btnValider = Composants.Bouton("Valider", Valider, 90));
                boutons.Add(btnRefuser = Composants.Bouton("Refuser…", Refuser, 100));
            }
            if (Autorisation.Peut(Permission.CommandesAnnuler))
            {
                btnAnnuler = Composants.Bouton("Annuler la commande…", Annuler, 180);
                Theme.BoutonDanger(btnAnnuler);
                boutons.Add(btnAnnuler);
            }
            if (Autorisation.Peut(Permission.FacturesGerer))
                boutons.Add(btnFacturer = Composants.Bouton("Générer la facture", Facturer, 160));
            if (Autorisation.Peut(Permission.FacturesConsulter))
                boutons.Add(btnVoirFacture = Composants.Bouton("Voir la facture", VoirFacture, 130));

            boutons.Add(Composants.Bouton("Détail / historique", (s, e) => Detail(), 160));
            return Composants.BarreActions(boutons.ToArray());
        }

        private CommandeResume Selection => grille.CurrentRow?.DataBoundItem as CommandeResume;

        private void Rechercher()
        {
            try
            {
                int? numero = Selection?.NumeroCommande;
                string statut = cmbStatut.SelectedIndex == 0 ? null : StatutCommande.Tous[cmbStatut.SelectedIndex - 1];
                grille.DataSource = commandeController.GetCommandes(dtpDu.Value, dtpAu.Value, statut);

                if (numero.HasValue)
                    foreach (DataGridViewRow ligne in grille.Rows)
                        if (((CommandeResume)ligne.DataBoundItem).NumeroCommande == numero.Value)
                        {
                            grille.CurrentCell = ligne.Cells[0];
                            break;
                        }

                AfficherDetail();
            }
            catch (Exception ex) { Ui.Erreur(this, "Erreur de chargement des commandes", ex); }
        }

        private void AfficherDetail()
        {
            CommandeResume c = Selection;
            bool modifiable = c != null && (c.Statut == StatutCommande.EnAttenteValidation || c.Statut == StatutCommande.Validee) && c.CodeFacture == null;

            if (btnModifier != null) btnModifier.Enabled = modifiable;
            if (btnAnnuler != null) btnAnnuler.Enabled = modifiable;
            if (btnValider != null) btnValider.Enabled = c?.Statut == StatutCommande.EnAttenteValidation;
            if (btnRefuser != null) btnRefuser.Enabled = c?.Statut == StatutCommande.EnAttenteValidation;
            if (btnFacturer != null) btnFacturer.Enabled = c != null && c.CodeFacture == null && StatutCommande.AvecStockRetire.Contains(c.Statut);
            if (btnVoirFacture != null) btnVoirFacture.Enabled = c?.CodeFacture != null;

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
                lblDetail.Text = "Commande n° " + c.NumeroCommande + " — " + c.Client +
                                 (c.RemisePourcent > 0 ? " — remise " + c.RemisePourcent.ToString("0.##") + " %" : "") +
                                 " — Total HT : " + Ui.Montant(c.TotalHT);
            }
            catch (Exception ex) { Ui.Erreur(this, "Erreur de chargement du détail", ex); }
        }

        private void Grille_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is CommandeResume c)) return;
            string colonne = grille.Columns[e.ColumnIndex].Name;

            if (colonne == "LibelleStatut")
                e.CellStyle.ForeColor = Theme.CouleurStatut(c.Statut);
            else if (colonne == "Origine")
            {
                e.Value = c.Origine == OrigineCommande.Client ? "Client" : "Commercial";
                e.FormattingApplied = true;
            }
            else if (c.Statut == StatutCommande.Annulee || c.Statut == StatutCommande.Refusee)
                e.CellStyle.ForeColor = Theme.Neutre;
        }

        // ------------------------------------------------------------------

        private void NouvelleCommande(object sender, EventArgs e)
        {
            using (var form = new CommandeForm())
                form.ShowDialog(this);
            Rechercher();
        }

        private void Modifier(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null) return;
            using (var form = new ModifierCommandeForm(c.NumeroCommande))
                form.ShowDialog(this);
            Rechercher();
        }

        private void Valider(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null || !Ui.Confirmer(this, "Valider la commande n° " + c.NumeroCommande + " ?\nLe stock sera vérifié puis retiré."))
                return;
            try
            {
                commandeController.Valider(c.NumeroCommande);
                Ui.Info(this, "Commande n° " + c.NumeroCommande + " validée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Validation impossible", ex); }
            Rechercher();
        }

        private void Refuser(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null) return;
            string motif = Composants.DemanderTexte(this, "Refuser la commande n° " + c.NumeroCommande, "Motif du refus (obligatoire) :", true);
            if (motif == null) return;
            try
            {
                commandeController.Refuser(c.NumeroCommande, motif);
                Ui.Info(this, "Commande n° " + c.NumeroCommande + " refusée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Refus impossible", ex); }
            Rechercher();
        }

        private void Annuler(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null) return;
            string motif = Composants.DemanderTexte(this, "Annuler la commande n° " + c.NumeroCommande,
                "Le stock éventuellement retiré sera réintégré. Motif (facultatif) :", false);
            if (motif == null) return;
            try
            {
                commandeController.Annuler(c.NumeroCommande, motif);
                Ui.Info(this, "Commande annulée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Rechercher();
        }

        private void Facturer(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null || !Ui.Confirmer(this, "Générer la facture de la commande n° " + c.NumeroCommande +
                                                 " ?\nLa commande ne pourra plus être modifiée ni annulée."))
                return;
            try
            {
                Facture facture = factureController.GenererDepuisCommande(c.NumeroCommande);
                Rechercher();
                using (var impression = new FactureImpression(facture))
                    impression.Apercu(this);
            }
            catch (Exception ex) { Ui.Erreur(this, "Erreur lors de la facturation", ex); Rechercher(); }
        }

        private void VoirFacture(object sender, EventArgs e)
        {
            CommandeResume c = Selection;
            if (c == null) return;
            try
            {
                int? numero = factureController.GetNumeroFactureDeCommande(c.NumeroCommande);
                if (numero == null) return;
                using (var impression = new FactureImpression(factureController.GetFacture(numero.Value)))
                    impression.Apercu(this);
            }
            catch (Exception ex) { Ui.Erreur(this, "Erreur d'affichage de la facture", ex); }
        }

        private void Detail()
        {
            CommandeResume c = Selection;
            if (c == null) return;
            using (var f = new CommandeDetailForm(c.NumeroCommande))
                f.ShowDialog(this);
        }
    }
}
