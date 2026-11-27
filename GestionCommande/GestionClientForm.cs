
using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Controllers.Exceptions;
using Controllers.Securite;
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
        private readonly TextBox txtRecherche = new TextBox();
        private readonly bool peutGerer = Autorisation.Peut(Permission.ClientsGerer);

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

            AjouterBouton("Ajouter", 20, 145, AjouterClient).Visible = peutGerer;
            AjouterBouton("Modifier", 145, 145, ModifierClient).Visible = peutGerer;
            AjouterBouton("Supprimer", 270, 145, SupprimerClient).Visible = peutGerer;
            AjouterBouton("Vider", 395, 145, (s, e) => ViderChamps()).Visible = peutGerer;

            // Recherche (nom, prénom, email, téléphone)
            AjouterLabel("Rechercher :", 450, 100);
            txtRecherche.SetBounds(570, 97, 250, 25);
            txtRecherche.TextChanged += (s, e) => ChargerClients();
            Controls.Add(txtRecherche);

            var historique = AjouterBouton("Commandes du client", 520, 145, (s, e) => HistoriqueCommandes());
            historique.Width = 170;
            historique.Visible = Autorisation.Peut(Permission.CommandesConsulter);
            var lier = AjouterBouton("Relier un compte…", 700, 145, (s, e) => LierCompte());
            lier.Width = 160;
            lier.Visible = peutGerer;

            foreach (var t in new[] { txtNom, txtPrenom, txtAdresse, txtTelephone, txtEmail })
                t.ReadOnly = !peutGerer;

            grille.SetBounds(20, 195, 840, 390);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom |
                            AnchorStyles.Left | AnchorStyles.Right;
            grille.ReadOnly = true;
            grille.AllowUserToAddRows = false;
            grille.MultiSelect = false;
            grille.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grille.AutoGenerateColumns = false;
            grille.RowHeadersVisible = false;
            Ui.Colonne(grille, "CodeClient", "Code", 60);
            Ui.Colonne(grille, "Nom", "Nom", 140);
            Ui.Colonne(grille, "Prenom", "Prénom", 140);
            Ui.Colonne(grille, "Email", "Email", 200);
            Ui.Colonne(grille, "Telephone", "Téléphone", 110);
            Ui.Colonne(grille, "Adresse", "Adresse", 200);
            var compte = Ui.Colonne(grille, "UtilisateurId", "Compte", 80);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex] == compte)
                {
                    e.Value = e.Value == null ? "" : "Relié";
                    e.FormattingApplied = true;
                }
            };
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

        private Button AjouterBouton(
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
            return b;
        }

        private void ChargerClients()
        {
            try
            {
                grille.DataSource = null;
                grille.DataSource = controller.Rechercher(txtRecherche.Text);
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
                throw new DonneeInvalideException("Tous les champs sont obligatoires.");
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

        /// <summary>Historique des commandes du client sélectionné.</summary>
        private void HistoriqueCommandes()
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un client dans le tableau.");
                return;
            }

            try
            {
                var commandes = new CommandeController().GetCommandes(null, null, null, codeSelectionne);
                if (commandes.Count == 0)
                {
                    MessageBox.Show(this, "Ce client n'a encore passé aucune commande.", "Commandes du client");
                    return;
                }

                string texte = string.Join("\n", commandes.Select(c =>
                    "n° " + c.NumeroCommande + "   " + c.DateCommande.ToString("dd/MM/yyyy") + "   " +
                    c.LibelleStatut + "   " + Ui.Montant(c.TotalHT) +
                    (c.CodeFacture != null ? "   (" + c.CodeFacture + ")" : "")));
                MessageBox.Show(this, texte + "\n\nTotal : " + Ui.Montant(commandes.Sum(c => c.TotalHT)),
                    "Commandes du client (" + commandes.Count + ")", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Chargement impossible", ex);
            }
        }

        /// <summary>Relie la fiche à un compte CLIENT inscrit (après vérification de son identité).</summary>
        private void LierCompte()
        {
            if (codeSelectionne == 0)
            {
                MessageBox.Show("Sélectionne un client dans le tableau.");
                return;
            }

            string email = Composants.DemanderTexte(this, "Relier un compte client",
                "Email du compte client inscrit à relier à cette fiche (vérifiez l'identité du client) :", true, txtEmail.Text);
            if (email == null) return;

            try
            {
                controller.LierCompte(codeSelectionne, email);
                Ui.Info(this, "Compte relié : le client voit désormais ses commandes et factures.");
                ChargerClients();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Liaison impossible", ex);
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
