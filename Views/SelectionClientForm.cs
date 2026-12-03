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
            // Colonnes explicites : la génération automatique affichait aussi les
            // identifiants techniques et les objets liés (commandes, factures...).
            grille.AutoGenerateColumns = false;
            grille.AllowUserToAddRows = false;
            grille.RowHeadersVisible = false;
            Colonne("CodeClient", "Code", 60);
            Colonne("Nom", "Nom", 150);
            Colonne("Prenom", "Prénom", 150);
            Colonne("Telephone", "Téléphone", 110);
            Colonne("Email", "Email", 200);

            btnChoisir.Text = "Choisir ce client";
            btnChoisir.Dock = DockStyle.Bottom;
            btnChoisir.Height = 45;
            btnChoisir.Click += (s, e) => Choisir();

            grille.CellDoubleClick += (s, e) => Choisir();

            Controls.Add(grille);
            Controls.Add(btnChoisir);

            Load += ChargerClients;
        }

        /// <summary>Colonne liée à une propriété ; aDroite pour les nombres (titre aligné comme la valeur).</summary>
        private void Colonne(string propriete, string titre, int largeur, string format = null, bool aDroite = false)
        {
            var c = new DataGridViewTextBoxColumn { DataPropertyName = propriete, Name = propriete, HeaderText = titre, Width = largeur };
            if (format != null) c.DefaultCellStyle.Format = format;
            if (aDroite)
            {
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            grille.Columns.Add(c);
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