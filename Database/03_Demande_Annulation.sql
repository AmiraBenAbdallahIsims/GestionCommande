/* =====================================================================
   GestionCommande - Demande d'annulation par le client
   ---------------------------------------------------------------------
   Une commande EN_PREPARATION ou PRETE ne peut pas être annulée
   directement par le client : il dépose une demande (motif obligatoire),
   le commercial l'accepte ou la refuse, puis le responsable stock
   confirme la remise en rayon (stock réintégré, commande ANNULEE).

   AnnulationStatut : NULL (aucune demande), DEMANDEE, ACCEPTEE, REFUSEE.
   Qui a fait quoi et quand : table HistoriqueStatutCommande.

   Script IDEMPOTENT, uniquement des ajouts.
   Exécution conseillée : sqlcmd ... -f 65001 -i 03_Demande_Annulation.sql
   ===================================================================== */

USE GestionCommande;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH('dbo.Commande', 'AnnulationStatut') IS NULL
    ALTER TABLE dbo.Commande ADD AnnulationStatut NVARCHAR(20) NULL;

IF COL_LENGTH('dbo.Commande', 'AnnulationDemandeLe') IS NULL
    ALTER TABLE dbo.Commande ADD AnnulationDemandeLe DATETIME2 NULL;

IF COL_LENGTH('dbo.Commande', 'AnnulationMotif') IS NULL
    ALTER TABLE dbo.Commande ADD AnnulationMotif NVARCHAR(250) NULL;

-- Motif du refus de la demande par le commercial.
IF COL_LENGTH('dbo.Commande', 'AnnulationReponse') IS NULL
    ALTER TABLE dbo.Commande ADD AnnulationReponse NVARCHAR(250) NULL;
GO

IF OBJECT_ID('dbo.CK_Commande_AnnulationStatut', 'C') IS NULL
    ALTER TABLE dbo.Commande ADD CONSTRAINT CK_Commande_AnnulationStatut
        CHECK (AnnulationStatut IS NULL OR AnnulationStatut IN (N'DEMANDEE', N'ACCEPTEE', N'REFUSEE'));
GO

PRINT 'Demande d''annulation : schéma à jour.';
