-- ============================================================================================
-- SentinelCore case-flow schema: base shape.
--
-- The case-flow database is owned by SQL scripts, not by EF migrations. This script is
-- idempotent: every object is created only when it is missing, so it can run on an empty
-- database and on an existing one. It never drops or rewrites existing data.
--
-- The EF model (SentinelCore.CaseFlowEngine.DBEntities.SentinelCoreDBContext) is the authority
-- for shape. When the model changes, add a new numbered script that repairs the delta; do not
-- edit the objects below, because existing databases have already taken them.
-- ============================================================================================

-- ---------------------------------------------------------------------------------------------
-- Sequences (must exist before the tables whose defaults reference them).
-- ---------------------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1
               FROM sys.sequences
               WHERE name = N'PatternMem_seq'
                 AND schema_id = SCHEMA_ID(N'dbo'))
CREATE SEQUENCE [dbo].[PatternMem_seq] AS int START WITH 234 INCREMENT BY 1 MINVALUE 1 MAXVALUE 999999 CYCLE;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.sequences
               WHERE name = N'Signal_ID_seq'
                 AND schema_id = SCHEMA_ID(N'dbo'))
CREATE SEQUENCE [dbo].[Signal_ID_seq] AS int START WITH 1 INCREMENT BY 1 MINVALUE 1 NO CYCLE;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.sequences
               WHERE name = N'SignalWhitelist_seq'
                 AND schema_id = SCHEMA_ID(N'dbo'))
CREATE SEQUENCE [dbo].[SignalWhitelist_seq] AS int START WITH 1 INCREMENT BY 1 MINVALUE 1 NO CYCLE;
GO

-- ---------------------------------------------------------------------------------------------
-- Tables. Foreign keys are added separately below so creation order never matters.
-- ---------------------------------------------------------------------------------------------

