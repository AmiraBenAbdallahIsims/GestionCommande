/* =====================================================================
   GestionCommande - Évolution du schéma (Stock, Facturation, Analytics)
   ---------------------------------------------------------------------
   - Script IDEMPOTENT : peut être exécuté plusieurs fois sans erreur.
   - Uniquement des AJOUTS : aucune table existante n'est recréée,
     aucune relation existante n'est modifiée.
   - Après exécution : dans Visual Studio, ouvrir
     DataAccess\GestionCommandeModel.edmx > clic droit >
     "Mettre à jour le modèle à partir de la base de données" si besoin.
   ===================================================================== */

USE GestionCommande;
GO

-- Options requises pour la colonne calculée persistée Facture.CodeFacture
-- (sqlcmd désactive QUOTED_IDENTIFIER par défaut).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

/* ---------------------------------------------------------------------
   1. ARTICLE : stock, seuil minimum, taux de TVA
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Article', 'StockActuel') IS NULL
    ALTER TABLE dbo.Article ADD StockActuel INT NOT NULL
        CONSTRAINT DF_Article_StockActuel DEFAULT (0);

IF COL_LENGTH('dbo.Article', 'SeuilMinimum') IS NULL
    ALTER TABLE dbo.Article ADD SeuilMinimum INT NOT NULL
        CONSTRAINT DF_Article_SeuilMinimum DEFAULT (0);

-- Taux de TVA en pourcentage (Tunisie : 7, 13 ou 19). Prix unitaire = HT.
IF COL_LENGTH('dbo.Article', 'TauxTVA') IS NULL
    ALTER TABLE dbo.Article ADD TauxTVA DECIMAL(5,2) NOT NULL
        CONSTRAINT DF_Article_TauxTVA DEFAULT (19.00);
GO

IF OBJECT_ID('dbo.CK_Article_StockActuel', 'C') IS NULL
    ALTER TABLE dbo.Article ADD CONSTRAINT CK_Article_StockActuel
        CHECK (StockActuel >= 0);

IF OBJECT_ID('dbo.CK_Article_SeuilMinimum', 'C') IS NULL
    ALTER TABLE dbo.Article ADD CONSTRAINT CK_Article_SeuilMinimum
        CHECK (SeuilMinimum >= 0);

IF OBJECT_ID('dbo.CK_Article_TauxTVA', 'C') IS NULL
    ALTER TABLE dbo.Article ADD CONSTRAINT CK_Article_TauxTVA
        CHECK (TauxTVA >= 0 AND TauxTVA <= 100);

/* ---------------------------------------------------------------------
   2. COMMANDE : statut
      Les commandes existantes ont été enregistrées par l'application
      actuelle (enregistrer = valider) -> statut 'Validee'.
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.Commande', 'Statut') IS NULL
    ALTER TABLE dbo.Commande ADD Statut NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Commande_Statut DEFAULT (N'Validee');
GO

IF OBJECT_ID('dbo.CK_Commande_Statut', 'C') IS NULL
    ALTER TABLE dbo.Commande ADD CONSTRAINT CK_Commande_Statut
        CHECK (Statut IN (N'Validee', N'Facturee', N'Annulee'));

/* ---------------------------------------------------------------------
   3. LIGNECOMMANDE : prix unitaire figé au moment de la commande
      Reprise des lignes existantes avec le prix actuel de l'article.
   --------------------------------------------------------------------- */
IF COL_LENGTH('dbo.LigneCommande', 'PrixUnitaire') IS NULL
    ALTER TABLE dbo.LigneCommande ADD PrixUnitaire DECIMAL(10,2) NULL;
GO

UPDATE lc
SET    lc.PrixUnitaire = a.PrixUnitaire
FROM   dbo.LigneCommande lc
JOIN   dbo.Article a ON a.CodeArticle = lc.CodeArticle
WHERE  lc.PrixUnitaire IS NULL;

IF EXISTS (SELECT 1 FROM sys.columns
           WHERE object_id = OBJECT_ID('dbo.LigneCommande')
             AND name = 'PrixUnitaire' AND is_nullable = 1)
    ALTER TABLE dbo.LigneCommande ALTER COLUMN PrixUnitaire DECIMAL(10,2) NOT NULL;

IF OBJECT_ID('dbo.CK_LigneCommande_PrixUnitaire', 'C') IS NULL
    ALTER TABLE dbo.LigneCommande ADD CONSTRAINT CK_LigneCommande_PrixUnitaire
        CHECK (PrixUnitaire >= 0);

