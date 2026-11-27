using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    /// <summary>Détail d'une commande : en-tête, lignes et historique des statuts (qui, quand, motif).</summary>
    public class CommandeDetailForm : Form
    {
        public CommandeDetailForm(int numeroCommande)
        {
            Text = "Commande n° " + numeroCommande;
            Size = new Size(900, 640);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;
            Font = Theme.Police;
            Padding = new Padding(16);

            var controller = new CommandeController();
            Commande c;
            try
            {
                c = controller.GetDetail(numeroCommande);
            }
            catch (Exception ex)
            {
                Load += (s, e) => { Ui.Erreur(this, "Chargement impossible", ex); Close(); };
                return;
            }

            decimal brut = c.LigneCommandes.Sum(l => l.SousTotal);
            decimal net = brut * (1 - c.RemisePourcent / 100m);

            var entete = Theme.Carte();
            entete.Dock = DockStyle.Top;
            entete.Height = 128;
            void Info(string libelle, string valeur, int x, int y, Color? couleur = null)
            {
                entete.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(x, y), AutoSize = true });
                entete.Controls.Add(new Label { Text = valeur ?? "—", Font = Theme.PoliceGras, ForeColor = couleur ?? Theme.Texte, Location = new Point(x + 120, y), AutoSize = true });
            }
            Info("Client", c.Client.NomComplet, 14, 14);
            Info("Statut", StatutCommande.Libelle(c.Statut), 14, 40, Theme.CouleurStatut(c.Statut));
            Info("Date", c.DateCommande.ToString("dd/MM/yyyy HH:mm"), 14, 66);
            Info("Livraison", c.AdresseLivraison, 14, 92);
            Info("Origine", c.Origine == OrigineCommande.Client ? "Client (portail)" : "Commercial", 450, 14);
            Info("Créée par", c.CreePar?.Prenom + " " + c.CreePar?.Nom, 450, 40);
            Info("Remise", c.RemisePourcent.ToString("0.##") + " %", 450, 66);
            Info("Total HT", Ui.Montant(net), 450, 92);

            if (c.Statut == StatutCommande.Refusee)
                Info("Motif du refus", c.MotifRefus, 14, 118, Theme.Danger);

            var lignes = Ui.CreerGrille();
            lignes.Dock = DockStyle.Fill;
            Ui.Colonne(lignes, "CodeArticle", "Code", 70);
            Ui.Colonne(lignes, "Designation", "Désignation", 360);
            Ui.Colonne(lignes, "PrixUnitaire", "Prix unitaire HT", 140, "N3", true);
            Ui.Colonne(lignes, "Quantite", "Quantité", 90, "N0", true);
            Ui.Colonne(lignes, "SousTotal", "Sous-total HT", 140, "N3", true);
            lignes.DataSource = c.LigneCommandes.OrderBy(l => l.CodeArticle).ToList();

            var historique = Ui.CreerGrille();
            historique.Dock = DockStyle.Bottom;
            historique.Height = 190;
            Ui.Colonne(historique, "DateChangement", "Date", 130, "dd/MM/yyyy HH:mm");
            Ui.Colonne(historique, "AncienStatut", "Ancien statut", 160);
            Ui.Colonne(historique, "NouveauStatut", "Nouveau statut", 160);
            Ui.Colonne(historique, "Utilisateur", "Par", 160);
            Ui.Colonne(historique, "Motif", "Motif", 260);
            historique.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(historique.Rows[e.RowIndex].DataBoundItem is HistoriqueStatutCommande h)) return;
                string col = historique.Columns[e.ColumnIndex].Name;
                if (col == "AncienStatut" || col == "NouveauStatut")
                {
                    e.Value = e.Value == null ? "—" : StatutCommande.Libelle((string)e.Value);
                    e.FormattingApplied = true;
                }
                else if (col == "Utilisateur")
                {
                    e.Value = h.Utilisateur == null ? "Système" : h.Utilisateur.Prenom + " " + h.Utilisateur.Nom;
                    e.FormattingApplied = true;
                }
            };
            historique.DataSource = controller.GetHistorique(numeroCommande);

            var titreHisto = new Label { Text = "Historique des statuts", Font = Theme.PoliceSousTitre, Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.BottomLeft };
            var titreLignes = new Label { Text = "Articles", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.BottomLeft };

            Controls.Add(lignes);
            Controls.Add(titreLignes);
            Controls.Add(entete);
            Controls.Add(titreHisto);
            Controls.Add(historique);
            Theme.Appliquer(this);
        }
    }
}
