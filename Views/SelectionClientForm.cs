using Controllers;
using Models;
using System;
using System.Windows.Forms;

namespace Views
{
    public class SelectionClientForm : Form
    {
        private readonly DataGridView grille =
            new DataGridView();

        private readonly Button btnChoisir =
            new Button();

        public Client ClientSelectionne { get; private set; }

        public SelectionClientForm()
        {
            Text = "Sélection d'un client";
            Width = 750;
            Height = 450;
            StartPosition = FormStartPosition.CenterParent;

            grille.Dock = DockStyle.Fill;
            grille.ReadOnly = true;
            grille.MultiSelect = false;
            grille.SelectionMode =
                DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = true;
            grille.AllowUserToAddRows = false;

            btnChoisir.Text = "Choisir ce client";
            btnChoisir.Dock = DockStyle.Bottom;
            btnChoisir.Height = 45;
            btnChoisir.Click += (s, e) => Choisir();

            grille.CellDoubleClick += (s, e) => Choisir();

            Controls.Add(grille);
            Controls.Add(btnChoisir);

            Load += ChargerClients;
        }

        private void ChargerClients(object sender, EventArgs e)
        {
            try
            {
                grille.DataSource =
                    new ClientController().GetAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur de chargement des clients :\n" +
                    ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void Choisir()
        {
            if (grille.CurrentRow == null ||
                grille.CurrentRow.DataBoundItem == null)
            {
                MessageBox.Show("Sélectionne un client.");
                return;
            }

            Client client =
                grille.CurrentRow.DataBoundItem as Client;

            if (client == null)
            {
                MessageBox.Show(
                    "Impossible de récupérer le client sélectionné.");
                return;
            }

            ClientSelectionne = client;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}