/* ---------------------------------------------------------------------
   4. MOUVEMENTSTOCK : historique des entrées / sorties / ajustements
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.MouvementStock', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.MouvementStock
    (
        IdMouvement     INT IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_MouvementStock PRIMARY KEY,
        CodeArticle     INT NOT NULL
                        CONSTRAINT FK_MouvementStock_Article
                        REFERENCES dbo.Article(CodeArticle),
        DateMouvement   DATETIME2 NOT NULL
                        CONSTRAINT DF_MouvementStock_Date DEFAULT (SYSDATETIME()),
        TypeMouvement   NVARCHAR(10) NOT NULL
                        CONSTRAINT CK_MouvementStock_Type
                        CHECK (TypeMouvement IN (N'ENTREE', N'SORTIE', N'AJUSTEMENT')),
        -- ENTREE/SORTIE : quantité > 0. AJUSTEMENT : écart signé (nouveau - ancien).
        Quantite        INT NOT NULL
                        CONSTRAINT CK_MouvementStock_Quantite CHECK (Quantite <> 0),
        StockApres      INT NOT NULL,
        NumeroCommande  INT NULL
                        CONSTRAINT FK_MouvementStock_Commande
                        REFERENCES dbo.Commande(NumeroCommande),
        Motif           NVARCHAR(250) NULL
    );

    CREATE INDEX IX_MouvementStock_Article_Date
        ON dbo.MouvementStock(CodeArticle, DateMouvement);
END;

/* ---------------------------------------------------------------------
   5. FACTURE + LIGNEFACTURE
      Les informations client / article sont COPIÉES : la facture reste
      identique même si le client ou l'article est modifié ensuite.
   --------------------------------------------------------------------- */
IF OBJECT_ID('dbo.Facture', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Facture
    (
        NumeroFacture    INT IDENTITY(1,1) NOT NULL
                         CONSTRAINT PK_Facture PRIMARY KEY,
        DateFacture      DATETIME2 NOT NULL
                         CONSTRAINT DF_Facture_Date DEFAULT (SYSDATETIME()),
        -- Numéro lisible généré par SQL Server : FAC-2026-00001
        CodeFacture      AS (N'FAC-' + CONVERT(NCHAR(4), YEAR(DateFacture)) + N'-'
                             + RIGHT(N'00000' + CONVERT(NVARCHAR(10), NumeroFacture), 5)) PERSISTED,
        NumeroCommande   INT NOT NULL
                         CONSTRAINT FK_Facture_Commande
                         REFERENCES dbo.Commande(NumeroCommande),
        DateCommande     DATETIME2 NOT NULL,
        CodeClient       INT NOT NULL,
        NomClient        NVARCHAR(100) NOT NULL,
        PrenomClient     NVARCHAR(100) NOT NULL,
        AdresseClient    NVARCHAR(250) NOT NULL,
        TelephoneClient  NVARCHAR(20)  NOT NULL,
        EmailClient      NVARCHAR(150) NOT NULL,
        AdresseLivraison NVARCHAR(250) NOT NULL,
        TotalHT          DECIMAL(12,3) NOT NULL,
        TotalTVA         DECIMAL(12,3) NOT NULL,
        TimbreFiscal     DECIMAL(12,3) NOT NULL,
        TotalTTC         DECIMAL(12,3) NOT NULL,
        CONSTRAINT UQ_Facture_Commande UNIQUE (NumeroCommande)
    );
END;

IF OBJECT_ID('dbo.LigneFacture', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LigneFacture
    (
        IdLigneFacture  INT IDENTITY(1,1) NOT NULL
                        CONSTRAINT PK_LigneFacture PRIMARY KEY,
        NumeroFacture   INT NOT NULL
                        CONSTRAINT FK_LigneFacture_Facture
                        REFERENCES dbo.Facture(NumeroFacture),
        CodeArticle     INT NOT NULL,          -- copie, volontairement sans FK
        Designation     NVARCHAR(150) NOT NULL,
        PrixUnitaireHT  DECIMAL(10,2) NOT NULL,
        Quantite        INT NOT NULL,
        TauxTVA         DECIMAL(5,2)  NOT NULL,
        MontantHT       DECIMAL(12,3) NOT NULL,
        MontantTVA      DECIMAL(12,3) NOT NULL,
        MontantTTC      DECIMAL(12,3) NOT NULL
    );

    CREATE INDEX IX_LigneFacture_Facture ON dbo.LigneFacture(NumeroFacture);
END;

/* ---------------------------------------------------------------------
   6. INDEX pour les statistiques
   --------------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Commande_DateCommande')
    CREATE INDEX IX_Commande_DateCommande ON dbo.Commande(DateCommande) INCLUDE (Statut, CodeClient);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Commande_CodeClient')
    CREATE INDEX IX_Commande_CodeClient ON dbo.Commande(CodeClient);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_LigneCommande_CodeArticle')
    CREATE INDEX IX_LigneCommande_CodeArticle ON dbo.LigneCommande(CodeArticle);

COMMIT TRANSACTION;
GO

PRINT 'Évolution du schéma terminée.';
