using Gym.Domain.Cards;
using Gym.Domain.Checkins;
using Gym.Domain.Classes;
using Gym.Domain.Finance;
using Gym.Domain.Members;
using Gym.Domain.Operations;
using Gym.Domain.Organizations;
using Gym.Domain.Platform;
using Gym.Domain.Sales;
using Gym.Domain.Staff;
using Gym.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Abstractions;

public interface IGymDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<Store> Stores { get; }
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<Permission> Permissions { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<RolePermission> RolePermissions { get; }
    DbSet<Employee> Employees { get; }
    DbSet<Member> Members { get; }
    DbSet<MemberTag> MemberTags { get; }
    DbSet<MemberTagLink> MemberTagLinks { get; }
    DbSet<BodyTest> BodyTests { get; }
    DbSet<HealthDeclaration> HealthDeclarations { get; }
    DbSet<CardType> CardTypes { get; }
    DbSet<MemberCard> MemberCards { get; }
    DbSet<CardOperation> CardOperations { get; }
    DbSet<CardLeave> CardLeaves { get; }
    DbSet<Checkin> Checkins { get; }
    DbSet<Device> Devices { get; }
    DbSet<Locker> Lockers { get; }
    DbSet<LockerRental> LockerRentals { get; }
    DbSet<CourseTemplate> CourseTemplates { get; }
    DbSet<ClassSchedule> ClassSchedules { get; }
    DbSet<ClassBooking> ClassBookings { get; }
    DbSet<PtPackage> PtPackages { get; }
    DbSet<PtLesson> PtLessons { get; }
    DbSet<CoachSlot> CoachSlots { get; }
    DbSet<TrainingRecord> TrainingRecords { get; }
    DbSet<Lead> Leads { get; }
    DbSet<LeadFollowUp> LeadFollowUps { get; }
    DbSet<Coupon> Coupons { get; }
    DbSet<MemberCoupon> MemberCoupons { get; }
    DbSet<Campaign> Campaigns { get; }
    DbSet<PointLedger> PointLedgers { get; }
    DbSet<MessageTemplate> MessageTemplates { get; }
    DbSet<MessageSend> MessageSends { get; }
    DbSet<DailySettlement> DailySettlements { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<Payment> Payments { get; }
    DbSet<Refund> Refunds { get; }
    DbSet<RevenueRecognition> RevenueRecognitions { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<IdempotencyRecord> IdempotencyRecords { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<CommissionRule> CommissionRules { get; }
    DbSet<Commission> Commissions { get; }
    DbSet<Payroll> Payrolls { get; }
    DbSet<ContractTemplate> ContractTemplates { get; }
    DbSet<Contract> Contracts { get; }
    DbSet<Product> Products { get; }
    DbSet<StockLedger> StockLedgers { get; }
    DbSet<Venue> Venues { get; }
    DbSet<VenueBooking> VenueBookings { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<PaymentNotice> PaymentNotices { get; }
    DbSet<Plan> Plans { get; }
    DbSet<Announcement> Announcements { get; }
    DbSet<StoredFile> StoredFiles { get; }
    DbSet<SupportTicket> SupportTickets { get; }
    DbSet<CardApproval> CardApprovals { get; }
    DbSet<ShiftHandover> ShiftHandovers { get; }
    DbSet<StaffShift> StaffShifts { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<MaintenanceOrder> MaintenanceOrders { get; }
    DbSet<ClassReview> ClassReviews { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
