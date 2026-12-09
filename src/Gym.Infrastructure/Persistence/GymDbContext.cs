using System.Reflection;
using System.Text.Json;
using Gym.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Gym.Domain.Cards;
using Gym.Domain.Checkins;
using Gym.Domain.Classes;
using Gym.Domain.Common;
using Gym.Domain.Finance;
using Gym.Domain.Members;
using Gym.Domain.Operations;
using Gym.Domain.Organizations;
using Gym.Domain.Platform;
using Gym.Domain.Sales;
using Gym.Domain.Security;
using Gym.Domain.Staff;
using Gym.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace Gym.Infrastructure.Persistence;

public class GymDbContext : DbContext, IGymDbContext
{
    private static readonly HashSet<string> UnlimitedStrings = new(StringComparer.Ordinal)
    {
        "Data", "Config", "Rule", "Rules", "StoreScope", "TimeRule", "Before", "After", "Summary",
        "Content", "PriceRule", "ResponseBody", "Remark", "Note", "Photos", "Payload", "Features", "Reply"
    };

    private static readonly HashSet<string> Audited = new(StringComparer.Ordinal)
    {
        nameof(Member), nameof(MemberCard), nameof(CardOperation), nameof(Checkin),
        nameof(Order), nameof(Payment), nameof(Refund), nameof(CardType),
        nameof(ClassBooking), nameof(PtLesson), nameof(Contract), nameof(TrainingRecord), nameof(CoachSlot)
    };

    private readonly ITenantContext _tenant;
    private readonly IIdGenerator _ids;
    private readonly TimeProvider _time;

    public GymDbContext(DbContextOptions<GymDbContext> options, ITenantContext tenant, IIdGenerator ids, TimeProvider time)
        : base(options)
    {
        _tenant = tenant;
        _ids = ids;
        _time = time;
    }

