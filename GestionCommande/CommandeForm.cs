using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models.Dto;
using Models;
using Views;

namespace GestionCommande
{
    public class CommandeForm : Form
    {
        private Client clientSelectionne;
        private Article articleSelectionne;

        private readonly BindingList<LigneCommande> lignes =
            new BindingList<LigneCommande>();

        private TextBox txtClient;
        private TextBox txtAdresse;
        private TextBox txtArticle;
        private Label lblDisponibilite;   // « Disponible » / « Stock épuisé » devant l'article choisi
        private Button btnAjouter;
        private NumericUpDown numQuantite;
        private readonly NumericUpDown numRemise = new NumericUpDown();
        private DataGridView grille;
        private Label lblTotal;

        // Mode CLIENT : commande pour lui-même uniquement, sans remise.
        private readonly bool modeClient =
            Session.EstConnecte && Session.Utilisateur.CodeRole == CodesRole.Client;
        private Client ficheClient;

        public CommandeForm()
        {
            ConstruireInterface();

            if (modeClient)
                Load += (s, e) => ChargerFicheClient();
        }

        /// <summary>Mode client : le client est imposé et son adresse proposée.</summary>
        private void ChargerFicheClient()
        {
            try
            {
                ficheClient = new ClientController().GetMaFiche();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Chargement de votre fiche client impossible", ex);
            }

            if (ficheClient == null)
            {
                MessageBox.Show(this,
                    "Votre compte n'est pas encore relié à une fiche client.\n" +
                    "Contactez notre service commercial pour pouvoir commander.",
                    "Commande impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Close();
                return;
            }

            clientSelectionne = ficheClient;
            txtClient.Text = ficheClient.NomComplet;
            txtAdresse.Text = ficheClient.Adresse;
        }

        private void ConstruireInterface()
        {
            Text = modeClient ? "Nouvelle commande" : "Gestion des commandes";
            Size = new Size(900, 650);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(800, 550);

            Label titre = new Label
            {
                Text = "NOUVELLE COMMANDE",
                Font = new Font("Arial", 18, FontStyle.Bold),
                Location = new Point(20, 15),
                AutoSize = true
            };

            Controls.Add(titre);

            // Client
            AjouterLabel("Client :", 25, 75);

            txtClient = new TextBox
            {
                Location = new Point(150, 72),
                Width = 350,
                ReadOnly = true
            };

            Controls.Add(txtClient);

            if (!modeClient)
                AjouterBouton(
                    "Choisir client", 515, 70, 130,
                    BtnChoisirClient_Click);

            if (Autorisation.Peut(Permission.ClientsGerer))
                AjouterBouton(
                    "Gérer clients", 655, 70, 150,
                    BtnGererClients_Click);

            // Adresse de livraison
            AjouterLabel("Adresse livraison :", 25, 120);

            txtAdresse = new TextBox
            {
                Location = new Point(150, 117),
                Width = 350
            };

            Controls.Add(txtAdresse);

            // Article
            AjouterLabel("Article :", 25, 165);

            txtArticle = new TextBox
            {
                Location = new Point(150, 162),
                Width = 240,
                ReadOnly = true
            };

            Controls.Add(txtArticle);

            lblDisponibilite = new Label
            {
                Location = new Point(398, 165),
                Size = new Size(110, 20),
                Font = new Font("Segoe UI Semibold", 9f),
                Visible = false
            };

            Controls.Add(lblDisponibilite);

            AjouterBouton(
                "Choisir article", 515, 160, 130,
                BtnChoisirArticle_Click);

            if (Autorisation.Peut(Permission.ProduitsGerer))
                AjouterBouton(
                    "Gérer articles", 655, 160, 150,
                    BtnGererArticles_Click);

            // Quantité
            AjouterLabel("Quantité :", 25, 210);

            numQuantite = new NumericUpDown
            {
                Location = new Point(150, 207),
                Minimum = 1,
                Maximum = 100000,
                Value = 1,
                Width = 100
            };

            Controls.Add(numQuantite);

            btnAjouter = AjouterBouton(
                "Ajouter à la commande", 280, 203, 220,
                BtnAjouterLigne_Click);

            // Remise commerciale (%) : au-delà du seuil, la commande passe en validation manuelle.
            // Un client ne peut pas appliquer de remise : champ masqué (valeur 0).
            numRemise.SetBounds(610, 207, 80, 25);
            numRemise.DecimalPlaces = 2;
            numRemise.Maximum = 100;
            numRemise.ValueChanged += (s, e) => CalculerTotal();
            if (!modeClient)
            {
                AjouterLabel("Remise (%) :", 520, 210);
                Controls.Add(numRemise);
            }

            // Tableau des articles commandés
            grille = new DataGridView
            {
                Location = new Point(25, 255),
                Size = new Size(830, 250),
                Anchor = AnchorStyles.Top |
                         AnchorStyles.Bottom |
                         AnchorStyles.Left |
                         AnchorStyles.Right,
                ReadOnly = true,
                AllowUserToAddRows = false,
                MultiSelect = false,
                SelectionMode =
                    DataGridViewSelectionMode.FullRowSelect,
                // Colonnes explicites : l'entité EF LigneCommande contient aussi
                // NumeroCommande, qui n'a pas de sens avant l'enregistrement.
                AutoGenerateColumns = false
            };

            Ui.Colonne(grille, "CodeArticle", "Code", 80);
            Ui.Colonne(grille, "Designation", "Désignation", 330);
            Ui.Colonne(grille, "PrixUnitaire", "Prix unitaire HT", 140, "N2", true);
            Ui.Colonne(grille, "Quantite", "Quantité", 100, "N0", true);
            Ui.Colonne(grille, "SousTotal", "Sous-total HT", 150, "N2", true);
            grille.DataSource = lignes;

            Controls.Add(grille);

            // Total
            lblTotal = new Label
            {
                Text = "Total : 0,00 DT",
                Font = new Font("Segoe UI Semibold", 12f),
                AutoSize = true,
                Location = new Point(25, 516),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            Controls.Add(lblTotal);

            // Recalculer le total lors d'un ajout ou d'une suppression
            lignes.ListChanged += (s, e) => CalculerTotal();

            // Boutons du bas
            // Ancrés en bas comme la grille et le total : ils suivent la taille de la
            // fenêtre au lieu d'être recouverts par le total.
            AjouterBouton(
                "Supprimer ligne", 25, 555, 150,
                BtnSupprimerLigne_Click).Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            AjouterBouton(
                "Enregistrer commande", 535, 555, 190,
                BtnEnregistrer_Click).Anchor = AnchorStyles.Bottom | AnchorStyles.Right;

            AjouterBouton(
                "Fermer", 735, 555, 120,
                (s, e) => Close()).Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        }

        private void AjouterLabel(string texte, int x, int y)
        {
            Controls.Add(new Label
            {
                Text = texte,
                Location = new Point(x, y),
                AutoSize = true
            });
        }

        private Button AjouterBouton(
            string texte,
            int x,
            int y,
            int largeur,
            EventHandler action)
        {
            Button bouton = new Button
            {
                Text = texte,
                Location = new Point(x, y),
                Size = new Size(largeur, 32)
            };

            bouton.Click += action;
            Controls.Add(bouton);
            return bouton;
        }

        // Choisir un client
        private void BtnChoisirClient_Click(
            object sender, EventArgs e)
        {
            using (SelectionClientForm form =
                   new SelectionClientForm())
            {
                Theme.Appliquer(form); // même style que le reste de l'ERP
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    clientSelectionne = form.ClientSelectionne;

                    if (clientSelectionne != null)
                    {
                        txtClient.Text =
                            clientSelectionne.NomComplet;

                        // Proposer l'adresse du client par défaut
                        if (string.IsNullOrWhiteSpace(txtAdresse.Text))
                        {
                            txtAdresse.Text =
                                clientSelectionne.Adresse;
                        }
                    }
                }
            }
        }

        // Choisir un article
        private void BtnChoisirArticle_Click(
            object sender, EventArgs e)
        {
            using (SelectionArticleForm form =
                   new SelectionArticleForm())
            {
                Theme.Appliquer(form); // même style que le reste de l'ERP
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    articleSelectionne = form.ArticleSelectionne;

                    if (articleSelectionne != null)
                    {
                        txtArticle.Text =
                            articleSelectionne.Designation;
                    }

                    AfficherDisponibilite();
                }
            }
        }

