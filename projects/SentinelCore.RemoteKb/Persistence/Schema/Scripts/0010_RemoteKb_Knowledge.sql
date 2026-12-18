-- ============================================================================================
-- RemoteKB schema: domain knowledge index.
--
-- The remote knowledge database is owned by SQL scripts, not by EF migrations. This script is
-- idempotent: objects are created only when they are missing, so it runs safely on an empty
-- database and on an existing one. Existing data is never dropped or rewritten.
--
-- The EF model (SentinelCore.RemoteKb.Persistence.SentinelRAGDBContext) is the authority for
-- shape. When the model changes, add a new numbered script that repairs the delta.
-- ============================================================================================

IF OBJECT_ID(N'[dbo].[DomainKnowledgePage]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[DomainKnowledgePage]
        (
            [DocumentId]       int           NOT NULL IDENTITY,
            [DocLastUpdated]   datetime2     NULL,
            [GeneratedSummary] nvarchar(max) NULL,
            [HeadingEmbedding] vector(1024)  NULL,
            [Headings]         nvarchar(max) NULL,
            [KeywordEmbedding] vector(1024)  NULL,
            [Keywords]         nvarchar(max) NULL,
            [PageUrl]          nvarchar(450) NULL,
            [SourceId]         int           NOT NULL,
            [SummaryEmbedding] vector(1024)  NULL,
            CONSTRAINT [PK_WinDocsHub] PRIMARY KEY CLUSTERED ([DocumentId])
        );
    END;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_DomainKnowledgePage_DocLastUpdated'
                 AND object_id = OBJECT_ID(N'[dbo].[DomainKnowledgePage]'))
CREATE INDEX [IX_DomainKnowledgePage_DocLastUpdated] ON [dbo].[DomainKnowledgePage] ([DocLastUpdated]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'UQ_WinDocsHub_PageURL'
                 AND object_id = OBJECT_ID(N'[dbo].[DomainKnowledgePage]'))
CREATE UNIQUE INDEX [UQ_WinDocsHub_PageURL] ON [dbo].[DomainKnowledgePage] ([PageUrl]);
GO
