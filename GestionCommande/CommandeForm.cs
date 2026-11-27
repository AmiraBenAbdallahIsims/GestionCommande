using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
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
        private NumericUpDown numQuantite;
        private DataGridView grille;
        private Label lblTotal;

        public CommandeForm()
        {
            ConstruireInterface();
        }

        private void ConstruireInterface()
        {
            Text = "Gestion des commandes";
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

            AjouterBouton(
                "Choisir client", 515, 70, 130,
                BtnChoisirClient_Click);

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
                Width = 350,
                ReadOnly = true
            };

            Controls.Add(txtArticle);

            AjouterBouton(
                "Choisir article", 515, 160, 130,
                BtnChoisirArticle_Click);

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

            AjouterBouton(
                "Ajouter à la commande", 280, 203, 220,
                BtnAjouterLigne_Click);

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
                AutoGenerateColumns = true,
                DataSource = lignes
            };

            Controls.Add(grille);

            // Total
            lblTotal = new Label
            {
                Text = "Total : 0,00 DT",
                Font = new Font("Arial", 12, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(25, 520),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };

            Controls.Add(lblTotal);

            // Recalculer le total lors d'un ajout ou d'une suppression
            lignes.ListChanged += (s, e) => CalculerTotal();

            // Boutons du bas
            AjouterBouton(
                "Supprimer ligne", 25, 555, 150,
                BtnSupprimerLigne_Click);

            AjouterBouton(
                "Enregistrer commande", 480, 555, 190,
                BtnEnregistrer_Click);

            AjouterBouton(
                "Fermer", 690, 555, 120,
                (s, e) => Close());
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

        private void AjouterBouton(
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
        }

        // Choisir un client
        private void BtnChoisirClient_Click(
            object sender, EventArgs e)
        {
            using (SelectionClientForm form =
                   new SelectionClientForm())
            {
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
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    articleSelectionne = form.ArticleSelectionne;

                    if (articleSelectionne != null)
                    {
                        txtArticle.Text =
                            articleSelectionne.Designation;
                    }
                }
            }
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

            int quantite = (int)numQuantite.Value;

            // Vérifier si cet article existe déjà dans la commande
            LigneCommande existante = lignes.FirstOrDefault(
                l => l.CodeArticle ==
                     articleSelectionne.CodeArticle);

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

            decimal total = lignes.Sum(l => l.SousTotal);

            lblTotal.Text =
                "Total : " + total.ToString("N2") + " DT";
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
                int numero = new CommandeController().Enregistrer(
                    clientSelectionne.CodeClient,
                    txtAdresse.Text,
                    lignes.ToList());

                decimal total = lignes.Sum(l => l.SousTotal);

                MessageBox.Show(
                    "Commande enregistrée avec succès !\n" +
                    "Numéro : " + numero + "\n" +
                    "Total : " + total.ToString("N2") + " DT",
                    "Confirmation",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                // Réinitialiser le formulaire
                clientSelectionne = null;
                articleSelectionne = null;

                txtClient.Clear();
                txtArticle.Clear();
                txtAdresse.Clear();

                lignes.Clear();
                numQuantite.Value = 1;

                CalculerTotal();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur lors de l'enregistrement :\n" +
                    ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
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