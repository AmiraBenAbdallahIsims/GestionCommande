/* =====================================================================
   GestionCommande - Évolution ERP (comptes, rôles, workflow, livraisons,
   paiements, fournisseurs, achats)
   ---------------------------------------------------------------------
   Prérequis : 01_Evolution_Stock_Facturation.sql déjà exécuté.
   - IDEMPOTENT : réexécutable sans erreur ni perte de données.
   - Aucune table existante n'est recréée. Seule la contrainte de statut
     des commandes est remplacée (nouveaux statuts du workflow), avec
     migration des valeurs existantes.
   - Compte administrateur initial :
       email : admin@erp.local   mot de passe provisoire : Admin@2026
       (changement obligatoire à la première connexion)
   ===================================================================== */

USE GestionCommande;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ---------------------------------------------------------------------
   1. RÔLES (pas de DIRECTEUR)
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Role', 'U') IS NULL
    CREATE TABLE dbo.Role
    (
        CodeRole  NVARCHAR(30) NOT NULL CONSTRAINT PK_Role PRIMARY KEY,
        Libelle   NVARCHAR(60) NOT NULL,
        Interne   BIT NOT NULL CONSTRAINT DF_Role_Interne DEFAULT (1)
    );

MERGE dbo.Role AS cible
USING (VALUES
    (N'ADMIN',                  N'Administrateur',          1),
    (N'COMMERCIAL',             N'Commercial',              1),
    (N'RESPONSABLE_STOCK',      N'Responsable stock',       1),
    (N'RESPONSABLE_LOGISTIQUE', N'Responsable logistique',  1),
    (N'LIVREUR',                N'Livreur',                 1),
    (N'COMPTABLE',              N'Comptable',               1),
    (N'CLIENT',                 N'Client',                  0)
) AS source (CodeRole, Libelle, Interne)
ON cible.CodeRole = source.CodeRole
WHEN MATCHED THEN UPDATE SET Libelle = source.Libelle, Interne = source.Interne
WHEN NOT MATCHED THEN INSERT (CodeRole, Libelle, Interne)
     VALUES (source.CodeRole, source.Libelle, source.Interne);

