using System;
using System.Windows.Forms;
using Controllers;
using Controllers.Securite;

namespace GestionCommande
{
    internal static class Program
    {
        /// <summary>
        /// Parcours : écran de connexion / inscription → (changement de mot de passe
        /// provisoire obligatoire) → fenêtre principale adaptée au rôle.
        /// La déconnexion ramène à l'écran de connexion.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Toute exception non interceptée par un écran passe par le même affichage
            // (Ui.Erreur) au lieu de fermer brutalement l'application.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Ui.Erreur(null, "Erreur inattendue", e.Exception);

            try
            {
                while (true)
                {
                    using (var accueil = new AccueilForm())
                    {
                        if (accueil.ShowDialog() != DialogResult.OK)
                            return; // fenêtre de connexion fermée : fin de l'application
                    }

                    if (Session.Utilisateur.DoitChangerMotDePasse)
                    {
                        using (var changement = new ChangerMotDePasseForm(true))
                        {
                            if (changement.ShowDialog() != DialogResult.OK)
                            {
                                new AuthController().Deconnecter();
                                continue;
                            }
                        }
                    }

                    bool deconnecte;
                    using (var shell = new ShellForm())
                    {
                        Application.Run(shell);
                        deconnecte = shell.Deconnecte;
                    }

                    if (!deconnecte)
                        return; // fenêtre principale fermée : fin de l'application
                }
            }
            catch (Exception ex)
            {
                Ui.Erreur(null, "Erreur application", ex);
            }
        }
    }
}
