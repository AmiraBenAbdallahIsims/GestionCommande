using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// ADMIN : seuils de validation des commandes (table ParametreValidation).
    /// Une commande dont le montant HT ou la remise dépasse un seuil passe en
    /// validation manuelle par un commercial. La règle elle-même est appliquée
    /// par CommandeController ; cette page ne fait que lire et enregistrer les seuils.
    /// </summary>
    public class ParametresForm : Form
    {
        private const int Marge = 20;
        private const int LargeurMax = 1100;

        private readonly ParametreController controller = new ParametreController();

        private readonly Panel defilement = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        private readonly Panel entete;
        private readonly CarteSeuil carteMontant;
        private readonly CarteSeuil carteRemise;
        private readonly Panel carteStock;
        private readonly Panel carteRoles;
        private readonly Label lblResume = new Label();
        private readonly Panel barre = new Panel { Height = 52, BackColor = Color.Transparent };
        private readonly Button btnEnregistrer = new Button { Text = "Enregistrer les seuils", Size = new Size(190, 36) };
        private readonly Button btnAnnuler = new Button { Text = "Annuler les modifications", Size = new Size(200, 36) };
        private readonly Label lblInfo = new Label { AutoSize = true, ForeColor = Theme.TexteSecondaire };

        public ParametresForm()
        {
            Text = "Seuils de validation";
            BackColor = Theme.Fond;

            entete = Composants.EnTetePage("Seuils de validation des commandes",
                "Une commande est validée automatiquement si elle respecte tous les seuils ci-dessous et que le stock est suffisant. " +
                "Sinon, elle attend la décision d'un commercial.");
            entete.Dock = DockStyle.None;

            carteMontant = new CarteSeuil(Composants.Glyphe.Argent, "Montant HT maximal", "DT", 3, 100000000m,
                v => v == 0
                    ? "Toute commande d'un montant non nul attend la validation d'un commercial."
                    : "Au-delà de " + v.ToString("N3", Ui.Fr) + " DT HT (remise déduite), la commande attend la validation d'un commercial.",
                v => v == 0 ? Tuple.Create("Systématique", Theme.Attention) : Tuple.Create("Actif", Theme.Succes),
                v => null);

            carteRemise = new CarteSeuil(Composants.Glyphe.Remise, "Remise maximale", "%", 2, 100m,
                v => v >= 100
                    ? "Aucune remise ne peut dépasser 100 % : ce contrôle ne bloque aucune commande."
                    : v == 0
                        ? "Toute commande avec une remise attend la validation d'un commercial."
                        : "Une remise supérieure à " + v.ToString("0.##", Ui.Fr) + " % nécessite la validation d'un commercial.",
                v => v >= 100 ? Tuple.Create("Inactif", Theme.Neutre)
                   : v == 0 ? Tuple.Create("Systématique", Theme.Attention)
                   : Tuple.Create("Actif", Theme.Succes),
                v => v > 100 ? "La remise maximale doit être comprise entre 0 et 100 %." : null);

            carteStock = ConstruireCarteStock();
            carteRoles = ConstruireCarteRoles();

            carteMontant.Modifiee += (s, e) => MettreAJourEtat();
            carteRemise.Modifiee += (s, e) => MettreAJourEtat();

            Theme.BoutonPrimaire(btnEnregistrer);
            btnEnregistrer.Tag = "style-fixe";
            btnEnregistrer.Click += (s, e) => Enregistrer();
            Theme.BoutonSecondaire(btnAnnuler);
            btnAnnuler.Tag = "style-fixe";
            btnAnnuler.Click += (s, e) => { carteMontant.Restaurer(); carteRemise.Restaurer(); MettreAJourEtat(); };
            btnEnregistrer.Location = new Point(0, 8);
            btnAnnuler.Location = new Point(btnEnregistrer.Right + 10, 8);
            lblInfo.Location = new Point(btnAnnuler.Right + 18, 18);
            barre.Controls.AddRange(new Control[] { btnEnregistrer, btnAnnuler, lblInfo });

            defilement.Controls.AddRange(new Control[] { entete, carteMontant, carteRemise, carteStock, carteRoles, barre });
            defilement.Resize += (s, e) => Disposer();
            Controls.Add(defilement);

            Load += (s, e) => { Charger(); Disposer(); };
        }

        // ------------------------------------------------------------------ cartes fixes

        private static Panel ConstruireCarteStock()
        {
            var carte = Theme.Carte();
            var icone = Composants.Icone(Composants.Glyphe.Stock, Theme.Primaire, 40);
            icone.Location = new Point(16, 16);
            carte.Controls.Add(icone);
            carte.Controls.Add(new Label { Text = "Disponibilité du stock", Font = Theme.PoliceSousTitre, Location = new Point(66, 14), AutoSize = true });
            var etat = Composants.Pastille("Toujours actif", Theme.Succes);
            etat.Location = new Point(68, 40);
            carte.Controls.Add(etat);
            carte.Controls.Add(new Label
            {
                Text = "Règle fixe", Font = new Font("Segoe UI Semibold", 14.5f), ForeColor = Theme.Texte,
                Location = new Point(14, 78), AutoSize = true
            });
            var description = new Label
            {
                Text = "Si un article commandé n'a pas assez de stock, la commande attend la validation d'un commercial, " +
                       "quel que soit son montant.",
                ForeColor = Theme.TexteSecondaire, Location = new Point(16, 116), AutoSize = false, Height = 60,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            carte.Controls.Add(description);
            carte.Resize += (s, e) => description.Width = carte.Width - 32;
            carte.Height = CarteSeuil.Hauteur;
            return carte;
        }

        private Panel ConstruireCarteRoles()
        {
            var carte = Theme.Carte("Qui valide les commandes en attente ?");
            int y = 48;
            void Role(string role, string detail)
            {
                var pastille = Composants.Pastille(role, Theme.PrimaireFonce);
                pastille.Location = new Point(16, y);
                carte.Controls.Add(pastille);
                var lbl = new Label
                {
                    Text = detail, ForeColor = Theme.Texte, Location = new Point(190, y + 3), AutoSize = false, Height = 22,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AutoEllipsis = true
                };
                carte.Controls.Add(lbl);
                carte.Resize += (s, e) => lbl.Width = Math.Max(100, carte.Width - 206);
                y += 34;
            }
            Role(CodesRole.Libelle(CodesRole.Commercial), "Valide ou refuse les commandes en attente (écran « Commandes à valider »).");
            Role(CodesRole.Libelle(CodesRole.Admin), "Validation exceptionnelle : commande créée par le commercial lui-même.");

            lblResume.Location = new Point(16, y + 8);
            lblResume.AutoSize = false;
            lblResume.Height = 40;
            lblResume.ForeColor = Theme.TexteSecondaire;
            lblResume.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            carte.Controls.Add(lblResume);
            carte.Resize += (s, e) => lblResume.Width = carte.Width - 32;
            carte.Height = y + 60;
            return carte;
        }

        // ------------------------------------------------------------------ données

        private void Charger()
        {
            try
            {
                var parametres = controller.GetAll();
                ParametreValidation montant = parametres.First(p => p.Cle == ParametreController.CleSeuilMontant);
                ParametreValidation remise = parametres.First(p => p.Cle == ParametreController.CleSeuilRemise);
                carteMontant.Definir(montant.Valeur);
                carteRemise.Definir(remise.Valeur);

                ParametreValidation derniere = parametres.OrderByDescending(p => p.DateModification).First();
                lblInfo.Text = "Dernière modification : " + derniere.DateModification.ToString("dd/MM/yyyy à HH:mm") +
                               NomAuteur(derniere.ModifieParUtilisateurId);
                MettreAJourEtat();
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        /// <summary>Nom de l'auteur de la dernière modification (facultatif : rien si indisponible).</summary>
        private static string NomAuteur(int? idUtilisateur)
        {
            if (!idUtilisateur.HasValue) return "";
            try
            {
                var u = new UtilisateurController().GetAll().FirstOrDefault(x => x.IdUtilisateur == idUtilisateur.Value);
                return u == null ? "" : " par " + u.NomComplet;
            }
            catch { return ""; }
        }

        private void MettreAJourEtat()
        {
            bool modifie = carteMontant.EstModifiee || carteRemise.EstModifiee;
            bool valide = carteMontant.EstValide && carteRemise.EstValide;
            btnEnregistrer.Enabled = modifie && valide;
            btnAnnuler.Enabled = modifie;

            lblResume.Text = "Avec ces réglages : " + carteMontant.Description + " " + carteRemise.Description;
        }

        private void Enregistrer()
        {
            if (!carteMontant.EstValide || !carteRemise.EstValide)
                return;
            if (!Ui.Confirmer(this, "Appliquer ces seuils aux prochaines commandes ?\n\n" +
                                    "Montant HT maximal : " + carteMontant.Valeur.ToString("N3", Ui.Fr) + " DT\n" +
                                    "Remise maximale : " + carteRemise.Valeur.ToString("0.##", Ui.Fr) + " %"))
                return;

            try
            {
                controller.Modifier(ParametreController.CleSeuilMontant, carteMontant.Valeur);
                controller.Modifier(ParametreController.CleSeuilRemise, carteRemise.Valeur);
                Ui.Info(this, "Seuils enregistrés. Ils s'appliquent aux prochaines commandes.");
                Charger();
            }
            catch (Exception ex) { Ui.Erreur(this, "Enregistrement impossible", ex); }
        }

        // ------------------------------------------------------------------ disposition

        /// <summary>Trois cartes côte à côte si la largeur le permet, sinon empilées.</summary>
        private bool enDisposition;

        private void Disposer()
        {
            // Le placement redimensionne la zone de défilement, ce qui relance Resize : pas de ré-entrée.
            if (enDisposition) return;
            enDisposition = true;
            try
            {
                DisposerCartes();
                if (ReinitialiserDefilement())
                    DisposerCartes();
            }
            finally { enDisposition = false; }
        }

        private void DisposerCartes()
        {
            int largeur = Math.Min(LargeurMax, defilement.ClientSize.Width - 2 * Marge);
            if (largeur < 320) largeur = 320;
            defilement.SuspendLayout(); // la zone de défilement est recalculée une fois, après placement
            int x = Marge - defilement.HorizontalScroll.Value;
            int y = Marge - defilement.VerticalScroll.Value;
            const int espace = 16;

            entete.SetBounds(x, y, largeur, entete.Height);
            y = entete.Bottom + 8;

            Control[] cartes = { carteMontant, carteRemise, carteStock };
            int colonnes = largeur >= 900 ? 3 : largeur >= 600 ? 2 : 1;
            int largeurCarte = (largeur - (colonnes - 1) * espace) / colonnes;
            for (int i = 0; i < cartes.Length; i++)
            {
                int col = i % colonnes, ligne = i / colonnes;
                cartes[i].SetBounds(x + col * (largeurCarte + espace), y + ligne * (CarteSeuil.Hauteur + espace),
                                    largeurCarte, CarteSeuil.Hauteur);
            }
            int lignes = (cartes.Length + colonnes - 1) / colonnes;
            y += lignes * (CarteSeuil.Hauteur + espace);

            carteRoles.SetBounds(x, y, largeur, carteRoles.Height);
            y = carteRoles.Bottom + 8;
            barre.SetBounds(x, y, largeur, barre.Height);
            defilement.ResumeLayout(true);
        }

        private bool ReinitialiserDefilement()
        {
            return Composants.AjusterDefilement(defilement, barre.Bottom + defilement.VerticalScroll.Value + Marge);
        }

        // ==================================================================

        /// <summary>Carte d'un seuil modifiable : valeur mise en avant, état, champ de saisie, contrôle.</summary>
        private sealed class CarteSeuil : Panel
        {
            public const int Hauteur = 290;

            private readonly NumericUpDown saisie = new NumericUpDown();
            private readonly Label lblValeur = new Label();
            private readonly Label lblDescription = new Label();
            private readonly Label lblErreur = new Label();
            private readonly Label lblEnregistre = new Label();
            private readonly Label etat;
            private readonly string unite;
            private readonly int decimales;
            private readonly Func<decimal, string> decrire;
            private readonly Func<decimal, Tuple<string, Color>> calculerEtat;
            private readonly Func<decimal, string> controler;
            private decimal valeurEnregistree;
            private bool chargement;

            public event EventHandler Modifiee;

            public decimal Valeur => saisie.Value;
            public bool EstModifiee => saisie.Value != valeurEnregistree;
            public bool EstValide { get; private set; } = true;
            public string Description => decrire(saisie.Value);

            public CarteSeuil(string glyphe, string titre, string unite, int decimales, decimal maximum,
                              Func<decimal, string> decrire, Func<decimal, Tuple<string, Color>> calculerEtat,
                              Func<decimal, string> controler)
            {
                this.unite = unite;
                this.decimales = decimales;
                this.decrire = decrire;
                this.calculerEtat = calculerEtat;
                this.controler = controler;

                BackColor = Theme.Surface;
                Paint += (s, e) =>
                {
                    using (var pen = new Pen(Theme.Bordure))
                        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                };

                var icone = Composants.Icone(glyphe, Theme.Primaire, 40);
                icone.Location = new Point(16, 16);
                Controls.Add(icone);
                Controls.Add(new Label { Text = titre, Font = Theme.PoliceSousTitre, Location = new Point(66, 14), AutoSize = true });
                etat = Composants.Pastille("", Theme.Neutre);
                etat.Location = new Point(68, 40);
                Controls.Add(etat);

                // Valeur actuelle mise en évidence
                lblValeur.Font = new Font("Segoe UI Semibold", 14.5f);
                lblValeur.ForeColor = Theme.PrimaireFonce;
                lblValeur.Location = new Point(14, 78);
                lblValeur.AutoSize = true;
                Controls.Add(lblValeur);

                lblDescription.ForeColor = Theme.TexteSecondaire;
                lblDescription.Location = new Point(16, 116);
                lblDescription.Height = 60;
                Controls.Add(lblDescription);

                Controls.Add(new Label { Text = "Nouveau seuil (" + unite + ")", Font = Theme.PolicePetite, ForeColor = Theme.TexteSecondaire, Location = new Point(16, 182), AutoSize = true });
                saisie.Location = new Point(16, 202);
                saisie.Width = 180;
                saisie.Font = new Font("Segoe UI", 11f);
                saisie.TextAlign = HorizontalAlignment.Right;
                saisie.DecimalPlaces = decimales;
                saisie.Minimum = 0;
                saisie.Maximum = maximum;
                saisie.ThousandsSeparator = true;
                saisie.ValueChanged += (s, e) => Rafraichir();
                saisie.TextChanged += (s, e) => Controler();
                Controls.Add(saisie);
                Controls.Add(new Label { Text = unite, ForeColor = Theme.TexteSecondaire, Location = new Point(202, 207), AutoSize = true });

                lblErreur.ForeColor = Theme.Danger;
                lblErreur.Location = new Point(16, 240);
                lblErreur.Height = 40;
                Controls.Add(lblErreur);

                lblEnregistre.ForeColor = Theme.Attention;
                lblEnregistre.Font = Theme.PolicePetite;
                lblEnregistre.Location = new Point(16, 240);
                lblEnregistre.Height = 40;
                Controls.Add(lblEnregistre);

                Resize += (s, e) =>
                {
                    lblDescription.Width = Width - 32;
                    lblErreur.Width = Width - 32;
                    lblEnregistre.Width = Width - 32;
                };
            }

            public void Definir(decimal valeur)
            {
                chargement = true;
                valeurEnregistree = Math.Min(Math.Max(valeur, saisie.Minimum), saisie.Maximum);
                saisie.Value = valeurEnregistree;
                chargement = false;
                Rafraichir();
            }

            public void Restaurer()
            {
                Definir(valeurEnregistree);
            }

            private string Formater(decimal v)
            {
                return unite == "%" ? v.ToString("0.##", Ui.Fr) + " %" : v.ToString("N" + decimales, Ui.Fr) + " " + unite;
            }

            /// <summary>Contrôle de la saisie en cours (avant que le champ ne corrige la valeur).</summary>
            private void Controler()
            {
                string texte = saisie.Text.Replace(" ", "").Replace(" ", "").Replace(" ", "");
                string message = null;
                if (texte.Length == 0)
                    message = "Saisissez une valeur.";
                else if (!decimal.TryParse(texte, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal v))
                    message = "Saisissez un nombre (par exemple " + Formater(saisie.Maximum > 100 ? 5000 : 10) + ").";
                else if (v < 0)
                    message = "La valeur ne peut pas être négative.";
                else if (v > saisie.Maximum)
                    message = controler(v) ?? "La valeur maximale est " + Formater(saisie.Maximum) + ".";

                Signaler(message);
            }

            private void Signaler(string message)
            {
                EstValide = message == null;
                lblErreur.Text = message == null ? "" : "⚠  " + message;
                lblErreur.Visible = message != null;
                lblEnregistre.Visible = message == null && EstModifiee;
                saisie.BackColor = message == null ? SystemColors.Window : Theme.FondDanger;
                if (!chargement) Modifiee?.Invoke(this, EventArgs.Empty);
            }

            private void Rafraichir()
            {
                decimal v = saisie.Value;
                lblValeur.Text = Formater(v);
                lblDescription.Text = decrire(v);
                var e = calculerEtat(v);
                Composants.ChangerPastille(etat, e.Item1, e.Item2);
                lblEnregistre.Text = "Modifié — valeur enregistrée : " + Formater(valeurEnregistree);
                Signaler(null);
            }
        }
    }
}