        /// <summary>
        /// État du stock devant l'article choisi : « Stock épuisé » en rouge (ajout impossible)
        /// ou « Disponible » en vert. La quantité demandée est contrôlée à l'ajout.
        /// </summary>
        private void AfficherDisponibilite()
        {
            if (articleSelectionne == null)
            {
                lblDisponibilite.Visible = false;
                btnAjouter.Enabled = true;
                return;
            }

            bool epuise = articleSelectionne.StockActuel <= 0;
            lblDisponibilite.Text = epuise ? "Stock épuisé" : "Disponible";
            lblDisponibilite.ForeColor = epuise ? Theme.Danger : Theme.Succes;
            lblDisponibilite.Visible = true;
            btnAjouter.Enabled = !epuise;
        }

        // Ajouter un article à la commande
        private void BtnAjouterLigne_Click(
            object sender, EventArgs e)
        {
            if (articleSelectionne == null)
            {
                MessageBox.Show(
                    "Sélectionne d'abord un article.",
                    "Information",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            if (articleSelectionne.StockActuel <= 0)
            {
                MessageBox.Show(
                    "« " + articleSelectionne.Designation + " » est en rupture de stock.\n" +
                    "Il ne peut pas être ajouté à la commande.",
                    "Stock épuisé",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            int quantite = (int)numQuantite.Value;

            // Vérifier si cet article existe déjà dans la commande
            LigneCommande existante = lignes.FirstOrDefault(
                l => l.CodeArticle ==
                     articleSelectionne.CodeArticle);

            // Contrôle du stock disponible (le contrôleur revérifie à l'enregistrement).
            int dejaCommande = existante?.Quantite ?? 0;

            if (dejaCommande + quantite > articleSelectionne.StockActuel)
            {
                // Article disponible mais quantité insuffisante : l'utilisateur doit ajuster
                // la quantité ; le maximum encore disponible lui est proposé.
                int restant = articleSelectionne.StockActuel - dejaCommande;

                MessageBox.Show(
                    "Quantité insuffisante pour « " + articleSelectionne.Designation + " ».\n\n" +
                    "Quantité demandée : " + quantite + "\n" +
                    "Quantité disponible : " + articleSelectionne.StockActuel +
                    (dejaCommande > 0 ? "  (déjà dans la commande : " + dejaCommande + ")" : "") + "\n\n" +
                    (restant > 0
                        ? "Veuillez ajuster la quantité (au plus " + restant + ")."
                        : "Toute la quantité disponible est déjà dans la commande."),
                    "Quantité insuffisante",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                if (restant > 0)
                {
                    numQuantite.Value = restant;
                    numQuantite.Select(0, numQuantite.Text.Length);
                    numQuantite.Focus();
                }
                return;
            }

            if (existante != null)
            {
                // Augmenter la quantité de la ligne existante
                existante.Quantite += quantite;

                // BindingList ne détecte pas automatiquement
                // le changement d'une propriété ordinaire.
                grille.Refresh();
                CalculerTotal();
            }
            else
            {
                // Ajouter une nouvelle ligne
                lignes.Add(new LigneCommande
                {
                    CodeArticle = articleSelectionne.CodeArticle,
                    Designation = articleSelectionne.Designation,
                    PrixUnitaire = articleSelectionne.PrixUnitaire,
                    Quantite = quantite
                });
            }

            // Réinitialiser la sélection de l'article
            articleSelectionne = null;
            txtArticle.Clear();
            AfficherDisponibilite();
            numQuantite.Value = 1;

            CalculerTotal();
        }

        // Supprimer une ligne
        private void BtnSupprimerLigne_Click(
            object sender, EventArgs e)
        {
            if (grille.CurrentRow == null ||
                grille.CurrentRow.DataBoundItem == null)
            {
                MessageBox.Show(
                    "Sélectionne une ligne à supprimer.");
                return;
            }

            LigneCommande ligne =
                grille.CurrentRow.DataBoundItem as LigneCommande;

            if (ligne != null)
            {
                lignes.Remove(ligne);
            }

            CalculerTotal();
        }

        // Calculer le total de la commande
        private void CalculerTotal()
        {
            if (lblTotal == null)
                return;

            decimal brut = lignes.Sum(l => l.SousTotal);
            decimal net = brut * (1 - numRemise.Value / 100m);

            lblTotal.Text = numRemise.Value > 0
                ? "Total HT : " + net.ToString("N2") + " DT  (remise " + numRemise.Value.ToString("0.##") + " % sur " + brut.ToString("N2") + ")"
                : "Total HT : " + brut.ToString("N2") + " DT";
        }

        // Enregistrer la commande
        private void BtnEnregistrer_Click(
            object sender, EventArgs e)
        {
            if (clientSelectionne == null)
            {
                MessageBox.Show("Sélectionne un client.");
                return;
            }

            if (string.IsNullOrWhiteSpace(txtAdresse.Text))
            {
                MessageBox.Show(
                    "Saisis une adresse de livraison.");
                txtAdresse.Focus();
                return;
            }

            if (lignes.Count == 0)
            {
                MessageBox.Show(
                    "Ajoute au moins un article à la commande.");
                return;
            }

            try
            {
                // Contrôle automatique : validée directement, ou en attente d'un commercial.
                ResultatCommande resultat = new CommandeController().Creer(
                    clientSelectionne.CodeClient,
                    txtAdresse.Text,
                    lignes.ToList(),
                    numRemise.Value);

                if (resultat.ValideeAutomatiquement)
                {
                    string message = "Commande n° " + resultat.NumeroCommande + " enregistrée et validée automatiquement.\n" +
                                     "Le stock est réservé ; elle part en préparation.";

                    if (Autorisation.Peut(Permission.FacturesGerer))
                    {
                        if (MessageBox.Show(message + "\n\nGénérer la facture maintenant ?", "Commande validée",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                            GenererFacture(resultat.NumeroCommande);
                    }
                    else
                    {
                        MessageBox.Show(message, "Commande validée", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                else
                {
                    MessageBox.Show(
                        modeClient
                            ? "Votre commande n° " + resultat.NumeroCommande + " est enregistrée.\n\n" +
                              "Elle sera examinée par notre service commercial avant d'être confirmée."
                            : "Commande n° " + resultat.NumeroCommande + " enregistrée : elle doit être validée manuellement.\n\n" +
                              "Raison : " + string.Join(" ; ", resultat.MotifsValidation) + "\n\n" +
                              "Elle apparaît dans la file « Commandes à valider » d'un commercial (ou de l'administrateur " +
                              "si vous en êtes le créateur).",
                        "Validation requise", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                if (modeClient)
                {
                    // Retour à l'espace client, qui rafraîchit sa liste.
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }

                // Réinitialiser le formulaire
                clientSelectionne = null;
                articleSelectionne = null;
                AfficherDisponibilite();

                txtClient.Clear();
                txtArticle.Clear();
                txtAdresse.Clear();

                lignes.Clear();
                numQuantite.Value = 1;
                numRemise.Value = 0;

                CalculerTotal();
            }
            catch (Exception ex)
            {
                // Règle métier (ex. stock insuffisant) : avertissement ;
                // erreur technique : message d'erreur.
                Ui.Erreur(this, "Erreur lors de l'enregistrement", ex);
            }
        }

        // Générer et afficher la facture d'une commande
        private void GenererFacture(int numeroCommande)
        {
            try
            {
                Facture facture =
                    new FactureController().GenererDepuisCommande(numeroCommande);

                using (var impression = new FactureImpression(facture))
                {
                    impression.Apercu(this);
                }
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur lors de la facturation", ex);
            }
        }

        // Ouvrir le formulaire de gestion des clients
        private void BtnGererClients_Click(
            object sender, EventArgs e)
        {
            using (GestionClientForm form = new GestionClientForm())
            {
                form.ShowDialog(this);
            }
        }

        // Ouvrir le formulaire de gestion des articles
        private void BtnGererArticles_Click(
            object sender, EventArgs e)
        {
            using (GestionArticleForm form = new GestionArticleForm())
            {
                form.ShowDialog(this);
            }
        }
    }
}