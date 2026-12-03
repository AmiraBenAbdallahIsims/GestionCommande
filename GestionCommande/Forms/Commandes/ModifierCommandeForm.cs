using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;
using Models.Dto;
using Views;

namespace GestionCommande
{
    /// <summary>
    /// Modification d'une commande validée : client, adresse de livraison et lignes
    /// (quantité modifiable dans la grille, suppression, ajout d'un article).
    /// Rien n'est enregistré avant « Enregistrer les modifications » :
    /// CommandeController.ModifierCommande applique tout en une transaction.
    /// </summary>
    public class ModifierCommandeForm : Form
    {
        private readonly CommandeController commandeController = new CommandeController();
        private readonly int numeroCommande;

        private readonly TextBox txtClient = new TextBox();
        private readonly TextBox txtAdresse = new TextBox();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly Label lblTotal = new Label();
        private readonly NumericUpDown numRemise = new NumericUpDown();

        private readonly BindingList<LigneCommande> lignes = new BindingList<LigneCommande>();

        private int codeClient;

        // Quantité maximale autorisée par article = quantité déjà dans la commande
        // (déjà sortie du stock) + stock actuel.
        private readonly Dictionary<int, int> quantiteMax = new Dictionary<int, int>();

        public ModifierCommandeForm(int numeroCommande)
        {
            this.numeroCommande = numeroCommande;

            Text = "Modifier la commande n° " + numeroCommande;
            Size = new Size(900, 620);
            MinimumSize = new Size(800, 550);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Controls.Add(Ui.CreerTitre("MODIFIER LA COMMANDE N° " + numeroCommande));

            // En-tête
            Controls.Add(Ui.CreerLabel("Client :", 20, 70));
            txtClient.SetBounds(160, 70, 380, 25);
            txtClient.ReadOnly = true;
            Controls.Add(txtClient);
            // Un CLIENT modifie sa propre commande : client et remise imposés.
            bool modeClient = Session.EstConnecte && Session.Utilisateur.CodeRole == CodesRole.Client;

            if (!modeClient)
                Controls.Add(Ui.CreerBouton("Changer de client", 555, 67, 160, ChangerClient));

            Controls.Add(Ui.CreerLabel("Adresse de livraison :", 20, 108));
            txtAdresse.SetBounds(160, 108, 555, 25);
            txtAdresse.MaxLength = 250;
            Controls.Add(txtAdresse);

            numRemise.SetBounds(820, 108, 60, 25);
            numRemise.DecimalPlaces = 2;
            numRemise.Maximum = 100;
            numRemise.ValueChanged += (s, e) => ActualiserTotal();
            if (!modeClient)
            {
                Controls.Add(Ui.CreerLabel("Remise (%) :", 730, 108));
                Controls.Add(numRemise);
            }

            // Lignes
            Controls.Add(Ui.CreerBouton("Ajouter un article", 20, 148, 160, AjouterArticle));
            Controls.Add(Ui.CreerBouton("Supprimer la ligne", 190, 148, 160, SupprimerLigne));

            var aide = Ui.CreerLabel("Double-cliquez sur une quantité pour la modifier.", 365, 152);
            aide.ForeColor = Color.DimGray;
            Controls.Add(aide);

            grille.SetBounds(20, 190, 845, 290);
            grille.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            grille.ReadOnly = false;
            grille.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            Ui.Colonne(grille, "CodeArticle", "Code", 70).ReadOnly = true;
            Ui.Colonne(grille, "Designation", "Désignation", 300).ReadOnly = true;
            Ui.Colonne(grille, "PrixUnitaire", "Prix unitaire HT", 130, "N3", true).ReadOnly = true;
            var colQuantite = Ui.Colonne(grille, "Quantite", "Quantité ✎", 100, "N0", true);
            colQuantite.DefaultCellStyle.BackColor = Color.FromArgb(255, 252, 230);
            Ui.Colonne(grille, "SousTotal", "Sous-total HT", 130, "N3", true).ReadOnly = true;
            var colMax = Ui.Colonne(grille, "", "Quantité max.", 100, null, true);
            colMax.Name = "Max";
            colMax.ReadOnly = true;

            grille.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "Quantite")
                    grille.BeginEdit(true);
            };
            grille.CellValidating += Grille_CellValidating;
            grille.CellEndEdit += (s, e) => { grille.Refresh(); ActualiserTotal(); };
            grille.CellFormatting += Grille_CellFormatting;
            grille.DataError += (s, e) => e.Cancel = true;
            grille.DataSource = lignes;
            Controls.Add(grille);

