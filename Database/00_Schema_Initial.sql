/* =====================================================================
   GestionCommande - Schéma initial (tables de base)
   ---------------------------------------------------------------------
   À exécuter AVANT 01_ et 02_ sur une base GestionCommande vide.
   Script IDEMPOTENT : ne crée que les tables absentes.
   ===================================================================== */

IF DB_ID('GestionCommande') IS NULL
    CREATE DATABASE GestionCommande;
GO

USE GestionCommande;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID('dbo.Categorie', 'U') IS NULL
CREATE TABLE dbo.Categorie (
    CodeCategorie INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categorie PRIMARY KEY,
    Designation   NVARCHAR(100) NOT NULL
);

IF OBJECT_ID('dbo.Client', 'U') IS NULL
CREATE TABLE dbo.Client (
    CodeClient INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Client PRIMARY KEY,
    Nom        NVARCHAR(100) NOT NULL,
    Prenom     NVARCHAR(100) NOT NULL,
    Adresse    NVARCHAR(255) NULL,
    Telephone  NVARCHAR(20)  NULL,
    Email      NVARCHAR(150) NULL
);

IF OBJECT_ID('dbo.Article', 'U') IS NULL
CREATE TABLE dbo.Article (
    CodeArticle   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Article PRIMARY KEY,
    Designation   NVARCHAR(150) NOT NULL,
    PrixUnitaire  DECIMAL(12,2) NOT NULL CONSTRAINT CK_Article_PrixUnitaire CHECK (PrixUnitaire >= 0),
    CodeCategorie INT NOT NULL
        CONSTRAINT FK_Article_Categorie REFERENCES dbo.Categorie (CodeCategorie)
);

IF OBJECT_ID('dbo.Commande', 'U') IS NULL
CREATE TABLE dbo.Commande (
    NumeroCommande   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Commande PRIMARY KEY,
    CodeClient       INT NOT NULL
        CONSTRAINT FK_Commande_Client REFERENCES dbo.Client (CodeClient),
    DateCommande     DATETIME2 NOT NULL CONSTRAINT DF_Commande_DateCommande DEFAULT (SYSDATETIME()),
    AdresseLivraison NVARCHAR(255) NOT NULL
);

IF OBJECT_ID('dbo.LigneCommande', 'U') IS NULL
CREATE TABLE dbo.LigneCommande (
    NumeroCommande INT NOT NULL
        CONSTRAINT FK_Ligne_Commande REFERENCES dbo.Commande (NumeroCommande),
    CodeArticle    INT NOT NULL
        CONSTRAINT FK_Ligne_Article REFERENCES dbo.Article (CodeArticle),
    Quantite       INT NOT NULL CONSTRAINT CK_LigneCommande_Quantite CHECK (Quantite > 0),
    CONSTRAINT PK_LigneCommande PRIMARY KEY (NumeroCommande, CodeArticle)
);
GO
