using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// COMPTABLE : commandes validées à facturer et factures non soldées
    /// (enregistrement des paiements clients).
    /// </summary>
    public class ComptabiliteForm : Form
    {
        private readonly FactureController factures = new FactureController();
        private readonly DataGridView aFacturer = Ui.CreerGrille();
        private readonly DataGridView impayees = Ui.CreerGrille();

        public ComptabiliteForm()
        {
            Text = "À facturer / impayés";
            BackColor = Theme.Fond;

            aFacturer.Dock = DockStyle.Fill;
            Ui.Colonne(aFacturer, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(aFacturer, "DateCommande", "Date", 120, "dd/MM/yyyy");
            Ui.Colonne(aFacturer, "Client", "Client", 200);
            Ui.Colonne(aFacturer, "LibelleStatut", "Statut", 150);
            Ui.Colonne(aFacturer, "RemisePourcent", "Remise %", 80, "0.##", true);
            Ui.Colonne(aFacturer, "TotalHT", "Total HT", 120, "N3", true);
            Composants.EtatVide(aFacturer, "Aucune commande à facturer.");

            var haut = new Panel { Dock = DockStyle.Top, Height = 270 };
            haut.Controls.Add(aFacturer);
            haut.Controls.Add(Composants.BarreActions(
                Composants.Bouton("Générer la facture", (s, e) => Facturer(), 170),
                Composants.Bouton("Actualiser", (s, e) => Charger(), 110)));
            haut.Controls.Add(new Label { Text = "Commandes à facturer", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            impayees.Dock = DockStyle.Fill;
            Ui.Colonne(impayees, "CodeFacture", "Facture", 130);
            Ui.Colonne(impayees, "DateFacture", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(impayees, "Client", "Client", 200);
            Ui.Colonne(impayees, "TotalTTC", "Total TTC", 120, "N3", true);
            Ui.Colonne(impayees, "TotalPaye", "Payé", 110, "N3", true);
            Ui.Colonne(impayees, "ResteAPayer", "Reste à payer", 120, "N3", true);
            Ui.Colonne(impayees, "LibelleStatutPaiement", "Statut", 150);
            impayees.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && impayees.Columns[e.ColumnIndex].Name == "LibelleStatutPaiement" &&
                    impayees.Rows[e.RowIndex].DataBoundItem is FactureResume f)
                    e.CellStyle.ForeColor = Theme.CouleurPaiement(f.StatutPaiement);
            };
            Composants.EtatVide(impayees, "Toutes les factures sont réglées.");

            var bas = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 12, 0, 0) };
            bas.Controls.Add(impayees);
            bas.Controls.Add(Composants.BarreActions(
                Composants.Bouton("Enregistrer un paiement…", (s, e) => Payer(), 200),
                Composants.Bouton("Paiements de la facture", (s, e) => VoirPaiements(), 180),
                Composants.Bouton("Aperçu", (s, e) => Apercu(), 100)));
            bas.Controls.Add(new Label { Text = "Factures non soldées", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            Controls.Add(bas);
            Controls.Add(haut);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                aFacturer.DataSource = new CommandeController().GetCommandes(null, null, null)
                    .Where(c => StatutCommande.AvecStockRetire.Contains(c.Statut) && c.CodeFacture == null)
                    .OrderBy(c => c.NumeroCommande).ToList();
                impayees.DataSource = factures.GetFactures(new DateTime(2000, 1, 1), DateTime.Today)
                    .Where(f => f.StatutPaiement != StatutPaiementFacture.Payee).ToList();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Facturer()
        {
            if (!(aFacturer.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            if (!Ui.Confirmer(this, "Générer la facture de la commande n° " + c.NumeroCommande + " ?\n" +
                                    "La commande ne pourra plus être modifiée ni annulée."))
                return;

            try
            {
                Facture f = factures.GenererDepuisCommande(c.NumeroCommande);
                Charger();
                using (var impression = new FactureImpression(f))
                    impression.Apercu(this);
            }
            catch (Exception ex) { Ui.Erreur(this, "Facturation impossible", ex); Charger(); }
        }

        private void Payer()
        {
            if (!(impayees.CurrentRow?.DataBoundItem is FactureResume f)) return;
            if (PaiementClientDialog.Saisir(this, f))
                Charger();
        }

        private void VoirPaiements()
        {
            if (!(impayees.CurrentRow?.DataBoundItem is FactureResume f)) return;
            using (var d = new PaiementsFactureForm(f.NumeroFacture, f.CodeFacture))
                d.ShowDialog(this);
            Charger();
        }

        private void Apercu()
        {
            if (!(impayees.CurrentRow?.DataBoundItem is FactureResume f)) return;
            try
            {
                using (var impression = new FactureImpression(factures.GetFacture(f.NumeroFacture)))
                    impression.Apercu(this);
            }
            catch (Exception ex) { Ui.Erreur(this, "Aperçu impossible", ex); }
        }
    }

    /// <summary>Saisie d'un paiement client (montant proposé = reste à payer).</summary>
    internal static class PaiementClientDialog
    {
        public static bool Saisir(IWin32Window owner, FactureResume f)
        {
            using (var d = new Form())
            {
                d.Text = "Paiement — facture " + f.CodeFacture;
                d.ClientSize = new Size(420, 270);
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.BackColor = Theme.Surface;
                d.Font = Theme.Police;

                d.Controls.Add(new Label { Text = "Reste à payer : " + Ui.Montant(f.ResteAPayer), Font = Theme.PoliceGras, Location = new Point(16, 14), AutoSize = true });
                d.Controls.Add(new Label { Text = "Montant (DT)", Location = new Point(16, 50), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var montant = new NumericUpDown { Location = new Point(16, 72), Width = 180, DecimalPlaces = 3, Maximum = 100000000, Value = Math.Max(0, f.ResteAPayer), ThousandsSeparator = true };
                d.Controls.Add(montant);
                d.Controls.Add(new Label { Text = "Mode", Location = new Point(216, 50), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var mode = new ComboBox { Location = new Point(216, 72), Width = 188, DropDownStyle = ComboBoxStyle.DropDownList };
                foreach (string m in ModePaiement.Clients) mode.Items.Add(ModePaiement.Libelle(m));
                mode.SelectedIndex = 0;
                d.Controls.Add(mode);
                d.Controls.Add(new Label { Text = "Référence (n° de chèque, de virement…)", Location = new Point(16, 110), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var reference = new TextBox { Location = new Point(16, 132), Width = 388, MaxLength = 100 };
                d.Controls.Add(reference);

                var ok = new Button { Text = "Enregistrer", Location = new Point(192, 214), Size = new Size(104, 34) };
                var annuler = new Button { Text = "Annuler", Location = new Point(300, 214), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
                Theme.BoutonPrimaire(ok);
                Theme.BoutonSecondaire(annuler);
                ok.Click += (s, e) =>
                {
                    try
                    {
                        string statut = new FactureController().EnregistrerPaiement(f.NumeroFacture, montant.Value,
                            ModePaiement.Clients[mode.SelectedIndex], reference.Text);
                        Ui.Info(d, "Paiement enregistré. Statut de la facture : " + StatutPaiementFacture.Libelle(statut) + ".");
                        d.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex) { Ui.Erreur(d, "Paiement impossible", ex); }
                };
                d.Controls.Add(ok);
                d.Controls.Add(annuler);
                d.CancelButton = annuler;
                return d.ShowDialog(owner) == DialogResult.OK;
            }
        }
    }

    /// <summary>Paiements d'une facture, avec annulation (motif obligatoire).</summary>
    internal class PaiementsFactureForm : Form
    {
        private readonly int numeroFacture;
        private readonly DataGridView grille = Ui.CreerGrille();

        public PaiementsFactureForm(int numeroFacture, string codeFacture)
        {
            this.numeroFacture = numeroFacture;
            Text = "Paiements — facture " + codeFacture;
            Size = new Size(820, 420);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;
            Font = Theme.Police;
            Padding = new Padding(12);

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "DatePaiement", "Date", 130, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "Montant", "Montant", 110, "N3", true);
            Ui.Colonne(grille, "Mode", "Mode", 90);
            Ui.Colonne(grille, "Reference", "Référence", 140);
            Ui.Colonne(grille, "Annule", "Annulé", 70);
            Ui.Colonne(grille, "MotifAnnulation", "Motif d'annulation", 200);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is Paiement p)) return;
                if (grille.Columns[e.ColumnIndex].Name == "Mode") { e.Value = ModePaiement.Libelle(p.Mode); e.FormattingApplied = true; }
                if (grille.Columns[e.ColumnIndex].Name == "Annule") { e.Value = p.Annule ? "Oui" : ""; e.FormattingApplied = true; }
                if (p.Annule) e.CellStyle.ForeColor = Theme.Neutre;
            };
            Composants.EtatVide(grille, "Aucun paiement.");

            Controls.Add(grille);
            if (Controllers.Securite.Autorisation.Peut(Controllers.Securite.Permission.PaiementsClientsGerer))
            {
                var annuler = Composants.Bouton("Annuler le paiement…", (s, e) => Annuler(), 180);
                Theme.BoutonDanger(annuler);
                Controls.Add(Composants.BarreActions(annuler));
            }
            Theme.Appliquer(this);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try { grille.DataSource = new FactureController().GetPaiements(numeroFacture); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Annuler()
        {
            if (!(grille.CurrentRow?.DataBoundItem is Paiement p) || p.Annule) return;
            string motif = Composants.DemanderTexte(this, "Annuler le paiement", "Motif de l'annulation (obligatoire) :", true);
            if (motif == null) return;
            try { new FactureController().AnnulerPaiement(p.IdPaiement, motif); }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Charger();
        }
    }
}
