using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Operations;

[Table("StoredFiles")]
public class StoredFile : TenantEntity
{
    public string Token { get; set; } = "";
    public string FileName { get; set; } = "";
    public string? ContentType { get; set; }
    public string RelativePath { get; set; } = "";
    public long Size { get; set; }
}

[Table("SupportTickets")]
public class SupportTicket : TenantEntity
{
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string? Contact { get; set; }
    public string Status { get; set; } = TicketStatuses.Open;
    public string? Reply { get; set; }
}

[Table("CardApprovals")]
public class CardApproval : TenantEntity
{
    public long MemberCardId { get; set; }
    public string OpType { get; set; } = "";
    public string? Payload { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = ApprovalStatuses.Pending;
    public string? Reason { get; set; }
    public long? ApproverId { get; set; }
    public DateTime? DecidedAt { get; set; }
}

[Table("ShiftHandovers")]
public class ShiftHandover : TenantEntity
{
    public string ShiftName { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public long OperatorId { get; set; }
    public long? NextOperatorId { get; set; }
    public decimal CashOpen { get; set; }
    public decimal CashClose { get; set; }
    public decimal CashSales { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = ShiftStatuses.Open;
}

[Table("StaffShifts")]
public class StaffShift : TenantEntity
{
    public long EmployeeId { get; set; }
    public DateTime WorkDate { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
}

[Table("AttendanceRecords")]
public class AttendanceRecord : TenantEntity
{
    public long EmployeeId { get; set; }
    public DateTime WorkDate { get; set; }
    public DateTime? CheckInAt { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public string Status { get; set; } = AttendanceStatuses.Present;
}

[Table("MaintenanceOrders")]
public class MaintenanceOrder : TenantEntity
{
    public long? DeviceId { get; set; }
    public string Kind { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Content { get; set; }
    public string Status { get; set; } = MaintenanceStatuses.Open;
    public DateTime ReportedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
}

[Table("ClassReviews")]
public class ClassReview : TenantEntity
{
    public long ScheduleId { get; set; }
    public long? BookingId { get; set; }
    public long MemberId { get; set; }
    public int Score { get; set; }
    public string? Comment { get; set; }
}
