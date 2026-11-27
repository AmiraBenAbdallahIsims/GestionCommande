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
    /// Page d'accueil adaptée au rôle : quelques indicateurs utiles + la file
    /// d'actions principale du rôle (réutilise les pages existantes).
    /// </summary>
    public class TableauRoleForm : Form
    {
        public TableauRoleForm()
        {
            Text = "Accueil";
            BackColor = Theme.Fond;
            Load += (s, e) => Construire();
        }

        private void Construire()
        {
            string role = Session.Utilisateur.CodeRole;
            DateTime debutMois = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            try
            {
                Panel[] cartes;
                Form page;

                switch (role)
                {
                    case CodesRole.Commercial:
                    case CodesRole.Admin:
                    {
                        var aValider = new CommandeController().GetCommandesAValider();
                        IndicateursCles k = new StatistiquesController().GetIndicateurs(debutMois, DateTime.Today);
                        cartes = role == CodesRole.Admin
                            ? new[]
                            {
                                Composants.Kpi("À valider par moi", aValider.Count.ToString(), aValider.Count > 0 ? Theme.Attention : (Color?)null),
                                Composants.Kpi("Commandes du mois", k.NombreCommandes.ToString()),
                                Composants.Kpi("CA HT du mois", Ui.Montant(k.ChiffreAffairesHT)),
                                Composants.Kpi("Dettes fournisseurs", Ui.Montant(new AchatController().GetTotalDettes())),
                                Composants.Kpi("Alertes stock", k.NombreArticlesSousSeuil.ToString(), k.NombreArticlesSousSeuil > 0 ? Theme.Danger : (Color?)null)
                            }
                            : new[]
                            {
                                Composants.Kpi("À valider par moi", aValider.Count.ToString(), aValider.Count > 0 ? Theme.Attention : (Color?)null),
                                Composants.Kpi("En attente (total)", k.CommandesEnAttente.ToString()),
                                Composants.Kpi("En cours", k.CommandesEnCours.ToString()),
                                Composants.Kpi("Livrées ce mois", k.CommandesTerminees.ToString(), Theme.Succes),
                                Composants.Kpi("CA HT du mois", Ui.Montant(k.ChiffreAffairesHT))
                            };
                        page = new ValidationCommandesForm();
                        break;
                    }

                    case CodesRole.ResponsableStock:
                    {
                        var commandes = new CommandeController().GetCommandes(null, null, null);
                        int alertes = new StockController().GetArticlesSousSeuil().Count;
                        cartes = new[]
                        {
                            Composants.Kpi("À préparer", commandes.Count(c => c.Statut == StatutCommande.Validee).ToString(), Theme.Attention),
                            Composants.Kpi("En préparation", commandes.Count(c => c.Statut == StatutCommande.EnPreparation).ToString()),
                            Composants.Kpi("Prêtes", commandes.Count(c => c.Statut == StatutCommande.Prete).ToString(), Theme.Succes),
                            Composants.Kpi("Alertes stock faible", alertes.ToString(), alertes > 0 ? Theme.Danger : (Color?)null)
                        };
                        page = new PreparationForm();
                        break;
                    }

                    case CodesRole.ResponsableLogistique:
                    {
                        var livraisons = new LivraisonController().GetLivraisons(null, null, null);
                        cartes = new[]
                        {
                            Composants.Kpi("Prêtes à planifier", new LivraisonController().GetCommandesPretes().Count.ToString(), Theme.Attention),
                            Composants.Kpi("Prévues aujourd'hui", livraisons.Count(l => l.DatePlanifiee.Date == DateTime.Today && l.Statut == StatutLivraison.Planifiee).ToString()),
                            Composants.Kpi("En cours", livraisons.Count(l => l.Statut == StatutLivraison.EnCours).ToString()),
                            Composants.Kpi("Échecs à traiter", livraisons.Count(l => l.Statut == StatutLivraison.Echec).ToString(), Theme.Danger)
                        };
                        page = new LivraisonsForm();
                        break;
                    }

                    case CodesRole.Livreur:
                    {
                        var miennes = new LivraisonController().GetLivraisons(null, null, null);
                        cartes = new[]
                        {
                            Composants.Kpi("À livrer aujourd'hui", miennes.Count(l => l.DatePlanifiee.Date <= DateTime.Today && l.Statut == StatutLivraison.Planifiee).ToString(), Theme.Attention),
                            Composants.Kpi("En cours", miennes.Count(l => l.Statut == StatutLivraison.EnCours).ToString()),
                            Composants.Kpi("Livrées ce mois", miennes.Count(l => l.Statut == StatutLivraison.Livree && l.DateLivraison >= debutMois).ToString(), Theme.Succes)
                        };
                        page = new MesLivraisonsForm();
                        break;
                    }

                    case CodesRole.Comptable:
                    {
                        var impayees = new FactureController().GetFactures(new DateTime(2000, 1, 1), DateTime.Today)
                            .Where(f => f.StatutPaiement != StatutPaiementFacture.Payee).ToList();
                        int aFacturer = new CommandeController().GetCommandes(null, null, null)
                            .Count(c => StatutCommande.AvecStockRetire.Contains(c.Statut) && c.CodeFacture == null);
                        cartes = new[]
                        {
                            Composants.Kpi("Commandes à facturer", aFacturer.ToString(), Theme.Attention),
                            Composants.Kpi("Factures impayées", impayees.Count.ToString(), impayees.Count > 0 ? Theme.Danger : (Color?)null),
                            Composants.Kpi("Reste à encaisser", Ui.Montant(impayees.Sum(f => f.ResteAPayer))),
                            Composants.Kpi("Dettes fournisseurs", Ui.Montant(new AchatController().GetTotalDettes()))
                        };
                        page = new ComptabiliteForm();
                        break;
                    }

                    default: // CLIENT
                        Composants.Incorporer(new EspaceClientForm(), this);
                        return;
                }

                var hote = new Panel { Dock = DockStyle.Fill };
                Controls.Add(hote);
                Controls.Add(Composants.BandeKpi(cartes));
                Composants.Incorporer(page, hote);
            }
            catch (Exception ex)
            {
                Ui.Erreur(this, "Chargement du tableau de bord impossible", ex);
            }
        }
    }
}
