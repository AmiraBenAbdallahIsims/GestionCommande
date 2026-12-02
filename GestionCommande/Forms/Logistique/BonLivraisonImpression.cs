using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Mise en page, aperçu, impression et export PDF d'un bon de livraison.
    /// Même principe que FactureImpression : un seul code de dessin GDI+ pour l'aperçu
    /// (PrintPreviewDialog), l'impression (PrintDialog) et le PDF (imprimante
    /// « Microsoft Print to PDF » de Windows, sans bibliothèque externe).
    /// Pagination : en-tête de tableau répété ; observations, réception et signatures
    /// sur la dernière page.
    /// </summary>
    public class BonLivraisonImpression : IDisposable
    {
        private const string ImprimantePdf = "Microsoft Print to PDF";

        // Dimensions en centièmes de pouce.
        private const int HauteurLigne = 24;
        private const int HauteurEnteteTableau = 28;
        private const int HauteurBasDocument = 330;   // observations + réception + signatures
        private const int HauteurPied = 45;
        private const int HauteurEntetePage1 = 280;
        private const int HauteurEntetePageSuivante = 50;

        private static readonly Color Accent = Color.FromArgb(31, 78, 121);
        private static readonly Color GrisClair = Color.FromArgb(242, 244, 247);
        private static readonly Color GrisTexte = Color.FromArgb(90, 90, 90);

        private readonly BonLivraison bon;
        private readonly List<LigneBonLivraison> lignes;
        private readonly PrintDocument document = new PrintDocument();
        private readonly Image logo;

        private readonly Font fSociete = new Font("Arial", 15, FontStyle.Bold);
        private readonly Font fTitre = new Font("Arial", 20, FontStyle.Bold);
        private readonly Font fNormal = new Font("Arial", 9);
        private readonly Font fGras = new Font("Arial", 9, FontStyle.Bold);
        private readonly Font fPetit = new Font("Arial", 8);

        private List<Tuple<int, int>> pages;
        private int pageCourante;

        /// <param name="bon">Bon complet, obtenu par BonLivraisonController.GetParId.</param>
        public BonLivraisonImpression(BonLivraison bon)
        {
            this.bon = bon ?? throw new ArgumentNullException(nameof(bon));
            lignes = bon.LigneBonLivraisons.OrderBy(l => l.IdLigne).ToList();
            logo = ChargerLogo();

            document.DocumentName = bon.NumeroBon;
            document.DefaultPageSettings.Margins = new Margins(50, 50, 50, 50);
            document.DefaultPageSettings.Landscape = false;
            document.BeginPrint += (s, e) => pageCourante = 0;
            document.PrintPage += ImprimerPage;
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        public void Apercu(IWin32Window owner)
        {
            using (var dialogue = new PrintPreviewDialog())
            {
                dialogue.Document = document;
                dialogue.Text = "Aperçu - Bon de livraison " + bon.NumeroBon;
                dialogue.Width = 950;
                dialogue.Height = 900;
                dialogue.StartPosition = FormStartPosition.CenterParent;
                dialogue.UseAntiAlias = true;
                dialogue.PrintPreviewControl.Zoom = 1.0;
                dialogue.ShowDialog(owner);
            }
        }

        public void Imprimer(IWin32Window owner)
        {
            using (var dialogue = new PrintDialog())
            {
                dialogue.Document = document;
                dialogue.UseEXDialog = true;

                if (dialogue.ShowDialog(owner) == DialogResult.OK)
                    document.Print();
            }
        }

        /// <summary>Demande l'emplacement puis génère le PDF.</summary>
        /// <returns>Le chemin du fichier créé, ou null si annulé / impossible.</returns>
        public string ExporterPdf(IWin32Window owner)
        {
            using (var dialogue = new SaveFileDialog())
            {
                dialogue.Title = "Exporter le bon de livraison en PDF";
                dialogue.Filter = "Document PDF (*.pdf)|*.pdf";
                dialogue.FileName = bon.NumeroBon + ".pdf";

                if (dialogue.ShowDialog(owner) != DialogResult.OK)
                    return null;

                var reglages = new PrinterSettings
                {
                    PrinterName = ImprimantePdf,
                    PrintToFile = true,
                    PrintFileName = dialogue.FileName
                };

                if (!reglages.IsValid)
                {
                    MessageBox.Show(owner,
                        "L'imprimante « " + ImprimantePdf + " » n'est pas installée sur ce poste.\n" +
                        "Activez-la dans Paramètres Windows > Imprimantes, ou utilisez « Imprimer ».",
                        "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return null;
                }

                if (File.Exists(dialogue.FileName))
                    File.Delete(dialogue.FileName);

                document.PrinterSettings = reglages;
                document.PrintController = new StandardPrintController();
                document.Print();
                document.PrintController = new PrintControllerWithStatusDialog(new StandardPrintController());
                document.PrinterSettings = new PrinterSettings();
                return dialogue.FileName;
            }
        }

        public void Dispose()
        {
            document.Dispose();
            logo?.Dispose();
            fSociete.Dispose(); fTitre.Dispose(); fNormal.Dispose(); fGras.Dispose(); fPetit.Dispose();
        }

        /// <summary>Logo facultatif (clé Societe.Logo) ; copié en mémoire pour ne pas verrouiller le fichier.</summary>
        private static Image ChargerLogo()
        {
            string chemin = ParametresApplication.SocieteLogo;
            if (string.IsNullOrWhiteSpace(chemin))
                return null;

            try
            {
                if (!Path.IsPathRooted(chemin))
                    chemin = Path.Combine(Application.StartupPath, chemin);
                if (!File.Exists(chemin))
                    return null;

                using (var flux = new MemoryStream(File.ReadAllBytes(chemin)))
                using (var image = Image.FromStream(flux))
                    return new Bitmap(image);
            }
            catch (Exception)
            {
                return null; // logo illisible : le document est imprimé sans logo
            }
        }

        // ------------------------------------------------------------------
        // Pagination
        // ------------------------------------------------------------------

        private List<Tuple<int, int>> CalculerPages(Rectangle zone)
        {
            int bas = zone.Bottom - HauteurPied;
            int capacitePage1 = Math.Max(1, (bas - (zone.Top + HauteurEntetePage1) - HauteurEnteteTableau) / HauteurLigne);
            int capaciteSuivante = Math.Max(1, (bas - (zone.Top + HauteurEntetePageSuivante) - HauteurEnteteTableau) / HauteurLigne);
            int lignesBas = (int)Math.Ceiling(HauteurBasDocument / (double)HauteurLigne);

            var resultat = new List<Tuple<int, int>>();
            int debut = 0;

            while (true)
            {
                int capacite = resultat.Count == 0 ? capacitePage1 : capaciteSuivante;
                int restantes = lignes.Count - debut;

                if (restantes + lignesBas <= capacite)
                {
                    resultat.Add(Tuple.Create(debut, restantes));
                    break;
                }

                int nombre = Math.Min(restantes, capacite);
                resultat.Add(Tuple.Create(debut, nombre));
                debut += nombre;

                if (debut >= lignes.Count)
                {
                    resultat.Add(Tuple.Create(debut, 0));
                    break;
                }
            }

            return resultat;
        }

        // ------------------------------------------------------------------
        // Dessin
        // ------------------------------------------------------------------

        private void ImprimerPage(object sender, PrintPageEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            Rectangle zone = e.MarginBounds;

            if (pageCourante == 0)
                pages = CalculerPages(zone);

            var page = pages[pageCourante];
            int y;

            if (pageCourante == 0)
            {
                y = DessinerEntete(g, zone);
            }
            else
            {
                g.DrawString("Bon de livraison " + bon.NumeroBon + " (suite)", fGras, Brushes.Black, zone.Left, zone.Top);
                y = zone.Top + HauteurEntetePageSuivante;
            }

            if (page.Item2 > 0 || pageCourante == 0)
                y = DessinerTableau(g, zone, y, page.Item1, page.Item2);

            bool dernierePage = pageCourante == pages.Count - 1;

            if (dernierePage)
                DessinerBas(g, zone, y + 18);

            DessinerPied(g, zone, pageCourante + 1, pages.Count);

            pageCourante++;
            e.HasMorePages = !dernierePage;

            if (!e.HasMorePages)
                pageCourante = 0;
        }

        private int DessinerEntete(Graphics g, Rectangle zone)
        {
            int x = zone.Left;
            int y = zone.Top;

            // Logo (facultatif, 70 de haut au maximum) puis société
            if (logo != null)
            {
                float echelle = Math.Min(140f / logo.Width, 70f / logo.Height);
                int l = (int)(logo.Width * echelle), h = (int)(logo.Height * echelle);
                g.DrawImage(logo, x, y, l, h);
                x += l + 14;
            }

            using (var accent = new SolidBrush(Accent))
                g.DrawString(ParametresApplication.SocieteNom, fSociete, accent, x, y);

            float ys = y + 30;
            foreach (string ligne in new[]
            {
                ParametresApplication.SocieteAdresse,
                ParametresApplication.SocieteTelephone,
                ParametresApplication.SocieteEmail,
                string.IsNullOrEmpty(ParametresApplication.SocieteMatriculeFiscal) ? ""
                    : "MF : " + ParametresApplication.SocieteMatriculeFiscal
            }.Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                g.DrawString(ligne, fNormal, Brushes.Black, x, ys);
                ys += 16;
            }

            // Titre et références (droite)
            var droite = new StringFormat { Alignment = StringAlignment.Far };
            using (var accent = new SolidBrush(Accent))
                g.DrawString("BON DE LIVRAISON", fTitre, accent, zone.Right, y - 2, droite);
            g.DrawString("N° " + bon.NumeroBon, fGras, Brushes.Black, zone.Right, y + 36, droite);
            g.DrawString("Émis le " + bon.DateEmission.ToString("dd/MM/yyyy HH:mm", Ui.Fr), fNormal, Brushes.Black, zone.Right, y + 54, droite);
            g.DrawString("Commande n° " + bon.NumeroCommande, fNormal, Brushes.Black, zone.Right, y + 70, droite);
            g.DrawString("Livraison n° " + bon.IdLivraison + " prévue le " +
                         bon.DatePlanifiee.ToString("dd/MM/yyyy", Ui.Fr), fNormal, Brushes.Black, zone.Right, y + 86, droite);

            y += 116;
            using (var trait = new Pen(Accent, 2))
                g.DrawLine(trait, zone.Left, y, zone.Right, y);

            // Blocs client / livraison
            y += 14;
            int largeurBloc = (zone.Width - 20) / 2;

            DessinerBloc(g, new Rectangle(zone.Left, y, largeurBloc, 120), "CLIENT — LIVRÉ À", new[]
            {
                bon.NomClient,
                bon.AdresseLivraison,
                string.IsNullOrEmpty(bon.TelephoneClient) ? "" : "Tél. : " + bon.TelephoneClient
            });

            DessinerBloc(g, new Rectangle(zone.Left + largeurBloc + 20, y, largeurBloc, 120), "LIVRAISON", new[]
            {
                "Livreur : " + bon.NomLivreur,
                "Date prévue : " + bon.DatePlanifiee.ToString("dd/MM/yyyy", Ui.Fr),
                "Statut du bon : " + bon.LibelleStatut,
                "Articles : " + lignes.Sum(l => l.QuantitePrevue).ToString("N0", Ui.Fr)
            });

            return zone.Top + HauteurEntetePage1;
        }

        private void DessinerBloc(Graphics g, Rectangle r, string titre, IEnumerable<string> lignesTexte)
        {
            using (var fond = new SolidBrush(GrisClair))
                g.FillRectangle(fond, r);
            using (var accent = new SolidBrush(Accent))
                g.DrawString(titre, fPetit, accent, r.Left + 10, r.Top + 8);

            float y = r.Top + 26;
            bool premiere = true;
            foreach (string ligne in lignesTexte)
            {
                var zoneTexte = new RectangleF(r.Left + 10, y, r.Width - 20, 18);
                g.DrawString(ligne ?? "", premiere ? fGras : fNormal, Brushes.Black, zoneTexte,
                    new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                y += 17;
                premiere = false;
            }
        }

        /// <summary>Colonnes : (titre, part de la largeur, aligné à droite).</summary>
        private static readonly Tuple<string, float, bool>[] Colonnes =
        {
            Tuple.Create("Réf.", 0.10f, false),
            Tuple.Create("Désignation", 0.54f, false),
            Tuple.Create("Qté prévue", 0.18f, true),
            Tuple.Create("Qté livrée", 0.18f, true)
        };

        private int DessinerTableau(Graphics g, Rectangle zone, int y, int debut, int nombre)
        {
            float[] xs = new float[Colonnes.Length + 1];
            xs[0] = zone.Left;
            for (int i = 0; i < Colonnes.Length; i++)
                xs[i + 1] = xs[i] + Colonnes[i].Item2 * zone.Width;

            using (var fond = new SolidBrush(Accent))
                g.FillRectangle(fond, zone.Left, y, zone.Width, HauteurEnteteTableau);

            for (int i = 0; i < Colonnes.Length; i++)
                Cellule(g, Colonnes[i].Item1, fGras, Brushes.White, xs[i], xs[i + 1], y, HauteurEnteteTableau, Colonnes[i].Item3);

            y += HauteurEnteteTableau;

            for (int n = 0; n < nombre; n++)
            {
                LigneBonLivraison l = lignes[debut + n];

                if (n % 2 == 1)
                    using (var fond = new SolidBrush(GrisClair))
                        g.FillRectangle(fond, zone.Left, y, zone.Width, HauteurLigne);

                string[] valeurs =
                {
                    l.CodeArticle.ToString(),
                    l.Designation,
                    l.QuantitePrevue.ToString("N0", Ui.Fr),
                    // Vide tant que la réception n'est pas confirmée : à compléter à la main sur le papier.
                    l.QuantiteLivree.HasValue ? l.QuantiteLivree.Value.ToString("N0", Ui.Fr) : ""
                };

                for (int i = 0; i < Colonnes.Length; i++)
                    Cellule(g, valeurs[i], fNormal, Brushes.Black, xs[i], xs[i + 1], y, HauteurLigne, Colonnes[i].Item3);

                using (var trait = new Pen(Color.FromArgb(225, 225, 225)))
                    g.DrawLine(trait, zone.Left, y + HauteurLigne, zone.Right, y + HauteurLigne);

                y += HauteurLigne;
            }

            return y;
        }

        private void Cellule(Graphics g, string texte, Font police, Brush pinceau,
                             float x1, float x2, int y, int hauteur, bool aDroite)
        {
            var format = new StringFormat
            {
                Alignment = aDroite ? StringAlignment.Far : StringAlignment.Near,
                LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap
            };

            g.DrawString(texte, police, pinceau, new RectangleF(x1 + 6, y, x2 - x1 - 12, hauteur), format);
        }

        /// <summary>Observations, informations de réception et zones de signature.</summary>
        private void DessinerBas(Graphics g, Rectangle zone, int y)
        {
            using (var accent = new SolidBrush(Accent))
            using (var gris = new SolidBrush(GrisTexte))
            using (var cadre = new Pen(Color.FromArgb(190, 190, 190)))
            {
                // Observations
                g.DrawString("OBSERVATIONS", fPetit, accent, zone.Left, y);
                var rObs = new Rectangle(zone.Left, y + 16, zone.Width, 60);
                g.DrawRectangle(cadre, rObs);
                if (!string.IsNullOrWhiteSpace(bon.CommentaireReception))
                    g.DrawString(bon.CommentaireReception, fNormal, Brushes.Black,
                        new RectangleF(rObs.Left + 8, rObs.Top + 6, rObs.Width - 16, rObs.Height - 10));

                // Réception
                y = rObs.Bottom + 14;
                g.DrawString("RÉCEPTION", fPetit, accent, zone.Left, y);
                y += 18;
                string reception = bon.EstReceptionne
                    ? "Reçu le " + bon.DateReception.Value.ToString("dd/MM/yyyy à HH:mm", Ui.Fr) + " par " +
                      bon.NomRecepteur + " (" + bon.LibelleMode.ToLowerInvariant() + ")"
                    : "Date de réception : ____ / ____ / ________      Nom du réceptionnaire : ______________________________";
                g.DrawString(reception, fNormal, Brushes.Black, zone.Left, y);

                // Signatures
                y += 30;
                int largeur = (zone.Width - 30) / 2;
                var rLivreur = new Rectangle(zone.Left, y, largeur, 120);
                var rClient = new Rectangle(zone.Left + largeur + 30, y, largeur, 120);

                g.DrawRectangle(cadre, rLivreur);
                g.DrawRectangle(cadre, rClient);
                g.DrawString("SIGNATURE DU LIVREUR", fPetit, accent, rLivreur.Left + 8, rLivreur.Top + 6);
                g.DrawString(bon.NomLivreur, fNormal, Brushes.Black, rLivreur.Left + 8, rLivreur.Top + 22);
                g.DrawString("SIGNATURE DU CLIENT / RÉCEPTIONNAIRE", fPetit, accent, rClient.Left + 8, rClient.Top + 6);

                if (bon.EstReceptionne && bon.ModeConfirmation == ModeConfirmationBon.Electronique)
                    g.DrawString("Réception confirmée électroniquement\npar " + bon.NomRecepteur + " le " +
                                 bon.DateReception.Value.ToString("dd/MM/yyyy HH:mm", Ui.Fr),
                                 fNormal, Brushes.Black, rClient.Left + 8, rClient.Top + 26);
                else
                    g.DrawString("Précédée de la mention « Reçu conforme »", fPetit, gris, rClient.Left + 8, rClient.Bottom - 18);
            }
        }

        private void DessinerPied(Graphics g, Rectangle zone, int numero, int total)
        {
            int y = zone.Bottom - 30;

            using (var trait = new Pen(Color.FromArgb(200, 200, 200)))
                g.DrawLine(trait, zone.Left, y, zone.Right, y);

            using (var gris = new SolidBrush(GrisTexte))
            {
                g.DrawString(ParametresApplication.SocieteNom + " — Bon de livraison " + bon.NumeroBon +
                             " (à conserver comme justificatif de livraison)", fPetit, gris, zone.Left, y + 6);
                g.DrawString("Page " + numero + " / " + total, fPetit, gris,
                             zone.Right, y + 6, new StringFormat { Alignment = StringAlignment.Far });
            }
        }
    }
}
