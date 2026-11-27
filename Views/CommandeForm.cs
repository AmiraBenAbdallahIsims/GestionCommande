using Controllers;
using Models;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;

namespace Views
{
    public class CommandeForm : Form
    {
        private Client clientChoisi;
        private Article articleChoisi;

        private readonly BindingList<LigneCommande> lignes =
            new BindingList<LigneCommande>();

        private readonly Label lblClient = new Label();
        private readonly Button btnClient = new Button();
        private readonly TextBox txtAdresse = new TextBox();
        private readonly Button btnArticle = new Button();
        private readonly NumericUpDown numQuantite = new NumericUpDown();
        private readonly Button btnAjouter = new Button();
        private readonly DataGridView grille = new DataGridView();
        private readonly Button btnSupprimer = new Button();
        private readonly Button btnEnregistrer = new Button();
        private readonly Label lblTotal = new Label();

        public CommandeForm()
        {
            Text = "Gestion des commandes";
            Width = 960;
            Height = 660;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = System.Drawing.Color.White;

            try
            {
                ConstruireInterface();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur dans ConstruireInterface: " + ex.Message);
            }
        }

        private void ConstruireInterface()
        {
            var titre = new Label
            {
                Text = "NOUVELLE COMMANDE",
                Left = 20,
                Top = 15,
                Width = 450,
                Height = 35,
                Font = new System.Drawing.Font(
                    "Segoe UI", 16, System.Drawing.FontStyle.Bold)
            };

            var lblClientTitre = new Label
            {
                Text = "Client :",
                Left = 20,
                Top = 70,
                Width = 100
            };

            lblClient.Text = "Aucun client sélectionné";
            lblClient.SetBounds(125, 70, 320, 25);

            btnClient.Text = "Choisir un client";
            btnClient.SetBounds(470, 65, 160, 32);
            btnClient.Click += BtnClient_Click;

            var lblAdresseTitre = new Label
            {
                Text = "Adresse de livraison :",
                Left = 20,
                Top = 115,
                Width = 135
            };

            txtAdresse.SetBounds(160, 110, 470, 28);

            btnArticle.Text = "Choisir un article";
            btnArticle.SetBounds(20, 160, 150, 32);
            btnArticle.Click += BtnArticle_Click;

            var lblQuantite = new Label
            {
                Text = "Quantité :",
                Left = 190,
                Top = 165,
                Width = 75
            };

            numQuantite.SetBounds(270, 160, 80, 30);
            numQuantite.Minimum = 1;
            numQuantite.Maximum = 10000;
            numQuantite.Value = 1;

            btnAjouter.Text = "Ajouter à la commande";
            btnAjouter.SetBounds(370, 160, 190, 32);
            btnAjouter.Click += BtnAjouter_Click;

            grille.SetBounds(20, 215, 900, 285);
            grille.ReadOnly = true;
            grille.AllowUserToAddRows = false;
            grille.AllowUserToDeleteRows = false;
            grille.MultiSelect = false;
            grille.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = false;

            grille.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "CodeArticle",
                HeaderText = "Code",
                Width = 75
            });

