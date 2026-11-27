using System;
using System.Drawing;
using System.Windows.Forms;

namespace GestionCommande
{
    /// <summary>Composants d'interface réutilisables (dialogues, cartes KPI, incorporation de pages).</summary>
    internal static class Composants
    {
        /// <summary>
        /// Incorpore un formulaire dans un conteneur (page dans la fenêtre principale
        /// ou dans un tableau de bord). Le thème est appliqué.
        /// </summary>
        public static Form Incorporer(Form page, Control conteneur)
        {
            page.TopLevel = false;
            page.FormBorderStyle = FormBorderStyle.None;
            page.Dock = DockStyle.Fill;
            RetirerTitreDouble(page);
            Theme.Appliquer(page);
            conteneur.Controls.Add(page);
            page.Show();
            return page;
        }

        /// <summary>
        /// Les écrans historiques affichent un grand titre en haut à gauche : une fois
        /// incorporés, l'en-tête de la fenêtre principale l'indique déjà. Le titre est
        /// retiré et les contrôles positionnés en absolu remontent d'autant.
        /// </summary>
        private static void RetirerTitreDouble(Form page)
        {
            Label titre = null;
            foreach (Control c in page.Controls)
                if (c is Label l && l.Font.Size >= 15 && l.Top < 45 && l.Dock == DockStyle.None)
                    titre = l;

            if (titre == null)
                return;

            int decalage = titre.Bottom + 4;
            page.Controls.Remove(titre);

            foreach (Control c in page.Controls)
                if (c.Dock == DockStyle.None && c.Top >= decalage)
                    c.Top -= decalage;
        }

        /// <summary>Demande un texte (motif, commentaire). Null si annulé.</summary>
        public static string DemanderTexte(IWin32Window owner, string titre, string libelle, bool obligatoire,
                                           string valeurInitiale = "")
        {
            using (var f = new Form())
            {
                f.Text = titre;
                f.ClientSize = new Size(460, 210);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.BackColor = Theme.Surface;
                f.Font = Theme.Police;

                f.Controls.Add(new Label { Text = libelle, Location = new Point(16, 16), Size = new Size(428, 36), ForeColor = Theme.TexteSecondaire });
                var zone = new TextBox { Location = new Point(16, 56), Size = new Size(428, 80), Multiline = true, MaxLength = 250, Text = valeurInitiale, BorderStyle = BorderStyle.FixedSingle };
                f.Controls.Add(zone);

                var ok = new Button { Text = "Valider", Location = new Point(228, 156), Size = new Size(104, 34) };
                var annuler = new Button { Text = "Annuler", Location = new Point(340, 156), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
                Theme.BoutonPrimaire(ok);
                Theme.BoutonSecondaire(annuler);
                ok.Click += (s, e) =>
                {
                    if (obligatoire && string.IsNullOrWhiteSpace(zone.Text))
                    {
                        MessageBox.Show(f, "Ce champ est obligatoire.", titre, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    f.DialogResult = DialogResult.OK;
                };
                f.Controls.Add(ok);
                f.Controls.Add(annuler);
                f.CancelButton = annuler;

                return f.ShowDialog(owner) == DialogResult.OK ? zone.Text.Trim() : null;
            }
        }

        /// <summary>Carte indicateur : libellé + valeur (couleur d'état facultative).</summary>
        public static Panel Kpi(string libelle, string valeur, Color? couleur = null, string detail = null)
        {
            var carte = new Panel { BackColor = Theme.Surface, Margin = new Padding(0, 0, 12, 0), Dock = DockStyle.Fill };
            carte.Paint += (s, e) =>
            {
                using (var pen = new Pen(Theme.Bordure))
                    e.Graphics.DrawRectangle(pen, 0, 0, carte.Width - 1, carte.Height - 1);
                using (var barre = new SolidBrush(couleur ?? Theme.Primaire))
                    e.Graphics.FillRectangle(barre, 0, 0, 4, carte.Height);
            };
            carte.Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(16, 10), AutoSize = true });
            carte.Controls.Add(new Label
            {
                Text = valeur, Font = new Font("Segoe UI Semibold", 16f),
                ForeColor = couleur ?? Theme.Texte, Location = new Point(14, 30), AutoSize = true
            });
            if (detail != null)
                carte.Controls.Add(new Label { Text = detail, ForeColor = Theme.TexteSecondaire, Font = Theme.PolicePetite, Location = new Point(16, 62), AutoSize = true });
            return carte;
        }

        /// <summary>Bande de cartes KPI réparties sur toute la largeur.</summary>
        public static TableLayoutPanel BandeKpi(params Panel[] cartes)
        {
            var bande = new TableLayoutPanel
            {
                Dock = DockStyle.Top, Height = 92, ColumnCount = cartes.Length, RowCount = 1,
                Padding = new Padding(0, 0, 0, 12), BackColor = Theme.Fond
            };
            foreach (var c in cartes)
            {
                bande.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cartes.Length));
                bande.Controls.Add(c);
            }
            return bande;
        }

        /// <summary>Barre d'actions alignée à gauche (boutons).</summary>
        public static FlowLayoutPanel BarreActions(params Button[] boutons)
        {
            var barre = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(0, 4, 0, 6), BackColor = Color.Transparent };
            foreach (var b in boutons)
            {
                b.Height = 34;
                b.Margin = new Padding(0, 0, 8, 0);
                barre.Controls.Add(b);
            }
            return barre;
        }

        public static Button Bouton(string texte, EventHandler action, int largeur = 150)
        {
            var b = new Button { Text = texte, Width = largeur, Height = 34 };
            b.Click += action;
            return b;
        }

        /// <summary>Message affiché dans une grille vide.</summary>
        public static void EtatVide(DataGridView grille, string message)
        {
            grille.Paint += (s, e) =>
            {
                if (grille.Rows.Count > 0) return;
                TextRenderer.DrawText(e.Graphics, message, Theme.Police,
                    new Rectangle(0, grille.ColumnHeadersHeight, grille.Width, grille.Height - grille.ColumnHeadersHeight),
                    Theme.TexteSecondaire, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }
    }
}
