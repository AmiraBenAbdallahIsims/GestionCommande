using System.Drawing;
using System.Windows.Forms;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Identité visuelle de l'ERP : une palette sobre (bleu principal, neutres,
    /// couleurs d'état réservées), la police Segoe UI et des styles de boutons /
    /// grilles. Theme.Appliquer modernise n'importe quel formulaire existant sans
    /// le réécrire.
    /// </summary>
    internal static class Theme
    {
        // Couleurs principales
        public static readonly Color Primaire = ColorTranslator.FromHtml("#257de0");
        public static readonly Color PrimaireFonce = ColorTranslator.FromHtml("#1b64be");
        public static readonly Color PrimaireClair = ColorTranslator.FromHtml("#e8f1fc");
        public static readonly Color Barre = ColorTranslator.FromHtml("#1f2937");
        public static readonly Color BarreSurvol = ColorTranslator.FromHtml("#2d3a4f");
        public static readonly Color BarreTexte = ColorTranslator.FromHtml("#cbd5e1");
        public static readonly Color Fond = ColorTranslator.FromHtml("#f5f7fa");
        public static readonly Color Surface = Color.White;
        public static readonly Color Bordure = ColorTranslator.FromHtml("#e3e7ee");
        public static readonly Color Texte = ColorTranslator.FromHtml("#191919");
        public static readonly Color TexteSecondaire = ColorTranslator.FromHtml("#666666");

        // Couleurs d'état (texte lisible sur fond blanc) — jamais utilisées pour autre chose
        public static readonly Color Succes = ColorTranslator.FromHtml("#0a7d1c");
        public static readonly Color Attention = ColorTranslator.FromHtml("#9a6700");
        public static readonly Color Danger = ColorTranslator.FromHtml("#b42318");
        public static readonly Color Neutre = ColorTranslator.FromHtml("#6b7280");
        public static readonly Color FondDanger = ColorTranslator.FromHtml("#fde8e7");
        public static readonly Color FondSucces = ColorTranslator.FromHtml("#e7f6ea");
        public static readonly Color FondAttention = ColorTranslator.FromHtml("#fff4d6");

        public static readonly Font Police = new Font("Segoe UI", 9.5f);
        public static readonly Font PoliceGras = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font PoliceTitre = new Font("Segoe UI Semibold", 17f);
        public static readonly Font PoliceSousTitre = new Font("Segoe UI Semibold", 11.5f);
        public static readonly Font PolicePetite = new Font("Segoe UI", 8.5f);

        /// <summary>Couleur du texte d'un statut de commande.</summary>
        public static Color CouleurStatut(string statut)
        {
            switch (statut)
            {
                case StatutCommande.EnAttenteValidation: return Attention;
                case StatutCommande.Livree: return Succes;
                case StatutCommande.Refusee: return Danger;
                case StatutCommande.Annulee: return Neutre;
                default: return PrimaireFonce;
            }
        }

        public static Color CouleurPaiement(string statut)
        {
            switch (statut)
            {
                case StatutPaiementFacture.Payee:
                case StatutPaiementAchat.Paye: return Succes;
                case StatutPaiementFacture.PartiellementPayee:
                case StatutPaiementAchat.PartiellementPaye: return Attention;
                default: return Danger;
            }
        }

        public static Color CouleurLivraison(string statut)
        {
            switch (statut)
            {
                case StatutLivraison.Livree: return Succes;
                case StatutLivraison.Echec: return Danger;
                case StatutLivraison.Retournee: return Neutre;
                default: return PrimaireFonce;
            }
        }

        // ------------------------------------------------------------------

        /// <summary>Applique le thème à un formulaire et à tous ses contrôles.</summary>
        public static void Appliquer(Control racine)
        {
            if (racine is Form form)
            {
                form.Font = Police;
                if (form.BackColor == SystemColors.Control || form.BackColor == Color.White)
                    form.BackColor = Fond;
            }

            foreach (Control c in racine.Controls)
                AppliquerControle(c);
        }

        private static void AppliquerControle(Control c)
        {
            switch (c)
            {
                case Button b when b.Tag as string != "style-fixe":
                    if (EstBoutonPrincipal(b.Text)) BoutonPrimaire(b); else BoutonSecondaire(b);
                    break;
                case DataGridView g:
                    Grille(g);
                    break;
                case Label l when l.Font.Size >= 15:
                    l.Font = PoliceTitre;
                    l.ForeColor = Texte;
                    break;
                case GroupBox gb:
                    gb.ForeColor = TexteSecondaire;
                    gb.BackColor = Surface;
                    break;
            }

            if (!(c is DataGridView))
                foreach (Control enfant in c.Controls)
                    AppliquerControle(enfant);
        }

        /// <summary>Les actions principales (enregistrer, valider...) sont mises en avant.</summary>
        private static bool EstBoutonPrincipal(string texte)
        {
            string t = (texte ?? "").ToLowerInvariant();
            return t.StartsWith("enregistrer") || t.StartsWith("ajouter") || t.StartsWith("valider") ||
                   t.StartsWith("se connecter") || t.StartsWith("créer") || t.StartsWith("planifier") ||
                   t.StartsWith("confirmer") || t.StartsWith("générer") || t.StartsWith("nouvelle") ||
                   t.StartsWith("nouveau");
        }

        public static void BoutonPrimaire(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Primaire;
            b.ForeColor = Color.White;
            b.FlatAppearance.MouseOverBackColor = PrimaireFonce;
            b.FlatAppearance.MouseDownBackColor = PrimaireFonce;
            b.Font = PoliceGras;
            b.Cursor = Cursors.Hand;
            b.EnabledChanged -= GriserSiInactif;
            b.EnabledChanged += GriserSiInactif;
            GriserSiInactif(b, null);
        }

        public static void BoutonSecondaire(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Bordure;
            b.BackColor = Surface;
            b.ForeColor = Texte;
            b.FlatAppearance.MouseOverBackColor = PrimaireClair;
            b.FlatAppearance.MouseDownBackColor = PrimaireClair;
            b.Font = Police;
            b.Cursor = Cursors.Hand;
        }

        public static void BoutonDanger(Button b)
        {
            BoutonSecondaire(b);
            b.ForeColor = Danger;
            b.FlatAppearance.BorderColor = ColorTranslator.FromHtml("#f3b8b4");
            b.FlatAppearance.MouseOverBackColor = FondDanger;
            b.Tag = "style-fixe";
        }

        /// <summary>Un bouton principal désactivé devient gris clair (état visuel explicite).</summary>
        private static void GriserSiInactif(object sender, System.EventArgs e)
        {
            var b = (Button)sender;
            b.BackColor = b.Enabled ? Primaire : ColorTranslator.FromHtml("#c9d3df");
        }

        public static void Grille(DataGridView g)
        {
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = Surface;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#f0f3f7");
            g.ColumnHeadersDefaultCellStyle.ForeColor = TexteSecondaire;
            g.ColumnHeadersDefaultCellStyle.Font = PoliceGras;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#f0f3f7");
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            // Un titre sur une seule ligne : la hauteur d'en-tête est fixe, un titre replié serait coupé.
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersHeight = 36;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.RowTemplate.Height = 32;
            foreach (DataGridViewRow ligne in g.Rows)
                ligne.Height = g.RowTemplate.Height;
            g.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ShowCellToolTips = true; // texte complet au survol si une cellule est trop étroite
            g.DefaultCellStyle.Font = Police;
            g.DefaultCellStyle.ForeColor = Texte;
            g.DefaultCellStyle.SelectionBackColor = PrimaireClair;
            g.DefaultCellStyle.SelectionForeColor = Texte;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#fafbfc");
            g.GridColor = ColorTranslator.FromHtml("#eef1f5");
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;

            // Le titre suit l'alignement des valeurs : un montant aligné à droite
            // apparaît sous un titre lui aussi aligné à droite.
            foreach (DataGridViewColumn c in g.Columns)
                AlignerEntete(c);

            if (!g.AutoGenerateColumns && g.Columns.Count > 0 && g.Tag as string != "largeur-fixe")
            {
                foreach (DataGridViewColumn c in g.Columns)
                {
                    c.FillWeight = c.Width;
                    c.MinimumWidth = LargeurMinimale(c, 0);
                }
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

                // Après chaque chargement, la largeur minimale suit le contenu affiché.
                g.DataBindingComplete -= AjusterLargeurs;
                g.DataBindingComplete += AjusterLargeurs;
                if (g.Rows.Count > 0) AjusterLargeurs(g, null);
            }

            // Ajouté après les gestionnaires de la page : la couleur d'état reste visible
            // sur la ligne sélectionnée.
            g.CellFormatting -= ConserverCouleurSelection;
            g.CellFormatting += ConserverCouleurSelection;

            g.CellPainting -= PeindreBadge;
            g.CellPainting += PeindreBadge;
        }

        // ------------------------------------------------------------------ grilles

        /// <summary>Largeur maximale réservée au contenu d'une colonne de texte libre (au-delà : « … » et info-bulle).</summary>
        private const int LargeurContenuMax = 280;

        private static void AlignerEntete(DataGridViewColumn c)
        {
            switch (c.DefaultCellStyle.Alignment)
            {
                case DataGridViewContentAlignment.MiddleRight:
                case DataGridViewContentAlignment.TopRight:
                case DataGridViewContentAlignment.BottomRight:
                    c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                    break;
                case DataGridViewContentAlignment.MiddleCenter:
                case DataGridViewContentAlignment.TopCenter:
                case DataGridViewContentAlignment.BottomCenter:
                    c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    break;
            }
        }

        /// <summary>Le titre entier, et le contenu jusqu'à LargeurContenuMax, doivent tenir dans la colonne.</summary>
        private static int LargeurMinimale(DataGridViewColumn c, int contenu)
        {
            int titre = TextRenderer.MeasureText(c.HeaderText ?? "", PoliceGras).Width + 12;
            int largeur = System.Math.Max(titre, System.Math.Min(contenu, LargeurContenuMax));
            return System.Math.Max(largeur, 40);
        }

        private static void AjusterLargeurs(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            var g = (DataGridView)sender;
            if (g.AutoSizeColumnsMode != DataGridViewAutoSizeColumnsMode.Fill) return;

            var mode = g.Rows.Count > 300 ? DataGridViewAutoSizeColumnMode.DisplayedCellsExceptHeader
                                          : DataGridViewAutoSizeColumnMode.AllCellsExceptHeader;
            const int marge = 4;
            var parContenu = new System.Collections.Generic.List<DataGridViewColumn>();
            int total = 0;
            foreach (DataGridViewColumn c in g.Columns)
            {
                if (!c.Visible) continue;
                int contenu = g.Rows.Count == 0 ? 0 : c.GetPreferredWidth(mode, true) + marge;
                if (EstBadge(c)) contenu += 16;
                c.MinimumWidth = LargeurMinimale(c, contenu);
                if (c.MinimumWidth == System.Math.Min(contenu, LargeurContenuMax) && c.MinimumWidth > LargeurMinimale(c, 0))
                    parContenu.Add(c);
                total += c.MinimumWidth;
            }

            // Dépassement de quelques pixels : chaque colonne dimensionnée par son contenu
            // rend au plus sa marge, ce qui évite une barre de défilement sans couper de texte.
            bool barreVerticale = false;
            foreach (Control enfant in g.Controls)
                if (enfant is VScrollBar v && v.Visible) barreVerticale = true;
            int excedent = total - (g.ClientSize.Width - (barreVerticale ? SystemInformation.VerticalScrollBarWidth : 0));
            if (excedent > 0 && excedent <= marge * parContenu.Count)
                foreach (DataGridViewColumn c in parContenu)
                {
                    if (excedent <= 0) break;
                    int retrait = System.Math.Min(marge, excedent);
                    c.MinimumWidth -= retrait;
                    excedent -= retrait;
                }

            // Une colonne bloquée à son minimum fausse la répartition du mode Fill (débordement
            // de quelques pixels) : le poids de chaque colonne couvre au moins son minimum.
            foreach (DataGridViewColumn c in g.Columns)
                if (c.Visible && c.FillWeight < c.MinimumWidth)
                    c.FillWeight = c.MinimumWidth;
        }

        // ------------------------------------------------------------------ badges de statut

        private static readonly Font PoliceBadge = new Font("Segoe UI Semibold", 8.5f);

        /// <summary>Colonnes de statut affichées en pastille colorée.</summary>
        private static bool EstBadge(DataGridViewColumn c)
        {
            string p = c.DataPropertyName ?? "";
            return p.StartsWith("LibelleStatut") || p == "LibelleLivraison" || p == "LibelleAnnulation" ||
                   (p == "Actif" && c.HeaderText == "Statut");
        }

        private static readonly System.Collections.Generic.Dictionary<string, Color> CouleursLibelles = CreerCouleursLibelles();

        private static System.Collections.Generic.Dictionary<string, Color> CreerCouleursLibelles()
        {
            var d = new System.Collections.Generic.Dictionary<string, Color>();
            foreach (string s in StatutCommande.Tous) d[StatutCommande.Libelle(s)] = CouleurStatut(s);
            foreach (string s in StatutLivraison.Tous) d[StatutLivraison.Libelle(s)] = CouleurLivraison(s);
            foreach (string s in new[] { StatutPaiementFacture.NonPayee, StatutPaiementFacture.PartiellementPayee, StatutPaiementFacture.Payee,
                                         StatutPaiementAchat.NonPaye, StatutPaiementAchat.PartiellementPaye, StatutPaiementAchat.Paye })
            {
                d[StatutPaiementFacture.Libelle(s)] = CouleurPaiement(s);
                d[StatutPaiementAchat.Libelle(s)] = CouleurPaiement(s);
            }
            d[StatutBonLivraison.Libelle(StatutBonLivraison.Emis)] = PrimaireFonce;
            d[StatutBonLivraison.Libelle(StatutBonLivraison.Receptionne)] = Succes;
            d[StatutBonLivraison.Libelle(StatutBonLivraison.NonLivre)] = Danger;
            d[StatutAnnulation.Libelle(StatutAnnulation.Demandee)] = Attention;
            d[StatutAnnulation.Libelle(StatutAnnulation.Acceptee)] = Attention;
            d[StatutAnnulation.Libelle(StatutAnnulation.Refusee)] = Neutre;
            d["Actif"] = Succes;
            d["Inactif"] = Neutre;
            d["Désactivé"] = Neutre;
            return d;
        }

        /// <summary>Couleur choisie par la page (CellFormatting) si elle existe, sinon celle du libellé.</summary>
        private static Color CouleurBadge(string libelle, Color couleurPage)
        {
            if (!couleurPage.IsEmpty && couleurPage.ToArgb() != Texte.ToArgb())
                return couleurPage;
            return CouleursLibelles.TryGetValue(libelle, out Color c) ? c : Neutre;
        }

        private static Color Melanger(Color c, Color fond, float partCouleur)
        {
            return Color.FromArgb(
                (int)(c.R * partCouleur + fond.R * (1 - partCouleur)),
                (int)(c.G * partCouleur + fond.G * (1 - partCouleur)),
                (int)(c.B * partCouleur + fond.B * (1 - partCouleur)));
        }

        private static void PeindreBadge(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var g = (DataGridView)sender;
            if (!EstBadge(g.Columns[e.ColumnIndex])) return;

            string texte = System.Convert.ToString(e.FormattedValue);
            if (string.IsNullOrWhiteSpace(texte)) return;

            bool selection = (e.State & DataGridViewElementStates.Selected) != 0;
            e.PaintBackground(e.CellBounds, selection);

            Color couleur = CouleurBadge(texte, e.CellStyle.ForeColor);
            int largeur = System.Math.Min(TextRenderer.MeasureText(texte, PoliceBadge).Width + 14, e.CellBounds.Width - 12);
            var pastille = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + (e.CellBounds.Height - 22) / 2, largeur, 22);
            DessinerPastille(e.Graphics, pastille, texte, couleur);
            e.Handled = true;
        }

        /// <summary>Pastille arrondie : fond clair de la couleur d'état, texte dans la couleur d'état.</summary>
        public static void DessinerPastille(Graphics gr, Rectangle pastille, string texte, Color couleur)
        {
            var ancien = gr.SmoothingMode;
            gr.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var chemin = Arrondi(pastille, pastille.Height / 2))
            using (var fond = new SolidBrush(Melanger(couleur, Color.White, 0.13f)))
            using (var bord = new Pen(Melanger(couleur, Color.White, 0.30f)))
            {
                gr.FillPath(fond, chemin);
                gr.DrawPath(bord, chemin);
            }
            gr.SmoothingMode = ancien;
            TextRenderer.DrawText(gr, texte, PoliceBadge, pastille, couleur,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        /// <summary>Largeur nécessaire à une pastille pour ce texte.</summary>
        public static int LargeurPastille(string texte)
        {
            return TextRenderer.MeasureText(texte ?? "", PoliceBadge).Width + 18;
        }

        public static Color Eclaircir(Color c, float partCouleur)
        {
            return Melanger(c, Color.White, partCouleur);
        }

        internal static System.Drawing.Drawing2D.GraphicsPath Arrondi(Rectangle r, int rayon)
        {
            int d = rayon * 2;
            var p = new System.Drawing.Drawing2D.GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static void ConserverCouleurSelection(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.CellStyle.ForeColor != Texte && !e.CellStyle.ForeColor.IsEmpty)
                e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }

        /// <summary>Carte blanche (fond de section) avec titre facultatif.</summary>
        public static Panel Carte(string titre = null)
        {
            var carte = new Panel { BackColor = Surface, Padding = new Padding(14, titre == null ? 12 : 40, 14, 12) };
            carte.Paint += (s, e) =>
            {
                using (var pen = new Pen(Bordure))
                    e.Graphics.DrawRectangle(pen, 0, 0, carte.Width - 1, carte.Height - 1);
                if (titre != null)
                    TextRenderer.DrawText(e.Graphics, titre, PoliceSousTitre, new Point(14, 12), Texte);
            };
            return carte;
        }
    }
}
