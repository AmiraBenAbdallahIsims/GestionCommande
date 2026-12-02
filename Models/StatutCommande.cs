namespace Models
{
    /// <summary>
    /// Statuts d'une commande (identiques à la contrainte CK_Commande_Statut).
    /// Les transitions autorisées sont centralisées dans Controllers.Workflow.WorkflowCommande.
    /// </summary>
    public static class StatutCommande
    {
        public const string EnAttenteValidation = "EN_ATTENTE_VALIDATION";

        /// <summary>Commande validée : le stock a été retiré.</summary>
        public const string Validee = "VALIDEE";

        public const string Refusee = "REFUSEE";
        public const string EnPreparation = "EN_PREPARATION";
        public const string Prete = "PRETE";
        public const string EnCoursLivraison = "EN_COURS_LIVRAISON";
        public const string Livree = "LIVREE";

        /// <summary>Commande annulée : le stock éventuellement retiré a été réintégré.</summary>
        public const string Annulee = "ANNULEE";

        public static readonly string[] Tous =
        {
            EnAttenteValidation, Validee, Refusee, EnPreparation, Prete, EnCoursLivraison, Livree, Annulee
        };

        /// <summary>Statuts pour lesquels le stock de la commande est retiré.</summary>
        public static readonly string[] AvecStockRetire =
        {
            Validee, EnPreparation, Prete, EnCoursLivraison, Livree
        };

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case EnAttenteValidation: return "En attente de validation";
                case Validee: return "Validée";
                case Refusee: return "Refusée";
                case EnPreparation: return "En préparation";
                case Prete: return "Prête";
                case EnCoursLivraison: return "En cours de livraison";
                case Livree: return "Livrée";
                case Annulee: return "Annulée";
                default: return statut;
            }
        }
    }

    /// <summary>Provenance d'une commande (CK_Commande_Origine).</summary>
    public static class OrigineCommande
    {
        public const string Commercial = "COMMERCIAL";
        public const string Client = "CLIENT";
    }

    /// <summary>
    /// Demande d'annulation d'une commande en préparation ou prête (CK_Commande_AnnulationStatut).
    /// DEMANDEE (par le client) → ACCEPTEE (par le commercial, attente de remise en rayon) ou REFUSEE.
    /// </summary>
    public static class StatutAnnulation
    {
        public const string Demandee = "DEMANDEE";
        public const string Acceptee = "ACCEPTEE";
        public const string Refusee = "REFUSEE";

        /// <summary>Demande en cours : la commande ne doit plus avancer (préparation, livraison).</summary>
        public static bool Bloquante(string statut)
        {
            return statut == Demandee || statut == Acceptee;
        }

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case Demandee: return "Annulation demandée";
                case Acceptee: return "Annulation acceptée (remise en stock à confirmer)";
                case Refusee: return "Annulation refusée";
                default: return "";
            }
        }
    }

    /// <summary>Statuts d'une livraison (CK_Livraison_Statut).</summary>
    public static class StatutLivraison
    {
        public const string Planifiee = "PLANIFIEE";
        public const string EnCours = "EN_COURS";
        public const string Livree = "LIVREE";
        public const string Echec = "ECHEC";
        public const string Retournee = "RETOURNEE";

        public static readonly string[] Tous = { Planifiee, EnCours, Livree, Echec, Retournee };

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case Planifiee: return "Planifiée";
                case EnCours: return "En cours";
                case Livree: return "Livrée";
                case Echec: return "Échec";
                case Retournee: return "Retournée";
                default: return statut;
            }
        }
    }

    /// <summary>Statuts d'un bon de livraison client (CK_BonLivraison_Statut).</summary>
    public static class StatutBonLivraison
    {
        /// <summary>Émis à la planification, remis au livreur avant le départ.</summary>
        public const string Emis = "EMIS";
        /// <summary>Réception confirmée (signature papier ou confirmation électronique).</summary>
        public const string Receptionne = "RECEPTIONNE";
        /// <summary>La livraison a échoué : le bon est clos, un nouveau bon sera émis à la replanification.</summary>
        public const string NonLivre = "NON_LIVRE";

        public static readonly string[] Tous = { Emis, Receptionne, NonLivre };

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case Emis: return "Émis";
                case Receptionne: return "Réceptionné";
                case NonLivre: return "Non livré";
                default: return statut;
            }
        }
    }

    /// <summary>Mode de confirmation de la réception d'un bon (CK_BonLivraison_Mode).</summary>
    public static class ModeConfirmationBon
    {
        /// <summary>Bon papier signé, saisi par le livreur.</summary>
        public const string Signature = "SIGNATURE";
        /// <summary>Confirmation par le client depuis son espace.</summary>
        public const string Electronique = "ELECTRONIQUE";

        public static string Libelle(string mode)
        {
            switch (mode)
            {
                case Signature: return "Signature papier";
                case Electronique: return "Confirmation électronique";
                case null: return "";
                default: return mode;
            }
        }
    }

    /// <summary>Statut de paiement d'une facture client (CK_Facture_StatutPaiement).</summary>
    public static class StatutPaiementFacture
    {
        public const string NonPayee = "NON_PAYEE";
        public const string PartiellementPayee = "PARTIELLEMENT_PAYEE";
        public const string Payee = "PAYEE";

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case NonPayee: return "Non payée";
                case PartiellementPayee: return "Partiellement payée";
                case Payee: return "Payée";
                default: return statut;
            }
        }
    }

    /// <summary>Statut de paiement d'un achat fournisseur (CK_Achat_Statut).</summary>
    public static class StatutPaiementAchat
    {
        public const string NonPaye = "NON_PAYE";
        public const string PartiellementPaye = "PARTIELLEMENT_PAYE";
        public const string Paye = "PAYE";

        public static string Libelle(string statut)
        {
            switch (statut)
            {
                case NonPaye: return "Non payé";
                case PartiellementPaye: return "Partiellement payé";
                case Paye: return "Payé";
                default: return statut;
            }
        }
    }

    /// <summary>Modes de règlement (CK_Paiement_Mode, CK_PaiementF_Mode).</summary>
    public static class ModePaiement
    {
        public const string Especes = "ESPECES";
        public const string Virement = "VIREMENT";
        public const string Cheque = "CHEQUE";

        /// <summary>Carte : paiements clients uniquement.</summary>
        public const string Carte = "CARTE";

        public static readonly string[] Clients = { Especes, Virement, Cheque, Carte };
        public static readonly string[] Fournisseurs = { Especes, Virement, Cheque };

        public static string Libelle(string mode)
        {
            switch (mode)
            {
                case Especes: return "Espèces";
                case Virement: return "Virement";
                case Cheque: return "Chèque";
                case Carte: return "Carte";
                default: return mode;
            }
        }
    }

    /// <summary>
    /// Valeurs possibles de MouvementStock.TypeMouvement
    /// (identiques à la contrainte CK_MouvementStock_Type en base).
    /// </summary>
    public static class TypeMouvementStock
    {
        public const string Entree = "ENTREE";
        public const string Sortie = "SORTIE";

        /// <summary>Correction d'inventaire : Quantite = écart signé.</summary>
        public const string Ajustement = "AJUSTEMENT";
    }

    /// <summary>Codes des rôles (table Role). Pas de DIRECTEUR.</summary>
    public static class CodesRole
    {
        public const string Admin = "ADMIN";
        public const string Commercial = "COMMERCIAL";
        public const string ResponsableStock = "RESPONSABLE_STOCK";
        public const string ResponsableLogistique = "RESPONSABLE_LOGISTIQUE";
        public const string Livreur = "LIVREUR";
        public const string Comptable = "COMPTABLE";

        /// <summary>Rôle externe, attribué automatiquement à l'inscription publique.</summary>
        public const string Client = "CLIENT";

        public static readonly string[] Internes =
        {
            Admin, Commercial, ResponsableStock, ResponsableLogistique, Livreur, Comptable
        };

        public static string Libelle(string code)
        {
            switch (code)
            {
                case Admin: return "Administrateur";
                case Commercial: return "Commercial";
                case ResponsableStock: return "Responsable stock";
                case ResponsableLogistique: return "Responsable logistique";
                case Livreur: return "Livreur";
                case Comptable: return "Comptable";
                case Client: return "Client";
                default: return code;
            }
        }
    }
}
