BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207203403_AddAccountDeletionRequests'
)
BEGIN
    CREATE TABLE [AccountDeletionRequests] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [Reason] nvarchar(1000) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [ProcessedById] nvarchar(max) NULL,
        [ProcessedAtUtc] datetime2 NULL,
        [AdminNote] nvarchar(1000) NULL,
        CONSTRAINT [PK_AccountDeletionRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AccountDeletionRequests_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207203403_AddAccountDeletionRequests'
)
BEGIN
    CREATE INDEX [IX_AccountDeletionRequests_Status_CreatedAtUtc] ON [AccountDeletionRequests] ([Status], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207203403_AddAccountDeletionRequests'
)
BEGIN
    CREATE INDEX [IX_AccountDeletionRequests_UserId] ON [AccountDeletionRequests] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207203403_AddAccountDeletionRequests'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207203403_AddAccountDeletionRequests', N'10.0.0');
END;

COMMIT;
GO

