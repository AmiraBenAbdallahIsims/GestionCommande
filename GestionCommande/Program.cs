
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GestionCommande
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // Lancer le formulaire principal
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Erreur application :\n" +
                    ex.Message +
                    "\n\nStack Trace :\n" +
                    ex.StackTrace,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }

    /// <summary>
    /// Formulaire principal de l'application
    /// </summary>
    public class MainForm : Form
    {
        public MainForm()
        {
            // Configuration de la fenêtre
            this.Text = "Gestion des Commandes";
            this.Width = 600;
            this.Height = 400;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.White;

            // Titre
            Label lblTitle = new Label();
            lblTitle.Text =
                "Bienvenue dans l'application Gestion Commande";
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 100;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Font = new Font(
                "Arial",
                16,
                FontStyle.Bold
            );

            // Bouton pour ouvrir CommandeForm
            Button btnCommande = new Button();
            btnCommande.Text = "Ouvrir la gestion des commandes";
            btnCommande.Dock = DockStyle.Fill;
            btnCommande.Font = new Font("Arial", 12);

            btnCommande.Click += BtnCommande_Click;

            // Ajouter les contrôles à la fenêtre
            this.Controls.Add(btnCommande);
            this.Controls.Add(lblTitle);
        }

        /// <summary>
        /// Ouvrir le formulaire des commandes
        /// </summary>
        private void BtnCommande_Click(object sender, EventArgs e)
        {
            try
            {
                using (CommandeForm cmdForm = new CommandeForm())
                {
                    cmdForm.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Impossible d'ouvrir CommandeForm :\n" +
                    ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }
}