/* ---------------------------------------------------------------------
   2. UTILISATEURS
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Utilisateur', 'U') IS NULL
    CREATE TABLE dbo.Utilisateur
    (
        IdUtilisateur          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Utilisateur PRIMARY KEY,
        Nom                    NVARCHAR(100) NOT NULL,
        Prenom                 NVARCHAR(100) NOT NULL,
        Email                  NVARCHAR(150) NOT NULL,
        -- PBKDF2-SHA256 : hash et sel en Base64, nombre d'itérations stocké
        MotDePasseHash         NVARCHAR(100) NOT NULL,
        MotDePasseSel          NVARCHAR(50)  NOT NULL,
        Iterations             INT NOT NULL,
        CodeRole               NVARCHAR(30) NOT NULL
                               CONSTRAINT FK_Utilisateur_Role REFERENCES dbo.Role(CodeRole),
        Actif                  BIT NOT NULL CONSTRAINT DF_Utilisateur_Actif DEFAULT (1),
        DoitChangerMotDePasse  BIT NOT NULL CONSTRAINT DF_Utilisateur_DoitChanger DEFAULT (0),
        DateCreation           DATETIME2 NOT NULL CONSTRAINT DF_Utilisateur_DateCreation DEFAULT (SYSDATETIME()),
        DerniereConnexion      DATETIME2 NULL,
        CONSTRAINT UQ_Utilisateur_Email UNIQUE (Email)
    );

-- Migration éventuelle d'un ancien rôle DIRECTEUR -> ADMIN, puis suppression du rôle.
IF EXISTS (SELECT 1 FROM dbo.Role WHERE CodeRole = N'DIRECTEUR')
BEGIN
    UPDATE dbo.Utilisateur SET CodeRole = N'ADMIN' WHERE CodeRole = N'DIRECTEUR';
    DELETE FROM dbo.Role WHERE CodeRole = N'DIRECTEUR';
END;

-- Administrateur initial (mot de passe provisoire : Admin@2026)
IF NOT EXISTS (SELECT 1 FROM dbo.Utilisateur WHERE CodeRole = N'ADMIN')
    INSERT INTO dbo.Utilisateur
        (Nom, Prenom, Email, MotDePasseHash, MotDePasseSel, Iterations, CodeRole, Actif, DoitChangerMotDePasse)
    VALUES
        (N'Administrateur', N'ERP', N'admin@erp.local',
         N'bgW4SkO1xbqu1igfMHi+fBpQtoFAEtsvhutYCuZIoJM=', N'VylI8a7C5rlJcVn6IrmOaA==',
         100000, N'ADMIN', 1, 1);

/* ---------------------------------------------------------------------
   3. PARAMÈTRES DE VALIDATION (modifiables par l'ADMIN uniquement)
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.ParametreValidation', 'U') IS NULL
    CREATE TABLE dbo.ParametreValidation
    (
        Cle                    NVARCHAR(50) NOT NULL CONSTRAINT PK_ParametreValidation PRIMARY KEY,
        Valeur                 DECIMAL(12,3) NOT NULL CONSTRAINT CK_ParametreValidation_Valeur CHECK (Valeur >= 0),
        Description            NVARCHAR(200) NOT NULL,
        DateModification       DATETIME2 NOT NULL CONSTRAINT DF_ParametreValidation_Date DEFAULT (SYSDATETIME()),
        ModifieParUtilisateurId INT NULL CONSTRAINT FK_ParametreValidation_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur)
    );

IF NOT EXISTS (SELECT 1 FROM dbo.ParametreValidation WHERE Cle = N'SEUIL_MONTANT')
    INSERT INTO dbo.ParametreValidation (Cle, Valeur, Description)
    VALUES (N'SEUIL_MONTANT', 5000, N'Montant HT au-delà duquel une commande doit être validée manuellement (DT)');

IF NOT EXISTS (SELECT 1 FROM dbo.ParametreValidation WHERE Cle = N'SEUIL_REMISE')
    INSERT INTO dbo.ParametreValidation (Cle, Valeur, Description)
    VALUES (N'SEUIL_REMISE', 10, N'Remise (%) au-delà de laquelle une commande doit être validée manuellement');

/* ---------------------------------------------------------------------
   4. FOURNISSEURS (fiches internes, pas de compte)
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Fournisseur', 'U') IS NULL
    CREATE TABLE dbo.Fournisseur
    (
        IdFournisseur  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Fournisseur PRIMARY KEY,
        Nom            NVARCHAR(150) NOT NULL,
        Email          NVARCHAR(150) NULL,
        Telephone      NVARCHAR(20)  NULL,
        Adresse        NVARCHAR(250) NULL,
        Actif          BIT NOT NULL CONSTRAINT DF_Fournisseur_Actif DEFAULT (1),
        DateCreation   DATETIME2 NOT NULL CONSTRAINT DF_Fournisseur_DateCreation DEFAULT (SYSDATETIME())
    );

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_Fournisseur_Email')
    CREATE UNIQUE INDEX UQ_Fournisseur_Email ON dbo.Fournisseur(Email) WHERE Email IS NOT NULL;
GO

/* ---------------------------------------------------------------------
   5. CLIENT : lien avec le compte utilisateur, email unique
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Client', 'UtilisateurId') IS NULL
    ALTER TABLE dbo.Client ADD UtilisateurId INT NULL
        CONSTRAINT FK_Client_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_Client_Utilisateur')
    CREATE UNIQUE INDEX UQ_Client_Utilisateur ON dbo.Client(UtilisateurId) WHERE UtilisateurId IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'UQ_Client_Email')
    CREATE UNIQUE INDEX UQ_Client_Email ON dbo.Client(Email);

/* ---------------------------------------------------------------------
   6. ARTICLE : fournisseur principal (optionnel)
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Article', 'FournisseurId') IS NULL
    ALTER TABLE dbo.Article ADD FournisseurId INT NULL
        CONSTRAINT FK_Article_Fournisseur REFERENCES dbo.Fournisseur(IdFournisseur);
GO

/* ---------------------------------------------------------------------
   7. COMMANDE : nouveaux statuts du workflow + traçabilité
   --------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints
               WHERE name = 'CK_Commande_Statut' AND definition LIKE '%EN_ATTENTE_VALIDATION%')
BEGIN
    IF OBJECT_ID('dbo.CK_Commande_Statut', 'C') IS NOT NULL
        ALTER TABLE dbo.Commande DROP CONSTRAINT CK_Commande_Statut;
    IF OBJECT_ID('dbo.DF_Commande_Statut', 'D') IS NOT NULL
        ALTER TABLE dbo.Commande DROP CONSTRAINT DF_Commande_Statut;
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Commande_DateCommande')
        DROP INDEX IX_Commande_DateCommande ON dbo.Commande;

    -- « EN_ATTENTE_VALIDATION » fait 21 caractères : élargissement de la colonne.
    ALTER TABLE dbo.Commande ALTER COLUMN Statut NVARCHAR(30) NOT NULL;
END;
GO

-- Migration des anciennes valeurs (la facture d'une commande « Facturee » est conservée).
UPDATE dbo.Commande SET Statut = N'VALIDEE' WHERE Statut IN (N'Validee', N'Facturee');
UPDATE dbo.Commande SET Statut = N'ANNULEE' WHERE Statut = N'Annulee';

IF OBJECT_ID('dbo.CK_Commande_Statut', 'C') IS NULL
    ALTER TABLE dbo.Commande ADD CONSTRAINT CK_Commande_Statut CHECK (Statut IN
        (N'EN_ATTENTE_VALIDATION', N'VALIDEE', N'REFUSEE', N'EN_PREPARATION',
         N'PRETE', N'EN_COURS_LIVRAISON', N'LIVREE', N'ANNULEE'));

IF OBJECT_ID('dbo.DF_Commande_Statut', 'D') IS NULL
    ALTER TABLE dbo.Commande ADD CONSTRAINT DF_Commande_Statut
        DEFAULT (N'EN_ATTENTE_VALIDATION') FOR Statut;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Commande_DateCommande')
    CREATE INDEX IX_Commande_DateCommande ON dbo.Commande(DateCommande) INCLUDE (Statut, CodeClient);

IF COL_LENGTH('dbo.Commande', 'Origine') IS NULL
    ALTER TABLE dbo.Commande ADD Origine NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Commande_Origine DEFAULT (N'COMMERCIAL')
        CONSTRAINT CK_Commande_Origine CHECK (Origine IN (N'COMMERCIAL', N'CLIENT'));

IF COL_LENGTH('dbo.Commande', 'CreeParUtilisateurId') IS NULL
    ALTER TABLE dbo.Commande ADD CreeParUtilisateurId INT NULL
        CONSTRAINT FK_Commande_CreePar REFERENCES dbo.Utilisateur(IdUtilisateur);

IF COL_LENGTH('dbo.Commande', 'ValideParUtilisateurId') IS NULL
    ALTER TABLE dbo.Commande ADD ValideParUtilisateurId INT NULL
        CONSTRAINT FK_Commande_ValidePar REFERENCES dbo.Utilisateur(IdUtilisateur);

IF COL_LENGTH('dbo.Commande', 'DateValidation') IS NULL
    ALTER TABLE dbo.Commande ADD DateValidation DATETIME2 NULL;

IF COL_LENGTH('dbo.Commande', 'MotifRefus') IS NULL
    ALTER TABLE dbo.Commande ADD MotifRefus NVARCHAR(250) NULL;

IF COL_LENGTH('dbo.Commande', 'RemisePourcent') IS NULL
    ALTER TABLE dbo.Commande ADD RemisePourcent DECIMAL(5,2) NOT NULL
        CONSTRAINT DF_Commande_RemisePourcent DEFAULT (0)
        CONSTRAINT CK_Commande_RemisePourcent CHECK (RemisePourcent >= 0 AND RemisePourcent <= 100);
GO

/* ---------------------------------------------------------------------
   8. HISTORIQUE DES STATUTS DE COMMANDE
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.HistoriqueStatutCommande', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.HistoriqueStatutCommande
    (
        IdHistorique    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistoriqueStatutCommande PRIMARY KEY,
        NumeroCommande  INT NOT NULL CONSTRAINT FK_HistoriqueStatut_Commande REFERENCES dbo.Commande(NumeroCommande),
        AncienStatut    NVARCHAR(30) NULL,
        NouveauStatut   NVARCHAR(30) NOT NULL,
        DateChangement  DATETIME2 NOT NULL CONSTRAINT DF_HistoriqueStatut_Date DEFAULT (SYSDATETIME()),
        -- NULL = action du système (validation automatique, migration)
        IdUtilisateur   INT NULL CONSTRAINT FK_HistoriqueStatut_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur),
        Motif           NVARCHAR(250) NULL
    );

    CREATE INDEX IX_HistoriqueStatut_Commande ON dbo.HistoriqueStatutCommande(NumeroCommande, DateChangement);

    -- Point de départ pour les commandes existantes.
    INSERT INTO dbo.HistoriqueStatutCommande (NumeroCommande, AncienStatut, NouveauStatut, DateChangement, Motif)
    SELECT NumeroCommande, NULL, Statut, DateCommande, N'Reprise des commandes existantes (migration ERP)'
    FROM dbo.Commande;
END;

/* ---------------------------------------------------------------------
   9. MOUVEMENT DE STOCK : utilisateur, fournisseur, achat
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.MouvementStock', 'IdUtilisateur') IS NULL
    ALTER TABLE dbo.MouvementStock ADD IdUtilisateur INT NULL
        CONSTRAINT FK_MouvementStock_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur);

IF COL_LENGTH('dbo.MouvementStock', 'FournisseurId') IS NULL
    ALTER TABLE dbo.MouvementStock ADD FournisseurId INT NULL
        CONSTRAINT FK_MouvementStock_Fournisseur REFERENCES dbo.Fournisseur(IdFournisseur);
GO

/* ---------------------------------------------------------------------
   10. ACHATS FOURNISSEUR (réceptions de marchandise)
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.AchatFournisseur', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.AchatFournisseur
    (
        IdAchat               INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AchatFournisseur PRIMARY KEY,
        IdFournisseur         INT NOT NULL CONSTRAINT FK_Achat_Fournisseur REFERENCES dbo.Fournisseur(IdFournisseur),
        NumeroBonLivraison    NVARCHAR(50) NOT NULL,
        DateAchat             DATETIME2 NOT NULL CONSTRAINT DF_Achat_Date DEFAULT (SYSDATETIME()),
        MontantTotal          DECIMAL(12,3) NOT NULL CONSTRAINT CK_Achat_Montant CHECK (MontantTotal > 0),
        Statut                NVARCHAR(20) NOT NULL CONSTRAINT DF_Achat_Statut DEFAULT (N'NON_PAYE')
                              CONSTRAINT CK_Achat_Statut CHECK (Statut IN (N'NON_PAYE', N'PARTIELLEMENT_PAYE', N'PAYE')),
        Annule                BIT NOT NULL CONSTRAINT DF_Achat_Annule DEFAULT (0),
        MotifAnnulation       NVARCHAR(250) NULL,
        DateAnnulation        DATETIME2 NULL,
        CreeParUtilisateurId  INT NOT NULL CONSTRAINT FK_Achat_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur),
        CONSTRAINT CK_Achat_MotifAnnulation CHECK (Annule = 0 OR MotifAnnulation IS NOT NULL)
    );

    -- Un même bon de livraison ne peut pas être saisi deux fois (hors achats annulés).
    CREATE UNIQUE INDEX UQ_Achat_Bon ON dbo.AchatFournisseur(IdFournisseur, NumeroBonLivraison) WHERE Annule = 0;
END;

IF OBJECT_ID('dbo.DetailAchat', 'U') IS NULL
    CREATE TABLE dbo.DetailAchat
    (
        IdDetailAchat      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DetailAchat PRIMARY KEY,
        IdAchat            INT NOT NULL CONSTRAINT FK_DetailAchat_Achat REFERENCES dbo.AchatFournisseur(IdAchat),
        CodeArticle        INT NOT NULL CONSTRAINT FK_DetailAchat_Article REFERENCES dbo.Article(CodeArticle),
        Quantite           INT NOT NULL CONSTRAINT CK_DetailAchat_Quantite CHECK (Quantite > 0),
        PrixAchatUnitaire  DECIMAL(12,3) NOT NULL CONSTRAINT CK_DetailAchat_Prix CHECK (PrixAchatUnitaire > 0)
    );

IF COL_LENGTH('dbo.MouvementStock', 'AchatId') IS NULL
    ALTER TABLE dbo.MouvementStock ADD AchatId INT NULL
        CONSTRAINT FK_MouvementStock_Achat REFERENCES dbo.AchatFournisseur(IdAchat);

/* ---------------------------------------------------------------------
   11. PAIEMENTS FOURNISSEUR (IdAchat NULL = avance)
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.PaiementFournisseur', 'U') IS NULL
    CREATE TABLE dbo.PaiementFournisseur
    (
        IdPaiementFournisseur INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PaiementFournisseur PRIMARY KEY,
        IdFournisseur         INT NOT NULL CONSTRAINT FK_PaiementF_Fournisseur REFERENCES dbo.Fournisseur(IdFournisseur),
        IdAchat               INT NULL CONSTRAINT FK_PaiementF_Achat REFERENCES dbo.AchatFournisseur(IdAchat),
        Montant               DECIMAL(12,3) NOT NULL CONSTRAINT CK_PaiementF_Montant CHECK (Montant > 0),
        DatePaiement          DATETIME2 NOT NULL CONSTRAINT DF_PaiementF_Date DEFAULT (SYSDATETIME()),
        Mode                  NVARCHAR(20) NOT NULL
                              CONSTRAINT CK_PaiementF_Mode CHECK (Mode IN (N'ESPECES', N'VIREMENT', N'CHEQUE')),
        Reference             NVARCHAR(100) NULL,
        Annule                BIT NOT NULL CONSTRAINT DF_PaiementF_Annule DEFAULT (0),
        MotifAnnulation       NVARCHAR(250) NULL,
        DateAnnulation        DATETIME2 NULL,
        CreeParUtilisateurId  INT NOT NULL CONSTRAINT FK_PaiementF_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur),
        CONSTRAINT CK_PaiementF_MotifAnnulation CHECK (Annule = 0 OR MotifAnnulation IS NOT NULL)
    );

/* ---------------------------------------------------------------------
   12. FACTURE : remise et statut de paiement ; PAIEMENTS CLIENTS
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Facture', 'RemisePourcent') IS NULL
    ALTER TABLE dbo.Facture ADD RemisePourcent DECIMAL(5,2) NOT NULL
        CONSTRAINT DF_Facture_RemisePourcent DEFAULT (0);

IF COL_LENGTH('dbo.Facture', 'MontantRemise') IS NULL
    ALTER TABLE dbo.Facture ADD MontantRemise DECIMAL(12,3) NOT NULL
        CONSTRAINT DF_Facture_MontantRemise DEFAULT (0);

IF COL_LENGTH('dbo.Facture', 'StatutPaiement') IS NULL
    ALTER TABLE dbo.Facture ADD StatutPaiement NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Facture_StatutPaiement DEFAULT (N'NON_PAYEE')
        CONSTRAINT CK_Facture_StatutPaiement CHECK (StatutPaiement IN (N'NON_PAYEE', N'PARTIELLEMENT_PAYEE', N'PAYEE'));
GO

IF OBJECT_ID('dbo.Paiement', 'U') IS NULL
    CREATE TABLE dbo.Paiement
    (
        IdPaiement            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Paiement PRIMARY KEY,
        NumeroFacture         INT NOT NULL CONSTRAINT FK_Paiement_Facture REFERENCES dbo.Facture(NumeroFacture),
        Montant               DECIMAL(12,3) NOT NULL CONSTRAINT CK_Paiement_Montant CHECK (Montant > 0),
        DatePaiement          DATETIME2 NOT NULL CONSTRAINT DF_Paiement_Date DEFAULT (SYSDATETIME()),
        Mode                  NVARCHAR(20) NOT NULL
                              CONSTRAINT CK_Paiement_Mode CHECK (Mode IN (N'ESPECES', N'VIREMENT', N'CHEQUE', N'CARTE')),
        Reference             NVARCHAR(100) NULL,
        Annule                BIT NOT NULL CONSTRAINT DF_Paiement_Annule DEFAULT (0),
        MotifAnnulation       NVARCHAR(250) NULL,
        CreeParUtilisateurId  INT NOT NULL CONSTRAINT FK_Paiement_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur),
        CONSTRAINT CK_Paiement_MotifAnnulation CHECK (Annule = 0 OR MotifAnnulation IS NOT NULL)
    );

/* ---------------------------------------------------------------------
   13. LIVRAISONS + HISTORIQUE
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Livraison', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Livraison
    (
        IdLivraison           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Livraison PRIMARY KEY,
        NumeroCommande        INT NOT NULL CONSTRAINT FK_Livraison_Commande REFERENCES dbo.Commande(NumeroCommande),
        IdLivreur             INT NOT NULL CONSTRAINT FK_Livraison_Livreur REFERENCES dbo.Utilisateur(IdUtilisateur),
        AdresseLivraison      NVARCHAR(250) NOT NULL,
        DatePlanifiee         DATE NOT NULL,
        Statut                NVARCHAR(20) NOT NULL CONSTRAINT DF_Livraison_Statut DEFAULT (N'PLANIFIEE')
                              CONSTRAINT CK_Livraison_Statut CHECK (Statut IN
                                  (N'PLANIFIEE', N'EN_COURS', N'LIVREE', N'ECHEC', N'RETOURNEE')),
        Commentaire           NVARCHAR(500) NULL,
        DateLivraison         DATETIME2 NULL,
        DateCreation          DATETIME2 NOT NULL CONSTRAINT DF_Livraison_DateCreation DEFAULT (SYSDATETIME()),
        CreeParUtilisateurId  INT NOT NULL CONSTRAINT FK_Livraison_CreePar REFERENCES dbo.Utilisateur(IdUtilisateur)
    );

    CREATE INDEX IX_Livraison_Livreur ON dbo.Livraison(IdLivreur, Statut);
    CREATE INDEX IX_Livraison_Commande ON dbo.Livraison(NumeroCommande);
END;

IF OBJECT_ID('dbo.HistoriqueLivraison', 'U') IS NULL
    CREATE TABLE dbo.HistoriqueLivraison
    (
        IdHistorique     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_HistoriqueLivraison PRIMARY KEY,
        IdLivraison      INT NOT NULL CONSTRAINT FK_HistoriqueLivraison_Livraison REFERENCES dbo.Livraison(IdLivraison),
        AncienStatut     NVARCHAR(20) NULL,
        NouveauStatut    NVARCHAR(20) NOT NULL,
        DateChangement   DATETIME2 NOT NULL CONSTRAINT DF_HistoriqueLivraison_Date DEFAULT (SYSDATETIME()),
        IdUtilisateur    INT NOT NULL CONSTRAINT FK_HistoriqueLivraison_Utilisateur REFERENCES dbo.Utilisateur(IdUtilisateur),
        Commentaire      NVARCHAR(500) NULL
    );

COMMIT TRANSACTION;
GO

PRINT 'Évolution ERP terminée.';
