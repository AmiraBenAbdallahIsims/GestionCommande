
using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;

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
    /// Formulaire principal de l'application : accès à tous les modules.
    /// </summary>
    public class MainForm : Form
    {
        private readonly Label lblAlerteStock = new Label();

        public MainForm()
        {
            // Configuration de la fenêtre
            this.Text = "Gestion des Commandes";
            this.Width = 760;
            this.Height = 560;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.White;

            // Titre
            Label lblTitle = new Label();
            lblTitle.Text =
                "Bienvenue dans l'application Gestion Commande";
            lblTitle.Dock = DockStyle.Top;
            lblTitle.Height = 90;
            lblTitle.TextAlign = ContentAlignment.MiddleCenter;
            lblTitle.Font = new Font(
                "Arial",
                16,
                FontStyle.Bold
            );

            // Grille de boutons : un bouton par module
            TableLayoutPanel menu = new TableLayoutPanel();
            menu.Dock = DockStyle.Fill;
            menu.ColumnCount = 2;
            menu.RowCount = 4;
            menu.Padding = new Padding(30, 0, 30, 10);
            menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int i = 0; i < 4; i++)
                menu.RowStyles.Add(new RowStyle(SizeType.Percent, 25));

            // La création d'une commande (CommandeForm) se fait depuis
            // « Liste des commandes » > « Nouvelle commande ».
            AjouterBouton(menu, "Liste des commandes", (s, e) => Ouvrir(new ListeCommandesForm()));
            AjouterBouton(menu, "Factures", (s, e) => Ouvrir(new ListeFacturesForm()));
            AjouterBouton(menu, "Gestion des clients", (s, e) => Ouvrir(new GestionClientForm()));
            AjouterBouton(menu, "Gestion des articles", (s, e) => Ouvrir(new GestionArticleForm()));
            AjouterBouton(menu, "Gestion des stocks", (s, e) => Ouvrir(new GestionStockForm()));
            AjouterBouton(menu, "Historique des stocks", (s, e) => Ouvrir(new HistoriqueStockForm()));
            Button tableauDeBord =
                AjouterBouton(menu, "Tableau de bord", (s, e) => Ouvrir(new TableauDeBordForm()));
            menu.SetColumnSpan(tableauDeBord, 2); // 7 boutons : le dernier occupe toute la ligne

            // Alerte de stock (articles sous le seuil minimum)
            lblAlerteStock.Dock = DockStyle.Bottom;
            lblAlerteStock.Height = 34;
            lblAlerteStock.TextAlign = ContentAlignment.MiddleCenter;
            lblAlerteStock.Font = new Font("Arial", 10, FontStyle.Bold);
            lblAlerteStock.ForeColor = Color.Firebrick;
            lblAlerteStock.Cursor = Cursors.Hand;
            lblAlerteStock.Click += (s, e) => Ouvrir(new GestionStockForm());

            // Ajouter les contrôles à la fenêtre
            this.Controls.Add(menu);
            this.Controls.Add(lblAlerteStock);
            this.Controls.Add(lblTitle);

            this.Shown += (s, e) => ActualiserAlerteStock();
        }

        private Button AjouterBouton(TableLayoutPanel menu, string texte, EventHandler action)
        {
            Button bouton = new Button();
            bouton.Text = texte;
            bouton.Dock = DockStyle.Fill;
            bouton.Margin = new Padding(8);
            bouton.Font = new Font("Arial", 11);
            bouton.Click += action;
            menu.Controls.Add(bouton);
            return bouton;
        }

        /// <summary>
        /// Ouvre un module en fenêtre modale puis met à jour l'alerte de stock.
        /// </summary>
        private void Ouvrir(Form form)
        {
            try
            {
                using (form)
                {
                    form.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Impossible d'ouvrir le module :\n" + ex.Message,
                    "Erreur",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }

            ActualiserAlerteStock();
        }

        private void ActualiserAlerteStock()
        {
            try
            {
                int nombre = new StockController().GetArticlesSousSeuil().Count;

                lblAlerteStock.Text = nombre == 0
                    ? ""
                    : "⚠ " + nombre + " article(s) sous le seuil minimum — cliquer pour voir le stock";
            }
            catch (Exception ex)
            {
                lblAlerteStock.Text = "⚠ Base de données inaccessible : " + ex.Message;
            }
        }
    }
}
