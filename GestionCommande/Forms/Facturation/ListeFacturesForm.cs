using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// Module Facturation : liste des factures, aperçu, impression, export PDF.
    /// </summary>
    public class ListeFacturesForm : Form
    {
        private readonly FactureController factureController = new FactureController();

        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly Label lblResume = new Label();

        public ListeFacturesForm()
        {
            Text = "Factures";
            Size = new Size(1080, 620);
            MinimumSize = new Size(900, 500);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerTitre("FACTURES"));

            Controls.Add(Ui.CreerLabel("Du :", 20, 65));
            dtpDu.SetBounds(55, 65, 120, 25);
            dtpDu.Format = DateTimePickerFormat.Short;
            dtpDu.Value = new DateTime(DateTime.Today.Year, 1, 1);
            Controls.Add(dtpDu);

            Controls.Add(Ui.CreerLabel("Au :", 190, 65));
            dtpAu.SetBounds(225, 65, 120, 25);
            dtpAu.Format = DateTimePickerFormat.Short;
            Controls.Add(dtpAu);

            Controls.Add(Ui.CreerBouton("Rechercher", 360, 62, 120, (s, e) => Rechercher()));

            // Paiements clients (consultation pour tous, saisie pour le comptable)
            Controls.Add(Ui.CreerBouton("Paiements de la facture", 500, 62, 190, (s, e) => VoirPaiements()));
            if (Autorisation.Peut(Permission.PaiementsClientsGerer))
                Controls.Add(Ui.CreerBouton("Enregistrer un paiement…", 700, 62, 200, (s, e) => Payer()));

            grille.SetBounds(20, 105, 1020, 410);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Ui.Colonne(grille, "CodeFacture", "N° facture", 130);
            Ui.Colonne(grille, "DateFacture", "Date", 95, "dd/MM/yyyy");
            Ui.Colonne(grille, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(grille, "Client", "Client", 190);
            Ui.Colonne(grille, "TotalHT", "Total HT", 105, "N3", true);
            Ui.Colonne(grille, "TotalTVA", "TVA", 90, "N3", true);
            Ui.Colonne(grille, "TotalTTC", "Total TTC", 110, "N3", true);
            Ui.Colonne(grille, "TotalPaye", "Payé", 100, "N3", true);
            Ui.Colonne(grille, "ResteAPayer", "Reste", 100, "N3", true);
            Ui.Colonne(grille, "LibelleStatutPaiement", "Paiement", 140);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "LibelleStatutPaiement" &&
                    grille.Rows[e.RowIndex].DataBoundItem is FactureResume f)
                    e.CellStyle.ForeColor = Theme.CouleurPaiement(f.StatutPaiement);
            };
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Apercu(); };
            Controls.Add(grille);

            lblResume.SetBounds(20, 528, 560, 20);
            lblResume.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblResume.Font = new Font(Font, FontStyle.Bold);
            Controls.Add(lblResume);

            int x = 530;
            foreach (var b in new[]
            {
                Ui.CreerBouton("Aperçu", x, 523, 110, (s, e) => Apercu()),
                Ui.CreerBouton("Imprimer", x + 120, 523, 110, (s, e) => Imprimer()),
                Ui.CreerBouton("Exporter PDF", x + 240, 523, 130, (s, e) => ExporterPdf()),
                Ui.CreerBouton("Fermer", x + 380, 523, 130, (s, e) => Close())
            })
            {
                b.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                Controls.Add(b);
            }

            Load += (s, e) => Rechercher();
        }

        private void Rechercher()
        {
            try
            {
                List<FactureResume> liste = factureController.GetFactures(dtpDu.Value, dtpAu.Value);
                grille.DataSource = liste;

                lblResume.Text = liste.Count + " facture(s)   —   Total TTC : " + Ui.Montant(liste.Sum(f => f.TotalTTC)) +
                                 "   —   Reste à encaisser : " + Ui.Montant(liste.Sum(f => f.ResteAPayer));
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement des factures", ex);
            }
        }

        /// <summary>Recharge la facture sélectionnée avec ses lignes.</summary>
        private Facture FactureSelectionnee()
        {
            if (!(grille.CurrentRow?.DataBoundItem is FactureResume f))
            {
                MessageBox.Show(this, "Sélectionne une facture.");
                return null;
            }

            return factureController.GetFacture(f.NumeroFacture);
        }

        private void Payer()
        {
            if (!(grille.CurrentRow?.DataBoundItem is FactureResume f)) return;
            if (f.ResteAPayer <= 0) { Ui.Info(this, "Cette facture est entièrement payée."); return; }
            if (PaiementClientDialog.Saisir(this, f)) Rechercher();
        }

        private void VoirPaiements()
        {
            if (!(grille.CurrentRow?.DataBoundItem is FactureResume f)) return;
            using (var d = new PaiementsFactureForm(f.NumeroFacture, f.CodeFacture))
                d.ShowDialog(this);
            Rechercher();
        }

        private void Apercu() => Executer(i => i.Apercu(this));

        private void Imprimer() => Executer(i => i.Imprimer(this));

        private void ExporterPdf()
        {
            Executer(i =>
            {
                string chemin = i.ExporterPdf(this);

                if (chemin != null && Ui.Confirmer(this, "PDF enregistré :\n" + chemin + "\n\nOuvrir le fichier ?"))
                    Process.Start(chemin);
            });
        }

        private void Executer(Action<FactureImpression> action)
        {
            try
            {
                Facture facture = FactureSelectionnee();
                if (facture == null)
                    return;

                using (var impression = new FactureImpression(facture))
                    action(impression);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur d'impression", ex);
            }
        }
    }
}
