using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Classes;

[Table("CourseTemplates")]
public class CourseTemplate : TenantEntity
{
    public string Name { get; set; } = "";
    public int Duration { get; set; }
    public int Capacity { get; set; }
    public string? Level { get; set; }
    public string? CoverUrl { get; set; }
}

[Table("ClassSchedules")]
public class ClassSchedule : TenantEntity
{
    public long CourseTemplateId { get; set; }
    public long? CoachId { get; set; }
    public long? RoomId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int Capacity { get; set; }
    public int BookedCount { get; set; }
    public string Status { get; set; } = "scheduled";
}

[Table("ClassBookings")]
public class ClassBooking : TenantEntity
{
    public long ScheduleId { get; set; }
    public long MemberId { get; set; }
    public long? MemberCardId { get; set; }
    public string Status { get; set; } = "booked";
    public DateTime BookedAt { get; set; }
}

[Table("PtPackages")]
public class PtPackage : TenantEntity
{
    public long MemberId { get; set; }
    public long? CoachId { get; set; }
    public long? MemberCardId { get; set; }
    public int TotalLessons { get; set; }
    public int RemainLessons { get; set; }
}

[Table("PtLessons")]
public class PtLesson : TenantEntity
{
    public long PtPackageId { get; set; }
    public long CoachId { get; set; }
    public long MemberId { get; set; }
    public DateTime StartAt { get; set; }
    public string Status { get; set; } = "booked";
    public DateTime? ConfirmedByMemberAt { get; set; }
    public string? Note { get; set; }
}

[Table("CoachSlots")]
public class CoachSlot : TenantEntity
{
    public long EmployeeId { get; set; }
    public int Weekday { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
}

[Table("TrainingRecords")]
public class TrainingRecord : TenantEntity
{
    public long MemberId { get; set; }
    public long? PtLessonId { get; set; }
    public long CoachId { get; set; }
    public string Content { get; set; } = "";
    public DateTime RecordedAt { get; set; }
}
