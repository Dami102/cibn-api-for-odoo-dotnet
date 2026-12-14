-- The application never creates or alters tables (the Node version ran TypeORM with `synchronize: false`, and this
-- port keeps that rule). The login / refresh-token endpoints need the table below, which already exists in the
-- production database. This script is only for NEW environments (a fresh dev or test database).
--
-- NOT executed during the port (no SQL Server was available); review before running.
--
-- `memberId` must have the same data type as Members.MemberId, because SQL Server requires a foreign key column to
-- match the column it references. The application maps it as a 64-bit integer, which also reads INT columns fine.

IF OBJECT_ID(N'dbo.refresh_tokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.refresh_tokens
    (
        id        INT           IDENTITY(1, 1) NOT NULL,
        memberId  BIGINT        NOT NULL,                 -- use INT here if Members.MemberId is INT
        token     NVARCHAR(255) NOT NULL,                 -- bcrypt hash (60 characters) of the refresh token
        expiresAt DATETIME      NOT NULL,
        revoked   BIT           NOT NULL CONSTRAINT DF_refresh_tokens_revoked   DEFAULT (0),
        createdAt DATETIME2     NOT NULL CONSTRAINT DF_refresh_tokens_createdAt DEFAULT (SYSUTCDATETIME()),
        updatedAt DATETIME2     NOT NULL CONSTRAINT DF_refresh_tokens_updatedAt DEFAULT (SYSUTCDATETIME()),

        CONSTRAINT PK_refresh_tokens PRIMARY KEY (id),
        CONSTRAINT FK_refresh_tokens_Members FOREIGN KEY (memberId)
            REFERENCES dbo.Members (MemberId) ON DELETE CASCADE
    );

    CREATE INDEX IX_refresh_tokens_memberId ON dbo.refresh_tokens (memberId);
END
