using Microsoft.EntityFrameworkCore;
using MotorsportPlatform.Api.Modules.Auth.Domain;
using MotorsportPlatform.Api.Modules.Entries.Domain;
using MotorsportPlatform.Api.Modules.Events.Domain;
using MotorsportPlatform.Api.Modules.Results.Domain;

namespace MotorsportPlatform.Api.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users { get; set; }
    public DbSet<UserRole> UserRoles { get; set; }
    public DbSet<EmailVerificationToken> EmailVerificationTokens { get; set; }
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
    public DbSet<Event> Events { get; set; }
    public DbSet<EventClass> EventClasses { get; set; }
    public DbSet<EventCustomField> EventCustomFields { get; set; }
    public DbSet<EventCoOrganiser> EventCoOrganisers { get; set; }
    public DbSet<Registration> Registrations { get; set; }
    public DbSet<Result> Results { get; set; }
    public DbSet<ResultAudit> ResultAudits { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("app");

        // Users
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.PublicId).HasColumnName("public_id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(320).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.DisplayName).HasColumnName("display_name").HasMaxLength(200).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(50);
            e.Property(x => x.EmailVerifiedAt).HasColumnName("email_verified_at");
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
            e.HasIndex(x => x.Email).IsUnique();
            e.HasIndex(x => x.PublicId).IsUnique();
        });

        // UserRoles
        modelBuilder.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles");
            e.HasKey(x => new { x.UserId, x.Role });
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.Role).HasColumnName("role").HasMaxLength(50);
            e.Property(x => x.GrantedAt).HasColumnName("granted_at").HasDefaultValueSql("now()");
            e.HasOne(x => x.User).WithMany(x => x.Roles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // EmailVerificationTokens
        modelBuilder.Entity<EmailVerificationToken>(e =>
        {
            e.ToTable("email_verification_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.TokenHash).HasColumnName("token_hash").IsRequired();
            e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            e.Property(x => x.UsedAt).HasColumnName("used_at");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(x => x.EmailVerificationTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // PasswordResetTokens
        modelBuilder.Entity<PasswordResetToken>(e =>
        {
            e.ToTable("password_reset_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.TokenHash).HasColumnName("token_hash").IsRequired();
            e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            e.Property(x => x.UsedAt).HasColumnName("used_at");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(x => x.PasswordResetTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Events
        modelBuilder.Entity<Event>(e =>
        {
            e.ToTable("events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.PublicId).HasColumnName("public_id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.OwnerUserId).HasColumnName("owner_user_id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(300).IsRequired();
            e.Property(x => x.EventType).HasColumnName("event_type").HasConversion<string>();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.VenueName).HasColumnName("venue_name").HasMaxLength(300).IsRequired();
            e.Property(x => x.VenueAddress).HasColumnName("venue_address").HasMaxLength(500).IsRequired();
            e.Property(x => x.StartsAt).HasColumnName("starts_at");
            e.Property(x => x.EndsAt).HasColumnName("ends_at");
            e.Property(x => x.Timezone).HasColumnName("timezone").HasMaxLength(100).HasDefaultValue("UTC");
            e.Property(x => x.MaxCapacity).HasColumnName("max_capacity");
            e.Property(x => x.ConfirmedCount).HasColumnName("confirmed_count").HasDefaultValue(0);
            e.Property(x => x.WaitlistEnabled).HasColumnName("waitlist_enabled").HasDefaultValue(false);
            e.Property(x => x.EntryListVisible).HasColumnName("entry_list_visible").HasDefaultValue(false);
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasDefaultValue(EventStatus.Draft);
            e.Property(x => x.RegistrationOpensAt).HasColumnName("registration_opens_at");
            e.Property(x => x.RegistrationClosesAt).HasColumnName("registration_closes_at");
            e.Property(x => x.CancelledReason).HasColumnName("cancelled_reason");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
            e.HasIndex(x => x.PublicId).IsUnique();
            e.HasIndex(x => new { x.Status, x.StartsAt });
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerUserId);
        });

        // EventClasses
        modelBuilder.Entity<EventClass>(e =>
        {
            e.ToTable("event_classes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.EventId).HasColumnName("event_id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.HasIndex(x => new { x.EventId, x.Name }).IsUnique();
            e.HasOne(x => x.Event).WithMany(x => x.Classes).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        // EventCustomFields
        modelBuilder.Entity<EventCustomField>(e =>
        {
            e.ToTable("event_custom_fields");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.EventId).HasColumnName("event_id");
            e.Property(x => x.FieldKey).HasColumnName("field_key").HasMaxLength(100).IsRequired();
            e.Property(x => x.Label).HasColumnName("label").HasMaxLength(200).IsRequired();
            e.Property(x => x.FieldType).HasColumnName("field_type").HasConversion<string>();
            e.Property(x => x.IsRequired).HasColumnName("is_required").HasDefaultValue(true);
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.HasIndex(x => new { x.EventId, x.FieldKey }).IsUnique();
            e.HasOne(x => x.Event).WithMany(x => x.CustomFields).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        // EventCoOrganisers
        modelBuilder.Entity<EventCoOrganiser>(e =>
        {
            e.ToTable("event_co_organisers");
            e.HasKey(x => new { x.EventId, x.UserId });
            e.Property(x => x.EventId).HasColumnName("event_id");
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.AddedAt).HasColumnName("added_at").HasDefaultValueSql("now()");
            e.HasOne(x => x.Event).WithMany(x => x.CoOrganisers).HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Registrations
        modelBuilder.Entity<Registration>(e =>
        {
            e.ToTable("registrations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.PublicId).HasColumnName("public_id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.EventId).HasColumnName("event_id");
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.EventClassId).HasColumnName("event_class_id");
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasDefaultValue(RegistrationStatus.Pending);
            e.Property(x => x.StartNumber).HasColumnName("start_number");
            e.Property(x => x.VehicleMake).HasColumnName("vehicle_make").HasMaxLength(100).IsRequired();
            e.Property(x => x.VehicleModel).HasColumnName("vehicle_model").HasMaxLength(100).IsRequired();
            e.Property(x => x.VehicleYear).HasColumnName("vehicle_year");
            e.Property(x => x.EngineCc).HasColumnName("engine_cc");
            e.Property(x => x.DriveConfig).HasColumnName("drive_config").HasMaxLength(10).IsRequired();
            e.Property(x => x.CustomFieldValues).HasColumnName("custom_field_values").HasColumnType("jsonb");
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at").HasDefaultValueSql("now()");
            e.Property(x => x.StatusChangedAt).HasColumnName("status_changed_at").HasDefaultValueSql("now()");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
            e.HasIndex(x => x.PublicId).IsUnique();
            e.HasIndex(x => new { x.EventId, x.Status });
            e.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
            e.HasOne(x => x.EventClass).WithMany().HasForeignKey(x => x.EventClassId);
        });

        // Results
        modelBuilder.Entity<Result>(e =>
        {
            e.ToTable("results");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.EventId).HasColumnName("event_id");
            e.Property(x => x.RegistrationId).HasColumnName("registration_id");
            e.Property(x => x.Flag).HasColumnName("flag").HasConversion<string>().HasDefaultValue(ResultFlag.Finisher);
            e.Property(x => x.TimeMs).HasColumnName("time_ms");
            e.Property(x => x.Score).HasColumnName("score").HasPrecision(10, 3);
            e.Property(x => x.ClassRank).HasColumnName("class_rank");
            e.Property(x => x.OverallRank).HasColumnName("overall_rank");
            e.Property(x => x.PublishedAt).HasColumnName("published_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("now()");
            e.HasIndex(x => new { x.EventId, x.RegistrationId }).IsUnique();
            e.HasOne(x => x.Event).WithMany().HasForeignKey(x => x.EventId);
            e.HasOne(x => x.Registration).WithMany().HasForeignKey(x => x.RegistrationId);
        });

        // ResultAudit
        modelBuilder.Entity<ResultAudit>(e =>
        {
            e.ToTable("result_audit");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
            e.Property(x => x.ResultId).HasColumnName("result_id");
            e.Property(x => x.ChangedBy).HasColumnName("changed_by");
            e.Property(x => x.ChangedAt).HasColumnName("changed_at").HasDefaultValueSql("now()");
            e.Property(x => x.FieldName).HasColumnName("field_name").HasMaxLength(100).IsRequired();
            e.Property(x => x.OldValue).HasColumnName("old_value");
            e.Property(x => x.NewValue).HasColumnName("new_value");
            e.HasOne(x => x.Result).WithMany(x => x.AuditLog).HasForeignKey(x => x.ResultId);
            e.HasOne(x => x.ChangedByUser).WithMany().HasForeignKey(x => x.ChangedBy);
        });
    }
}
