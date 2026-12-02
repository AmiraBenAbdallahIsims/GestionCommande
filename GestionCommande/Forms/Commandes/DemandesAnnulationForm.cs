using System;
using System.Windows.Forms;
using Controllers;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// COMMERCIAL : demandes d'annulation déposées par les clients pour des commandes
    /// en préparation ou prêtes. Accepter suspend la commande jusqu'à la remise en stock
    /// (confirmée par le responsable stock) ; refuser (motif obligatoire) la laisse continuer.
    /// </summary>
    public class DemandesAnnulationForm : Form
    {
        private readonly CommandeController controller = new CommandeController();
        private readonly DataGridView grille = Ui.CreerGrille();

        public DemandesAnnulationForm()
        {
            Text = "Demandes d'annulation";
            BackColor = Theme.Fond;

            var titre = new Label
            {
                Text = "Demandes d'annulation des clients — commandes déjà en préparation ou prêtes",
                Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32
            };

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(grille, "Client", "Client", 180);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 130);
            Ui.Colonne(grille, "TotalHT", "Total HT", 110, "N3", true);
            Ui.Colonne(grille, "AnnulationMotif", "Motif du client", 320);
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Detail(); };
            Composants.EtatVide(grille, "Aucune demande d'annulation en attente.");

            var accepter = Composants.Bouton("Accepter", (s, e) => Accepter(), 120);
            var refuser = Composants.Bouton("Refuser…", (s, e) => Refuser(), 120);
            Theme.BoutonDanger(refuser);

            Controls.Add(grille);
            Controls.Add(Composants.BarreActions(
                accepter, refuser,
                Composants.Bouton("Détail / historique", (s, e) => Detail(), 160),
                Composants.Bouton("Actualiser", (s, e) => Charger(), 120)));
            Controls.Add(titre);
            Load += (s, e) => Charger();
        }

        private CommandeResume Selection => grille.CurrentRow?.DataBoundItem as CommandeResume;

        private void Charger()
        {
            try { grille.DataSource = controller.GetDemandesAnnulation(); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Accepter()
        {
            CommandeResume c = Selection;
            if (c == null) return;

            if (!Ui.Confirmer(this, "Accepter l'annulation de la commande n° " + c.NumeroCommande + " ?\n\n" +
                                    "La préparation et la livraison sont suspendues. La commande sera annulée " +
                                    "(et le stock réintégré) dès que le responsable stock aura confirmé la remise en rayon."))
                return;

            try
            {
                controller.AccepterAnnulation(c.NumeroCommande);
                Ui.Info(this, "Annulation acceptée : le responsable stock doit confirmer la remise en rayon.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Charger();
        }

        private void Refuser()
        {
            CommandeResume c = Selection;
            if (c == null) return;

            string motif = Composants.DemanderTexte(this, "Refuser l'annulation de la commande n° " + c.NumeroCommande,
                "Motif du refus (obligatoire, visible par le client) :", true);
            if (string.IsNullOrWhiteSpace(motif)) return;

            try
            {
                controller.RefuserAnnulation(c.NumeroCommande, motif);
                Ui.Info(this, "Demande refusée : la commande n° " + c.NumeroCommande + " reprend son cours.");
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
