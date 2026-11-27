
using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    public class GestionClientForm : Form
    {
        private readonly ClientController controller = new ClientController();
        private readonly DataGridView grille = new DataGridView();

        private readonly TextBox txtNom = new TextBox();
        private readonly TextBox txtPrenom = new TextBox();
        private readonly TextBox txtAdresse = new TextBox();
        private readonly TextBox txtTelephone = new TextBox();
        private readonly TextBox txtEmail = new TextBox();

        private int codeSelectionne = 0;

        public GestionClientForm()
        {
            Text = "Gestion des clients";
            Size = new Size(900, 650);
            StartPosition = FormStartPosition.CenterParent;

            AjouterLabel("Nom :", 20, 20);
            txtNom.SetBounds(150, 17, 250, 25);
            Controls.Add(txtNom);

            AjouterLabel("Prénom :", 20, 60);
            txtPrenom.SetBounds(150, 57, 250, 25);
            Controls.Add(txtPrenom);

            AjouterLabel("Adresse :", 20, 100);
            txtAdresse.SetBounds(150, 97, 250, 25);
            Controls.Add(txtAdresse);

            AjouterLabel("Téléphone :", 450, 20);
            txtTelephone.SetBounds(570, 17, 250, 25);
            Controls.Add(txtTelephone);

            AjouterLabel("Email :", 450, 60);
            txtEmail.SetBounds(570, 57, 250, 25);
            Controls.Add(txtEmail);

            AjouterBouton("Ajouter", 20, 145, AjouterClient);
            AjouterBouton("Modifier", 145, 145, ModifierClient);
            AjouterBouton("Supprimer", 270, 145, SupprimerClient);
            AjouterBouton("Vider", 395, 145, (s, e) => ViderChamps());

            grille.SetBounds(20, 195, 840, 390);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                            AnchorStyles.Left | AnchorStyles.Right;
            grille.ReadOnly = true;
            grille.AllowUserToAddRows = false;
            grille.MultiSelect = false;
            grille.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = true;
            grille.CellClick += Grille_CellClick;
            Controls.Add(grille);

            ChargerClients();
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
            string texte, int x, int y, EventHandler action)
        {
            Button b = new Button
            {
                Text = texte,
                Location = new Point(x, y),
                Size = new Size(110, 32)
            };

            b.Click += action;
            Controls.Add(b);
        }

        private void ChargerClients()
        {
            try
            {
                grille.DataSource = null;
                grille.DataSource = controller.GetAll();
                grille.ClearSelection();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de chargement : " + ex.Message);
            }
        }

        private void Grille_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;

            Client c = grille.Rows[e.RowIndex].DataBoundItem as Client;

            if (c == null)
                return;

            codeSelectionne = c.CodeClient;
            txtNom.Text = c.Nom;
            txtPrenom.Text = c.Prenom;
            txtAdresse.Text = c.Adresse;
            txtTelephone.Text = c.Telephone;
            txtEmail.Text = c.Email;
        }

        private Client LireClient()
        {
            if (string.IsNullOrWhiteSpace(txtNom.Text) ||
                string.IsNullOrWhiteSpace(txtPrenom.Text) ||
                string.IsNullOrWhiteSpace(txtAdresse.Text) ||
                string.IsNullOrWhiteSpace(txtTelephone.Text) ||
                string.IsNullOrWhiteSpace(txtEmail.Text))
            {
                throw new Exception("Tous les champs sont obligatoires.");
            }

            return new Client
            {
                CodeClient = codeSelectionne,
                Nom = txtNom.Text.Trim(),
                Prenom = txtPrenom.Text.Trim(),
                Adresse = txtAdresse.Text.Trim(),
                Telephone = txtTelephone.Text.Trim(),
                Email = txtEmail.Text.Trim()
            };
        }

        private void AjouterClient(object sender, EventArgs e)
        {
            try
            {
                Client c = LireClient();
                controller.Ajouter(c);

                MessageBox.Show("Client ajouté avec succès.");
                ViderChamps();
                ChargerClients();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur d'ajout : " + ex.Message);
            }
        }

        private void ModifierClient(object sender, EventArgs e)
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un client dans le tableau.");
                return;
            }

            try
            {
                controller.Modifier(LireClient());

                MessageBox.Show("Client modifié avec succès.");
                ViderChamps();
                ChargerClients();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Erreur de modification : " + ex.Message);
            }
        }

        private void SupprimerClient(object sender, EventArgs e)
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un client dans le tableau.");
                return;
            }

            DialogResult resultat = MessageBox.Show(
                "Voulez-vous vraiment supprimer ce client ?",
                "Confirmation",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (resultat != DialogResult.Yes)
                return;

            try
            {
                controller.Supprimer(codeSelectionne);

                MessageBox.Show("Client supprimé avec succès.");
                ViderChamps();
                ChargerClients();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Impossible de supprimer ce client. Il est peut-être lié à une commande.\n" +
                    ex.Message);
            }
        }

        private void ViderChamps()
        {
            codeSelectionne = 0;
            txtNom.Clear();
            txtPrenom.Clear();
            txtAdresse.Clear();
            txtTelephone.Clear();
            txtEmail.Clear();
            grille.ClearSelection();
        }
    }
}
