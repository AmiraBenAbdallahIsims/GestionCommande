using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Controllers;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// Module Analytics : indicateurs clés + graphiques, filtrables par période.
    /// Règles de lisibilité appliquées :
    ///  - une seule mesure par graphique (pas de double axe : commandes et CA
    ///    sont dans deux graphiques distincts) ;
    ///  - couleurs catégorielles dans un ordre fixe (statut = toujours la même couleur) ;
    ///  - étiquettes visibles sur l'anneau des statuts + infobulles au survol ;
    ///  - un tableau de détail accompagne les graphiques.
    /// </summary>
    public class TableauDeBordForm : Form
    {
        // Palette validée (ordre fixe) — cf. skill dataviz, palette de référence.
        private static readonly Color Serie1 = ColorTranslator.FromHtml("#257de0"); // bleu
        private static readonly Color Serie2 = ColorTranslator.FromHtml("#f47230"); // orange
        private static readonly Color Serie3 = ColorTranslator.FromHtml("#00b894"); // aqua
        private static readonly Color Critique = ColorTranslator.FromHtml("#dc3c3d");
        private static readonly Color TextePrincipal = ColorTranslator.FromHtml("#191919");
        private static readonly Color TexteSecondaire = ColorTranslator.FromHtml("#666666");
        private static readonly Color Grille = ColorTranslator.FromHtml("#e6e6e6");
        private static readonly Color FondPage = ColorTranslator.FromHtml("#f9f9f9");

        private static readonly Font PoliceGraphique = new Font("Segoe UI", 8.5f);
        private static readonly Font PoliceTitreGraphique = new Font("Segoe UI", 10f, FontStyle.Bold);

        private readonly StatistiquesController stats = new StatistiquesController();

        private readonly ComboBox cmbPeriode = new ComboBox();
        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();
        private readonly ComboBox cmbGranularite = new ComboBox();

        private readonly Dictionary<string, Label> valeursKpi = new Dictionary<string, Label>();
        private Label kpiSousSeuilTitre;

        private readonly Chart chartCommandes = CreerGraphique("Commandes par période");
        private readonly Chart chartCA = CreerGraphique("Chiffre d'affaires HT par période (DT)");
        private readonly Chart chartStatuts = CreerGraphique("Commandes par statut");
        private readonly Chart chartArticles = CreerGraphique("Top 5 articles (quantité vendue)");
        private readonly Chart chartClients = CreerGraphique("Top 5 clients (CA HT, DT)");
        private readonly DataGridView grilleDetail = Ui.CreerGrille();

        private bool chargementEnCours;

        public TableauDeBordForm()
        {
            Text = "Tableau de bord";
            Size = new Size(1280, 860);
            MinimumSize = new Size(1100, 760);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FondPage;

            var titre = Ui.CreerTitre("TABLEAU DE BORD");
            Controls.Add(titre);

            ConstruireFiltres();
            ConstruireKpi();
            ConstruireGraphiques();

            Load += (s, e) => { cmbPeriode.SelectedIndex = 5; }; // « Cette année »
        }

        // ------------------------------------------------------------------
        // Construction
        // ------------------------------------------------------------------

        private void ConstruireFiltres()
        {
            int y = 62;
            Controls.Add(Ui.CreerLabel("Période :", 20, y));
            cmbPeriode.SetBounds(85, y, 170, 25);
            cmbPeriode.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbPeriode.Items.AddRange(new object[]
            {
                "Aujourd'hui", "7 derniers jours", "30 derniers jours", "Ce mois",
                "Mois dernier", "Cette année", "Année dernière", "Personnalisée"
            });
            cmbPeriode.SelectedIndexChanged += (s, e) => AppliquerPeriode();
            Controls.Add(cmbPeriode);

            Controls.Add(Ui.CreerLabel("Du :", 270, y));
            dtpDu.SetBounds(300, y, 115, 25);
            dtpDu.Format = DateTimePickerFormat.Short;
            dtpDu.ValueChanged += (s, e) => DateModifiee();
            Controls.Add(dtpDu);

            Controls.Add(Ui.CreerLabel("Au :", 425, y));
            dtpAu.SetBounds(455, y, 115, 25);
            dtpAu.Format = DateTimePickerFormat.Short;
            dtpAu.ValueChanged += (s, e) => DateModifiee();
            Controls.Add(dtpAu);

            Controls.Add(Ui.CreerLabel("Regrouper par :", 590, y));
            cmbGranularite.SetBounds(690, y, 100, 25);
            cmbGranularite.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbGranularite.Items.AddRange(new object[] { "Jour", "Mois", "Année" });
            cmbGranularite.SelectedIndex = 1;
            cmbGranularite.SelectedIndexChanged += (s, e) => { if (!chargementEnCours) Actualiser(); };
            Controls.Add(cmbGranularite);

            Controls.Add(Ui.CreerBouton("Actualiser", 805, y - 3, 110, (s, e) => Actualiser()));
        }

        private void ConstruireKpi()
        {
            var bande = new TableLayoutPanel
            {
                Location = new Point(20, 100),
                Size = new Size(1225, 82),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                ColumnCount = 6,
                RowCount = 1
            };

            for (int i = 0; i < 6; i++)
                bande.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));

            string[,] tuiles =
            {
                { "commandes", "Commandes" },
                { "attente", "En attente de validation" },
                { "livrees", "Livrées" },
                { "ca", "Chiffre d'affaires HT" },
                { "livraisons", "Livraisons OK / échec" },
                { "sousSeuil", "Stock sous le seuil" }
            };

            for (int i = 0; i < tuiles.GetLength(0); i++)
            {
                var tuile = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(0, 0, 10, 0) };

                var libelle = new Label
                {
                    Text = tuiles[i, 1],
                    ForeColor = TexteSecondaire,
                    Font = new Font("Segoe UI", 9f),
                    Location = new Point(12, 10),
                    AutoSize = true
                };

                var valeur = new Label
                {
                    Text = "—",
                    ForeColor = TextePrincipal,
                    Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                    Location = new Point(10, 32),
                    AutoSize = true
                };

                tuile.Controls.Add(libelle);
                tuile.Controls.Add(valeur);
                bande.Controls.Add(tuile, i, 0);
                valeursKpi[tuiles[i, 0]] = valeur;

                if (tuiles[i, 0] == "sousSeuil")
                    kpiSousSeuilTitre = libelle;
            }

            Controls.Add(bande);
        }

        private void ConstruireGraphiques()
        {
            var grilleGraphiques = new TableLayoutPanel
            {
                Location = new Point(20, 195),
                Size = new Size(1225, 610),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                ColumnCount = 3,
                RowCount = 2
            };

            for (int i = 0; i < 3; i++)
                grilleGraphiques.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            for (int i = 0; i < 2; i++)
                grilleGraphiques.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            grilleGraphiques.Controls.Add(chartCommandes, 0, 0);
            grilleGraphiques.Controls.Add(chartCA, 1, 0);
            grilleGraphiques.Controls.Add(chartStatuts, 2, 0);
            grilleGraphiques.Controls.Add(chartArticles, 0, 1);
            grilleGraphiques.Controls.Add(chartClients, 1, 1);

            // Vue tableau (accessibilité) : détail chiffré par période.
            var panneauDetail = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(4) };
            var titreDetail = new Label
            {
                Text = "Détail par période",
                Font = PoliceTitreGraphique,
                ForeColor = TextePrincipal,
                Dock = DockStyle.Top,
                Height = 26,
                Padding = new Padding(6, 6, 0, 0)
            };
            grilleDetail.Dock = DockStyle.Fill;
            grilleDetail.BorderStyle = BorderStyle.None;
            Ui.Colonne(grilleDetail, "Libelle", "Période", 110);
            Ui.Colonne(grilleDetail, "NombreCommandes", "Commandes", 90, "N0", true);
            Ui.Colonne(grilleDetail, "ChiffreAffairesHT", "CA HT (DT)", 130, "N3", true);
            panneauDetail.Controls.Add(grilleDetail);
            panneauDetail.Controls.Add(titreDetail);
            grilleGraphiques.Controls.Add(panneauDetail, 2, 1);

            Controls.Add(grilleGraphiques);
        }

        /// <summary>Graphique vierge au style commun : grille et axes discrets.</summary>
        private static Chart CreerGraphique(string titre)
        {
            var chart = new Chart
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(4),
                AntiAliasing = AntiAliasingStyles.All,
                TextAntiAliasingQuality = TextAntiAliasingQuality.High
            };

            chart.Titles.Add(new Title(titre, Docking.Top, PoliceTitreGraphique, TextePrincipal)
            {
                Alignment = ContentAlignment.TopLeft
            });

            var zone = new ChartArea("zone") { BackColor = Color.White };

            foreach (Axis axe in new[] { zone.AxisX, zone.AxisY })
            {
                axe.LabelStyle.Font = PoliceGraphique;
                axe.LabelStyle.ForeColor = TexteSecondaire;
                axe.LineColor = Grille;
                axe.MajorTickMark.Enabled = false;
                axe.MajorGrid.LineColor = Grille;
            }

            zone.AxisX.MajorGrid.Enabled = false;
            zone.AxisX.Interval = 1;
            zone.AxisX.IsLabelAutoFit = true;
            zone.AxisX.LabelAutoFitStyle = LabelAutoFitStyles.LabelsAngleStep45 | LabelAutoFitStyles.DecreaseFont;
            zone.AxisY.LabelStyle.Format = "#,0";

            chart.ChartAreas.Add(zone);
            return chart;
        }

        // ------------------------------------------------------------------
        // Filtres
        // ------------------------------------------------------------------

        private void AppliquerPeriode()
        {
            if (cmbPeriode.SelectedIndex == 7) // Personnalisée : on garde les dates
                return;

            DateTime aujourdhui = DateTime.Today;
            DateTime debutMois = new DateTime(aujourdhui.Year, aujourdhui.Month, 1);
            DateTime du, au = aujourdhui;
            int granularite;

            switch (cmbPeriode.SelectedIndex)
            {
                case 0: du = aujourdhui; granularite = 0; break;
                case 1: du = aujourdhui.AddDays(-6); granularite = 0; break;
                case 2: du = aujourdhui.AddDays(-29); granularite = 0; break;
                case 3: du = debutMois; granularite = 0; break;
                case 4: du = debutMois.AddMonths(-1); au = debutMois.AddDays(-1); granularite = 0; break;
                case 6: du = new DateTime(aujourdhui.Year - 1, 1, 1); au = new DateTime(aujourdhui.Year - 1, 12, 31); granularite = 1; break;
                default: du = new DateTime(aujourdhui.Year, 1, 1); granularite = 1; break;
            }

            chargementEnCours = true;
            dtpDu.Value = du;
            dtpAu.Value = au;
            cmbGranularite.SelectedIndex = granularite;
            chargementEnCours = false;

            Actualiser();
        }

        private void DateModifiee()
        {
            if (chargementEnCours)
                return;

            // Une date saisie à la main bascule sur « Personnalisée ».
            chargementEnCours = true;
            cmbPeriode.SelectedIndex = 7;
            chargementEnCours = false;
        }

        // ------------------------------------------------------------------
        // Chargement
        // ------------------------------------------------------------------

        private void Actualiser()
        {
            DateTime du = dtpDu.Value.Date;
            DateTime au = dtpAu.Value.Date;

            if (du > au)
            {
                MessageBox.Show(this, "La date de début doit précéder la date de fin.");
                return;
            }

            var granularite = (Granularite)cmbGranularite.SelectedIndex;

            if (granularite == Granularite.Jour && (au - du).TotalDays > 366)
            {
                MessageBox.Show(this, "Période trop longue pour un regroupement par jour : choisis « Mois » ou « Année ».");
                return;
            }

            Cursor = Cursors.WaitCursor;

            try
            {
                AfficherIndicateurs(stats.GetIndicateurs(du, au));

                List<StatPeriode> periodes = stats.GetCommandesParPeriode(du, au, granularite);
                RemplirColonnes(chartCommandes, periodes.Select(p => p.Libelle), periodes.Select(p => (double)p.NombreCommandes), "#,0");
                RemplirColonnes(chartCA, periodes.Select(p => p.Libelle), periodes.Select(p => (double)p.ChiffreAffairesHT), "#,0.000");
                grilleDetail.DataSource = periodes;
                grilleDetail.ClearSelection();

                RemplirStatuts(stats.GetCommandesParStatut(du, au));

                List<TopArticle> articles = stats.GetTopArticles(du, au, 5);
                RemplirBarres(chartArticles, articles.Select(a => a.Designation), articles.Select(a => (double)a.QuantiteVendue), "#,0");

                List<TopClient> clients = stats.GetTopClients(du, au, 5);
                RemplirBarres(chartClients, clients.Select(c => c.NomComplet), clients.Select(c => (double)c.ChiffreAffairesHT), "#,0.000");
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Erreur de chargement des statistiques", ex);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void AfficherIndicateurs(IndicateursCles k)
        {
            valeursKpi["commandes"].Text = k.NombreCommandes.ToString("N0", Ui.Fr);
            valeursKpi["attente"].Text = k.CommandesEnAttente.ToString("N0", Ui.Fr);
            valeursKpi["attente"].ForeColor = k.CommandesEnAttente > 0 ? Theme.Attention : TextePrincipal;
            valeursKpi["livrees"].Text = k.CommandesTerminees.ToString("N0", Ui.Fr) + "  (" + k.CommandesEnCours + " en cours)";
            valeursKpi["livrees"].Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            valeursKpi["ca"].Text = Ui.Montant(k.ChiffreAffairesHT);
            valeursKpi["livraisons"].Text = k.LivraisonsEffectuees + " / " + k.LivraisonsEchouees;
            valeursKpi["livraisons"].ForeColor = k.LivraisonsEchouees > 0 ? Critique : TextePrincipal;

            // Statut « critique » : couleur + icône + libellé (jamais la couleur seule).
            bool alerte = k.NombreArticlesSousSeuil > 0;
            valeursKpi["sousSeuil"].Text = (alerte ? "⚠ " : "") + k.NombreArticlesSousSeuil;
            valeursKpi["sousSeuil"].ForeColor = alerte ? Critique : TextePrincipal;
            kpiSousSeuilTitre.Text = "Stock sous le seuil";
        }

        private static void RemplirColonnes(Chart chart, IEnumerable<string> libelles, IEnumerable<double> valeurs, string format)
        {
            chart.Series.Clear();

            var serie = new Series
            {
                ChartType = SeriesChartType.Column,
                Color = Serie1,
                BorderWidth = 0,
                ToolTip = "#VALX : #VAL{" + format + "}"
            };
            serie["PointWidth"] = "0.6";

            var l = libelles.ToList();
            var v = valeurs.ToList();
            for (int i = 0; i < l.Count; i++)
                serie.Points.AddXY(l[i], v[i]);

            chart.Series.Add(serie);
            chart.ChartAreas[0].AxisY.LabelStyle.Format = "#,0";

            // Sur peu de points, valeur affichée au-dessus des barres non nulles.
            if (l.Count <= 12)
            {
                foreach (DataPoint p in serie.Points.Where(p => p.YValues[0] > 0))
                {
                    p.Label = "#VAL{" + format + "}";
                    p.Font = PoliceGraphique;
                    p.LabelForeColor = TexteSecondaire;
                }
            }

            AfficherMessageVide(chart, v.All(x => x == 0));
        }

        private static void RemplirBarres(Chart chart, IEnumerable<string> libelles, IEnumerable<double> valeurs, string format)
        {
            chart.Series.Clear();

            var serie = new Series
            {
                ChartType = SeriesChartType.Bar,
                Color = Serie1,
                BorderWidth = 0,
                ToolTip = "#VALX : #VAL{" + format + "}",
                IsValueShownAsLabel = true,
                LabelFormat = format,
                Font = PoliceGraphique,
                LabelForeColor = TexteSecondaire
            };
            serie["PointWidth"] = "0.6";
            serie["BarLabelStyle"] = "Outside";

            // Ordre inversé : le premier du classement apparaît en haut.
            var l = libelles.ToList();
            var v = valeurs.ToList();
            for (int i = l.Count - 1; i >= 0; i--)
                serie.Points.AddXY(l[i], v[i]);

            chart.Series.Add(serie);

            // Marge à droite : l'étiquette de la plus grande barre reste à l'extérieur, lisible.
            double max = v.Count == 0 ? 0 : v.Max();
            chart.ChartAreas[0].AxisY.Maximum = max > 0 ? max * 1.45 : double.NaN;
            chart.ChartAreas[0].AxisY.LabelStyle.Format = "#,0";
            serie.SmartLabelStyle.Enabled = false;

            AfficherMessageVide(chart, l.Count == 0);
        }

        private void RemplirStatuts(List<StatStatut> statuts)
        {
            chartStatuts.Series.Clear();
            chartStatuts.Legends.Clear();

            // Couleur liée au statut (ordre fixe), jamais au rang.
            Color[] couleurs =
            {
                ColorTranslator.FromHtml("#f2a600"), // en attente
                Serie1,                              // validée
                ColorTranslator.FromHtml("#ec4647"), // refusée
                ColorTranslator.FromHtml("#6a4ce2"), // en préparation
                Serie3,                              // prête
                Serie2,                              // en cours de livraison
                ColorTranslator.FromHtml("#008a17"), // livrée
                ColorTranslator.FromHtml("#9ca3af")  // annulée
            };

            var serie = new Series
            {
                ChartType = SeriesChartType.Doughnut,
                BorderColor = Color.White,
                BorderWidth = 2,
                Font = PoliceGraphique
            };
            serie["DoughnutRadius"] = "50";
            // 8 statuts : les nombres sont dans la légende (lisible même pour les petites parts).
            serie["PieLabelStyle"] = "Disabled";

            for (int i = 0; i < statuts.Count; i++)
            {
                StatStatut s = statuts[i];
                int index = serie.Points.AddXY(s.Libelle, s.NombreCommandes);
                DataPoint p = serie.Points[index];
                p.Color = couleurs[i % couleurs.Length];
                p.LegendText = s.Libelle + " : " + s.NombreCommandes;
                p.ToolTip = s.Libelle + " : " + s.NombreCommandes + " commande(s) — " + Ui.Montant(s.MontantHT);

                if (s.NombreCommandes == 0) p.IsEmpty = true;
                p.IsVisibleInLegend = s.NombreCommandes > 0;
                p.LabelForeColor = TextePrincipal;
            }

            chartStatuts.Series.Add(serie);
            chartStatuts.Legends.Add(new Legend
            {
                Docking = Docking.Bottom,
                Alignment = StringAlignment.Center,
                Font = PoliceGraphique,
                ForeColor = TexteSecondaire
            });

            AfficherMessageVide(chartStatuts, statuts.All(s => s.NombreCommandes == 0));
        }

        /// <summary>Message explicite plutôt qu'un graphique vide.</summary>
        private static void AfficherMessageVide(Chart chart, bool vide)
        {
            const string nom = "vide";
            Title existant = chart.Titles.FindByName(nom);
            if (existant != null)
                chart.Titles.Remove(existant);

            if (vide)
            {
                chart.Titles.Add(new Title("Aucune donnée sur la période", Docking.Top, PoliceGraphique, TexteSecondaire)
                {
                    Name = nom,
                    Alignment = ContentAlignment.MiddleCenter,
                    DockedToChartArea = "zone",
                    IsDockedInsideChartArea = true
                });
            }
        }
    }
}
