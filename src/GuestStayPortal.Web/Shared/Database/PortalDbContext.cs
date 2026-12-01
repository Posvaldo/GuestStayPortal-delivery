using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GuestStayPortal.Web.Shared.Database;

public class PortalDbContext(DbContextOptions<PortalDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>
    /// The application computes the <c>*Normalized</c> values; a binary collation keeps the
    /// database from folding case or accents a second time, so uniqueness is exact.
    /// </summary>
    public const string NormalizedCollation = "Latin1_General_100_BIN2";

    private const string LongText = "nvarchar(max)";

    public DbSet<Property> Properties => Set<Property>();

    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();

    public DbSet<AdminSession> AdminSessions => Set<AdminSession>();

    public DbSet<AdminPasswordReset> AdminPasswordResets => Set<AdminPasswordReset>();

    public DbSet<Reservation> Reservations => Set<Reservation>();

    public DbSet<ReservationChange> ReservationChanges => Set<ReservationChange>();

    public DbSet<Service> Services => Set<Service>();

    public DbSet<ServiceDateBlock> ServiceDateBlocks => Set<ServiceDateBlock>();

    public DbSet<ServiceTermsVersion> ServiceTermsVersions => Set<ServiceTermsVersion>();

    public DbSet<ServiceOrder> ServiceOrders => Set<ServiceOrder>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();

    public DbSet<GuestSession> GuestSessions => Set<GuestSession>();

    public DbSet<GuestAccessAttempt> GuestAccessAttempts => Set<GuestAccessAttempt>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<AdminLoginAttempt> AdminLoginAttempts => Set<AdminLoginAttempt>();

    /// <summary>Data Protection key ring, so antiforgery tokens survive restarts and deployments.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HavePrecision(3);
        configurationBuilder.Properties<string>().HaveMaxLength(200);

        EnumAsText<ReservationStatus>(configurationBuilder);
        EnumAsText<ReservationSource>(configurationBuilder);
        EnumAsText<ServiceType>(configurationBuilder);
        EnumAsText<OrderStatus>(configurationBuilder);
        EnumAsText<PaymentStatus>(configurationBuilder);
        EnumAsText<PaymentProvider>(configurationBuilder);
        EnumAsText<WebhookProcessingStatus>(configurationBuilder);
        EnumAsText<ActorType>(configurationBuilder);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Property>(e =>
        {
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.Address).HasMaxLength(500);
            e.HasIndex(x => x.PublicCode).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Property_Currency", "[Currency] = N'USD'"));
        });

        modelBuilder.Entity<AdminUser>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.PasswordHash).HasMaxLength(500);
            e.Property(x => x.NotificationEmail).HasMaxLength(320);
            e.Property(x => x.NotificationCc).HasMaxLength(2000);
            e.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<AdminSession>(e =>
        {
            Parent<AdminSession, AdminUser>(e, x => x.AdminUserId);
            e.HasIndex(x => x.TokenHash);
        });

        modelBuilder.Entity<AdminPasswordReset>(e =>
        {
            Parent<AdminPasswordReset, AdminUser>(e, x => x.AdminUserId);
            e.HasIndex(x => x.TokenHash);
        });

        modelBuilder.Entity<Reservation>(e =>
        {
            Parent<Reservation, Property>(e, x => x.PropertyId);
            e.Property(x => x.ConfirmationCodeNormalized).UseCollation(NormalizedCollation);
            e.Property(x => x.FirstNameNormalized).UseCollation(NormalizedCollation);
            e.Property(x => x.LastNameNormalized).UseCollation(NormalizedCollation);
            e.Property(x => x.Notes).HasColumnType(LongText);
            e.HasIndex(x => new { x.PropertyId, x.ConfirmationCodeNormalized }).IsUnique();
            e.HasIndex(x => new { x.PropertyId, x.Status, x.CheckIn });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Reservation_CheckOut_After_CheckIn", "[CheckOut] > [CheckIn]");
                t.HasCheckConstraint("CK_Reservation_Status", In<ReservationStatus>("Status"));
                t.HasCheckConstraint("CK_Reservation_Source", In<ReservationSource>("Source"));
            });
        });

        modelBuilder.Entity<ReservationChange>(e =>
        {
            Parent<ReservationChange, Reservation>(e, x => x.ReservationId);
            e.Property(x => x.OldValue).HasColumnType(LongText);
            e.Property(x => x.NewValue).HasColumnType(LongText);
        });

        modelBuilder.Entity<Service>(e =>
        {
            Parent<Service, Property>(e, x => x.PropertyId);
            e.Property(x => x.Description).HasColumnType(LongText);
            e.Property(x => x.Config).HasColumnType(LongText);
            e.Property(x => x.TermsText).HasColumnType(LongText);
            e.Property(x => x.TermsVersion).HasMaxLength(50);
            e.HasIndex(x => new { x.PropertyId, x.Type }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Service_Type", In<ServiceType>("Type"));
                t.HasCheckConstraint("CK_Service_Config_Json", "ISJSON([Config]) = 1");
            });
        });

        modelBuilder.Entity<ServiceDateBlock>(e =>
        {
            Parent<ServiceDateBlock, Service>(e, x => x.ServiceId);
            e.HasIndex(x => new { x.ServiceId, x.BlockedDate }).IsUnique();
        });

        modelBuilder.Entity<ServiceTermsVersion>(e =>
        {
            Parent<ServiceTermsVersion, Service>(e, x => x.ServiceId);
            e.Property(x => x.Text).HasColumnType(LongText);
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.HasIndex(x => new { x.ServiceId, x.VersionNumber }).IsUnique();
            e.HasIndex(x => new { x.ServiceId, x.Sha256 }).IsUnique();

            // Named explicitly: the table rename loop below runs after this and the trigger is keyed by table name.
            // Declaring the trigger makes EF avoid INSERT ... OUTPUT, which SQL Server rejects on tables with triggers.
            e.ToTable("ServiceTermsVersion", t =>
            {
                t.HasCheckConstraint("CK_ServiceTermsVersion_Number_Positive", "[VersionNumber] >= 1");
                t.HasCheckConstraint("CK_ServiceTermsVersion_Sha256_Length", "LEN([Sha256]) = 64");
                t.HasTrigger("TR_ServiceTermsVersion_Immutable");
            });
        });

        modelBuilder.Entity<ServiceOrder>(e =>
        {
            Parent<ServiceOrder, Reservation>(e, x => x.ReservationId);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.ReservationId, x.Status });

            // At most one PAID late check-out per reservation (Diseño v1 §6, v2 §5).
            e.HasIndex(x => x.ReservationId)
                .IsUnique()
                .HasDatabaseName("UX_ServiceOrder_Paid_LateCheckout")
                .HasFilter($"[Status] = N'{EnumText.ToText(OrderStatus.Paid)}' AND [ServiceType] = N'{EnumText.ToText(ServiceType.LateCheckout)}'");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ServiceOrder_Status", In<OrderStatus>("Status"));
                t.HasCheckConstraint("CK_ServiceOrder_ServiceType", In<ServiceType>("ServiceType"));
                t.HasCheckConstraint("CK_ServiceOrder_Currency", "[Currency] = N'USD'");
                t.HasCheckConstraint("CK_ServiceOrder_Subtotal_Positive", "[Subtotal] > 0");
                t.HasCheckConstraint("CK_ServiceOrder_Total_Positive", "[Total] > 0");
            });
        });

        modelBuilder.Entity<OrderItem>(e =>
        {
            Parent<OrderItem, ServiceOrder>(e, x => x.OrderId);
            Parent<OrderItem, Service>(e, x => x.ServiceId);
            e.Property(x => x.DescriptionSnapshot).HasColumnType(LongText);
            e.Property(x => x.TermsTextSnapshot).HasColumnType(LongText);
            e.Property(x => x.TermsVersionSnapshot).HasMaxLength(50);
            e.Property(x => x.MetadataSnapshot).HasColumnType(LongText);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_OrderItem_UnitPrice_Positive", "[UnitPrice] > 0");
                t.HasCheckConstraint("CK_OrderItem_Quantity_Positive", "[Quantity] > 0");
                t.HasCheckConstraint("CK_OrderItem_Total_Positive", "[Total] > 0");
            });
        });

        modelBuilder.Entity<Payment>(e =>
        {
            Parent<Payment, ServiceOrder>(e, x => x.OrderId);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => x.ProviderOrderId);

            // A plain unique index in SQL Server admits a single NULL; the filter lets
            // several payments without capture coexist (Diseño v2 §5).
            e.HasIndex(x => x.ProviderCaptureId).IsUnique().HasFilter("[ProviderCaptureId] IS NOT NULL");
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Payment_Status", In<PaymentStatus>("Status"));
                t.HasCheckConstraint("CK_Payment_Provider", In<PaymentProvider>("Provider"));
                t.HasCheckConstraint("CK_Payment_Currency", "[Currency] = N'USD'");
                t.HasCheckConstraint("CK_Payment_Amount_Positive", "[Amount] > 0");
            });
        });

        modelBuilder.Entity<PaymentWebhookEvent>(e =>
        {
            e.HasIndex(x => x.ProviderEventId).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_PaymentWebhookEvent_ProcessingStatus", In<WebhookProcessingStatus>("ProcessingStatus")));
        });

        modelBuilder.Entity<GuestSession>(e =>
        {
            Parent<GuestSession, Reservation>(e, x => x.ReservationId);
            e.HasIndex(x => x.TokenHash);
        });

        modelBuilder.Entity<GuestAccessAttempt>(e =>
        {
            Parent<GuestAccessAttempt, Property>(e, x => x.PropertyId);
            e.HasIndex(x => new { x.PropertyId, x.IdentifierHash, x.AttemptedAt });
        });

        modelBuilder.Entity<NotificationPreference>(e =>
        {
            Parent<NotificationPreference, AdminUser>(e, x => x.AdminUserId);
            e.HasIndex(x => new { x.AdminUserId, x.EventType }).IsUnique();
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Metadata).HasColumnType(LongText);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.ToTable(t => t.HasCheckConstraint("CK_AuditLog_ActorType", In<ActorType>("ActorType")));
        });

        modelBuilder.Entity<AdminLoginAttempt>(e =>
        {
            e.HasIndex(x => new { x.IdentifierHash, x.AttemptedAt });
        });

        modelBuilder.Entity<DataProtectionKey>(e =>
        {
            e.Property(x => x.Xml).HasColumnType(LongText);
        });

        // Tables are named after the entity (singular), as in the data model of the spec.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            entity.SetTableName(entity.ClrType.Name);
        }
    }

    private static void EnumAsText<TEnum>(ModelConfigurationBuilder configurationBuilder)
        where TEnum : struct, Enum =>
        configurationBuilder.Properties<TEnum>().HaveConversion<EnumTextConverter<TEnum>>().HaveMaxLength(32);

    private static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"[{column}] IN ({EnumText.SqlList<TEnum>()})";

    /// <summary>Required foreign key without cascade: nothing is deleted implicitly.</summary>
    private static void Parent<TChild, TParent>(
        EntityTypeBuilder<TChild> child,
        System.Linq.Expressions.Expression<Func<TChild, object?>> foreignKey)
        where TChild : class
        where TParent : class =>
        child.HasOne<TParent>().WithMany().HasForeignKey(foreignKey).OnDelete(DeleteBehavior.Restrict);
}
