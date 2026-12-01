IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [AdminUser] (
        [Id] uniqueidentifier NOT NULL,
        [Email] nvarchar(320) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_AdminUser] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [AuditLog] (
        [Id] uniqueidentifier NOT NULL,
        [ActorType] nvarchar(32) NOT NULL,
        [ActorId] nvarchar(200) NULL,
        [Action] nvarchar(200) NOT NULL,
        [EntityType] nvarchar(200) NOT NULL,
        [EntityId] nvarchar(200) NULL,
        [Metadata] nvarchar(max) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_AuditLog] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AuditLog_ActorType] CHECK ([ActorType] IN (N'ADMIN', N'GUEST', N'SYSTEM'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [PaymentWebhookEvent] (
        [Id] uniqueidentifier NOT NULL,
        [ProviderEventId] nvarchar(200) NOT NULL,
        [EventType] nvarchar(200) NOT NULL,
        [ReceivedAt] datetimeoffset(3) NOT NULL,
        [ProcessedAt] datetimeoffset(3) NULL,
        [ProcessingStatus] nvarchar(32) NOT NULL,
        CONSTRAINT [PK_PaymentWebhookEvent] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_PaymentWebhookEvent_ProcessingStatus] CHECK ([ProcessingStatus] IN (N'RECEIVED', N'PROCESSED', N'FAILED', N'IGNORED'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [Property] (
        [Id] uniqueidentifier NOT NULL,
        [PublicCode] nvarchar(200) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Address] nvarchar(500) NOT NULL,
        [Timezone] nvarchar(200) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [WhatsappPhone] nvarchar(200) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_Property] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Property_Currency] CHECK ([Currency] = N'USD')
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [AdminSession] (
        [Id] uniqueidentifier NOT NULL,
        [AdminUserId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(200) NOT NULL,
        [ExpiresAt] datetimeoffset(3) NOT NULL,
        [LastSeenAt] datetimeoffset(3) NOT NULL,
        [RevokedAt] datetimeoffset(3) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_AdminSession] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AdminSession_AdminUser_AdminUserId] FOREIGN KEY ([AdminUserId]) REFERENCES [AdminUser] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [NotificationPreference] (
        [Id] uniqueidentifier NOT NULL,
        [AdminUserId] uniqueidentifier NOT NULL,
        [EventType] nvarchar(200) NOT NULL,
        [Enabled] bit NOT NULL,
        CONSTRAINT [PK_NotificationPreference] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_NotificationPreference_AdminUser_AdminUserId] FOREIGN KEY ([AdminUserId]) REFERENCES [AdminUser] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [GuestAccessAttempt] (
        [Id] uniqueidentifier NOT NULL,
        [PropertyId] uniqueidentifier NOT NULL,
        [IdentifierHash] nvarchar(200) NOT NULL,
        [AttemptedAt] datetimeoffset(3) NOT NULL,
        [Succeeded] bit NOT NULL,
        CONSTRAINT [PK_GuestAccessAttempt] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GuestAccessAttempt_Property_PropertyId] FOREIGN KEY ([PropertyId]) REFERENCES [Property] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [Reservation] (
        [Id] uniqueidentifier NOT NULL,
        [PropertyId] uniqueidentifier NOT NULL,
        [GuestFirstName] nvarchar(200) NOT NULL,
        [GuestLastName] nvarchar(200) NOT NULL,
        [ConfirmationCode] nvarchar(200) NOT NULL,
        [ConfirmationCodeNormalized] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [FirstNameNormalized] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [LastNameNormalized] nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
        [CheckIn] datetimeoffset(3) NOT NULL,
        [CheckOut] datetimeoffset(3) NOT NULL,
        [Status] nvarchar(32) NOT NULL,
        [Source] nvarchar(32) NOT NULL,
        [Notes] nvarchar(max) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_Reservation] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Reservation_CheckOut_After_CheckIn] CHECK ([CheckOut] > [CheckIn]),
        CONSTRAINT [CK_Reservation_Source] CHECK ([Source] IN (N'MANUAL_EXTERNAL')),
        CONSTRAINT [CK_Reservation_Status] CHECK ([Status] IN (N'CONFIRMED', N'CANCELLED', N'COMPLETED')),
        CONSTRAINT [FK_Reservation_Property_PropertyId] FOREIGN KEY ([PropertyId]) REFERENCES [Property] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [Service] (
        [Id] uniqueidentifier NOT NULL,
        [PropertyId] uniqueidentifier NOT NULL,
        [Type] nvarchar(32) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Description] nvarchar(max) NULL,
        [IsActive] bit NOT NULL,
        [Config] nvarchar(max) NOT NULL,
        [TermsText] nvarchar(max) NULL,
        [TermsVersion] nvarchar(50) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_Service] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Service_Config_Json] CHECK (ISJSON([Config]) = 1),
        CONSTRAINT [CK_Service_Type] CHECK ([Type] IN (N'ELECTRICITY_CONTRIBUTION', N'LATE_CHECKOUT')),
        CONSTRAINT [FK_Service_Property_PropertyId] FOREIGN KEY ([PropertyId]) REFERENCES [Property] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [GuestSession] (
        [Id] uniqueidentifier NOT NULL,
        [ReservationId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(200) NOT NULL,
        [ExpiresAt] datetimeoffset(3) NOT NULL,
        [RevokedAt] datetimeoffset(3) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_GuestSession] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GuestSession_Reservation_ReservationId] FOREIGN KEY ([ReservationId]) REFERENCES [Reservation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [ReservationChange] (
        [Id] uniqueidentifier NOT NULL,
        [ReservationId] uniqueidentifier NOT NULL,
        [ChangedBy] nvarchar(200) NOT NULL,
        [ChangedAt] datetimeoffset(3) NOT NULL,
        [Field] nvarchar(200) NOT NULL,
        [OldValue] nvarchar(max) NULL,
        [NewValue] nvarchar(max) NULL,
        CONSTRAINT [PK_ReservationChange] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReservationChange_Reservation_ReservationId] FOREIGN KEY ([ReservationId]) REFERENCES [Reservation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [ServiceOrder] (
        [Id] uniqueidentifier NOT NULL,
        [ReservationId] uniqueidentifier NOT NULL,
        [ServiceType] nvarchar(32) NOT NULL,
        [Status] nvarchar(32) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [Subtotal] decimal(12,2) NOT NULL,
        [Total] decimal(12,2) NOT NULL,
        [ExpiresAt] datetimeoffset(3) NOT NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ServiceOrder] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ServiceOrder_Currency] CHECK ([Currency] = N'USD'),
        CONSTRAINT [CK_ServiceOrder_ServiceType] CHECK ([ServiceType] IN (N'ELECTRICITY_CONTRIBUTION', N'LATE_CHECKOUT')),
        CONSTRAINT [CK_ServiceOrder_Status] CHECK ([Status] IN (N'PENDING_PAYMENT', N'PAID', N'CANCELLED')),
        CONSTRAINT [CK_ServiceOrder_Subtotal_Positive] CHECK ([Subtotal] > 0),
        CONSTRAINT [CK_ServiceOrder_Total_Positive] CHECK ([Total] > 0),
        CONSTRAINT [FK_ServiceOrder_Reservation_ReservationId] FOREIGN KEY ([ReservationId]) REFERENCES [Reservation] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [ServiceDateBlock] (
        [Id] uniqueidentifier NOT NULL,
        [ServiceId] uniqueidentifier NOT NULL,
        [BlockedDate] date NOT NULL,
        [Reason] nvarchar(200) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_ServiceDateBlock] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ServiceDateBlock_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Service] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [OrderItem] (
        [Id] uniqueidentifier NOT NULL,
        [OrderId] uniqueidentifier NOT NULL,
        [ServiceId] uniqueidentifier NOT NULL,
        [ServiceNameSnapshot] nvarchar(200) NOT NULL,
        [DescriptionSnapshot] nvarchar(max) NULL,
        [UnitPrice] decimal(12,2) NOT NULL,
        [Quantity] int NOT NULL,
        [Total] decimal(12,2) NOT NULL,
        [TermsTextSnapshot] nvarchar(max) NOT NULL,
        [TermsVersionSnapshot] nvarchar(50) NOT NULL,
        [TermsAcceptedAt] datetimeoffset(3) NOT NULL,
        [MetadataSnapshot] nvarchar(max) NULL,
        CONSTRAINT [PK_OrderItem] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_OrderItem_Quantity_Positive] CHECK ([Quantity] > 0),
        CONSTRAINT [CK_OrderItem_Total_Positive] CHECK ([Total] > 0),
        CONSTRAINT [CK_OrderItem_UnitPrice_Positive] CHECK ([UnitPrice] > 0),
        CONSTRAINT [FK_OrderItem_ServiceOrder_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [ServiceOrder] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrderItem_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Service] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE TABLE [Payment] (
        [Id] uniqueidentifier NOT NULL,
        [OrderId] uniqueidentifier NOT NULL,
        [Provider] nvarchar(32) NOT NULL,
        [ProviderOrderId] nvarchar(200) NULL,
        [ProviderCaptureId] nvarchar(200) NULL,
        [Status] nvarchar(32) NOT NULL,
        [Amount] decimal(12,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [IdempotencyKey] nvarchar(200) NOT NULL,
        [CapturedAt] datetimeoffset(3) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        [UpdatedAt] datetimeoffset(3) NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Payment] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Payment_Amount_Positive] CHECK ([Amount] > 0),
        CONSTRAINT [CK_Payment_Currency] CHECK ([Currency] = N'USD'),
        CONSTRAINT [CK_Payment_Provider] CHECK ([Provider] IN (N'PAYPAL')),
        CONSTRAINT [CK_Payment_Status] CHECK ([Status] IN (N'CREATED', N'APPROVED', N'CAPTURED', N'FAILED')),
        CONSTRAINT [FK_Payment_ServiceOrder_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [ServiceOrder] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_AdminSession_AdminUserId] ON [AdminSession] ([AdminUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_AdminSession_TokenHash] ON [AdminSession] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AdminUser_Email] ON [AdminUser] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_AuditLog_EntityType_EntityId] ON [AuditLog] ([EntityType], [EntityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_GuestAccessAttempt_PropertyId_IdentifierHash_AttemptedAt] ON [GuestAccessAttempt] ([PropertyId], [IdentifierHash], [AttemptedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_GuestSession_ReservationId] ON [GuestSession] ([ReservationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_GuestSession_TokenHash] ON [GuestSession] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NotificationPreference_AdminUserId_EventType] ON [NotificationPreference] ([AdminUserId], [EventType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_OrderItem_OrderId] ON [OrderItem] ([OrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_OrderItem_ServiceId] ON [OrderItem] ([ServiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Payment_IdempotencyKey] ON [Payment] ([IdempotencyKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_Payment_OrderId] ON [Payment] ([OrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Payment_ProviderCaptureId] ON [Payment] ([ProviderCaptureId]) WHERE [ProviderCaptureId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_Payment_ProviderOrderId] ON [Payment] ([ProviderOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaymentWebhookEvent_ProviderEventId] ON [PaymentWebhookEvent] ([ProviderEventId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Property_PublicCode] ON [Property] ([PublicCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Reservation_PropertyId_ConfirmationCodeNormalized] ON [Reservation] ([PropertyId], [ConfirmationCodeNormalized]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_Reservation_PropertyId_Status_CheckIn] ON [Reservation] ([PropertyId], [Status], [CheckIn]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_ReservationChange_ReservationId] ON [ReservationChange] ([ReservationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Service_PropertyId_Type] ON [Service] ([PropertyId], [Type]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceDateBlock_ServiceId_BlockedDate] ON [ServiceDateBlock] ([ServiceId], [BlockedDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    CREATE INDEX [IX_ServiceOrder_ReservationId_Status] ON [ServiceOrder] ([ReservationId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ServiceOrder_Paid_LateCheckout] ON [ServiceOrder] ([ReservationId]) WHERE [Status] = N''PAID'' AND [ServiceType] = N''LATE_CHECKOUT''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114111304_Init'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114111304_Init', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114163356_AdminAuthSupport'
)
BEGIN
    CREATE TABLE [AdminLoginAttempt] (
        [Id] uniqueidentifier NOT NULL,
        [IdentifierHash] nvarchar(200) NOT NULL,
        [AttemptedAt] datetimeoffset(3) NOT NULL,
        [Succeeded] bit NOT NULL,
        CONSTRAINT [PK_AdminLoginAttempt] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114163356_AdminAuthSupport'
)
BEGIN
    CREATE TABLE [DataProtectionKey] (
        [Id] int NOT NULL IDENTITY,
        [FriendlyName] nvarchar(200) NULL,
        [Xml] nvarchar(max) NULL,
        CONSTRAINT [PK_DataProtectionKey] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114163356_AdminAuthSupport'
)
BEGIN
    CREATE INDEX [IX_AdminLoginAttempt_IdentifierHash_AttemptedAt] ON [AdminLoginAttempt] ([IdentifierHash], [AttemptedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114163356_AdminAuthSupport'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114163356_AdminAuthSupport', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181619_AddServiceTermsVersion'
)
BEGIN
    CREATE TABLE [ServiceTermsVersion] (
        [Id] uniqueidentifier NOT NULL,
        [ServiceId] uniqueidentifier NOT NULL,
        [VersionNumber] int NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [Sha256] nvarchar(64) NOT NULL,
        [PublishedAt] datetimeoffset(3) NOT NULL,
        [PublishedBy] nvarchar(200) NOT NULL,
        CONSTRAINT [PK_ServiceTermsVersion] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ServiceTermsVersion_Number_Positive] CHECK ([VersionNumber] >= 1),
        CONSTRAINT [CK_ServiceTermsVersion_Sha256_Length] CHECK (LEN([Sha256]) = 64),
        CONSTRAINT [FK_ServiceTermsVersion_Service_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Service] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181619_AddServiceTermsVersion'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceTermsVersion_ServiceId_Sha256] ON [ServiceTermsVersion] ([ServiceId], [Sha256]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181619_AddServiceTermsVersion'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceTermsVersion_ServiceId_VersionNumber] ON [ServiceTermsVersion] ([ServiceId], [VersionNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181619_AddServiceTermsVersion'
)
BEGIN
    EXEC(N'CREATE TRIGGER [TR_ServiceTermsVersion_Immutable] ON [ServiceTermsVersion] INSTEAD OF UPDATE, DELETE AS BEGIN THROW 51000, N''ServiceTermsVersion es append-only.'', 1; END')
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261115181619_AddServiceTermsVersion'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261115181619_AddServiceTermsVersion', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117231318_AdminPasswordRecovery'
)
BEGIN
    ALTER TABLE [AdminSession] ADD [IsPersistent] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117231318_AdminPasswordRecovery'
)
BEGIN
    CREATE TABLE [AdminPasswordReset] (
        [Id] uniqueidentifier NOT NULL,
        [AdminUserId] uniqueidentifier NOT NULL,
        [TokenHash] nvarchar(200) NOT NULL,
        [ExpiresAt] datetimeoffset(3) NOT NULL,
        [UsedAt] datetimeoffset(3) NULL,
        [CreatedAt] datetimeoffset(3) NOT NULL,
        CONSTRAINT [PK_AdminPasswordReset] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AdminPasswordReset_AdminUser_AdminUserId] FOREIGN KEY ([AdminUserId]) REFERENCES [AdminUser] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117231318_AdminPasswordRecovery'
)
BEGIN
    CREATE INDEX [IX_AdminPasswordReset_AdminUserId] ON [AdminPasswordReset] ([AdminUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117231318_AdminPasswordRecovery'
)
BEGIN
    CREATE INDEX [IX_AdminPasswordReset_TokenHash] ON [AdminPasswordReset] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261117231318_AdminPasswordRecovery'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261117231318_AdminPasswordRecovery', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118020255_AdminNotificationContact'
)
BEGIN
    ALTER TABLE [AdminUser] ADD [NotificationCc] nvarchar(2000) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118020255_AdminNotificationContact'
)
BEGIN
    ALTER TABLE [AdminUser] ADD [NotificationEmail] nvarchar(320) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118020255_AdminNotificationContact'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261118020255_AdminNotificationContact', N'10.0.15');
END;

COMMIT;
GO