    public long CurrentTenantId => _tenant.TenantId;
    public long CurrentStoreId => _tenant.StoreId;
    public bool BypassStoreFilter => _tenant.BypassStoreFilter;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<MemberTag> MemberTags => Set<MemberTag>();
    public DbSet<MemberTagLink> MemberTagLinks => Set<MemberTagLink>();
    public DbSet<BodyTest> BodyTests => Set<BodyTest>();
    public DbSet<HealthDeclaration> HealthDeclarations => Set<HealthDeclaration>();
    public DbSet<CardType> CardTypes => Set<CardType>();
    public DbSet<MemberCard> MemberCards => Set<MemberCard>();
    public DbSet<CardOperation> CardOperations => Set<CardOperation>();
    public DbSet<CardLeave> CardLeaves => Set<CardLeave>();
    public DbSet<Checkin> Checkins => Set<Checkin>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Locker> Lockers => Set<Locker>();
    public DbSet<LockerRental> LockerRentals => Set<LockerRental>();
    public DbSet<CourseTemplate> CourseTemplates => Set<CourseTemplate>();
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
    public DbSet<ClassBooking> ClassBookings => Set<ClassBooking>();
    public DbSet<PtPackage> PtPackages => Set<PtPackage>();
    public DbSet<PtLesson> PtLessons => Set<PtLesson>();
    public DbSet<CoachSlot> CoachSlots => Set<CoachSlot>();
    public DbSet<TrainingRecord> TrainingRecords => Set<TrainingRecord>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<LeadFollowUp> LeadFollowUps => Set<LeadFollowUp>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<MemberCoupon> MemberCoupons => Set<MemberCoupon>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<PointLedger> PointLedgers => Set<PointLedger>();
    public DbSet<MessageTemplate> MessageTemplates => Set<MessageTemplate>();
    public DbSet<MessageSend> MessageSends => Set<MessageSend>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Refund> Refunds => Set<Refund>();
    public DbSet<RevenueRecognition> RevenueRecognitions => Set<RevenueRecognition>();
    public DbSet<DailySettlement> DailySettlements => Set<DailySettlement>();
    public DbSet<CommissionRule> CommissionRules => Set<CommissionRule>();
    public DbSet<Commission> Commissions => Set<Commission>();
    public DbSet<Payroll> Payrolls => Set<Payroll>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockLedger> StockLedgers => Set<StockLedger>();
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<VenueBooking> VenueBookings => Set<VenueBooking>();
    public DbSet<ContractTemplate> ContractTemplates => Set<ContractTemplate>();
    public DbSet<Contract> Contracts => Set<Contract>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<PaymentNotice> PaymentNotices => Set<PaymentNotice>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<StoredFile> StoredFiles => Set<StoredFile>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<CardApproval> CardApprovals => Set<CardApproval>();
    public DbSet<ShiftHandover> ShiftHandovers => Set<ShiftHandover>();
    public DbSet<StaffShift> StaffShifts => Set<StaffShift>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<MaintenanceOrder> MaintenanceOrders => Set<MaintenanceOrder>();
    public DbSet<ClassReview> ClassReviews => Set<ClassReview>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<decimal?>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MemberCard>()
            .HasOne(c => c.Member)
            .WithMany(m => m.Cards)
            .HasForeignKey(c => c.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<MemberCard>()
            .HasOne(c => c.CardType)
            .WithMany()
            .HasForeignKey(c => c.CardTypeId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CardOperation>()
            .HasOne(o => o.MemberCard)
            .WithMany(c => c.Operations)
            .HasForeignKey(o => o.MemberCardId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<OrderItem>()
            .HasOne(i => i.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Payment>()
            .HasOne(p => p.Order)
            .WithMany(o => o.Payments)
            .HasForeignKey(p => p.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        SoftDeleteUnique(modelBuilder.Entity<Tenant>().HasIndex(t => t.Code).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<User>().HasIndex(u => new { u.TenantId, u.UserName }).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<Member>().HasIndex(m => new { m.TenantId, m.PhoneHash }).IsUnique());
        modelBuilder.Entity<Member>().HasIndex(m => m.QrCode);
        SoftDeleteUnique(modelBuilder.Entity<Member>().HasIndex(m => new { m.TenantId, m.WechatOpenId }).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<MemberCard>().HasIndex(c => c.CardNo).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<Order>().HasIndex(o => o.OrderNo).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<Permission>().HasIndex(p => p.Code).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<Role>().HasIndex(r => new { r.TenantId, r.Code }).IsUnique());
        modelBuilder.Entity<IdempotencyRecord>().HasIndex(i => new { i.TenantId, i.Key }).IsUnique();
        modelBuilder.Entity<RefreshToken>().HasIndex(t => t.TokenHash);
        modelBuilder.Entity<Permission>().HasQueryFilter(p => !p.IsDeleted);
        modelBuilder.Entity<Plan>().HasQueryFilter(p => !p.IsDeleted);
        modelBuilder.Entity<Announcement>().HasQueryFilter(p => !p.IsDeleted);
        modelBuilder.Entity<PaymentNotice>().HasQueryFilter(p => !p.IsDeleted);
        SoftDeleteUnique(modelBuilder.Entity<Plan>().HasIndex(p => p.Code).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<PaymentNotice>().HasIndex(p => new { p.Channel, p.EventId }).IsUnique());
        SoftDeleteUnique(modelBuilder.Entity<StoredFile>().HasIndex(f => new { f.TenantId, f.Token }).IsUnique());

        ApplyTenantFilters(modelBuilder);
        ApplyConventions(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        PrepareEntries();
        AppendAuditLogs();
        PrepareEntries();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void PrepareEntries()
    {
        var now = _time.GetUtcNow().UtcDateTime;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>().ToList())
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.UpdatedAt = now;
            }

            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.Id == 0)
                    entry.Entity.Id = _ids.Next();
                if (entry.Entity.CreatedAt == default)
                    entry.Entity.CreatedAt = now;
                if (entry.Entity.CreatedBy is null && _tenant.UserId > 0)
                    entry.Entity.CreatedBy = _tenant.UserId;
                if (entry.Entity is TenantEntity tenantEntity && tenantEntity.TenantId == 0 && _tenant.TenantId > 0)
                    tenantEntity.TenantId = _tenant.TenantId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }
    }

    private void AppendAuditLogs()
    {
        if (_tenant.UserId <= 0)
            return;

        var now = _time.GetUtcNow().UtcDateTime;
        var logs = new List<AuditLog>();
        foreach (var entry in ChangeTracker.Entries<BaseEntity>().ToList())
        {
            if (entry.Entity is AuditLog || entry.State is not (EntityState.Added or EntityState.Modified))
                continue;
            var name = entry.Metadata.ClrType.Name;
            if (!Audited.Contains(name))
                continue;

            var action = entry.Entity.IsDeleted && entry.State == EntityState.Modified
                ? "Deleted"
                : entry.State == EntityState.Added ? "Created" : "Updated";
            var data = new Dictionary<string, object?>();
            foreach (var prop in entry.Properties)
            {
                if (prop.Metadata.IsPrimaryKey())
                    continue;
                if (prop.Metadata.Name is "PhoneEnc" or "PasswordHash")
                    continue;
                if (entry.State == EntityState.Modified && !prop.IsModified)
                    continue;
                data[prop.Metadata.Name] = prop.CurrentValue;
            }

            var tenantId = entry.Entity is TenantEntity te ? te.TenantId : _tenant.TenantId;
            var storeId = entry.Entity is TenantEntity te2 ? te2.StoreId : _tenant.StoreId;
            logs.Add(new AuditLog
            {
                TenantId = tenantId,
                StoreId = storeId,
                UserId = _tenant.UserId,
                Action = action,
                Entity = name,
                EntityId = entry.Entity.Id,
                Data = Trim(JsonSerializer.Serialize(data, JsonDefaults.Options)),
                Ip = _tenant.IpAddress,
                At = now,
                CreatedBy = _tenant.UserId
            });
        }

        if (logs.Count > 0)
            AuditLogs.AddRange(logs);
    }

    private static string Trim(string json) => json.Length <= 4000 ? json : json[..4000];

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        var method = GetType().GetMethod(nameof(SetTenantFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var type in typeof(TenantEntity).Assembly.GetTypes())
        {
            if (!type.IsClass || type.IsAbstract || !typeof(TenantEntity).IsAssignableFrom(type))
                continue;
            method.MakeGenericMethod(type).Invoke(this, new object[] { modelBuilder });
        }

        foreach (var entity in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (!typeof(TenantEntity).IsAssignableFrom(entity.ClrType))
                continue;
            var tenantId = entity.FindProperty(nameof(TenantEntity.TenantId));
            var storeId = entity.FindProperty(nameof(TenantEntity.StoreId));
            if (tenantId is null || storeId is null)
                continue;
            entity.AddIndex(new[] { tenantId, storeId });
        }
    }

    private void SetTenantFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : TenantEntity
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(e =>
            !e.IsDeleted
            && e.TenantId == CurrentTenantId
            && (BypassStoreFilter || e.StoreId == 0 || e.StoreId == CurrentStoreId));
    }

    private void SoftDeleteUnique<T>(IndexBuilder<T> index)
    {
        if (Database.IsSqlServer())
            index.HasFilter("[IsDeleted] = 0");
    }

    private void ApplyConventions(ModelBuilder modelBuilder)
    {
        var sqlServer = Database.IsSqlServer();
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var prop in entity.GetProperties())
            {
                if (prop.Name == nameof(BaseEntity.Id) && prop.ClrType == typeof(long))
                {
                    prop.SetValueGeneratorFactory((_, _) => new SnowflakeValueGenerator());
                    prop.ValueGenerated = ValueGenerated.OnAdd;
                    if (sqlServer)
                        prop.SetAnnotation("SqlServer:ValueGenerationStrategy", SqlServerValueGenerationStrategy.None);
                }
                if (sqlServer && (prop.ClrType == typeof(DateTime) || prop.ClrType == typeof(DateTime?)))
                    prop.SetColumnType("datetime2");
                if (prop.ClrType != typeof(string) || prop.GetMaxLength() is not null || UnlimitedStrings.Contains(prop.Name))
                    continue;
                if (prop.Name.EndsWith("Url", StringComparison.Ordinal) || prop.Name is "PhoneEnc" or "PasswordHash")
                    prop.SetMaxLength(500);
                else
                    prop.SetMaxLength(200);
            }
        }
    }
}
