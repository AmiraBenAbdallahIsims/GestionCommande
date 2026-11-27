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
    /// Mise en page, aperçu, impression et export PDF d'une facture.
    /// Un seul code de dessin (GDI+) sert aux trois usages :
    ///  - aperçu : PrintPreviewDialog ;
    ///  - impression : PrintDialog ;
    ///  - PDF : imprimante « Microsoft Print to PDF » (intégrée à Windows 10/11),
    ///    sans aucune bibliothèque externe.
    /// Gère la pagination (en-tête de tableau répété, totaux sur la dernière page).
    /// </summary>
    public class FactureImpression : IDisposable
    {
        private const string ImprimantePdf = "Microsoft Print to PDF";

        // Dimensions en centièmes de pouce (unité GDI+ par défaut à l'impression).
        private const int HauteurLigne = 24;
        private const int HauteurEnteteTableau = 28;
        private const int HauteurTotaux = 260;
        private const int HauteurPied = 45;
        private const int HauteurEntetePage1 = 270;
        private const int HauteurEntetePageSuivante = 50;

        private static readonly Color Accent = Color.FromArgb(31, 78, 121);
        private static readonly Color GrisClair = Color.FromArgb(242, 244, 247);
        private static readonly Color GrisTexte = Color.FromArgb(90, 90, 90);

        private readonly Facture facture;
        private readonly List<LigneFacture> lignes;
        private readonly PrintDocument document = new PrintDocument();

        private readonly Font fSociete = new Font("Arial", 15, FontStyle.Bold);
        private readonly Font fTitre = new Font("Arial", 24, FontStyle.Bold);
        private readonly Font fNormal = new Font("Arial", 9);
        private readonly Font fGras = new Font("Arial", 9, FontStyle.Bold);
        private readonly Font fPetit = new Font("Arial", 8);
        private readonly Font fTotal = new Font("Arial", 11, FontStyle.Bold);

        // Pagination : liste des (première ligne, nombre de lignes) par page.
        private List<Tuple<int, int>> pages;
        private int pageCourante;

        public FactureImpression(Facture facture)
        {
            this.facture = facture ?? throw new ArgumentNullException(nameof(facture));
            lignes = facture.LigneFactures.OrderBy(l => l.IdLigneFacture).ToList();

            document.DocumentName = facture.CodeFacture;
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
                dialogue.Text = "Aperçu - Facture " + facture.CodeFacture;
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
                dialogue.Title = "Exporter la facture en PDF";
                dialogue.Filter = "Document PDF (*.pdf)|*.pdf";
                dialogue.FileName = facture.CodeFacture + ".pdf";

                if (dialogue.ShowDialog(owner) != DialogResult.OK)
                    return null;

                return ExporterPdf(owner, dialogue.FileName) ? dialogue.FileName : null;
            }
        }

        public bool ExporterPdf(IWin32Window owner, string chemin)
        {
            var reglages = new PrinterSettings
            {
                PrinterName = ImprimantePdf,
                PrintToFile = true,
                PrintFileName = chemin
            };

            if (!reglages.IsValid)
            {
                MessageBox.Show(owner,
                    "L'imprimante « " + ImprimantePdf + " » n'est pas installée sur ce poste.\n" +
                    "Activez-la dans Paramètres Windows > Imprimantes, ou utilisez « Imprimer ».",
                    "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (File.Exists(chemin))
                File.Delete(chemin);

            document.PrinterSettings = reglages;
            document.PrintController = new StandardPrintController(); // pas de fenêtre de progression
            document.Print();
            document.PrintController = new PrintControllerWithStatusDialog(new StandardPrintController());
            document.PrinterSettings = new PrinterSettings();
            return true;
        }

        public void Dispose()
        {
            document.Dispose();
            fSociete.Dispose(); fTitre.Dispose(); fNormal.Dispose();
            fGras.Dispose(); fPetit.Dispose(); fTotal.Dispose();
        }

        // ------------------------------------------------------------------
        // Pagination
        // ------------------------------------------------------------------

        private List<Tuple<int, int>> CalculerPages(Rectangle zone)
        {
            int bas = zone.Bottom - HauteurPied;
            int capacitePage1 = Math.Max(1, (bas - (zone.Top + HauteurEntetePage1) - HauteurEnteteTableau) / HauteurLigne);
            int capaciteSuivante = Math.Max(1, (bas - (zone.Top + HauteurEntetePageSuivante) - HauteurEnteteTableau) / HauteurLigne);
            int lignesTotaux = (int)Math.Ceiling(HauteurTotaux / (double)HauteurLigne);

            var resultat = new List<Tuple<int, int>>();
            int debut = 0;

            while (true)
            {
                int capacite = resultat.Count == 0 ? capacitePage1 : capaciteSuivante;
                int restantes = lignes.Count - debut;

                // Dernière page : les lignes restantes ET les totaux tiennent.
                if (restantes + lignesTotaux <= capacite)
                {
                    resultat.Add(Tuple.Create(debut, restantes));
                    break;
                }

                // Les lignes tiennent mais pas les totaux : totaux sur une page suivante.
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
                g.DrawString("Facture " + facture.CodeFacture + " (suite)", fGras, Brushes.Black, zone.Left, zone.Top);
                y = zone.Top + HauteurEntetePageSuivante;
            }

            if (page.Item2 > 0 || pageCourante == 0)
                y = DessinerTableau(g, zone, y, page.Item1, page.Item2);

            bool dernierePage = pageCourante == pages.Count - 1;

            if (dernierePage)
                DessinerTotaux(g, zone, y + 15);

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

            // Société (gauche)
            g.DrawString(ParametresApplication.SocieteNom, fSociete, new SolidBrush(Accent), x, y);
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
            g.DrawString("FACTURE", fTitre, new SolidBrush(Accent), zone.Right, y - 4, droite);
            g.DrawString("N° " + facture.CodeFacture, fGras, Brushes.Black, zone.Right, y + 40, droite);
            g.DrawString("Date : " + facture.DateFacture.ToString("dd/MM/yyyy", Ui.Fr), fNormal, Brushes.Black, zone.Right, y + 58, droite);
            g.DrawString("Commande n° " + facture.NumeroCommande + " du " +
                         facture.DateCommande.ToString("dd/MM/yyyy", Ui.Fr), fNormal, Brushes.Black, zone.Right, y + 74, droite);

            y += 112;
            using (var trait = new Pen(Accent, 2))
                g.DrawLine(trait, zone.Left, y, zone.Right, y);

            // Blocs client / livraison
            y += 14;
            int largeurBloc = (zone.Width - 20) / 2;

            DessinerBloc(g, new Rectangle(zone.Left, y, largeurBloc, 120), "FACTURÉ À", new[]
            {
                facture.NomCompletClient,
                facture.AdresseClient,
                "Tél. : " + facture.TelephoneClient,
                facture.EmailClient,
                "Code client : " + facture.CodeClient
            });

            DessinerBloc(g, new Rectangle(zone.Left + largeurBloc + 20, y, largeurBloc, 120), "LIVRÉ À", new[]
            {
                facture.NomCompletClient,
                facture.AdresseLivraison
            });

            return zone.Top + HauteurEntetePage1;
        }

        private void DessinerBloc(Graphics g, Rectangle r, string titre, IEnumerable<string> lignesTexte)
        {
            using (var fond = new SolidBrush(GrisClair))
                g.FillRectangle(fond, r);

            g.DrawString(titre, fPetit, new SolidBrush(Accent), r.Left + 10, r.Top + 8);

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

        /// <summary>Colonnes du tableau : (titre, part de la largeur, aligné à droite).</summary>
        private static readonly Tuple<string, float, bool>[] Colonnes =
        {
            Tuple.Create("Réf.", 0.08f, false),
            Tuple.Create("Désignation", 0.38f, false),
            Tuple.Create("Qté", 0.08f, true),
            Tuple.Create("P.U. HT", 0.14f, true),
            Tuple.Create("TVA", 0.10f, true),
            Tuple.Create("Montant HT", 0.22f, true)
        };

        private int DessinerTableau(Graphics g, Rectangle zone, int y, int debut, int nombre)
        {
            float[] xs = new float[Colonnes.Length + 1];
            xs[0] = zone.Left;
            for (int i = 0; i < Colonnes.Length; i++)
                xs[i + 1] = xs[i] + Colonnes[i].Item2 * zone.Width;

            // En-tête
            using (var fond = new SolidBrush(Accent))
                g.FillRectangle(fond, zone.Left, y, zone.Width, HauteurEnteteTableau);

            for (int i = 0; i < Colonnes.Length; i++)
                Cellule(g, Colonnes[i].Item1, fGras, Brushes.White, xs[i], xs[i + 1], y, HauteurEnteteTableau, Colonnes[i].Item3);

            y += HauteurEnteteTableau;

            // Lignes
            for (int n = 0; n < nombre; n++)
            {
                LigneFacture l = lignes[debut + n];

                if (n % 2 == 1)
                    using (var fond = new SolidBrush(GrisClair))
                        g.FillRectangle(fond, zone.Left, y, zone.Width, HauteurLigne);

                string[] valeurs =
                {
                    l.CodeArticle.ToString(),
                    l.Designation,
                    l.Quantite.ToString("N0", Ui.Fr),
                    l.PrixUnitaireHT.ToString("N3", Ui.Fr),
                    l.TauxTVA.ToString("0.##", Ui.Fr) + " %",
                    l.MontantHT.ToString("N3", Ui.Fr)
                };

                for (int i = 0; i < Colonnes.Length; i++)
                    Cellule(g, valeurs[i], fNormal, Brushes.Black, xs[i], xs[i + 1], y, HauteurLigne, Colonnes[i].Item3);

                y += HauteurLigne;
            }

            using (var trait = new Pen(Color.FromArgb(200, 200, 200)))
                g.DrawLine(trait, zone.Left, y, zone.Right, y);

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

        private void DessinerTotaux(Graphics g, Rectangle zone, int y)
        {
            int largeur = 330;
            int x = zone.Right - largeur;
            var droite = new StringFormat { Alignment = StringAlignment.Far };

            void Ligne(string libelle, decimal montant, Font police)
            {
                g.DrawString(libelle, police, Brushes.Black, x, y);
                g.DrawString(montant.ToString("N3", Ui.Fr) + " DT", police, Brushes.Black, zone.Right, y, droite);
                y += 20;
            }

            if (facture.MontantRemise > 0)
            {
                Ligne("Total brut HT", facture.TotalHT + facture.MontantRemise, fNormal);
                Ligne("Remise " + facture.RemisePourcent.ToString("0.##", Ui.Fr) + " %", -facture.MontantRemise, fNormal);
                Ligne("Total net HT", facture.TotalHT, fGras);
            }
            else
            {
                Ligne("Total HT", facture.TotalHT, fNormal);
            }

            // Détail de la TVA par taux
            foreach (var groupe in lignes.GroupBy(l => l.TauxTVA).OrderBy(gr => gr.Key))
            {
                string libelle = "TVA " + groupe.Key.ToString("0.##", Ui.Fr) + " % sur " +
                                 groupe.Sum(l => l.MontantTTC - l.MontantTVA).ToString("N3", Ui.Fr);
                g.DrawString(libelle, fPetit, new SolidBrush(GrisTexte), x + 10, y + 1);
                g.DrawString(groupe.Sum(l => l.MontantTVA).ToString("N3", Ui.Fr) + " DT", fPetit,
                             new SolidBrush(GrisTexte), zone.Right, y + 1, droite);
                y += 17;
            }

            Ligne("Total TVA", facture.TotalTVA, fNormal);
            Ligne("Timbre fiscal", facture.TimbreFiscal, fNormal);

            y += 6;
            using (var fond = new SolidBrush(Accent))
                g.FillRectangle(fond, x - 10, y, largeur + 10, 32);

            g.DrawString("NET À PAYER TTC", fTotal, Brushes.White, x, y + 7);
            g.DrawString(facture.TotalTTC.ToString("N3", Ui.Fr) + " DT", fTotal, Brushes.White, zone.Right - 6, y + 7, droite);
        }

        private void DessinerPied(Graphics g, Rectangle zone, int numero, int total)
        {
            int y = zone.Bottom - 30;

            using (var trait = new Pen(Color.FromArgb(200, 200, 200)))
                g.DrawLine(trait, zone.Left, y, zone.Right, y);

            g.DrawString(ParametresApplication.SocieteNom + " — Merci pour votre confiance.",
                         fPetit, new SolidBrush(GrisTexte), zone.Left, y + 6);
            g.DrawString("Page " + numero + " / " + total, fPetit, new SolidBrush(GrisTexte),
                         zone.Right, y + 6, new StringFormat { Alignment = StringAlignment.Far });
        }
    }
}
