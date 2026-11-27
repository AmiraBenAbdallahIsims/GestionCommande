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
            g.ColumnHeadersHeight = 34;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.RowTemplate.Height = 30;
            g.DefaultCellStyle.Font = Police;
            g.DefaultCellStyle.ForeColor = Texte;
            g.DefaultCellStyle.SelectionBackColor = PrimaireClair;
            g.DefaultCellStyle.SelectionForeColor = Texte;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#fafbfc");
            g.GridColor = ColorTranslator.FromHtml("#eef1f5");
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;

            if (!g.AutoGenerateColumns && g.Columns.Count > 0 && g.Tag as string != "largeur-fixe")
            {
                foreach (DataGridViewColumn c in g.Columns)
                {
                    c.FillWeight = c.Width;
                    c.MinimumWidth = System.Math.Min(c.Width, 60);
                }
                g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            }

            // Ajouté après les gestionnaires de la page : la couleur d'état reste visible
            // sur la ligne sélectionnée.
            g.CellFormatting -= ConserverCouleurSelection;
            g.CellFormatting += ConserverCouleurSelection;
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
