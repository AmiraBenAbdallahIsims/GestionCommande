using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Controllers;
using Models;

namespace GestionCommande
{
    /// <summary>
    /// ADMIN : seuils de validation des commandes (table ParametreValidation).
    /// Une commande dont le montant HT ou la remise dépasse un seuil passe en
    /// validation manuelle par un commercial.
    /// </summary>
    public class ParametresForm : Form
    {
        private readonly ParametreController controller = new ParametreController();
        private readonly NumericUpDown numMontant = new NumericUpDown();
        private readonly NumericUpDown numRemise = new NumericUpDown();
        private readonly Label lblInfo = new Label();

        public ParametresForm()
        {
            Text = "Seuils de validation";
            BackColor = Theme.Fond;

            var carte = Theme.Carte("Seuils de validation des commandes");
            carte.SetBounds(0, 0, 620, 310);

            carte.Controls.Add(new Label
            {
                Text = "Une commande est validée automatiquement si son montant et sa remise restent sous ces seuils " +
                       "et que le stock est suffisant. Sinon, elle attend la décision d'un commercial.",
                Location = new Point(16, 48), Size = new Size(586, 40), ForeColor = Theme.TexteSecondaire
            });

            carte.Controls.Add(new Label { Text = "Montant HT maximal (DT)", Location = new Point(16, 104), AutoSize = true });
            numMontant.SetBounds(260, 100, 160, 28);
            numMontant.DecimalPlaces = 3;
            numMontant.Maximum = 100000000;
            numMontant.ThousandsSeparator = true;
            carte.Controls.Add(numMontant);

            carte.Controls.Add(new Label { Text = "Remise maximale (%)", Location = new Point(16, 148), AutoSize = true });
            numRemise.SetBounds(260, 144, 160, 28);
            numRemise.DecimalPlaces = 2;
            numRemise.Maximum = 100;
            carte.Controls.Add(numRemise);

            lblInfo.SetBounds(16, 190, 586, 22);
            lblInfo.ForeColor = Theme.TexteSecondaire;
            carte.Controls.Add(lblInfo);

            var enregistrer = new Button { Text = "Enregistrer", Location = new Point(16, 240), Size = new Size(130, 36) };
            Theme.BoutonPrimaire(enregistrer);
            enregistrer.Click += (s, e) => Enregistrer();
            carte.Controls.Add(enregistrer);

            Controls.Add(carte);
            Load += (s, e) => Charger();
        }

        private void Charger()
        {
            try
            {
                var parametres = controller.GetAll();
                ParametreValidation montant = parametres.First(p => p.Cle == ParametreController.CleSeuilMontant);
                ParametreValidation remise = parametres.First(p => p.Cle == ParametreController.CleSeuilRemise);
                numMontant.Value = montant.Valeur;
                numRemise.Value = remise.Valeur;
                DateTime derniere = parametres.Max(p => p.DateModification);
                lblInfo.Text = "Dernière modification : " + derniere.ToString("dd/MM/yyyy HH:mm");
            }
            catch (Exception ex) { Ui.Erreur(this, "Chargement impossible", ex); }
        }

        private void Enregistrer()
        {
            if (!Ui.Confirmer(this, "Appliquer ces seuils aux prochaines commandes ?"))
                return;

            try
            {
                controller.Modifier(ParametreController.CleSeuilMontant, numMontant.Value);
                controller.Modifier(ParametreController.CleSeuilRemise, numRemise.Value);
                Ui.Info(this, "Seuils enregistrés.");
                Charger();
            }
            catch (Exception ex) { Ui.Erreur(this, "Enregistrement impossible", ex); }
        }
    }
}
