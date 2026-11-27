using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// File « Commandes à valider » (cas exceptionnels) : COMMERCIAL (hors ses propres
    /// commandes) ou ADMIN (commandes créées par un commercial). Refus = motif obligatoire.
    /// </summary>
    public class ValidationCommandesForm : Form
    {
        private readonly CommandeController controller = new CommandeController();
        private readonly DataGridView grille = Ui.CreerGrille();

        public ValidationCommandesForm()
        {
            Text = "Commandes à valider";
            BackColor = Theme.Fond;

            var titre = new Label
            {
                Text = "Commandes à valider — montant ou remise au-delà des seuils, ou stock insuffisant",
                Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32
            };

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(grille, "DateCommande", "Date", 130, "dd/MM/yyyy HH:mm");
            Ui.Colonne(grille, "Client", "Client", 190);
            Ui.Colonne(grille, "CreePar", "Créée par", 150);
            Ui.Colonne(grille, "Origine", "Origine", 100);
            Ui.Colonne(grille, "RemisePourcent", "Remise %", 80, "0.##", true);
            Ui.Colonne(grille, "TotalHT", "Total HT", 120, "N3", true);
            Ui.Colonne(grille, "NombreArticles", "Articles", 70, "N0", true);
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Detail(); };
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "Origine")
                {
                    e.Value = (string)e.Value == Models.OrigineCommande.Client ? "Client (portail)" : "Commercial";
                    e.FormattingApplied = true;
                }
            };
            Composants.EtatVide(grille, "Aucune commande en attente de votre validation.");

            var actions = Composants.BarreActions(
                Composants.Bouton("Valider", (s, e) => Valider(), 120),
                Composants.Bouton("Refuser…", (s, e) => Refuser(), 120),
                Composants.Bouton("Détail / historique", (s, e) => Detail(), 160),
                Composants.Bouton("Actualiser", (s, e) => Charger(), 120));

            Controls.Add(grille);
            Controls.Add(actions);
            Controls.Add(titre);
            Load += (s, e) => Charger();
        }

        private CommandeResume Selection => grille.CurrentRow?.DataBoundItem as CommandeResume;

        private void Charger()
        {
            try { grille.DataSource = controller.GetCommandesAValider(); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Valider()
        {
            CommandeResume c = Selection;
            if (c == null) return;

            if (!Ui.Confirmer(this, "Valider la commande n° " + c.NumeroCommande + " (" + Ui.Montant(c.TotalHT) +
                                    ") ?\nLe stock sera vérifié puis retiré."))
                return;

            try
            {
                controller.Valider(c.NumeroCommande);
                Ui.Info(this, "Commande n° " + c.NumeroCommande + " validée. Elle passe en préparation.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Validation impossible", ex); }
            Charger();
        }

        private void Refuser()
        {
            CommandeResume c = Selection;
            if (c == null) return;

            string motif = Composants.DemanderTexte(this, "Refuser la commande n° " + c.NumeroCommande,
                "Motif du refus (obligatoire, visible dans l'historique) :", true);
            if (motif == null) return;

            try
            {
                controller.Refuser(c.NumeroCommande, motif);
                Ui.Info(this, "Commande n° " + c.NumeroCommande + " refusée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Refus impossible", ex); }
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
