/* =====================================================================
   03_Bon_Livraison.sql : bons de livraison clients
   ---------------------------------------------------------------------
   - Idempotent : peut être relancé sans erreur ni perte de données.
   - Uniquement des AJOUTS : aucune table existante n'est modifiée.
   - À exécuter après 01_Evolution_Stock_Facturation.sql et 02_Evolution_ERP.sql.

   Relations :
     Livraison      1 ── 0..1  BonLivraison        (index UNIQUE sur IdLivraison)
     BonLivraison   1 ── 1..*  LigneBonLivraison   (composition : lignes créées avec le bon)
     LigneCommande  1 ── 0..*  LigneBonLivraison   (FK composée NumeroCommande + CodeArticle :
                                                    l'article doit appartenir à la commande)
     Article        1 ── 0..*  LigneBonLivraison
     Utilisateur    1 ── 0..*  BonLivraison        (émetteur ; confirmateur de la réception)

   Note : NomClient, TelephoneClient, AdresseLivraison et Designation sont des COPIES
   figées au moment de l'émission (comme pour Facture / LigneFacture) : le document
   reste identique même si la fiche client ou l'article change ensuite.
   ===================================================================== */

USE GestionCommande;
GO

-- Options requises pour une colonne calculée PERSISTED indexée (NumeroBon).
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

/* ---------------------------------------------------------------------
   1. BonLivraison : en-tête du document remis au client
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.BonLivraison', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BonLivraison
    (
        IdBonLivraison           INT IDENTITY(1,1) NOT NULL
                                 CONSTRAINT PK_BonLivraison PRIMARY KEY,
        DateEmission             DATETIME2 NOT NULL
                                 CONSTRAINT DF_BonLivraison_DateEmission DEFAULT (SYSDATETIME()),
        -- Numéro lisible généré par SQL Server, même mécanisme que Facture.CodeFacture :
        -- BL-2026-00001
        NumeroBon                AS (N'BL-' + CONVERT(NCHAR(4), YEAR(DateEmission)) + N'-'
                                     + RIGHT(N'00000' + CONVERT(NVARCHAR(10), IdBonLivraison), 5)) PERSISTED,
        IdLivraison              INT NOT NULL
                                 CONSTRAINT FK_BonLivraison_Livraison
                                 REFERENCES dbo.Livraison(IdLivraison),
        -- Copies figées
        NomClient                NVARCHAR(201) NOT NULL,   -- Nom + ' ' + Prenom (100 + 1 + 100)
        TelephoneClient          NVARCHAR(20)  NULL,
        AdresseLivraison         NVARCHAR(250) NOT NULL,
        Statut                   NVARCHAR(20)  NOT NULL
                                 CONSTRAINT DF_BonLivraison_Statut DEFAULT (N'EMIS'),
        EmisParUtilisateurId     INT NOT NULL
                                 CONSTRAINT FK_BonLivraison_Emetteur
                                 REFERENCES dbo.Utilisateur(IdUtilisateur),
        -- Réception (renseignée à la confirmation)
        DateReception            DATETIME2     NULL,
        NomRecepteur             NVARCHAR(150) NULL,
        CommentaireReception     NVARCHAR(500) NULL,
        ModeConfirmation         NVARCHAR(20)  NULL,       -- SIGNATURE (papier) / ELECTRONIQUE
        ConfirmeParUtilisateurId INT NULL
                                 CONSTRAINT FK_BonLivraison_Confirmateur
                                 REFERENCES dbo.Utilisateur(IdUtilisateur),

        CONSTRAINT CK_BonLivraison_Statut
            CHECK (Statut IN (N'EMIS', N'RECEPTIONNE', N'NON_LIVRE')),
        CONSTRAINT CK_BonLivraison_Mode
            CHECK (ModeConfirmation IS NULL OR ModeConfirmation IN (N'SIGNATURE', N'ELECTRONIQUE')),
        -- Un bon réceptionné a obligatoirement une date et un réceptionnaire ;
        -- un bon non réceptionné n'en a pas.
        CONSTRAINT CK_BonLivraison_Reception
            CHECK (   (Statut = N'RECEPTIONNE' AND DateReception IS NOT NULL
                       AND NomRecepteur IS NOT NULL AND ModeConfirmation IS NOT NULL)
                   OR (Statut <> N'RECEPTIONNE' AND DateReception IS NULL))
    );
END
GO

-- Au plus UN bon par livraison (cardinalité 1 ── 0..1) : empêche les doublons même en
-- cas de double clic ou de deux postes simultanés.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_BonLivraison_Livraison'
               AND object_id = OBJECT_ID(N'dbo.BonLivraison'))
    CREATE UNIQUE INDEX UQ_BonLivraison_Livraison ON dbo.BonLivraison(IdLivraison);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UQ_BonLivraison_Numero'
               AND object_id = OBJECT_ID(N'dbo.BonLivraison'))
    CREATE UNIQUE INDEX UQ_BonLivraison_Numero ON dbo.BonLivraison(NumeroBon);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_BonLivraison_Statut_Date'
               AND object_id = OBJECT_ID(N'dbo.BonLivraison'))
    CREATE INDEX IX_BonLivraison_Statut_Date ON dbo.BonLivraison(Statut, DateEmission);
GO

/* ---------------------------------------------------------------------
   2. LigneBonLivraison : articles et quantités de CETTE livraison
   --------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.LigneBonLivraison', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.LigneBonLivraison
    (
        IdLigne          INT IDENTITY(1,1) NOT NULL
                         CONSTRAINT PK_LigneBonLivraison PRIMARY KEY,
        IdBonLivraison   INT NOT NULL
                         CONSTRAINT FK_LigneBonLivraison_Bon
                         REFERENCES dbo.BonLivraison(IdBonLivraison),
        NumeroCommande   INT NOT NULL,
        CodeArticle      INT NOT NULL
                         CONSTRAINT FK_LigneBonLivraison_Article
                         REFERENCES dbo.Article(CodeArticle),
        Designation      NVARCHAR(150) NOT NULL,   -- copie figée de Article.Designation
        QuantitePrevue   INT NOT NULL,
        QuantiteLivree   INT NULL,                 -- NULL tant que la réception n'est pas confirmée

        -- La ligne doit correspondre à une ligne de la commande (même article, même commande).
        CONSTRAINT FK_LigneBonLivraison_LigneCommande
            FOREIGN KEY (NumeroCommande, CodeArticle)
            REFERENCES dbo.LigneCommande(NumeroCommande, CodeArticle),

        CONSTRAINT CK_LigneBonLivraison_QuantitePrevue
            CHECK (QuantitePrevue > 0),
        CONSTRAINT CK_LigneBonLivraison_QuantiteLivree
            CHECK (QuantiteLivree IS NULL OR (QuantiteLivree >= 0 AND QuantiteLivree <= QuantitePrevue)),
        -- Un article n'apparaît qu'une fois par bon.
        CONSTRAINT UQ_LigneBonLivraison_Article UNIQUE (IdBonLivraison, CodeArticle)
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LigneBonLivraison_LigneCommande'
               AND object_id = OBJECT_ID(N'dbo.LigneBonLivraison'))
    CREATE INDEX IX_LigneBonLivraison_LigneCommande
        ON dbo.LigneBonLivraison(NumeroCommande, CodeArticle);
GO

PRINT N'03_Bon_Livraison.sql : terminé.';
GO
