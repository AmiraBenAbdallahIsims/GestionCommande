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
    /// Espace CLIENT (rôle externe) : uniquement ses commandes, leur livraison et ses factures.
    /// Le client passe ses commandes, les modifie ou les annule tant qu'elles ne sont
    /// pas en préparation ni facturées (règles revérifiées par CommandeController).
    /// </summary>
    public class EspaceClientForm : Form
    {
        private readonly DataGridView commandes = Ui.CreerGrille();
        private readonly DataGridView factures = Ui.CreerGrille();
        private readonly Button btnModifier;
        private readonly Button btnAnnuler;

        public EspaceClientForm()
        {
            Text = "Mon espace client";
            BackColor = Theme.Fond;

            var bienvenue = new Label
            {
                Text = "Bienvenue " + Session.Utilisateur.NomComplet + ". Suivez ici vos commandes, leurs livraisons et vos factures.",
                Dock = DockStyle.Top, Height = 36, ForeColor = Theme.TexteSecondaire
            };

            if (Session.Utilisateur.CodeClient == null)
                bienvenue.Text += "  Votre compte n'est pas encore relié à une fiche client : contactez notre service commercial.";

            commandes.Dock = DockStyle.Fill;
            Ui.Colonne(commandes, "NumeroCommande", "N°", 60, null, true);
            Ui.Colonne(commandes, "DateCommande", "Date", 120, "dd/MM/yyyy");
            Ui.Colonne(commandes, "LibelleStatut", "Statut", 170);
            Ui.Colonne(commandes, "LibelleLivraison", "Livraison", 120);
            Ui.Colonne(commandes, "NombreArticles", "Articles", 70, "N0", true);
            Ui.Colonne(commandes, "TotalHT", "Total HT", 120, "N3", true);
            Ui.Colonne(commandes, "CodeFacture", "Facture", 130);
            Ui.Colonne(commandes, "LibelleAnnulation", "Annulation", 200);
            commandes.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || !(commandes.Rows[e.RowIndex].DataBoundItem is CommandeResume c)) return;
                string colonne = commandes.Columns[e.ColumnIndex].Name;
                if (colonne == "LibelleStatut")
                    e.CellStyle.ForeColor = Theme.CouleurStatut(c.Statut);
                else if (colonne == "LibelleAnnulation")
                    e.CellStyle.ForeColor = c.AnnulationStatut == StatutAnnulation.Refusee ? Theme.Danger : Theme.Attention;
            };
            Composants.EtatVide(commandes, "Vous n'avez pas encore de commande.");

            var haut = new Panel { Dock = DockStyle.Fill };
            haut.Controls.Add(commandes);
            var nouvelle = Composants.Bouton("Nouvelle commande", (s, e) => NouvelleCommande(), 170);
            nouvelle.Enabled = Session.Utilisateur.CodeClient != null;
            btnModifier = Composants.Bouton("Modifier…", (s, e) => Modifier(), 110);
            btnAnnuler = Composants.Bouton("Annuler la commande…", (s, e) => Annuler(), 180);
            Theme.BoutonDanger(btnAnnuler);
            haut.Controls.Add(Composants.BarreActions(
                nouvelle,
                Composants.Bouton("Détail", (s, e) => Detail(), 100),
                Composants.Bouton("Bon de livraison", (s, e) => BonLivraison(), 150),
                btnModifier, btnAnnuler));
            commandes.SelectionChanged += (s, e) => ActualiserActions();
            haut.Controls.Add(new Label { Text = "Mes commandes", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            factures.Dock = DockStyle.Fill;
            Ui.Colonne(factures, "CodeFacture", "Facture", 130);
            Ui.Colonne(factures, "DateFacture", "Date", 100, "dd/MM/yyyy");
            Ui.Colonne(factures, "NumeroCommande", "Commande", 85, null, true);
            Ui.Colonne(factures, "TotalTTC", "Total TTC", 120, "N3", true);
            Ui.Colonne(factures, "ResteAPayer", "Reste à payer", 120, "N3", true);
            Ui.Colonne(factures, "LibelleStatutPaiement", "Statut", 150);
            Composants.EtatVide(factures, "Aucune facture.");

            var bas = new Panel { Dock = DockStyle.Bottom, Height = 250, Padding = new Padding(0, 12, 0, 0) };
            bas.Controls.Add(factures);
            bas.Controls.Add(Composants.BarreActions(
                Composants.Bouton("Aperçu", (s, e) => Facture(false), 100),
                Composants.Bouton("Télécharger en PDF", (s, e) => Facture(true), 170)));
            bas.Controls.Add(new Label { Text = "Mes factures", Font = Theme.PoliceSousTitre, Dock = DockStyle.Top, Height = 32 });

            Controls.Add(haut);
            Controls.Add(bas);
            Controls.Add(bienvenue);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                commandes.DataSource = new CommandeController().GetCommandes(null, null, null);
                factures.DataSource = new FactureController().GetFactures(new DateTime(2000, 1, 1), DateTime.Today);
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
            ActualiserActions();
        }

        /// <summary>
        /// Modifier / annuler : uniquement tant que la commande n'est pas en préparation
        /// et n'est pas facturée (le contrôleur revérifie ces règles).
        /// </summary>
        private static bool EstModifiable(CommandeResume c)
        {
            return c != null &&
                   (c.Statut == StatutCommande.EnAttenteValidation || c.Statut == StatutCommande.Validee) &&
                   string.IsNullOrEmpty(c.CodeFacture);
        }

        /// <summary>En préparation ou prête, non facturée, sans demande déjà déposée.</summary>
        private static bool PeutDemanderAnnulation(CommandeResume c)
        {
            return c != null &&
                   (c.Statut == StatutCommande.EnPreparation || c.Statut == StatutCommande.Prete) &&
                   string.IsNullOrEmpty(c.CodeFacture) &&
                   c.AnnulationStatut == null;
        }

        /// <summary>
        /// Le bouton d'annulation s'adapte au statut : annulation directe (en attente, validée),
        /// demande d'annulation (en préparation, prête) ; sinon il explique pourquoi c'est impossible.
        /// </summary>
        private void ActualiserActions()
        {
            var c = commandes.CurrentRow?.DataBoundItem as CommandeResume;
            btnModifier.Enabled = EstModifiable(c);
            btnAnnuler.Text = PeutDemanderAnnulation(c) ? "Demander l'annulation…" : "Annuler la commande…";
            btnAnnuler.Enabled = c != null && c.Statut != StatutCommande.Annulee && c.Statut != StatutCommande.Refusee;
        }

        private void NouvelleCommande()
        {
            using (var f = new CommandeForm())
                if (f.ShowDialog(this) == DialogResult.OK)
                    Charger();
        }

        private void Modifier()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            if (!EstModifiable(c))
            {
                MessageBox.Show(this, "Cette commande ne peut plus être modifiée (elle est « " + c.LibelleStatut +
                    " »" + (string.IsNullOrEmpty(c.CodeFacture) ? "" : ", facturée") + ").",
                    "Modification impossible", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var f = new ModifierCommandeForm(c.NumeroCommande))
                if (f.ShowDialog(this) == DialogResult.OK)
                    Charger();
        }

        private void Detail()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            using (var f = new CommandeDetailForm(c.NumeroCommande))
                f.ShowDialog(this);
        }

        /// <summary>
        /// Dernier bon de livraison de la commande choisie : consultation, impression,
        /// et confirmation électronique de la réception.
        /// </summary>
        private void BonLivraison()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;
            try
            {
                var bons = new BonLivraisonController().GetParCommande(c.NumeroCommande);
                if (bons.Count == 0)
                {
                    Ui.Info(this, "Aucun bon de livraison pour la commande n° " + c.NumeroCommande +
                                  " : il sera disponible dès que la livraison sera planifiée.");
                    return;
                }
                BonLivraisonDetailForm.Ouvrir(this, bons[0].IdBonLivraison); // le plus récent
                Charger();
            }
            catch (Exception ex) { Ui.Erreur(this, "Bon de livraison indisponible", ex); }
        }

        private void Annuler()
        {
            if (!(commandes.CurrentRow?.DataBoundItem is CommandeResume c)) return;

            if (PeutDemanderAnnulation(c))
            {
                DemanderAnnulation(c);
                return;
            }

            if (!EstModifiable(c))
            {
                MessageBox.Show(this, RaisonAnnulationImpossible(c), "Annulation impossible",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string motif = Composants.DemanderTexte(this, "Annuler la commande n° " + c.NumeroCommande,
                "Pourquoi annulez-vous cette commande ? (facultatif)", false);
            if (motif == null) return;

            try
            {
                new CommandeController().Annuler(c.NumeroCommande, string.IsNullOrEmpty(motif) ? "Annulée par le client" : motif);
                Ui.Info(this, "Votre commande n° " + c.NumeroCommande + " est annulée.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Annulation impossible", ex); }
            Charger();
        }

        private void DemanderAnnulation(CommandeResume c)
        {
            string motif = Composants.DemanderTexte(this, "Demander l'annulation de la commande n° " + c.NumeroCommande,
                "Votre commande est déjà en préparation : notre service commercial étudiera votre demande.\n" +
                "Pourquoi souhaitez-vous l'annuler ? (obligatoire)", true);
            if (string.IsNullOrWhiteSpace(motif)) return;

            try
            {
                new CommandeController().DemanderAnnulation(c.NumeroCommande, motif);
                Ui.Info(this, "Votre demande d'annulation de la commande n° " + c.NumeroCommande + " est envoyée.\n" +
                              "La préparation est suspendue en attendant la réponse de notre service commercial.");
            }
            catch (Exception ex) { Ui.Erreur(this, "Demande impossible", ex); }
            Charger();
        }

        /// <summary>Message clair selon le statut, avec ce que le client peut encore faire.</summary>
        private static string RaisonAnnulationImpossible(CommandeResume c)
        {
            if (!string.IsNullOrEmpty(c.CodeFacture))
                return "Cette commande est facturée (" + c.CodeFacture + ") : elle ne peut plus être annulée en ligne.\n" +
                       "Contactez notre service commercial.";

            switch (c.AnnulationStatut)
            {
                case StatutAnnulation.Demandee:
                    return "Votre demande d'annulation est en cours d'examen par notre service commercial.";
                case StatutAnnulation.Acceptee:
                    return "Votre demande d'annulation est acceptée : la commande sera annulée dès que la " +
                           "marchandise aura été remise en stock.";
                case StatutAnnulation.Refusee:
                    return "Votre demande d'annulation a été refusée" +
                           (string.IsNullOrEmpty(c.AnnulationReponse) ? "" : " : " + c.AnnulationReponse) +
                           ".\nContactez notre service commercial.";
            }

            switch (c.Statut)
            {
                case StatutCommande.EnCoursLivraison:
                    return "Votre commande est en cours de livraison : elle ne peut plus être annulée en ligne.\n" +
                           "Vous pouvez refuser le colis auprès du livreur.";
                case StatutCommande.Livree:
                    return "Votre commande est livrée : pour un retour, contactez notre service commercial.";
                default:
                    return "Cette commande ne peut plus être annulée (elle est « " + c.LibelleStatut + " »).";
            }
        }

        private void Facture(bool pdf)
        {
            if (!(factures.CurrentRow?.DataBoundItem is FactureResume f)) return;
            try
            {
                using (var impression = new FactureImpression(new FactureController().GetFacture(f.NumeroFacture)))
                {
                    if (pdf) impression.ExporterPdf(this);
                    else impression.Apercu(this);
                }
            }
            catch (Exception ex) { Ui.Erreur(this, "Facture indisponible", ex); }
        }
    }
}
