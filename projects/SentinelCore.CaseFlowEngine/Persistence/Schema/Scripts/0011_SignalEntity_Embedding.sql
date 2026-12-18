-- ============================================================================================
-- SentinelCore case-flow schema: signal embedding column.
--
-- The SignalEntity EF model maps [Embedding] as vector(1024); the base script that created the
-- table predates it. This delta brings an existing case-flow database to the model's shape,
-- following the base script's own rule: the model is the authority for shape and a numbered
-- script repairs the delta rather than editing objects already taken by existing databases.
-- Idempotent: the column is added only when it is missing, and no data is dropped or rewritten.
-- ============================================================================================

IF OBJECT_ID(N'[dbo].[SignalEntity]', N'U') IS NOT NULL
   AND COL_LENGTH(N'[dbo].[SignalEntity]', N'Embedding') IS NULL
	BEGIN
		ALTER TABLE [dbo].[SignalEntity] ADD [Embedding] vector(1024) NULL;
	END;
GO