            lblTotal.SetBounds(20, 495, 400, 25);
            lblTotal.Font = new Font("Arial", 12, FontStyle.Bold);
            lblTotal.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(lblTotal);

            var btnEnregistrer = Ui.CreerBouton("Enregistrer les modifications", 535, 530, 210, Enregistrer);
            var btnAnnuler = Ui.CreerBouton("Annuler", 755, 530, 110, (s, e) => Close());
            btnEnregistrer.Anchor = btnAnnuler.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            Controls.Add(btnEnregistrer);
            Controls.Add(btnAnnuler);

            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                Commande commande = commandeController.GetDetail(numeroCommande);

                if (commande.Statut != StatutCommande.Validee && commande.Statut != StatutCommande.EnAttenteValidation)
                {
                    MessageBox.Show(this, "Seule une commande en attente ou validée (pas encore en préparation) peut être modifiée.",
                        "Modification impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Close();
                    return;
                }

                codeClient = commande.CodeClient;
                txtClient.Text = commande.Client.NomComplet;
                txtAdresse.Text = commande.AdresseLivraison;
                numRemise.Value = commande.RemisePourcent;
                bool stockRetire = commande.Statut == StatutCommande.Validee;

                foreach (LigneCommande l in commande.LigneCommandes.OrderBy(l => l.CodeArticle))
                {
                    lignes.Add(new LigneCommande
                    {
                        CodeArticle = l.CodeArticle,
                        Designation = l.Designation,
                        PrixUnitaire = l.PrixUnitaire,
                        Quantite = l.Quantite
                    });

                    // Une commande validée a déjà retiré sa quantité du stock.
                    quantiteMax[l.CodeArticle] = (stockRetire ? l.Quantite : 0) + (l.Article?.StockActuel ?? 0);
                }

                ActualiserTotal();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement de la commande", ex);
                Close();
            }
        }

        private void ChangerClient(object sender, EventArgs e)
        {
            using (var form = new SelectionClientForm())
            {
                Theme.Appliquer(form); // même style que le reste de l'ERP
                if (form.ShowDialog(this) == DialogResult.OK && form.ClientSelectionne != null)
                {
                    codeClient = form.ClientSelectionne.CodeClient;
                    txtClient.Text = form.ClientSelectionne.NomComplet;

                    if (Ui.Confirmer(this, "Utiliser l'adresse de ce client comme adresse de livraison ?\n" +
                                           form.ClientSelectionne.Adresse))
                        txtAdresse.Text = form.ClientSelectionne.Adresse;
                }
            }
        }

        private void AjouterArticle(object sender, EventArgs e)
        {
            using (var form = new AjoutLigneCommandeForm(numeroCommande))
            {
                if (form.ShowDialog(this) != DialogResult.OK || form.ArticleChoisi == null)
                    return;

                Article article = form.ArticleChoisi;
                LigneCommande existante = lignes.FirstOrDefault(l => l.CodeArticle == article.CodeArticle);

                if (!quantiteMax.ContainsKey(article.CodeArticle))
                    quantiteMax[article.CodeArticle] = article.StockActuel;

                int nouvelleQuantite = (existante?.Quantite ?? 0) + form.Quantite;

                if (nouvelleQuantite > quantiteMax[article.CodeArticle])
                {
                    MessageBox.Show(this,
                        "Stock insuffisant pour « " + article.Designation + " ».\n" +
                        "Quantité maximale pour cette commande : " + quantiteMax[article.CodeArticle],
                        "Stock insuffisant", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                if (existante != null)
                {
                    existante.Quantite = nouvelleQuantite; // prix figé conservé
                    grille.Refresh();
                }
                else
                {
                    lignes.Add(new LigneCommande
                    {
                        CodeArticle = article.CodeArticle,
                        Designation = article.Designation,
                        PrixUnitaire = article.PrixUnitaire,
                        Quantite = form.Quantite
                    });
                }

                ActualiserTotal();
            }
        }

        private void SupprimerLigne(object sender, EventArgs e)
        {
            if (!(grille.CurrentRow?.DataBoundItem is LigneCommande ligne))
            {
                MessageBox.Show(this, "Sélectionne une ligne à supprimer.");
                return;
            }

            if (lignes.Count == 1)
            {
                MessageBox.Show(this,
                    "La commande doit contenir au moins un article.\n" +
                    "Pour la supprimer entièrement, utilisez « Annuler la commande ».",
                    "Suppression impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            lignes.Remove(ligne);
            ActualiserTotal();
        }

        /// <summary>Quantité saisie : entier &gt; 0 et dans la limite du stock.</summary>
        private void Grille_CellValidating(object sender, DataGridViewCellValidatingEventArgs e)
        {
            if (grille.Columns[e.ColumnIndex].Name != "Quantite" ||
                !(grille.Rows[e.RowIndex].DataBoundItem is LigneCommande ligne))
                return;

            string saisie = Convert.ToString(e.FormattedValue).Replace(" ", "").Replace(" ", "");

            if (!int.TryParse(saisie, out int quantite) || quantite <= 0)
            {
                MessageBox.Show(this, "La quantité doit être un nombre entier supérieur à zéro.");
                e.Cancel = true;
                return;
            }

            int max = quantiteMax.TryGetValue(ligne.CodeArticle, out int m) ? m : int.MaxValue;

            if (quantite > max)
            {
                MessageBox.Show(this,
                    "Stock insuffisant pour « " + ligne.Designation + " ».\n" +
                    "Quantité maximale pour cette commande : " + max,
                    "Stock insuffisant", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        }

        private void Grille_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || grille.Columns[e.ColumnIndex].Name != "Max" ||
                !(grille.Rows[e.RowIndex].DataBoundItem is LigneCommande ligne))
                return;

            e.Value = quantiteMax.TryGetValue(ligne.CodeArticle, out int max) ? max.ToString("N0", Ui.Fr) : "";
            e.CellStyle.ForeColor = Color.DimGray;
            e.FormattingApplied = true;
        }

        private void ActualiserTotal()
        {
            decimal brut = lignes.Sum(l => l.SousTotal);
            lblTotal.Text = "Total HT : " + Ui.Montant(brut * (1 - numRemise.Value / 100m)) +
                            (numRemise.Value > 0 ? "  (remise " + numRemise.Value.ToString("0.##") + " %)" : "");
        }

        private void Enregistrer(object sender, EventArgs e)
        {
            if (!grille.EndEdit())
                return;

            if (string.IsNullOrWhiteSpace(txtAdresse.Text))
            {
                MessageBox.Show(this, "Saisis une adresse de livraison.");
                txtAdresse.Focus();
                return;
            }

            try
            {
                ResultatCommande r = commandeController.ModifierCommande(
                    numeroCommande, codeClient, txtAdresse.Text, lignes.ToList(), numRemise.Value);

                Ui.Info(this, r.ValideeAutomatiquement
                    ? "Commande n° " + numeroCommande + " modifiée et validée : le stock a été ajusté."
                    : "Commande n° " + numeroCommande + " modifiée : elle doit être validée manuellement.\n" +
                      "Raison : " + string.Join(" ; ", r.MotifsValidation));
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur lors de l'enregistrement des modifications", ex);
            }
        }
    }
}
