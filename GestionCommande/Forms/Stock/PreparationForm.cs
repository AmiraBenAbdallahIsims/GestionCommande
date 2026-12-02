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
    /// RESPONSABLE_STOCK : commandes validées à préparer (VALIDEE → EN_PREPARATION → PRETE),
    /// remise en rayon des commandes dont l'annulation est acceptée, et alertes de stock faible. Le stock a déjà été retiré à la validation :
    /// la préparation ne le modifie pas (aucune sortie en double).
    /// </summary>
    public class PreparationForm : Form
    {
        private readonly CommandeController controller = new CommandeController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly DataGridView lignes = Ui.CreerGrille();
        private readonly DataGridView alertes = Ui.CreerGrille();

        public PreparationForm()
        {
            Text = "Préparation";
            BackColor = Theme.Fond;

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(grille, "DateCommande", "Date", 125, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "Client", "Client", 170);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 120);
            Ui.Colonne(grille, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(grille, "AdresseLivraison", "Livraison", 180);
            Ui.Colonne(grille, "LibelleAnnulation", "Annulation", 230);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(grille.Rows[e.RowIndex].DataBoundItem is CommandeResume c)) return;
                string colonne = grille.Columns[e.ColumnIndex].Name;
                if (colonne == "LibelleStatut")
                    e.CellStyle.ForeColor = c.Statut == StatutCommande.EnPreparation ? Theme.Attention : Theme.PrimaireFonce;
                else if (colonne == "LibelleAnnulation")
                    e.CellStyle.ForeColor = Theme.Danger;
            };
            grille.SelectionChanged += (s, e) => AfficherLignes();
            Composants.EtatVide(grille, "Aucune commande à préparer.");

            lignes.Dock = DockStyle.Bottom;
            lignes.Height = 170;
            Ui.Colonne(lignes, "CodeArticle", "Code", 70);
            Ui.Colonne(lignes, "Designation", "Article à préparer", 300);
            Ui.Colonne(lignes, "Quantite", "Quantité", 90, "N0", true);

            var gauche = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
            gauche.Controls.Add(grille);
            gauche.Controls.Add(Composants.BarreActions(
                Composants.Bouton("Démarrer la préparation", (s, e) => Changer(true), 190),
                Composants.Bouton("Marquer prête", (s, e) => Changer(false), 140),
                Composants.Bouton("Confirmer la remise en stock", (s, e) => ConfirmerRemiseEnStock(), 220),
                Composants.Bouton("Détail", (s, e) => Detail(), 100),
                Composants.Bouton("Actualiser", (s, e) => Charger(), 110)));
            gauche.Controls.Add(new Label { Text = "Commandes à préparer", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });
            gauche.Controls.Add(lignes);

            alertes.Dock = DockStyle.Fill;
            Ui.Colonne(alertes, "Designation", "Produit", 170);
            Ui.Colonne(alertes, "StockActuel", "Stock", 60, "N0", true);
            Ui.Colonne(alertes, "SeuilMinimum", "Seuil", 60, "N0", true);
            alertes.DefaultCellStyle.ForeColor = Theme.Danger;
            Composants.EtatVide(alertes, "Aucune alerte.");

            var droite = new Panel { Dock = DockStyle.Right, Width = 330 };
            droite.Controls.Add(alertes);
            droite.Controls.Add(new Label { Text = "Alertes de stock faible", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            Controls.Add(gauche);
            Controls.Add(droite);
            Load += (s, e) => Charger();
        }

        private CommandeResume Selection => grille.CurrentRow?.DataBoundItem as CommandeResume;

        private void Charger()
        {
            try
            {
                grille.DataSource = controller.GetCommandes(null, null, null)
                    .Where(c => c.Statut == StatutCommande.Validee || c.Statut == StatutCommande.EnPreparation ||
                                // Annulation acceptée : marchandise à remettre en rayon (même si déjà prête)
                                c.AnnulationStatut == StatutAnnulation.Acceptee)
                    .OrderBy(c => c.NumeroCommande).ToList();
                alertes.DataSource = new StockController().GetArticlesSousSeuil();
                AfficherLignes();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void AfficherLignes()
        {
            CommandeResume c = Selection;
            if (c == null) { lignes.DataSource = null; return; }
            try { lignes.DataSource = controller.GetDetail(c.NumeroCommande).LigneCommandes.OrderBy(l => l.CodeArticle).ToList(); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Changer(bool demarrer)
        {
            CommandeResume c = Selection;
            if (c == null) return;

            try
            {
                if (demarrer) controller.DemarrerPreparation(c.NumeroCommande);
                else controller.TerminerPreparation(c.NumeroCommande);
                Ui.Info(this, demarrer
                    ? "Préparation de la commande n° " + c.NumeroCommande + " démarrée."
                    : "Commande n° " + c.NumeroCommande + " prête : elle est transmise à la logistique.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Charger();
        }

        /// <summary>Annulation acceptée par le commercial : marchandise remise en rayon → stock réintégré, commande annulée.</summary>
        private void ConfirmerRemiseEnStock()
        {
            CommandeResume c = Selection;
            if (c == null) return;

            if (c.AnnulationStatut != StatutAnnulation.Acceptee)
            {
                MessageBox.Show(this, "Aucune annulation acceptée n'attend de remise en stock pour la commande n° " +
                    c.NumeroCommande + ".", "Remise en stock", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!Ui.Confirmer(this, "Confirmez-vous que tous les articles de la commande n° " + c.NumeroCommande +
                                    " sont remis en rayon ?\n\nLe stock sera réintégré et la commande annulée."))
                return;

            try
            {
                controller.ConfirmerRemiseEnStock(c.NumeroCommande);
                Ui.Info(this, "Commande n° " + c.NumeroCommande + " annulée : le stock a été réintégré.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Charger();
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
