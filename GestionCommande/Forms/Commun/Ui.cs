using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using Controllers.Exceptions;

namespace GestionCommande
{
    /// <summary>
    /// Petits utilitaires d'interface partagés par les nouveaux formulaires
    /// (messages d'erreur, grilles en lecture seule, mise en forme).
    /// </summary>
    internal static class Ui
    {
        /// <summary>
        /// Culture française avec une espace insécable classique comme séparateur
        /// de milliers : l'espace fine (U+202F) de Windows n'est pas affichée par
        /// toutes les polices des DataGridView (« 1935,000 » au lieu de « 1 935,000 »).
        /// </summary>
        public static readonly CultureInfo Fr = CreerCultureFr();

        private static CultureInfo CreerCultureFr()
        {
            var culture = (CultureInfo)new CultureInfo("fr-FR").Clone();
            culture.NumberFormat.NumberGroupSeparator = " ";
            culture.NumberFormat.CurrencyGroupSeparator = " ";
            return culture;
        }

        public static readonly Font Titre = new Font("Arial", 18, FontStyle.Bold);
        public static readonly Color FondAlerte = Color.FromArgb(253, 226, 226);
        public static readonly Color TexteAlerte = Color.FromArgb(160, 30, 30);
        public static readonly Color TexteSucces = Color.FromArgb(20, 110, 50);

        /// <summary>
        /// Affiche une erreur : avertissement pour une règle métier,
        /// erreur technique sinon.
        /// </summary>
        public static void Erreur(IWin32Window owner, string contexte, Exception ex)
        {
            // Point unique d'affichage des erreurs (voir Controllers/Exceptions).
            if (ex is AccesRefuseException)
                MessageBox.Show(owner, ex.Message, "Accès refusé", MessageBoxButtons.OK, MessageBoxIcon.Stop);
            else if (ex is BusinessException) // règle métier : message prévu pour l'utilisateur
                MessageBox.Show(owner, ex.Message, "Opération impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            else // panne technique (base inaccessible, bug...)
                MessageBox.Show(owner, contexte + " :\n" + ex.Message, "Erreur", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        public static void Info(IWin32Window owner, string message)
        {
            MessageBox.Show(owner, message, "Information",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public static bool Confirmer(IWin32Window owner, string message)
        {
            return MessageBox.Show(owner, message, "Confirmation",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        public static Label CreerTitre(string texte)
        {
            return new Label
            {
                Text = texte,
                Font = Titre,
                Location = new Point(20, 15),
                AutoSize = true
            };
        }

        /// <summary>Grille en lecture seule, colonnes définies explicitement.</summary>
        public static DataGridView CreerGrille()
        {
            var grille = new DataGridView
            {
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoGenerateColumns = false,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            grille.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 248, 250);
            return grille;
        }

        /// <summary>Ajoute une colonne liée à une propriété.</summary>
        public static DataGridViewTextBoxColumn Colonne(
            DataGridView grille, string propriete, string titre, int largeur,
            string format = null, bool aDroite = false)
        {
            var colonne = new DataGridViewTextBoxColumn
            {
                DataPropertyName = propriete,
                Name = propriete,
                HeaderText = titre,
                Width = largeur,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            if (format != null)
            {
                colonne.DefaultCellStyle.Format = format;
                colonne.DefaultCellStyle.FormatProvider = Fr;
            }

            if (aDroite)
            {
                // Valeur et titre alignés du même côté : le chiffre reste sous son titre.
                colonne.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                colonne.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
            }

            grille.Columns.Add(colonne);
            return colonne;
        }

        public static Button CreerBouton(string texte, int x, int y, int largeur, EventHandler action)
        {
            var bouton = new Button
            {
                Text = texte,
                Location = new Point(x, y),
                Size = new Size(largeur, 32)
            };

            bouton.Click += action;
            return bouton;
        }

        public static Label CreerLabel(string texte, int x, int y)
        {
            return new Label { Text = texte, Location = new Point(x, y + 4), AutoSize = true };
        }

        public static string Montant(decimal montant)
        {
            return montant.ToString("N3", Fr) + " DT";
        }
    }
}
