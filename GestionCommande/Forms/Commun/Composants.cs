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
            // AutoSize : si les boutons ne tiennent pas sur une ligne (petite fenêtre),
            // la barre s'agrandit au lieu de masquer ceux qui passent à la ligne.
            var barre = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, Height = 46, Padding = new Padding(0, 4, 0, 4), BackColor = Color.Transparent,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true
            };
            foreach (var b in boutons)
            {
                b.Height = 34;
                b.Margin = new Padding(0, 0, 8, 6);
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

        // ------------------------------------------------------------------ icônes, pastilles, en-têtes

        /// <summary>Glyphes de la police d'icônes Windows (Segoe MDL2 Assets).</summary>
        public static class Glyphe
        {
            public const string Personne = "";
            public const string Email = "";
            public const string Role = "";
            public const string Cadenas = "";
            public const string Fiche = "";
            public const string Argent = "";
            public const string Remise = "";
            public const string Stock = "";
            public const string Info = "";
            public const string Valide = "";
            public const string Erreur = "";
            public const string Horloge = "";
        }

        private static readonly bool IconesDisponibles = PoliceInstallee("Segoe MDL2 Assets");

        private static bool PoliceInstallee(string nom)
        {
            using (var polices = new System.Drawing.Text.InstalledFontCollection())
                foreach (var f in polices.Families)
                    if (f.Name == nom) return true;
            return false;
        }

        /// <summary>Icône ronde : glyphe dans la couleur donnée sur fond clair de la même couleur.</summary>
        public static Control Icone(string glyphe, Color couleur, int taille = 36)
        {
            var icone = new Panel { Size = new Size(taille, taille), BackColor = Color.Transparent, Margin = new Padding(0) };
            var police = IconesDisponibles ? new Font("Segoe MDL2 Assets", taille * 0.36f) : Theme.PoliceGras;
            icone.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var fond = new SolidBrush(Theme.Eclaircir(couleur, 0.12f)))
                    e.Graphics.FillEllipse(fond, 0, 0, taille - 1, taille - 1);
                TextRenderer.DrawText(e.Graphics, IconesDisponibles ? glyphe : "•", police,
                    new Rectangle(0, 0, taille, taille), couleur,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            icone.Disposed += (s, e) => { if (IconesDisponibles) police.Dispose(); };
            return icone;
        }

        /// <summary>Pastille d'état (même rendu que les statuts des grilles). Texte et couleur modifiables ensuite.</summary>
        public static Label Pastille(string texte, Color couleur)
        {
            var pastille = new Label { AutoSize = false, Height = 24, BackColor = Color.Transparent, Tag = couleur, Margin = new Padding(0) };
            void Redimensionner() => pastille.Width = Theme.LargeurPastille(pastille.Text);
            pastille.TextChanged += (s, e) => { Redimensionner(); pastille.Invalidate(); };
            pastille.Text = texte;
            Redimensionner();
            pastille.Paint += (s, e) =>
            {
                e.Graphics.Clear(pastille.Parent?.BackColor ?? Theme.Surface);
                if (!string.IsNullOrEmpty(pastille.Text))
                    Theme.DessinerPastille(e.Graphics, new Rectangle(0, 1, pastille.Width - 1, pastille.Height - 3),
                                           pastille.Text, (Color)pastille.Tag);
            };
            return pastille;
        }

        public static void ChangerPastille(Label pastille, string texte, Color couleur)
        {
            pastille.Tag = couleur;
            pastille.Text = texte;
            pastille.Invalidate();
        }

        /// <summary>
        /// Après un placement manuel des cartes, retire la barre de défilement devenue inutile
        /// (AutoScroll agrandit la zone mais ne la réduit pas seul). Vrai si la zone a été réinitialisée :
        /// l'appelant replace alors ses contrôles.
        /// </summary>
        public static bool AjusterDefilement(ScrollableControl zone, int basContenu)
        {
            if (basContenu > zone.ClientSize.Height || !zone.VerticalScroll.Visible)
                return false;
            zone.AutoScroll = false;
            zone.AutoScroll = true;
            return true;
        }

        /// <summary>En-tête de page : titre et courte description.</summary>
        public static Panel EnTetePage(string titre, string description)
        {
            // Description sur deux lignes au plus : elle se replie en petite fenêtre au lieu d'être coupée.
            var entete = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Color.Transparent };
            var lblDescription = new Label
            {
                Text = description, ForeColor = Theme.TexteSecondaire, Dock = DockStyle.Top,
                AutoSize = false, Height = 42, AutoEllipsis = true
            };
            var lblTitre = new Label { Text = titre, Font = Theme.PoliceSousTitre, ForeColor = Theme.Texte, Dock = DockStyle.Top, Height = 30 };
            entete.Controls.Add(lblDescription);
            entete.Controls.Add(lblTitre);
            return entete;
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
