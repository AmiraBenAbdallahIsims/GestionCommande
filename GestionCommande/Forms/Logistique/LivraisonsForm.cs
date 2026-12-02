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
    /// RESPONSABLE_LOGISTIQUE : commandes prêtes à planifier (affectation d'un livreur)
    /// et suivi des livraisons (réaffectation, retours après échec, historique).
    /// Bon de livraison : émis automatiquement à la planification ; le bouton « Bon de
    /// livraison » l'émet pour une livraison antérieure qui n'en a pas, sinon l'ouvre.
    /// </summary>
    public class LivraisonsForm : Form
    {
        private readonly LivraisonController controller = new LivraisonController();
        private readonly DataGridView pretes = Ui.CreerGrille();
        private readonly DataGridView suivi = Ui.CreerGrille();
        private readonly ComboBox cmbStatut = new ComboBox();
        private readonly bool peutPlanifier = Autorisation.Peut(Permission.LivraisonsPlanifier);

        public LivraisonsForm()
        {
            Text = "Livraisons";
            BackColor = Theme.Fond;

            // --- Commandes prêtes
            pretes.Dock = DockStyle.Fill;
            Ui.Colonne(pretes, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(pretes, "Client", "Client", 190);
            Ui.Colonne(pretes, "AdresseLivraison", "Adresse de livraison", 260);
            Ui.Colonne(pretes, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(pretes, "LibelleLivraison", "Dernière livraison", 140);
            Composants.EtatVide(pretes, "Aucune commande prête à livrer.");

            var haut = new Panel { Dock = DockStyle.Top, Height = 250 };
            haut.Controls.Add(pretes);
            if (peutPlanifier)
                haut.Controls.Add(Composants.BarreActions(Composants.Bouton("Planifier la livraison…", (s, e) => Planifier(), 190)));
            haut.Controls.Add(new Label { Text = "Commandes prêtes à livrer", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            // --- Suivi
            suivi.Dock = DockStyle.Fill;
            Ui.Colonne(suivi, "IdLivraison", "N° liv.", 65, null, true);
            Ui.Colonne(suivi, "NumeroCommande", "Commande", 80, null, true);
            Ui.Colonne(suivi, "DatePlanifiee", "Date prévue", 100, "dd/MM/yyyy");
            Ui.Colonne(suivi, "Client", "Client", 170);
            Ui.Colonne(suivi, "Livreur", "Livreur", 150);
            Ui.Colonne(suivi, "LibelleStatut", "Statut", 100);
            Ui.Colonne(suivi, "NumeroBon", "Bon de livraison", 120);
            Ui.Colonne(suivi, "Commentaire", "Commentaire", 240);
            suivi.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && suivi.Columns[e.ColumnIndex].Name == "LibelleStatut" &&
                    suivi.Rows[e.RowIndex].DataBoundItem is LivraisonResume l)
                    e.CellStyle.ForeColor = Theme.CouleurLivraison(l.Statut);
            };
            Composants.EtatVide(suivi, "Aucune livraison.");

            cmbStatut.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatut.Width = 160;
            cmbStatut.Items.Add("Tous les statuts");
            foreach (string st in StatutLivraison.Tous) cmbStatut.Items.Add(StatutLivraison.Libelle(st));
            cmbStatut.SelectedIndex = 0;
            cmbStatut.SelectedIndexChanged += (s, e) => Charger();

            var boutons = new List<Button>();
            if (peutPlanifier)
            {
                boutons.Add(Composants.Bouton("Réaffecter…", (s, e) => Reaffecter(), 120));
                var retour = Composants.Bouton("Enregistrer un retour…", (s, e) => Retour(), 180);
                Theme.BoutonDanger(retour); // opération sensible : annule la commande
                boutons.Add(retour);
            }
            boutons.Add(Composants.Bouton("Bon de livraison", (s, e) => BonLivraison(), 140));
            boutons.Add(Composants.Bouton("Historique", (s, e) => Historique(), 110));
            boutons.Add(Composants.Bouton("Actualiser", (s, e) => Charger(), 110));
            var actions = Composants.BarreActions(boutons.ToArray());
            cmbStatut.Margin = new Padding(16, 6, 0, 0);
            actions.Controls.Add(cmbStatut);

            var bas = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 12, 0, 0) };
            bas.Controls.Add(suivi);
            bas.Controls.Add(actions);
            bas.Controls.Add(new Label { Text = "Suivi des livraisons", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            Controls.Add(bas);
            Controls.Add(haut);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                if (peutPlanifier)
                    pretes.DataSource = controller.GetCommandesPretes();
                string statut = cmbStatut.SelectedIndex <= 0 ? null : StatutLivraison.Tous[cmbStatut.SelectedIndex - 1];
                suivi.DataSource = controller.GetLivraisons(null, null, statut)
                    .OrderByDescending(l => l.DatePlanifiee).ThenByDescending(l => l.IdLivraison).ToList();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Planifier()
        {
            if (!(pretes.CurrentRow?.DataBoundItem is CommandeResume c)) return;

            using (var d = new PlanificationDialog(controller.GetLivreurs(), c.AdresseLivraison, DateTime.Today, null))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int idLivraison = controller.Planifier(c.NumeroCommande, d.IdLivreur, d.DatePrevue, d.Adresse);
                    int? idBon = new BonLivraisonController().GetIdParLivraison(idLivraison);
                    Ui.Info(this, "Livraison de la commande n° " + c.NumeroCommande + " planifiée le " +
                                  d.DatePrevue.ToString("dd/MM/yyyy") + ".\nLe bon de livraison a été émis : " +
                                  "le livreur peut le consulter et l'imprimer avant son départ.");
                    if (idBon.HasValue && Ui.Confirmer(this, "Afficher le bon de livraison maintenant ?"))
                        BonLivraisonDetailForm.Ouvrir(this, idBon.Value);
                }
                catch (Exception ex) { Ui.Erreur(this, "Planification impossible", ex); }
            }
            Charger();
        }

        private void Reaffecter()
        {
            if (!(suivi.CurrentRow?.DataBoundItem is LivraisonResume l)) return;

            using (var d = new PlanificationDialog(controller.GetLivreurs(), null, l.DatePlanifiee < DateTime.Today ? DateTime.Today : l.DatePlanifiee, l.IdLivreur))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    controller.Reaffecter(l.IdLivraison, d.IdLivreur, d.DatePrevue);
                    Ui.Info(this, "Livraison n° " + l.IdLivraison + " réaffectée.");
                }
                catch (Exception ex) { Ui.Erreur(this, "Réaffectation impossible", ex); }
            }
            Charger();
        }

        private void Retour()
        {
            if (!(suivi.CurrentRow?.DataBoundItem is LivraisonResume l)) return;

            string motif = Composants.DemanderTexte(this, "Retour de marchandise — livraison n° " + l.IdLivraison,
                "La commande sera annulée et le stock réintégré. Motif (obligatoire) :", true);
            if (motif == null) return;

            try
            {
                controller.EnregistrerRetour(l.IdLivraison, motif);
                Ui.Info(this, "Retour enregistré : stock réintégré, commande annulée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Retour impossible", ex); }
            Charger();
        }

        /// <summary>Ouvre le bon de la livraison choisie, ou l'émet s'il n'existe pas encore.</summary>
        private void BonLivraison()
        {
            if (!(suivi.CurrentRow?.DataBoundItem is LivraisonResume l)) return;

            try
            {
                if (l.IdBonLivraison.HasValue)
                {
                    BonLivraisonDetailForm.Ouvrir(this, l.IdBonLivraison.Value);
                    return;
                }

                if (!peutPlanifier)
                {
                    Ui.Info(this, "Aucun bon de livraison n'a été émis pour la livraison n° " + l.IdLivraison + ".");
                    return;
                }

                if (!Ui.Confirmer(this, "Aucun bon n'existe pour la livraison n° " + l.IdLivraison +
                                        ".\nGénérer le bon de livraison maintenant ?"))
                    return;

                int idBon = new BonLivraisonController().Generer(l.IdLivraison);
                Charger();
                BonLivraisonDetailForm.Ouvrir(this, idBon);
            }
            catch (Exception ex) { Ui.Erreur(this, "Bon de livraison indisponible", ex); }
        }

        private void Historique()
        {
            if (!(suivi.CurrentRow?.DataBoundItem is LivraisonResume l)) return;
            try
            {
                var lignes = controller.GetHistorique(l.IdLivraison).Select(h =>
                    h.DateChangement.ToString("dd/MM/yyyy HH:mm") + "  " +
                    (h.AncienStatut == null ? "" : StatutLivraison.Libelle(h.AncienStatut) + " → ") +
                    StatutLivraison.Libelle(h.NouveauStatut) + "  (" + h.Utilisateur.Prenom + " " + h.Utilisateur.Nom + ")" +
                    (string.IsNullOrEmpty(h.Commentaire) ? "" : "\n      " + h.Commentaire));
                MessageBox.Show(this, string.Join("\n", lignes), "Historique — livraison n° " + l.IdLivraison,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { Ui.Erreur(this, "Historique indisponible", ex); }
        }
    }

    /// <summary>Choix du livreur, de la date et (à la création) de l'adresse.</summary>
    internal class PlanificationDialog : Form
    {
        private readonly ComboBox cmbLivreur = new ComboBox();
        private readonly DateTimePicker dtp = new DateTimePicker();
        private readonly TextBox txtAdresse = new TextBox();

        public int IdLivreur => (int)cmbLivreur.SelectedValue;
        public DateTime DatePrevue => dtp.Value.Date;
        public string Adresse => txtAdresse.Text;

        public PlanificationDialog(List<UtilisateurResume> livreurs, string adresse, DateTime date, int? livreurActuel)
        {
            Text = adresse == null ? "Réaffecter la livraison" : "Planifier la livraison";
            ClientSize = new Size(460, adresse == null ? 190 : 250);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            Controls.Add(new Label { Text = "Livreur", Location = new Point(16, 16), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            cmbLivreur.SetBounds(16, 38, 428, 28);
            cmbLivreur.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLivreur.DisplayMember = "NomComplet";
            cmbLivreur.ValueMember = "IdUtilisateur";
            cmbLivreur.DataSource = livreurs;
            if (livreurActuel.HasValue) cmbLivreur.SelectedValue = livreurActuel.Value;
            Controls.Add(cmbLivreur);

            Controls.Add(new Label { Text = "Date prévue", Location = new Point(16, 74), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            dtp.SetBounds(16, 96, 180, 28);
            dtp.Format = DateTimePickerFormat.Short;
            dtp.MinDate = DateTime.Today;
            dtp.Value = date < DateTime.Today ? DateTime.Today : date;
            Controls.Add(dtp);

            int y = 140;
            if (adresse != null)
            {
                Controls.Add(new Label { Text = "Adresse de livraison", Location = new Point(16, 132), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                txtAdresse.SetBounds(16, 154, 428, 28);
                txtAdresse.Text = adresse;
                Controls.Add(txtAdresse);
                y = 200;
            }

            var ok = new Button { Text = "Planifier", Location = new Point(228, y), Size = new Size(104, 34) };
            var annuler = new Button { Text = "Annuler", Location = new Point(340, y), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
            Theme.BoutonPrimaire(ok);
            Theme.BoutonSecondaire(annuler);
            ok.Click += (s, e) =>
            {
                if (cmbLivreur.SelectedValue == null)
                {
                    MessageBox.Show(this, livreurs.Count == 0 ? "Aucun livreur actif : créez un compte livreur." : "Choisissez un livreur.");
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);
            Controls.Add(annuler);
            CancelButton = annuler;
        }
    }
}
