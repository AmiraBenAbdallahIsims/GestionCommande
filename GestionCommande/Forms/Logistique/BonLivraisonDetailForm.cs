using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Détail d'un bon de livraison (tous les rôles autorisés) : en-tête, articles,
    /// réception ; aperçu, impression et PDF. Le CLIENT peut y confirmer
    /// électroniquement la réception d'un bon émis. Les droits sont vérifiés
    /// par BonLivraisonController (périmètre livreur / client).
    /// </summary>
    public class BonLivraisonDetailForm : Form
    {
        private readonly int idBonLivraison;
        private readonly BonLivraisonController controller = new BonLivraisonController();

        /// <summary>Vrai si la réception a été confirmée depuis cette fenêtre.</summary>
        public bool Modifie { get; private set; }

        public BonLivraisonDetailForm(int idBonLivraison)
        {
            this.idBonLivraison = idBonLivraison;
            Size = new Size(900, 620);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;
            Font = Theme.Police;
            Padding = new Padding(16);
            Construire();
        }

        private void Construire()
        {
            Controls.Clear();

            BonLivraison bon;
            try
            {
                bon = controller.GetParId(idBonLivraison);
            }
            catch (Exception ex)
            {
                Text = "Bon de livraison";
                Load += (s, e) => { Ui.Erreur(this, "Chargement impossible", ex); Close(); };
                return;
            }

            Text = "Bon de livraison " + bon.NumeroBon;

            var entete = Theme.Carte();
            entete.Dock = DockStyle.Top;
            entete.Height = 154;
            void Info(string libelle, string valeur, int x, int y, Color? couleur = null)
            {
                entete.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(x, y), AutoSize = true });
                entete.Controls.Add(new Label { Text = string.IsNullOrEmpty(valeur) ? "—" : valeur, Font = Theme.PoliceGras, ForeColor = couleur ?? Theme.Texte, Location = new Point(x + 120, y), AutoSize = true, MaximumSize = new Size(300, 0) });
            }
            Info("N° du bon", bon.NumeroBon, 14, 14);
            Info("Émis le", bon.DateEmission.ToString("dd/MM/yyyy HH:mm"), 14, 40);
            Info("Commande", "n° " + bon.NumeroCommande, 14, 66);
            Info("Client", bon.NomClient + (string.IsNullOrEmpty(bon.TelephoneClient) ? "" : " — " + bon.TelephoneClient), 14, 92);
            Info("Adresse", bon.AdresseLivraison, 14, 118);
            Info("Statut du bon", bon.LibelleStatut, 450, 14, CouleurBon(bon.Statut));
            Info("Livraison", "n° " + bon.IdLivraison + " — " + StatutLivraison.Libelle(bon.StatutLivraison), 450, 40, Theme.CouleurLivraison(bon.StatutLivraison));
            Info("Livreur", bon.NomLivreur, 450, 66);
            Info("Date prévue", bon.DatePlanifiee.ToString("dd/MM/yyyy"), 450, 92);
            Info("Réception", bon.EstReceptionne
                ? bon.DateReception.Value.ToString("dd/MM/yyyy HH:mm") + " — " + bon.NomRecepteur + " (" + bon.LibelleMode + ")"
                : "non confirmée", 450, 118);

            var lignes = Ui.CreerGrille();
            lignes.Dock = DockStyle.Fill;
            Ui.Colonne(lignes, "CodeArticle", "Réf.", 70);
            Ui.Colonne(lignes, "Designation", "Désignation", 420);
            Ui.Colonne(lignes, "QuantitePrevue", "Qté prévue", 110, "N0", true);
            Ui.Colonne(lignes, "QuantiteLivree", "Qté livrée", 110, "N0", true);
            lignes.DataSource = bon.LigneBonLivraisons.OrderBy(l => l.IdLigne).ToList();

            var observations = new Label
            {
                Text = "Observations : " + (string.IsNullOrWhiteSpace(bon.CommentaireReception) ? "—" : bon.CommentaireReception),
                Dock = DockStyle.Bottom, Height = 30, ForeColor = Theme.TexteSecondaire, TextAlign = ContentAlignment.MiddleLeft
            };

            var boutons = new System.Collections.Generic.List<Button>
            {
                Composants.Bouton("Aperçu", (s, e) => Imprimer(bon, 0), 100),
                Composants.Bouton("Imprimer…", (s, e) => Imprimer(bon, 1), 110),
                Composants.Bouton("Exporter en PDF", (s, e) => Imprimer(bon, 2), 150)
            };

            bool clientPeutConfirmer = Autorisation.Peut(Permission.EspaceClient) &&
                bon.Statut == StatutBonLivraison.Emis &&
                (bon.StatutLivraison == StatutLivraison.Planifiee || bon.StatutLivraison == StatutLivraison.EnCours);
            if (clientPeutConfirmer)
            {
                var confirmer = Composants.Bouton("Confirmer la réception…", (s, e) => ConfirmerClient(bon), 200);
                Theme.BoutonPrimaire(confirmer);
                boutons.Insert(0, confirmer);
            }

            var actions = Composants.BarreActions(boutons.ToArray());
            actions.Dock = DockStyle.Bottom;

            var titreLignes = new Label { Text = "Articles à livrer", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.BottomLeft };

            Controls.Add(lignes);
            Controls.Add(titreLignes);
            Controls.Add(entete);
            Controls.Add(observations);
            Controls.Add(actions);
            Theme.Appliquer(this);
        }

        internal static Color CouleurBon(string statut)
        {
            switch (statut)
            {
                case StatutBonLivraison.Receptionne: return Theme.Succes;
                case StatutBonLivraison.NonLivre: return Theme.Danger;
                default: return Theme.Attention;
            }
        }

        /// <param name="mode">0 = aperçu, 1 = imprimer, 2 = PDF.</param>
        private void Imprimer(BonLivraison bon, int mode)
        {
            try
            {
                using (var impression = new BonLivraisonImpression(bon))
                {
                    if (mode == 0) impression.Apercu(this);
                    else if (mode == 1) impression.Imprimer(this);
                    else
                    {
                        string chemin = impression.ExporterPdf(this);
                        if (chemin != null) Ui.Info(this, "PDF enregistré :\n" + chemin);
                    }
                }
            }
            catch (Exception ex) { Ui.Erreur(this, "Impression impossible", ex); }
        }

        private void ConfirmerClient(BonLivraison bon)
        {
            string remarque = Composants.DemanderTexte(this, "Confirmer la réception — " + bon.NumeroBon,
                "Je confirme avoir reçu la marchandise de ce bon, complète et conforme. Remarque (facultatif) :", false);
            if (remarque == null) return;

            try
            {
                controller.ConfirmerReceptionClient(bon.IdBonLivraison, remarque);
                Modifie = true;
                Ui.Info(this, "Merci : la réception du bon " + bon.NumeroBon + " est confirmée.");
                Construire();
            }
            catch (Exception ex) { Ui.Erreur(this, "Confirmation impossible", ex); }
        }

        /// <summary>Ouvre le détail du bon (raccourci utilisé par les écrans de livraison).</summary>
        internal static void Ouvrir(IWin32Window owner, int idBonLivraison)
        {
            using (var f = new BonLivraisonDetailForm(idBonLivraison))
                f.ShowDialog(owner);
        }
    }

    /// <summary>
    /// Saisie de la réception par le livreur (bon papier signé) : nom du réceptionnaire
    /// obligatoire, commentaire facultatif. La réception est complète (quantités prévues).
    /// </summary>
    internal class ReceptionDialog : Form
    {
        private readonly TextBox txtNom = new TextBox();
        private readonly TextBox txtCommentaire = new TextBox();

        public string NomRecepteur => txtNom.Text.Trim();
        public string Commentaire => txtCommentaire.Text.Trim();

        public ReceptionDialog(string numeroBon, string client)
        {
            Text = "Confirmer la livraison — " + numeroBon;
            ClientSize = new Size(460, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            Controls.Add(new Label
            {
                Text = "Livraison chez " + client + ". Toutes les quantités du bon sont considérées comme livrées.",
                Location = new Point(16, 14), Size = new Size(428, 36), ForeColor = Theme.TexteSecondaire
            });

            Controls.Add(new Label { Text = "Nom du réceptionnaire (signataire du bon) *", Location = new Point(16, 56), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            txtNom.SetBounds(16, 78, 428, 28);
            txtNom.MaxLength = 150;
            txtNom.Text = client;
            Controls.Add(txtNom);

            Controls.Add(new Label { Text = "Observations (facultatif)", Location = new Point(16, 116), AutoSize = true, ForeColor = Theme.TexteSecondaire });
            txtCommentaire.SetBounds(16, 138, 428, 90);
            txtCommentaire.Multiline = true;
            txtCommentaire.MaxLength = 500;
            txtCommentaire.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(txtCommentaire);

            var ok = new Button { Text = "Confirmer", Location = new Point(228, 248), Size = new Size(104, 34) };
            var annuler = new Button { Text = "Annuler", Location = new Point(340, 248), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
            Theme.BoutonPrimaire(ok);
            Theme.BoutonSecondaire(annuler);
            ok.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtNom.Text))
                {
                    MessageBox.Show(this, "Indiquez le nom de la personne qui a signé le bon.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            Controls.Add(ok);
            Controls.Add(annuler);
            AcceptButton = ok;
            CancelButton = annuler;
        }
    }
}
