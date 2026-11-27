using System;
using System.Drawing;
using System.Windows.Forms;
using Controllers;
using Controllers.Exceptions;

namespace GestionCommande
{
    /// <summary>
    /// Changement du mot de passe de l'utilisateur connecté.
    /// En mode « obligatoire » (mot de passe provisoire), annuler = se déconnecter.
    /// </summary>
    public class ChangerMotDePasseForm : Form
    {
        private readonly TextBox txtAncien = new TextBox();
        private readonly TextBox txtNouveau = new TextBox();
        private readonly TextBox txtConfirmation = new TextBox();
        private readonly Label lblMessage = new Label();

        public ChangerMotDePasseForm(bool obligatoire)
        {
            Text = "Changer le mot de passe";
            ClientSize = new Size(440, obligatoire ? 400 : 370);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Surface;
            Font = Theme.Police;

            int y = 20;
            Controls.Add(new Label { Text = "Changer le mot de passe", Font = Theme.PoliceSousTitre, Location = new Point(20, y), AutoSize = true });
            y += 34;

            if (obligatoire)
            {
                Controls.Add(new Label
                {
                    Text = "Votre mot de passe est provisoire : choisissez un mot de passe personnel pour continuer.",
                    ForeColor = Theme.Attention, BackColor = Theme.FondAttention, Padding = new Padding(6),
                    Location = new Point(20, y), Size = new Size(400, 40)
                });
                y += 48;
            }

            Champ("Mot de passe actuel", txtAncien, ref y);
            Champ("Nouveau mot de passe (8 caractères min., lettres et chiffres)", txtNouveau, ref y);
            Champ("Confirmation", txtConfirmation, ref y);

            var afficher = new CheckBox { Text = "Afficher les mots de passe", Location = new Point(20, y - 6), AutoSize = true, ForeColor = Theme.TexteSecondaire };
            afficher.CheckedChanged += (s, e) =>
            {
                foreach (var t in new[] { txtAncien, txtNouveau, txtConfirmation })
                    t.UseSystemPasswordChar = !afficher.Checked;
            };
            Controls.Add(afficher);

            lblMessage.SetBounds(20, y + 18, 400, 36);
            lblMessage.ForeColor = Theme.Danger;
            Controls.Add(lblMessage);

            var valider = new Button { Text = "Enregistrer", Location = new Point(200, ClientSize.Height - 52), Size = new Size(110, 34) };
            var annuler = new Button
            {
                Text = obligatoire ? "Se déconnecter" : "Annuler",
                Location = new Point(316, ClientSize.Height - 52), Size = new Size(104, 34),
                DialogResult = DialogResult.Cancel
            };
            Theme.BoutonPrimaire(valider);
            Theme.BoutonSecondaire(annuler);
            valider.Click += Valider;
            Controls.Add(valider);
            Controls.Add(annuler);
            AcceptButton = valider;
            CancelButton = annuler;
        }

        private void Champ(string libelle, TextBox zone, ref int y)
        {
            Controls.Add(new Label { Text = libelle, ForeColor = Theme.TexteSecondaire, Location = new Point(20, y), AutoSize = true });
            zone.SetBounds(20, y + 20, 400, 28);
            zone.UseSystemPasswordChar = true;
            zone.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(zone);
            y += 58;
        }

        private void Valider(object sender, EventArgs e)
        {
            try
            {
                new AuthController().ChangerMotDePasse(txtAncien.Text, txtNouveau.Text, txtConfirmation.Text);
                MessageBox.Show(this, "Votre mot de passe a été modifié.", "Mot de passe",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (BusinessException ex)
            {
                lblMessage.Text = ex.Message;
            }
        }
    }
}
