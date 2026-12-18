-- ============================================================================================
-- SentinelCore case-flow schema: CaseEntity <-> PatternMemoryEntity is an optional one-to-one.
--
-- A case only needs its signal. Pattern memory is produced after the case concludes, so the case
-- is inserted with PatternMemoryEntityId left NULL, and it is claimed at most once afterwards.
-- The index is unique *and filtered* because SQL Server treats NULLs as equal inside a unique
-- index — an unfiltered unique index would allow only one active case in the whole table.
--
-- Idempotent: each block inspects the current catalog state and only repairs what is wrong.
-- ============================================================================================

-- The foreign key is dropped first: it must not be re-validated against the reshaped index while
-- the column is mid-change, and it is re-created with the correct delete behavior at the end.
IF EXISTS (SELECT 1
           FROM sys.foreign_keys
           WHERE name = N'FK_CaseEntity_PatternMemoryEntity_PatternMemoryEntityId')
    AND EXISTS (SELECT 1
                FROM sys.foreign_keys
                WHERE name = N'FK_CaseEntity_PatternMemoryEntity_PatternMemoryEntityId'
                  AND delete_referential_action <> 0) -- 0 = NO_ACTION
ALTER TABLE [dbo].[CaseEntity]
    DROP CONSTRAINT [FK_CaseEntity_PatternMemoryEntity_PatternMemoryEntityId];
GO

-- The index is dropped whenever it is not already the exact unique, filtered shape we need.
IF EXISTS (SELECT 1
           FROM sys.indexes
           WHERE name = N'IX_CaseEntity_PatternMemoryEntityId'
             AND object_id = OBJECT_ID(N'[dbo].[CaseEntity]')
             AND (is_unique = 0 OR filter_definition IS NULL))
    DROP INDEX [IX_CaseEntity_PatternMemoryEntityId] ON [dbo].[CaseEntity];
GO

IF EXISTS (SELECT 1
           FROM sys.columns
           WHERE object_id = OBJECT_ID(N'[dbo].[CaseEntity]')
             AND name = N'PatternMemoryEntityId'
             AND is_nullable = 0)
ALTER TABLE [dbo].[CaseEntity]
    ALTER COLUMN [PatternMemoryEntityId] int NULL;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_CaseEntity_PatternMemoryEntityId'
                 AND object_id = OBJECT_ID(N'[dbo].[CaseEntity]'))
CREATE UNIQUE INDEX [IX_CaseEntity_PatternMemoryEntityId]
    ON [dbo].[CaseEntity] ([PatternMemoryEntityId]) WHERE ([PatternMemoryEntityId] IS NOT NULL);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.foreign_keys
               WHERE name = N'FK_CaseEntity_PatternMemoryEntity_PatternMemoryEntityId')
ALTER TABLE [dbo].[CaseEntity]
    ADD CONSTRAINT [FK_CaseEntity_PatternMemoryEntity_PatternMemoryEntityId]
        FOREIGN KEY ([PatternMemoryEntityId]) REFERENCES [dbo].[PatternMemoryEntity] ([Id]);
GO
