using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// Fenêtre principale de l'ERP : barre latérale (menu filtré par les permissions),
    /// en-tête (utilisateur, rôle, profil, déconnexion) et zone de contenu où les
    /// écrans sont incorporés. Un seul shell pour tous les rôles.
    /// </summary>
    public class ShellForm : Form
    {
        /// <summary>Vrai si l'utilisateur s'est déconnecté (retour à l'écran de connexion).</summary>
        public bool Deconnecte { get; private set; }

        private sealed class EntreeMenu
        {
            public string Section;
            public string Libelle;
            public Permission[] Permissions;
            public Func<Form> Creer;
        }

        private readonly Panel barreLaterale = new Panel();
        private readonly Panel entete = new Panel();
        private readonly Panel contenu = new Panel();
        private readonly Label lblTitrePage = new Label();
        private readonly List<Button> boutonsMenu = new List<Button>();
        private Form pageCourante;

        public ShellForm()
        {
            UtilisateurConnecte u = Session.Utilisateur;
            Text = "GestionCommande ERP — " + u.NomComplet + " (" + CodesRole.Libelle(u.CodeRole) + ")";
            Size = new Size(1440, 900);
            MinimumSize = new Size(1200, 760);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            BackColor = Theme.Fond;
            Font = Theme.Police;

            contenu.Dock = DockStyle.Fill;
            contenu.Padding = new Padding(20, 16, 20, 16);
            contenu.BackColor = Theme.Fond;

            ConstruireEntete(u);
            ConstruireBarreLaterale();

            Controls.Add(contenu);
            Controls.Add(entete);
            Controls.Add(barreLaterale);

            Shown += (s, e) => boutonsMenu.First().PerformClick();
        }

        // ------------------------------------------------------------------
        // Menu : point unique où chaque écran est associé à ses permissions
        // ------------------------------------------------------------------

        private static IEnumerable<EntreeMenu> EntreesMenu()
        {
            EntreeMenu E(string section, string libelle, Func<Form> creer, params Permission[] p) =>
                new EntreeMenu { Section = section, Libelle = libelle, Creer = creer, Permissions = p };

            yield return E(null, "Accueil", () => new TableauRoleForm());

            yield return E("VENTES", "Commandes", () => new ListeCommandesForm(), Permission.CommandesConsulter);
            yield return E("VENTES", "Nouvelle commande", () => new CommandeForm(), Permission.CommandesCreer);
            yield return E("VENTES", "Commandes à valider", () => new ValidationCommandesForm(), Permission.CommandesValider);
            yield return E("VENTES", "Demandes d'annulation", () => new DemandesAnnulationForm(), Permission.CommandesAnnuler);
            yield return E("VENTES", "Clients", () => new GestionClientForm(), Permission.ClientsConsulter);

            yield return E("STOCK", "Produits", () => new GestionArticleForm(), Permission.ProduitsConsulter);
            yield return E("STOCK", "État du stock", () => new GestionStockForm(), Permission.StockConsulter);
            yield return E("STOCK", "Mouvements de stock", () => new HistoriqueStockForm(), Permission.StockConsulter);
            yield return E("STOCK", "Préparation", () => new PreparationForm(), Permission.CommandesPreparer);

            yield return E("ACHATS", "Fournisseurs", () => new FournisseursForm(),
                Permission.FournisseursConsulter, Permission.FinanceFournisseurConsulter);
            yield return E("ACHATS", "Réceptions", () => new AchatsForm(), Permission.AchatsConsulter);

            yield return E("LOGISTIQUE", "Livraisons", () => new LivraisonsForm(), Permission.LivraisonsConsulter);
            yield return E("LOGISTIQUE", "Mes livraisons", () => new MesLivraisonsForm(), Permission.LivraisonsEffectuer);
            yield return E("LOGISTIQUE", "Bons de livraison", () => new BonsLivraisonForm(), Permission.BonsLivraisonConsulter);

            yield return E("FINANCE", "À facturer / impayés", () => new ComptabiliteForm(), Permission.FacturesGerer);
            yield return E("FINANCE", "Factures", () => new ListeFacturesForm(), Permission.FacturesConsulter);

            yield return E("PILOTAGE", "Tableau de bord", () => new TableauDeBordForm(), Permission.StatistiquesConsulter);

            yield return E("ADMINISTRATION", "Utilisateurs", () => new UtilisateursForm(), Permission.UtilisateursGerer);
            yield return E("ADMINISTRATION", "Seuils de validation", () => new ParametresForm(), Permission.ParametresGerer);
        }

        private void ConstruireBarreLaterale()
        {
            barreLaterale.Dock = DockStyle.Left;
            barreLaterale.Width = 236;
            barreLaterale.BackColor = Theme.Barre;
            barreLaterale.AutoScroll = true;

            var pile = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                AutoScroll = true, Padding = new Padding(0, 8, 0, 8), BackColor = Theme.Barre
            };

            // Marque
            var marque = new Label
            {
                Text = "  GestionCommande", Font = new Font("Segoe UI Semibold", 13f), ForeColor = Color.White,
                Size = new Size(230, 52), TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 0, 0, 8)
            };
            pile.Controls.Add(marque);

            string sectionCourante = null;
            foreach (EntreeMenu entree in EntreesMenu().Where(m => m.Permissions.Length == 0 || Autorisation.PeutUneDe(m.Permissions)))
            {
                if (entree.Section != null && entree.Section != sectionCourante)
                {
                    sectionCourante = entree.Section;
                    pile.Controls.Add(new Label
                    {
                        Text = "    " + entree.Section, ForeColor = ColorTranslator.FromHtml("#8a97ab"),
                        Font = new Font("Segoe UI Semibold", 8f), Size = new Size(230, 30),
                        TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 6, 0, 2)
                    });
                }

                pile.Controls.Add(CreerBoutonMenu(entree));
            }

            barreLaterale.Controls.Add(pile);
        }

        private Button CreerBoutonMenu(EntreeMenu entree)
        {
            var b = new Button
            {
                Text = "      " + entree.Libelle, TextAlign = ContentAlignment.MiddleLeft,
                Size = new Size(230, 38), Margin = new Padding(0), FlatStyle = FlatStyle.Flat,
                ForeColor = Theme.BarreTexte, BackColor = Theme.Barre, Font = Theme.Police,
                Cursor = Cursors.Hand, Tag = "style-fixe"
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.BarreSurvol;
            b.Click += (s, e) => Naviguer(b, entree.Libelle, entree.Creer);
            boutonsMenu.Add(b);
            return b;
        }

        private void Naviguer(Button bouton, string titre, Func<Form> creer)
        {
            foreach (Button b in boutonsMenu)
            {
                b.BackColor = Theme.Barre;
                b.ForeColor = Theme.BarreTexte;
                b.Font = Theme.Police;
            }

            bouton.BackColor = Theme.Primaire;
            bouton.ForeColor = Color.White;
            bouton.Font = Theme.PoliceGras;
            OuvrirPage(titre, creer());
        }

        /// <summary>Affiche une page dans la zone de contenu (la précédente est libérée).</summary>
        public void OuvrirPage(string titre, Form page)
        {
            Cursor = Cursors.WaitCursor;
            contenu.SuspendLayout();

            if (pageCourante != null)
            {
                Form ancienne = pageCourante;
                pageCourante = null;
                ancienne.Close();
                ancienne.Dispose();
            }

            lblTitrePage.Text = titre;
            pageCourante = Composants.Incorporer(page, contenu);

            // « Fermer » dans une page = retour à l'accueil
            page.FormClosed += (s, e) =>
            {
                if (pageCourante == page && !IsDisposed)
                    BeginInvoke((Action)(() => boutonsMenu.First().PerformClick()));
            };

            contenu.ResumeLayout();
            Cursor = Cursors.Default;
        }

        // ------------------------------------------------------------------
        // En-tête
        // ------------------------------------------------------------------

        private void ConstruireEntete(UtilisateurConnecte u)
        {
            entete.Dock = DockStyle.Top;
            entete.Height = 60;
            entete.BackColor = Theme.Surface;
            var bordure = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Theme.Bordure };
            entete.Controls.Add(bordure);

            lblTitrePage.SetBounds(20, 14, 600, 32);
            lblTitrePage.Font = Theme.PoliceSousTitre;
            lblTitrePage.ForeColor = Theme.Texte;
            entete.Controls.Add(lblTitrePage);

            var droite = new FlowLayoutPanel
            {
                Dock = DockStyle.Right, Width = 560, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(0, 13, 16, 0), BackColor = Theme.Surface, WrapContents = false
            };

            var deconnexion = new Button { Text = "Se déconnecter", Size = new Size(124, 34), Margin = new Padding(8, 0, 0, 0) };
            Theme.BoutonSecondaire(deconnexion);
            deconnexion.Click += (s, e) =>
            {
                if (Ui.Confirmer(this, "Se déconnecter ?"))
                {
                    new AuthController().Deconnecter();
                    Deconnecte = true;
                    Close();
                }
            };

            var profil = new Button { Text = "Mon profil", Size = new Size(100, 34), Margin = new Padding(8, 0, 0, 0) };
            Theme.BoutonSecondaire(profil);
            profil.Click += (s, e) =>
            {
                foreach (Button b in boutonsMenu) { b.BackColor = Theme.Barre; b.ForeColor = Theme.BarreTexte; b.Font = Theme.Police; }
                OuvrirPage("Mon profil", new ProfilForm());
            };

            var badge = new Label
            {
                Text = CodesRole.Libelle(u.CodeRole), AutoSize = true, Padding = new Padding(8, 4, 8, 4),
                BackColor = Theme.PrimaireClair, ForeColor = Theme.PrimaireFonce, Font = Theme.PoliceGras,
                Margin = new Padding(8, 5, 0, 0)
            };

            var nom = new Label { Text = u.NomComplet, AutoSize = true, Font = Theme.PoliceGras, ForeColor = Theme.Texte, Margin = new Padding(8, 8, 0, 0) };

            droite.Controls.Add(deconnexion);
            droite.Controls.Add(profil);
            droite.Controls.Add(badge);
            droite.Controls.Add(nom);
            entete.Controls.Add(droite);
            bordure.BringToFront(); // ancré en premier : le trait occupe toute la largeur
        }
    }
}
