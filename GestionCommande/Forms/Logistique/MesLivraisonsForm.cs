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
    /// LIVREUR : uniquement ses livraisons affectées. Démarrer, confirmer la livraison
    /// ou signaler un échec (commentaire obligatoire).
    /// Bon de livraison : consultable et imprimable avant le départ ; à la confirmation,
    /// le livreur saisit le nom du réceptionnaire qui a signé le bon (sauf si le client
    /// a déjà confirmé électroniquement).
    /// </summary>
    public class MesLivraisonsForm : Form
    {
        private readonly LivraisonController controller = new LivraisonController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly DataGridView articles = Ui.CreerGrille();
        private readonly CheckBox chkTerminees = new CheckBox();

        public MesLivraisonsForm()
        {
            Text = "Mes livraisons";
            BackColor = Theme.Fond;

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "DatePlanifiee", "Date prévue", 100, "dd/MM/yyyy");
            Ui.Colonne(grille, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(grille, "Client", "Client", 170);
            Ui.Colonne(grille, "TelephoneClient", "Téléphone", 110);
            Ui.Colonne(grille, "AdresseLivraison", "Adresse", 280);
            Ui.Colonne(grille, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(grille, "LibelleStatut", "Statut", 100);
            Ui.Colonne(grille, "NumeroBon", "Bon de livraison", 120);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "LibelleStatut" &&
                    grille.Rows[e.RowIndex].DataBoundItem is LivraisonResume l)
                    e.CellStyle.ForeColor = Theme.CouleurLivraison(l.Statut);
            };
            grille.SelectionChanged += (s, e) => AfficherArticles();
            Composants.EtatVide(grille, "Aucune livraison à effectuer.");

            articles.Dock = DockStyle.Bottom;
            articles.Height = 160;
            Ui.Colonne(articles, "Designation", "Article", 320);
            Ui.Colonne(articles, "Quantite", "Quantité", 90, "N0", true);

            chkTerminees.Text = "Afficher aussi les livraisons terminées";
            chkTerminees.AutoSize = true;
            chkTerminees.Margin = new Padding(16, 8, 0, 0);
            chkTerminees.CheckedChanged += (s, e) => Charger();

            var actions = Composants.BarreActions(
                Composants.Bouton("Bon de livraison", (s, e) => OuvrirBon(), 140),
                Composants.Bouton("Démarrer", (s, e) => Executer("demarrer"), 110),
                Composants.Bouton("Confirmer la livraison", (s, e) => Executer("confirmer"), 180),
                Composants.Bouton("Signaler un échec…", (s, e) => Executer("echec"), 160),
                Composants.Bouton("Actualiser", (s, e) => Charger(), 110));
            actions.Controls.Add(chkTerminees);

            Controls.Add(grille);
            Controls.Add(actions);
            Controls.Add(new Label { Text = "Articles à remettre", Font = Theme.PoliceSousTitre, Dock = DockStyle.Bottom, Height = 32, TextAlign = ContentAlignment.BottomLeft });
            Controls.Add(articles);
            Load += (s, e) => Charger();
        }

        private LivraisonResume Selection => grille.CurrentRow?.DataBoundItem as LivraisonResume;

        private void Charger()
        {
            try
            {
                var liste = controller.GetLivraisons(null, null, null);
                if (!chkTerminees.Checked)
                    liste = liste.Where(l => l.Statut == StatutLivraison.Planifiee || l.Statut == StatutLivraison.EnCours).ToList();
                grille.DataSource = liste;
                AfficherArticles();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void AfficherArticles()
        {
            LivraisonResume l = Selection;
            if (l == null) { articles.DataSource = null; return; }
            try { articles.DataSource = controller.GetArticlesALivrer(l.IdLivraison); }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void OuvrirBon()
        {
            LivraisonResume l = Selection;
            if (l == null) return;
            if (!l.IdBonLivraison.HasValue)
            {
                Ui.Info(this, "Aucun bon n'a encore été émis pour cette livraison : contactez la logistique.");
                return;
            }
            BonLivraisonDetailForm.Ouvrir(this, l.IdBonLivraison.Value);
        }

        /// <summary>
        /// Confirmation : saisie du réceptionnaire si le bon n'est pas encore réceptionné ;
        /// simple commentaire si le client a confirmé électroniquement ou s'il n'y a pas de bon.
        /// </summary>
        /// <returns>Faux si l'utilisateur a annulé.</returns>
        private bool Confirmer(LivraisonResume l)
        {
            BonLivraison bon = l.IdBonLivraison.HasValue
                ? new BonLivraisonController().GetParId(l.IdBonLivraison.Value)
                : null;

            if (bon != null && !bon.EstReceptionne)
            {
                using (var d = new ReceptionDialog(bon.NumeroBon, l.Client))
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    controller.ConfirmerAvecReception(l.IdLivraison, d.NomRecepteur, d.Commentaire);
                }
                Ui.Info(this, "Livraison confirmée. Bon " + bon.NumeroBon + " signé par le réceptionnaire.");
                return true;
            }

            string texte = bon != null
                ? "Le client a déjà confirmé la réception du bon " + bon.NumeroBon + ". Commentaire (facultatif) :"
                : "Livraison effectuée chez " + l.Client + ". Commentaire (facultatif) :";
            string remarque = Composants.DemanderTexte(this, "Confirmer la livraison", texte, false);
            if (remarque == null) return false;
            controller.Confirmer(l.IdLivraison, remarque);
            Ui.Info(this, "Livraison confirmée.");
            return true;
        }

        private void Executer(string action)
        {
            LivraisonResume l = Selection;
            if (l == null) return;

            try
            {
                switch (action)
                {
                    case "demarrer":
                        controller.Demarrer(l.IdLivraison);
                        break;
                    case "confirmer":
                        if (!Confirmer(l)) return;
                        break;
                    case "echec":
                        string raison = Composants.DemanderTexte(this, "Signaler un échec",
                            "Raison de l'échec (obligatoire) : client absent, adresse introuvable…", true);
                        if (raison == null) return;
                        controller.SignalerEchec(l.IdLivraison, raison);
                        Ui.Info(this, "Échec enregistré : la logistique va replanifier la livraison.");
                        break;
                }
            }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Charger();
        }
    }
}