            grille.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Designation",
                HeaderText = "Désignation",
                Width = 300
            });

            grille.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "PrixUnitaire",
                HeaderText = "Prix unitaire",
                Width = 140,
                DefaultCellStyle = { Format = "N2" }
            });

            grille.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Quantite",
                HeaderText = "Quantité",
                Width = 100
            });

            grille.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "SousTotal",
                HeaderText = "Sous-total",
                Width = 150,
                DefaultCellStyle = { Format = "N2" }
            });

            grille.DataSource = lignes;

            btnSupprimer.Text = "Supprimer la ligne";
            btnSupprimer.SetBounds(20, 520, 160, 32);
            btnSupprimer.Click += BtnSupprimer_Click;

            lblTotal.Text = "Total : 0,00";
            lblTotal.SetBounds(600, 520, 300, 30);
            lblTotal.Font = new System.Drawing.Font(
                "Segoe UI", 12, System.Drawing.FontStyle.Bold);

            btnEnregistrer.Text = "Enregistrer la commande";
            btnEnregistrer.SetBounds(650, 560, 270, 40);
            btnEnregistrer.Click += BtnEnregistrer_Click;

            Controls.AddRange(new Control[]
            {
                titre, lblClientTitre, lblClient, btnClient,
                lblAdresseTitre, txtAdresse, btnArticle, lblQuantite,
                numQuantite, btnAjouter, grille, btnSupprimer,
                lblTotal, btnEnregistrer
            });
        }

        private void BtnClient_Click(object sender, EventArgs e)
        {
            try
            {
                var form = new SelectionClientForm();
                try
                {
                    if (form.ShowDialog(this) == DialogResult.OK &&
                        form.ClientSelectionne != null)
                    {
                        clientChoisi = form.ClientSelectionne;

                        lblClient.Text =
                            clientChoisi.CodeClient + " - " +
                            clientChoisi.NomComplet;

                        if (string.IsNullOrWhiteSpace(txtAdresse.Text))
                            txtAdresse.Text = clientChoisi.Adresse ?? "";
                    }
                }
                finally
                {
                    form?.Dispose();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur lors du chargement des clients :\n" + ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void BtnArticle_Click(object sender, EventArgs e)
        {
            try
            {
                var form = new SelectionArticleForm();
                try
                {
                    if (form.ShowDialog(this) == DialogResult.OK)
                    {
                        articleChoisi = form.ArticleSelectionne;

                        if (articleChoisi != null)
                            btnArticle.Text = articleChoisi.Designation;
                    }
                }
                finally
                {
                    form?.Dispose();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur lors du chargement des articles :\n" + ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void BtnAjouter_Click(object sender, EventArgs e)
        {
            if (articleChoisi == null)
            {
                MessageBox.Show("Choisis d'abord un article.");
                return;
            }

            int quantite = (int)numQuantite.Value;

            var existante = lignes.FirstOrDefault(
                l => l.CodeArticle == articleChoisi.CodeArticle);

            if (existante != null)
            {
                existante.Quantite += quantite;
                grille.Refresh();
            }
            else
            {
                lignes.Add(new LigneCommande
                {
                    CodeArticle = articleChoisi.CodeArticle,
                    Designation = articleChoisi.Designation,
                    PrixUnitaire = articleChoisi.PrixUnitaire,
                    Quantite = quantite
                });
            }

            articleChoisi = null;
            btnArticle.Text = "Choisir un article";
            numQuantite.Value = 1;

            ActualiserTotal();
        }

        private void BtnSupprimer_Click(object sender, EventArgs e)
        {
            if (grille.CurrentRow != null && grille.CurrentRow.DataBoundItem is LigneCommande ligne)
            {
                lignes.Remove(ligne);
                ActualiserTotal();
            }
            else
            {
                MessageBox.Show("Sélectionne une ligne à supprimer.");
            }
        }

        private void ActualiserTotal()
        {
            decimal total = lignes.Sum(l => l.SousTotal);
            lblTotal.Text = $"Total : {total:N2}";
        }

        private void BtnEnregistrer_Click(object sender, EventArgs e)
        {
            if (clientChoisi == null)
            {
                MessageBox.Show("Sélectionne un client.");
                return;
            }

            if (lignes.Count == 0)
            {
                MessageBox.Show("Ajoute au moins un article.");
                return;
            }

            try
            {
                var controller = new CommandeController();

                int numero = controller.Enregistrer(
                    clientChoisi.CodeClient,
                    txtAdresse.Text.Trim(),
                    lignes.ToList());

                MessageBox.Show(
                    $"Commande n° {numero} enregistrée avec succès.",
                    "Succès",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                lignes.Clear();
                clientChoisi = null;
                articleChoisi = null;

                lblClient.Text = "Aucun client sélectionné";
                btnArticle.Text = "Choisir un article";
                txtAdresse.Clear();
                ActualiserTotal();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur lors de l'enregistrement :\n" + ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
