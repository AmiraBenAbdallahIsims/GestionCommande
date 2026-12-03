using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;
using Models.Dto;

namespace GestionCommande
{
    /// <summary>
    /// Module G : fiches fournisseurs (recherche, filtre par statut, création, modification,
    /// activation / désactivation — jamais de suppression). Accès à la fiche financière
    /// pour le COMPTABLE et l'ADMIN.
    /// </summary>
    public class FournisseursForm : Form
    {
        private readonly FournisseurController controller = new FournisseurController();
        private readonly DataGridView grille = Ui.CreerGrille();
        private readonly TextBox txtRecherche = new TextBox();
        private readonly ComboBox cmbStatut = new ComboBox();

        public FournisseursForm()
        {
            Text = "Fournisseurs";
            BackColor = Theme.Fond;

            grille.Dock = DockStyle.Fill;
            Ui.Colonne(grille, "Nom", "Nom", 230);
            Ui.Colonne(grille, "Email", "Email", 220);
            Ui.Colonne(grille, "Telephone", "Téléphone", 120);
            Ui.Colonne(grille, "Adresse", "Adresse", 260);
            Ui.Colonne(grille, "Actif", "Statut", 90);
            grille.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grille.Columns[e.ColumnIndex].Name == "Actif" &&
                    grille.Rows[e.RowIndex].DataBoundItem is Fournisseur f)
                {
                    e.Value = f.Actif ? "Actif" : "Inactif";
                    e.CellStyle.ForeColor = f.Actif ? Theme.Succes : Theme.Neutre;
                    e.FormattingApplied = true;
                }
            };
            grille.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OuvrirFiche(); };
            Composants.EtatVide(grille, "Aucun fournisseur.");

            txtRecherche.Width = 220;
            txtRecherche.Margin = new Padding(16, 6, 0, 0);
            txtRecherche.TextChanged += (s, e) => Charger();
            cmbStatut.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbStatut.Width = 130;
            cmbStatut.Margin = new Padding(8, 6, 0, 0);
            cmbStatut.Items.AddRange(new object[] { "Tous", "Actifs", "Inactifs" });
            cmbStatut.SelectedIndex = 1;
            cmbStatut.SelectedIndexChanged += (s, e) => Charger();

            var boutons = new System.Collections.Generic.List<Button>();
            if (Autorisation.Peut(Permission.FournisseursGerer))
            {
                boutons.Add(Composants.Bouton("Nouveau fournisseur…", (s, e) => Editer(null), 180));
                boutons.Add(Composants.Bouton("Modifier…", (s, e) => { if (Selection != null) Editer(Selection); }, 110));
                boutons.Add(Composants.Bouton("Activer / désactiver", (s, e) => BasculerActif(), 160));
            }
            if (Autorisation.Peut(Permission.FinanceFournisseurConsulter))
                boutons.Add(Composants.Bouton("Fiche financière", (s, e) => OuvrirFiche(), 150));

            var actions = Composants.BarreActions(boutons.ToArray());
            // Libellé, zone de recherche et filtre restent groupés si la barre passe à la ligne.
            var recherche = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0), BackColor = Color.Transparent };
            recherche.Controls.Add(new Label { Text = "Rechercher :", AutoSize = true, Margin = new Padding(16, 10, 0, 0) });
            recherche.Controls.Add(txtRecherche);
            recherche.Controls.Add(cmbStatut);
            actions.Controls.Add(recherche);

            Controls.Add(grille);
            Controls.Add(actions);
            Load += (s, e) => Charger();
        }

        private Fournisseur Selection => grille.CurrentRow?.DataBoundItem as Fournisseur;

        private void Charger()
        {
            try
            {
                bool? actif = cmbStatut.SelectedIndex == 0 ? (bool?)null : cmbStatut.SelectedIndex == 1;
                grille.DataSource = controller.Rechercher(txtRecherche.Text, actif);
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        /// <param name="existant">null = création.</param>
        private void Editer(Fournisseur existant)
        {
            using (var d = new FournisseurDialog(existant))
            {
                if (d.ShowDialog(this) == DialogResult.OK)
                    Charger();
            }
        }

        private void BasculerActif()
        {
            Fournisseur f = Selection;
            if (f == null) return;
            if (!Ui.Confirmer(this, (f.Actif ? "Désactiver" : "Réactiver") + " le fournisseur « " + f.Nom + " » ?" +
                                    (f.Actif ? "\nIl ne sera plus proposé pour les nouveaux achats ; son historique est conservé." : "")))
                return;
            try { controller.DefinirActif(f.IdFournisseur, !f.Actif); }
            catch (Exception ex) { Ui.Erreur(this, "Opération impossible", ex); }
            Charger();
        }

        private void OuvrirFiche()
        {
            Fournisseur f = Selection;
            if (f == null || !Autorisation.Peut(Permission.FinanceFournisseurConsulter)) return;
            using (var fiche = new FicheFournisseurForm(f.IdFournisseur))
                fiche.ShowDialog(this);
        }
    }

    /// <summary>Création / modification d'une fiche fournisseur.</summary>
    internal class FournisseurDialog : Form
    {
        public FournisseurDialog(Fournisseur existant)
        {
            Text = existant == null ? "Nouveau fournisseur" : "Modifier le fournisseur";
            ClientSize = new Size(440, 320);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            var nom = new TextBox { Text = existant?.Nom, MaxLength = 150 };
            var email = new TextBox { Text = existant?.Email, MaxLength = 150 };
            var tel = new TextBox { Text = existant?.Telephone, MaxLength = 20 };
            var adresse = new TextBox { Text = existant?.Adresse, MaxLength = 250 };

            int y = 14;
            foreach (var (libelle, zone) in new[] { ("Nom *", nom), ("Email", email), ("Téléphone", tel), ("Adresse", adresse) })
            {
                Controls.Add(new Label { Text = libelle, Location = new Point(16, y), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                zone.SetBounds(16, y + 20, 408, 28);
                Controls.Add(zone);
                y += 58;
            }

            var ok = new Button { Text = "Enregistrer", Location = new Point(212, y + 14), Size = new Size(104, 34) };
            var annuler = new Button { Text = "Annuler", Location = new Point(320, y + 14), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
            Theme.BoutonPrimaire(ok);
            Theme.BoutonSecondaire(annuler);
            ok.Click += (s, e) =>
            {
                try
                {
                    var f = new Fournisseur
                    {
                        IdFournisseur = existant?.IdFournisseur ?? 0,
                        Nom = nom.Text, Email = email.Text, Telephone = tel.Text, Adresse = adresse.Text
                    };
                    if (existant == null) new FournisseurController().Ajouter(f);
                    else new FournisseurController().Modifier(f);
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { Ui.Erreur(this, "Enregistrement impossible", ex); }
            };
            Controls.Add(ok);
            Controls.Add(annuler);
            CancelButton = annuler;
        }
    }

    /// <summary>
    /// Module H : fiche financière d'un fournisseur — total des achats, total payé,
    /// avances, reste à payer (calculés), achats et paiements filtrables par période.
    /// Le COMPTABLE enregistre et annule les paiements ; l'ADMIN consulte.
    /// </summary>
    internal class FicheFournisseurForm : Form
    {
        private readonly int idFournisseur;
        private readonly AchatController achats = new AchatController();
        private readonly Panel bandeau = new Panel { Dock = DockStyle.Top, Height = 92 };
        private readonly DataGridView grilleAchats = Ui.CreerGrille();
        private readonly DataGridView grillePaiements = Ui.CreerGrille();
        private readonly DateTimePicker dtpDu = new DateTimePicker();
        private readonly DateTimePicker dtpAu = new DateTimePicker();
        private readonly bool peutPayer = Autorisation.Peut(Permission.PaiementsFournisseurGerer);

        public FicheFournisseurForm(int idFournisseur)
        {
            this.idFournisseur = idFournisseur;
            Size = new Size(1100, 760);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Fond;
            Font = Theme.Police;
            Padding = new Padding(16);

            dtpDu.Format = dtpAu.Format = DateTimePickerFormat.Short;
            dtpDu.Width = dtpAu.Width = 110;
            dtpDu.Value = new DateTime(DateTime.Today.Year, 1, 1);
            dtpDu.ValueChanged += (s, e) => Charger();
            dtpAu.ValueChanged += (s, e) => Charger();

            var filtres = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40 };
            filtres.Controls.Add(new Label { Text = "Période du", AutoSize = true, Margin = new Padding(0, 8, 4, 0) });
            filtres.Controls.Add(dtpDu);
            filtres.Controls.Add(new Label { Text = "au", AutoSize = true, Margin = new Padding(8, 8, 4, 0) });
            filtres.Controls.Add(dtpAu);

            grilleAchats.Dock = DockStyle.Fill;
            Ui.Colonne(grilleAchats, "DateAchat", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(grilleAchats, "NumeroBonLivraison", "Bon de livraison", 140);
            Ui.Colonne(grilleAchats, "MontantTotal", "Montant", 110, "N3", true);
            Ui.Colonne(grilleAchats, "TotalPaye", "Payé", 110, "N3", true);
            Ui.Colonne(grilleAchats, "ResteAPayer", "Reste", 110, "N3", true);
            Ui.Colonne(grilleAchats, "LibelleStatut", "Statut", 140);
            grilleAchats.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(grilleAchats.Rows[e.RowIndex].DataBoundItem is AchatResume a)) return;
                if (a.Annule) e.CellStyle.ForeColor = Theme.Neutre;
                else if (grilleAchats.Columns[e.ColumnIndex].Name == "LibelleStatut") e.CellStyle.ForeColor = Theme.CouleurPaiement(a.Statut);
            };

            grillePaiements.Dock = DockStyle.Fill;
            Ui.Colonne(grillePaiements, "DatePaiement", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(grillePaiements, "Nature", "Nature", 120);
            Ui.Colonne(grillePaiements, "NumeroBonLivraison", "Achat réglé", 120);
            Ui.Colonne(grillePaiements, "Montant", "Montant", 110, "N3", true);
            Ui.Colonne(grillePaiements, "LibelleMode", "Mode", 90);
            Ui.Colonne(grillePaiements, "Reference", "Référence", 120);
            Ui.Colonne(grillePaiements, "MotifAnnulation", "Annulation", 180);
            grillePaiements.CellFormatting += (s, e) =>
            {
                if (e.RowIndex >= 0 && grillePaiements.Rows[e.RowIndex].DataBoundItem is PaiementFournisseurResume p && p.Annule)
                    e.CellStyle.ForeColor = Theme.Neutre;
            };

            var zoneAchats = new Panel { Dock = DockStyle.Left, Width = 520, Padding = new Padding(0, 0, 12, 0) };
            zoneAchats.Controls.Add(grilleAchats);
            zoneAchats.Controls.Add(new Label { Text = "Achats (réceptions)", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            var zonePaiements = new Panel { Dock = DockStyle.Fill };
            zonePaiements.Controls.Add(grillePaiements);
            if (peutPayer)
            {
                var annuler = Composants.Bouton("Annuler le paiement…", (s, e) => AnnulerPaiement(), 170);
                Theme.BoutonDanger(annuler);
                zonePaiements.Controls.Add(Composants.BarreActions(
                    Composants.Bouton("Enregistrer un paiement…", (s, e) => Payer(), 200), annuler));
            }
            zonePaiements.Controls.Add(new Label { Text = "Paiements et avances", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            var corps = new Panel { Dock = DockStyle.Fill };
            corps.Controls.Add(zonePaiements);
            corps.Controls.Add(zoneAchats);

            Controls.Add(corps);
            Controls.Add(filtres);
            Controls.Add(bandeau);
            Theme.Appliquer(this);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                SyntheseFournisseur s = achats.GetSynthese(idFournisseur);
                Text = "Fiche financière — " + s.Nom;

                bandeau.Controls.Clear();
                var cartes = Composants.BandeKpi(
                    Composants.Kpi("Total des achats", Ui.Montant(s.TotalAchats)),
                    Composants.Kpi("Total payé", Ui.Montant(s.TotalPaye)),
                    Composants.Kpi("dont avances", Ui.Montant(s.AvancesVersees)),
                    Composants.Kpi(s.Solde >= 0 ? "Reste à payer" : "Avance disponible", Ui.Montant(Math.Abs(s.Solde)),
                                   s.Solde > 0 ? Theme.Danger : Theme.Succes),
                    Composants.Kpi("Dernier paiement", s.DernierPaiement?.ToString("dd/MM/yyyy") ?? "—"));
                cartes.Dock = DockStyle.Fill;
                bandeau.Controls.Add(cartes);

                grilleAchats.DataSource = achats.GetAchats(idFournisseur, dtpDu.Value, dtpAu.Value);
                grillePaiements.DataSource = achats.GetPaiements(idFournisseur, dtpDu.Value, dtpAu.Value);
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Payer()
        {
            var achatsOuverts = achats.GetAchats(idFournisseur, new DateTime(2000, 1, 1), DateTime.Today)
                .Where(a => !a.Annule && a.ResteAPayer > 0).ToList();

            using (var d = new Form())
            {
                d.Text = "Paiement fournisseur";
                d.ClientSize = new Size(460, 330);
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.BackColor = Theme.Surface;
                d.Font = Theme.Police;

                d.Controls.Add(new Label { Text = "Règle l'achat (ou avance sans achat)", Location = new Point(16, 14), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var cmbAchat = new ComboBox { Location = new Point(16, 36), Width = 428, DropDownStyle = ComboBoxStyle.DropDownList };
                cmbAchat.Items.Add("Avance (sans achat lié)");
                foreach (var a in achatsOuverts)
                    cmbAchat.Items.Add("Bon " + a.NumeroBonLivraison + " du " + a.DateAchat.ToString("dd/MM/yyyy") + " — reste " + Ui.Montant(a.ResteAPayer));
                cmbAchat.SelectedIndex = achatsOuverts.Count > 0 ? 1 : 0;
                d.Controls.Add(cmbAchat);

                d.Controls.Add(new Label { Text = "Montant (DT)", Location = new Point(16, 76), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var montant = new NumericUpDown { Location = new Point(16, 98), Width = 180, DecimalPlaces = 3, Maximum = 100000000, ThousandsSeparator = true };
                d.Controls.Add(montant);
                cmbAchat.SelectedIndexChanged += (s, e) =>
                {
                    if (cmbAchat.SelectedIndex > 0) montant.Value = achatsOuverts[cmbAchat.SelectedIndex - 1].ResteAPayer;
                };
                if (cmbAchat.SelectedIndex > 0) montant.Value = achatsOuverts[0].ResteAPayer;

                d.Controls.Add(new Label { Text = "Date", Location = new Point(216, 76), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var date = new DateTimePicker { Location = new Point(216, 98), Width = 130, Format = DateTimePickerFormat.Short, MaxDate = DateTime.Today };
                d.Controls.Add(date);

                d.Controls.Add(new Label { Text = "Mode", Location = new Point(16, 136), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var mode = new ComboBox { Location = new Point(16, 158), Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
                foreach (string m in ModePaiement.Fournisseurs) mode.Items.Add(ModePaiement.Libelle(m));
                mode.SelectedIndex = 1;
                d.Controls.Add(mode);

                d.Controls.Add(new Label { Text = "Référence", Location = new Point(216, 136), AutoSize = true, ForeColor = Theme.TexteSecondaire });
                var reference = new TextBox { Location = new Point(216, 158), Width = 228, MaxLength = 100 };
                d.Controls.Add(reference);

                var ok = new Button { Text = "Enregistrer", Location = new Point(232, 270), Size = new Size(104, 34) };
                var annuler = new Button { Text = "Annuler", Location = new Point(340, 270), Size = new Size(104, 34), DialogResult = DialogResult.Cancel };
                Theme.BoutonPrimaire(ok);
                Theme.BoutonSecondaire(annuler);
                ok.Click += (s, e) =>
                {
                    try
                    {
                        int? idAchat = cmbAchat.SelectedIndex == 0 ? (int?)null : achatsOuverts[cmbAchat.SelectedIndex - 1].IdAchat;
                        achats.EnregistrerPaiement(idFournisseur, idAchat, montant.Value,
                            ModePaiement.Fournisseurs[mode.SelectedIndex], reference.Text, date.Value);
                        d.DialogResult = DialogResult.OK;
                    }
                    catch (Exception ex) { Ui.Erreur(d, "Paiement impossible", ex); }
                };
                d.Controls.Add(ok);
                d.Controls.Add(annuler);
                d.CancelButton = annuler;
                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    Ui.Info(this, "Paiement enregistré.");
                    Charger();
                }
            }
        }

        private void AnnulerPaiement()
        {
            if (!(grillePaiements.CurrentRow?.DataBoundItem is PaiementFournisseurResume p) || p.Annule) return;
            string motif = Composants.DemanderTexte(this, "Annuler le paiement",
                "Le paiement restera visible mais sera exclu du solde. Motif (obligatoire) :", true);
            if (motif == null) return;
            try { achats.AnnulerPaiement(p.IdPaiementFournisseur, motif); }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Charger();
        }
    }
}