IF OBJECT_ID(N'[dbo].[PatternMemoryEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[PatternMemoryEntity]
        (
            [Id]                  int            NOT NULL IDENTITY,
            [PatternMemoryId]     int            NOT NULL DEFAULT (NEXT VALUE FOR [PatternMem_seq]),
            [CaseId]              int            NOT NULL,
            [Signal]              nvarchar(1024) NULL,
            [SignalEmbedding]     vector(1024)   NULL,
            [SummaryEmbedding]    vector(1024)   NULL,
            [Summary]             nvarchar(max)  NULL,
            [Timestamp]           datetime2      NOT NULL,
            [ConclusionEmbedding] vector(1024)   NULL,
            [ConclusionSummary]   nvarchar(max)  NULL,
            [FindingEmbedding]    vector(1024)   NULL,
            [FindingSummary]      nvarchar(max)  NULL,
            CONSTRAINT [PK_PatternMemory] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[SignalEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[SignalEntity]
        (
            [Id]         int           NOT NULL IDENTITY,
            [SignalId]   int           NOT NULL DEFAULT (NEXT VALUE FOR [Signal_ID_seq]),
            [SignalText] nvarchar(max) NOT NULL,
            [Source]     nvarchar(max) NOT NULL,
            [FirstSeen]  datetime2     NOT NULL,
            [Notes]      nvarchar(max) NULL,
            [CaseId]     int           NOT NULL,
            CONSTRAINT [PK_Signals] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[SignalWhitelist]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[SignalWhitelist]
        (
            [Id]                int            NOT NULL IDENTITY,
            [SignalWhitelistId] int            NOT NULL DEFAULT (NEXT VALUE FOR [SignalWhitelist_seq]),
            [SignalText]        nvarchar(max)  NOT NULL,
            [SignalTextHash]    nvarchar(64)   NULL,
            [Source]            nvarchar(256)  NOT NULL,
            [Notes]             nvarchar(4000) NOT NULL,
            [SignalEmbedding]   vector(1024)   NULL,
            [EmbeddingModelId]  nvarchar(128)  NOT NULL,
            [AddedAt]           datetime2      NOT NULL DEFAULT (getdate()),
            [AddedBy]           nvarchar(256)  NOT NULL,
            [HitCount]          int            NOT NULL,
            [LastHitAt]         datetime2      NULL,
            CONSTRAINT [PK_SignalWhitelist] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[SignalWhitelistHit]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[SignalWhitelistHit]
        (
            [Id]                int           NOT NULL IDENTITY,
            [SignalWhitelistId] int           NOT NULL,
            [SignalText]        nvarchar(max) NOT NULL,
            [Source]            nvarchar(256) NOT NULL,
            [MatchScore]        float(53)     NOT NULL,
            [MatchKind]         int           NOT NULL,
            [EmbeddingModelId]  nvarchar(128) NOT NULL,
            [DetectedAt]        datetime2     NOT NULL DEFAULT (getdate()),
            CONSTRAINT [PK_SignalWhitelistHit] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[CaseEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[CaseEntity]
        (
            [Id]                     int           NOT NULL IDENTITY,
            [CaseStatus]             int           NOT NULL,
            [CreatedAt]              datetime2     NOT NULL DEFAULT (getdate()),
            [UpdatedAt]              datetime2     NULL,
            [CaseTranscript]         nvarchar(max) NULL,
            [SignalEntityId]         int           NOT NULL,
            [InvestigationOutcomeId] int           NULL,
            [PatternMemoryEntityId]  int           NULL,
            [Notes]                  nvarchar(max) NULL,
            [Findings]               nvarchar(max) NULL,
            CONSTRAINT [PK_CaseEntity] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[ArtifactEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[ArtifactEntity]
        (
            [Id]                  int           NOT NULL IDENTITY,
            [ArtifactId]          int           NOT NULL,
            [CaseId]              int           NOT NULL,
            [ArtifactSource]      nvarchar(max) NOT NULL,
            [ArtifactType]        nvarchar(max) NOT NULL,
            [ArtifactDescription] nvarchar(max) NOT NULL,
            [ArtifactPath]        nvarchar(max) NOT NULL,
            [CreatedDate]         datetime2     NOT NULL,
            [ModifiedDate]        datetime2     NOT NULL,
            CONSTRAINT [PK_ArtifactEntity] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[EvidenceEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[EvidenceEntity]
        (
            [Id]             int           NOT NULL,
            [CaseId]         int           NOT NULL,
            [EvidenceId]     int           NOT NULL IDENTITY,
            [CollectorAgent] nvarchar(max) NOT NULL,
            [SourcePath]     nvarchar(max) NOT NULL,
            [SourceType]     nvarchar(max) NOT NULL,
            [Observation]    nvarchar(max) NOT NULL,
            [ObservedAt]     datetime2     NOT NULL,
            [CreatedAt]      datetime2     NOT NULL,
            [Confidence]     float(53)     NOT NULL,
            CONSTRAINT [PK_EvidenceEntity] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

IF OBJECT_ID(N'[dbo].[RemediationEntity]', N'U') IS NULL
    BEGIN
        CREATE TABLE [dbo].[RemediationEntity]
        (
            [Id]            int           NOT NULL IDENTITY,
            [Summary]       nvarchar(max) NULL,
            [Command]       nvarchar(max) NULL,
            [Confidence]    float(53)     NULL,
            [Notes]         nvarchar(max) NULL,
            [CaseID]        int           NULL     DEFAULT (0),
            [AgentVerified] bit           NOT NULL DEFAULT (CONVERT([bit], (0))),
            [Impact]        nvarchar(max) NULL,
            CONSTRAINT [PK_RemediationEntities] PRIMARY KEY CLUSTERED ([Id])
        );
    END;
GO

-- ---------------------------------------------------------------------------------------------
-- Indexes.
-- ---------------------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_ArtifactEntity_CaseRecordId'
                 AND object_id = OBJECT_ID(N'[dbo].[ArtifactEntity]'))
CREATE INDEX [IX_ArtifactEntity_CaseRecordId] ON [dbo].[ArtifactEntity] ([CaseId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_CaseEntities_CreatedAt'
                 AND object_id = OBJECT_ID(N'[dbo].[CaseEntity]'))
CREATE INDEX [IX_CaseEntities_CreatedAt] ON [dbo].[CaseEntity] ([CreatedAt]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_CaseEntity'
                 AND object_id = OBJECT_ID(N'[dbo].[CaseEntity]'))
CREATE UNIQUE INDEX [IX_CaseEntity] ON [dbo].[CaseEntity] ([SignalEntityId]);
GO


IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_CaseEntity_InvestigationOutcomeId'
                 AND object_id = OBJECT_ID(N'[dbo].[CaseEntity]'))
CREATE INDEX [IX_CaseEntity_InvestigationOutcomeId] ON [dbo].[CaseEntity] ([InvestigationOutcomeId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_EvidenceEntity_CaseId'
                 AND object_id = OBJECT_ID(N'[dbo].[EvidenceEntity]'))
CREATE INDEX [IX_EvidenceEntity_CaseId] ON [dbo].[EvidenceEntity] ([CaseId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_PatternMemory_CaseRecordId'
                 AND object_id = OBJECT_ID(N'[dbo].[PatternMemoryEntity]'))
CREATE INDEX [IX_PatternMemory_CaseRecordId] ON [dbo].[PatternMemoryEntity] ([CaseId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_RemediationEntities_CaseID'
                 AND object_id = OBJECT_ID(N'[dbo].[RemediationEntity]'))
CREATE INDEX [IX_RemediationEntities_CaseID] ON [dbo].[RemediationEntity] ([CaseID]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'AK_Signals_SignalId'
                 AND object_id = OBJECT_ID(N'[dbo].[SignalEntity]'))
CREATE UNIQUE INDEX [AK_Signals_SignalId] ON [dbo].[SignalEntity] ([SignalId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'AK_SignalWhitelist_SignalWhitelistId'
                 AND object_id = OBJECT_ID(N'[dbo].[SignalWhitelist]'))
CREATE UNIQUE INDEX [AK_SignalWhitelist_SignalWhitelistId] ON [dbo].[SignalWhitelist] ([SignalWhitelistId]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_SignalWhitelist_SignalTextHash'
                 AND object_id = OBJECT_ID(N'[dbo].[SignalWhitelist]'))
CREATE INDEX [IX_SignalWhitelist_SignalTextHash] ON [dbo].[SignalWhitelist] ([SignalTextHash]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_SignalWhitelistHit_DetectedAt'
                 AND object_id = OBJECT_ID(N'[dbo].[SignalWhitelistHit]'))
CREATE INDEX [IX_SignalWhitelistHit_DetectedAt] ON [dbo].[SignalWhitelistHit] ([DetectedAt]);
GO

IF NOT EXISTS (SELECT 1
               FROM sys.indexes
               WHERE name = N'IX_SignalWhitelistHit_SignalWhitelistId'
                 AND object_id = OBJECT_ID(N'[dbo].[SignalWhitelistHit]'))
CREATE INDEX [IX_SignalWhitelistHit_SignalWhitelistId] ON [dbo].[SignalWhitelistHit] ([SignalWhitelistId]);
GO

-- ---------------------------------------------------------------------------------------------
-- Foreign keys.
-- ---------------------------------------------------------------------------------------------
IF NOT EXISTS (SELECT 1
               FROM sys.foreign_keys
               WHERE name = N'FK_CaseEntity_SignalEntity_SignalEntityId')
ALTER TABLE [dbo].[CaseEntity]
    ADD CONSTRAINT [FK_CaseEntity_SignalEntity_SignalEntityId]
        FOREIGN KEY ([SignalEntityId]) REFERENCES [dbo].[SignalEntity] ([Id]) ON DELETE CASCADE;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.foreign_keys
               WHERE name = N'FK_ArtifactEntity_CaseEntity_CaseId')
ALTER TABLE [dbo].[ArtifactEntity]
    ADD CONSTRAINT [FK_ArtifactEntity_CaseEntity_CaseId]
        FOREIGN KEY ([CaseId]) REFERENCES [dbo].[CaseEntity] ([Id]) ON DELETE CASCADE;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.foreign_keys
               WHERE name = N'FK_EvidenceEntity_CaseEntity_CaseId')
ALTER TABLE [dbo].[EvidenceEntity]
    ADD CONSTRAINT [FK_EvidenceEntity_CaseEntity_CaseId]
        FOREIGN KEY ([CaseId]) REFERENCES [dbo].[CaseEntity] ([Id]) ON DELETE CASCADE;
GO

IF NOT EXISTS (SELECT 1
               FROM sys.foreign_keys
               WHERE name = N'FK_RemediationEntities_CaseEntity_CaseID')
ALTER TABLE [dbo].[RemediationEntity]
    ADD CONSTRAINT [FK_RemediationEntities_CaseEntity_CaseID]
        FOREIGN KEY ([CaseID]) REFERENCES [dbo].[CaseEntity] ([Id]) ON DELETE CASCADE;
GO
