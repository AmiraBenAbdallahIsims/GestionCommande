using System;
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
    /// Espace CLIENT (rôle externe) : uniquement ses commandes, leur livraison et ses factures.
    /// Annulation possible tant que la commande n'est pas en préparation.
    /// Le portail de commande (catalogue, panier) est prévu dans un complément ultérieur.
    /// </summary>
    public class EspaceClientForm : Form
    {
        private readonly DataGridView commandes = Ui.CreerGrille();
        private readonly DataGridView factures = Ui.CreerGrille();

        public EspaceClientForm()
        {
            Text = "Mon espace client";
            BackColor = Theme.Fond;

            var bienvenue = new Label
            {
                Text = "Bienvenue " + Session.Utilisateur.NomComplet + ". Suivez ici vos commandes, leurs livraisons et vos factures.",
                Dock = DockStyle.Top, Height = 36, ForeColor = Theme.TexteSecondaire
            };

            if (Session.Utilisateur.CodeClient == null)
                bienvenue.Text += "  Votre compte n'est pas encore relié à une fiche client : contactez notre service commercial.";

            commandes.Dock = DockStyle.Fill;
            Ui.Colonne(commandes, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(commandes, "DateCommande", "Date", 120, "dd/MM/yyyy");
            Ui.Colonne(commandes, "LibelleStatut", "Statut", 170);
            Ui.Colonne(commandes, "LibelleLivraison", "Livraison", 120);
            Ui.Colonne(commandes, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(commandes, "TotalHT", "Total HT", 120, "N3", true);
            Ui.Colonne(commandes, "CodeFacture", "Facture", 130);
            commandes.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && commandes.Columns[e.ColumnIndex].Name == "LibelleStatut" &&
                    commandes.Rows[e.RowIndex].DataBoundItem is CommandeResume c)
                    e.CellStyle.ForeColor = Theme.CouleurStatut(c.Statut);
            };
            Composants.EtatVide(commandes, "Vous n'avez pas encore de commande.");

            var haut = new Panel { Dock = DockStyle.Fill };
            haut.Controls.Add(commandes);
            var annuler = Composants.Bouton("Annuler la commande…", (s, e) => Annuler(), 180);
            Theme.BoutonDanger(annuler);
            haut.Controls.Add(Composants.BarreActions(Composants.Bouton("Détail", (s, e) => Detail(), 100),
                Composants.Bouton("Bon de livraison", (s, e) => BonLivraison(), 150), annuler));
            haut.Controls.Add(new Label { Text = "Mes commandes", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            factures.Dock = DockStyle.Fill;
            Ui.Colonne(factures, "CodeFacture", "Facture", 130);
            Ui.Colonne(factures, "DateFacture", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(factures, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(factures, "TotalTTC", "Total TTC", 120, "N3", true);
            Ui.Colonne(factures, "ResteAPayer", "Reste à payer", 120, "N3", true);
            Ui.Colonne(factures, "LibelleStatutPaiement", "Statut", 150);
            Composants.EtatVide(factures, "Aucune facture.");

            var bas = new Panel { Dock = DockStyle.Bottom, Height = 250, Padding = new Padding(0, 12, 0, 0) };
            bas.Controls.Add(factures);
            bas.Controls.Add(Composants.BarreActions(
                Composants.Bouton("Aperçu", (s, e) => Facture(false), 100),
                Composants.Bouton("Télécharger en PDF", (s, e) => Facture(true), 170)));
            bas.Controls.Add(new Label { Text = "Mes factures", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            Controls.Add(haut);
            Controls.Add(bas);
            Controls.Add(bienvenue);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                commandes.DataSource = new CommandeController().GetCommandes(null, null, null);
                factures.DataSource = new FactureController().GetFactures(new DateTime(2000, 1, 1), DateTime.Today);
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Detail()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            using (var f = new CommandeDetailForm(c.NumeroCommande))
                f.ShowDialog(this);
        }

        /// <summary>
        /// Dernier bon de livraison de la commande choisie : consultation, impression,
        /// et confirmation électronique de la réception.
        /// </summary>
        private void BonLivraison()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            try
            {
                var bons = new BonLivraisonController().GetParCommande(c.NumeroCommande);
                if (bons.Count == 0)
                {
                    Ui.Info(this, "Aucun bon de livraison pour la commande n° " + c.NumeroCommande +
                                  " : il sera disponible dès que la livraison sera planifiée.");
                    return;
                }
                BonLivraisonDetailForm.Ouvrir(this, bons[0].IdBonLivraison); // le plus récent
                Charger();
            }
            catch (Exception ex) { Ui.Erreur(this, "Bon de livraison indisponible", ex); }
        }

        private void Annuler()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            if (c.Statut != StatutCommande.EnAttenteValidation && c.Statut != StatutCommande.Validee)
            {
                MessageBox.Show(this, "Cette commande ne peut plus être annulée (elle est « " + c.LibelleStatut + " »).",
                    "Annulation impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string motif = Composants.DemanderTexte(this, "Annuler la commande n° " + c.NumeroCommande,
                "Pourquoi annulez-vous cette commande ? (facultatif)", false);
            if (motif == null) return;

            try
            {
                new CommandeController().Annuler(c.NumeroCommande, string.IsNullOrEmpty(motif) ? "Annulée par le client" : motif);
                Ui.Info(this, "Votre commande n° " + c.NumeroCommande + " est annulée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Charger();
        }

        private void Facture(bool pdf)
        {
            if (!(factures.CurrentRow?.DataBoundItem is FactureResume f)) return;
            try
            {
                using (var impression = new FactureImpression(new FactureController().GetFacture(f.NumeroFacture)))
                {
                    if (pdf) impression.ExporterPdf(this);
                    else impression.Apercu(this);
                }
            }
            catch (Exception ex) { Ui.Erreur(this, "Facture indisponible", ex); }
        }
    }
}
