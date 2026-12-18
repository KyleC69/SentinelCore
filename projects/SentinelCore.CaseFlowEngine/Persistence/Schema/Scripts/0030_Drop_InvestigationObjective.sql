-- ============================================================================================
-- SentinelCore case-flow schema: drop the orphan InvestigationObjective table.
--
-- The InvestigationObjective is a transport object authored by the classifier agent and consumed
-- by the investigation team. It is not case-flow state: the Case Flow Engine owns case identity and
-- timestamps, and the objective no longer carries either. Its entity and mapping were removed with
-- the DTO purification, so the table is orphaned.
--
-- Idempotent: the block only drops what still exists.
-- ============================================================================================
IF EXISTS (SELECT 1
           FROM sys.foreign_keys
           WHERE parent_object_id = OBJECT_ID(N'[dbo].[InvestigationObjective]'))
    BEGIN
        DECLARE @dropFk nvarchar(max) = N'';

        SELECT @dropFk =
               @dropFk + N'ALTER TABLE [dbo].[InvestigationObjective] DROP CONSTRAINT ' + QUOTENAME(name) + N';' +
               NCHAR(10)
        FROM sys.foreign_keys
        WHERE parent_object_id = OBJECT_ID(N'[dbo].[InvestigationObjective]');

        EXEC sp_executesql @dropFk;
    END
GO

IF OBJECT_ID(N'[dbo].[InvestigationObjective]', N'U') IS NOT NULL
    DROP TABLE [dbo].[InvestigationObjective];
GO