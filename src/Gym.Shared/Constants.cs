namespace Gym.Shared;

public static class Statuses
{
    public const string Active = "active";
    public const string Inactive = "inactive";
    public const string Disabled = "disabled";
    public const string Expired = "expired";
    public const string Frozen = "frozen";
    public const string Refunded = "refunded";
    public const string Depleted = "depleted";
    public const string Pending = "pending";
    public const string Paid = "paid";
    public const string Blacklist = "blacklist";
    public const string Ended = "ended";
}

public static class CardKinds
{
    public const string Times = "times";
    public const string Period = "period";
    public const string StoredValue = "stored_value";
    public const string PersonalTraining = "pt";

    public static readonly string[] All = [Times, Period, StoredValue, PersonalTraining];
}

public static class ActivateModes
{
    public const string Immediate = "immediate";
    public const string FirstCheckin = "first_checkin";
    public static readonly string[] All = [Immediate, FirstCheckin];
}

public static class CheckinMethods
{
    public const string Qrcode = "qrcode";
    public const string Face = "face";
    public const string Card = "card";
    public const string Manual = "manual";
    public static readonly string[] All = [Qrcode, Face, Card, Manual];
}

public static class PayChannels
{
    public const string Wechat = "wechat";
    public const string Alipay = "alipay";
    public const string Cash = "cash";
    public const string Pos = "pos";
    public const string Balance = "balance";
    public static readonly string[] All = [Wechat, Alipay, Cash, Pos, Balance];
}

public static class RoleCodes
{
    public const string FrontDesk = "frontdesk";
    public const string Coach = "coach";
    public const string Viewer = "viewer";
    public const string Headquarters = "headquarters";
    public const string Boss = "boss";
    public const string Platform = "platform";
}

public static class PermissionCodes
{
    public const string MemberView = "member:view";
    public const string MemberCreate = "member:create";
    public const string MemberEdit = "member:edit";
    public const string MemberDelete = "member:delete";
    public const string MemberMerge = "member:merge";
    public const string MemberImport = "member:import";
    public const string MemberExport = "member:export";
    public const string MemberViewSensitive = "member:view-sensitive";
    public const string CardView = "card:view";
    public const string CardCreate = "card:create";
    public const string CardEdit = "card:edit";
    public const string CardOpen = "card:open";
    public const string CardRefund = "card:refund";
    public const string CheckinCreate = "checkin:create";
    public const string CheckinView = "checkin:view";
    public const string ClassView = "class:view";
    public const string ClassEdit = "class:edit";
    public const string ClassBook = "class:book";
    public const string PtView = "pt:view";
    public const string PtBook = "pt:book";
    public const string PtComplete = "pt:complete";
    public const string SalesView = "sales:view";
    public const string SalesEdit = "sales:edit";
    public const string OrderView = "order:view";
    public const string OrderPay = "order:pay";
    public const string OrderRefund = "order:refund";
    public const string FinanceView = "finance:view";
    public const string FinanceSettle = "finance:settle";
    public const string LockerView = "locker:view";
    public const string LockerEdit = "locker:edit";
    public const string VenueView = "venue:view";
    public const string VenueBook = "venue:book";
    public const string DeviceView = "device:view";
    public const string DeviceEdit = "device:edit";
    public const string ProductView = "product:view";
    public const string ProductEdit = "product:edit";
    public const string CouponView = "coupon:view";
    public const string CouponIssue = "coupon:issue";
    public const string CampaignView = "campaign:view";
    public const string CampaignEdit = "campaign:edit";
    public const string PointView = "point:view";
    public const string PointAdjust = "point:adjust";
    public const string MessageView = "message:view";
    public const string MessageSend = "message:send";
    public const string StaffView = "staff:view";
    public const string StaffEdit = "staff:edit";
    public const string RoleView = "role:view";
    public const string RoleEdit = "role:edit";
    public const string CommissionView = "commission:view";
    public const string CommissionEdit = "commission:edit";
    public const string ContractView = "contract:view";
    public const string ContractEdit = "contract:edit";
    public const string ReportView = "report:view";
    public const string SettingsView = "settings:view";
    public const string SettingsEdit = "settings:edit";

    public static readonly IReadOnlyList<(string Code, string Name)> All =
    [
        (MemberView, "查看会员"),
        (MemberCreate, "新建会员"),
        (MemberEdit, "修改会员"),
        (MemberDelete, "删除会员"),
        (MemberMerge, "合并会员"),
        (MemberImport, "导入会员"),
        (MemberExport, "导出会员"),
        (MemberViewSensitive, "查看会员敏感信息"),
        (CardView, "查看卡种和持卡"),
        (CardCreate, "新建卡种"),
        (CardEdit, "修改卡种和卡务"),
        (CardOpen, "开卡"),
        (CardRefund, "退卡"),
        (CheckinCreate, "签到"),
        (CheckinView, "查看签到"),
        (ClassView, "查看团课"),
        (ClassEdit, "排课和课程模板"),
        (ClassBook, "预约和上课签到"),
        (PtView, "查看私教"),
        (PtBook, "预约私教"),
        (PtComplete, "核销私教"),
        (SalesView, "查看线索"),
        (SalesEdit, "跟进和分配线索"),
        (OrderView, "查看订单"),
        (OrderPay, "收款"),
        (OrderRefund, "退款"),
        (FinanceView, "查看营收和日结"),
        (FinanceSettle, "提交日结"),
        (LockerView, "查看储物柜"),
        (LockerEdit, "分配和归还储物柜"),
        (VenueView, "查看场地"),
        (VenueBook, "预订场地"),
        (DeviceView, "查看设备"),
        (DeviceEdit, "管理设备和远程开门"),
        (ProductView, "查看商品"),
        (ProductEdit, "商品和库存"),
        (CouponView, "查看优惠券"),
        (CouponIssue, "发放优惠券"),
        (CampaignView, "查看营销活动"),
        (CampaignEdit, "管理营销活动"),
        (PointView, "查看积分"),
        (PointAdjust, "调整积分"),
        (MessageView, "查看消息"),
        (MessageSend, "发送消息"),
        (StaffView, "查看员工"),
        (StaffEdit, "管理员工"),
        (RoleView, "查看角色"),
        (RoleEdit, "管理角色权限"),
        (CommissionView, "查看提成"),
        (CommissionEdit, "计算提成和工资"),
        (ContractView, "查看合同"),
        (ContractEdit, "发起和签署合同"),
        (ReportView, "查看报表"),
        (SettingsView, "查看设置"),
        (SettingsEdit, "修改设置")
    ];
}

public static class CommissionTypes
{
    public const string CardRate = "card_rate";
    public const string LessonAmount = "lesson_amount";
    public static readonly string[] All = [CardRate, LessonAmount];
}

public static class DeviceTypes
{
    public const string Gate = "gate";
    public const string Face = "face";
    public const string Access = "access";
    public const string Locker = "locker";
    public static readonly string[] All = [Gate, Face, Access, Locker];
}

public static class LockerStatuses
{
    public const string Idle = "idle";
    public const string Occupied = "occupied";
    public const string Disabled = "disabled";
    public static readonly string[] All = [Idle, Occupied, Disabled];
}

public static class StockChangeTypes
{
    public const string In = "in";
    public const string Out = "out";
    public const string Check = "check";
    public const string Sale = "sale";
    public const string Void = "void";
}

public static class CouponTypes
{
    public const string Cash = "cash";
    public const string Discount = "discount";
    public static readonly string[] All = [Cash, Discount];
}

public static class CouponStatuses
{
    public const string Unused = "unused";
    public const string Used = "used";
}

public static class CampaignTypes
{
    public const string Group = "group";
    public const string Flash = "flash";
    public const string Referral = "referral";
    public static readonly string[] All = [Group, Flash, Referral];
}

public static class CampaignStatuses
{
    public const string Draft = "draft";
    public const string Online = "online";
    public const string Offline = "offline";
    public static readonly string[] Publish = [Online, Offline];
}

public static class MessageChannels
{
    public const string Sms = "sms";
    public const string Wechat = "wechat";
    public static readonly string[] All = [Sms, Wechat];
}

public static class MessageSendStatuses
{
    public const string Sent = "sent";
    public const string Failed = "failed";
}

public static class LeadStages
{
    public const string New = "new";
    public const string Following = "following";
    public const string Trial = "trial";
    public const string Won = "won";
    public const string Lost = "lost";
    public const string Pool = "pool";

    public static readonly string[] All = [New, Following, Trial, Won, Lost, Pool];
}

public static class InvoiceStatuses
{
    public const string Pending = "pending";
    public const string Issued = "issued";
    public const string Rejected = "rejected";
    public static readonly string[] All = [Pending, Issued, Rejected];
}

public static class ApprovalStatuses
{
    public const string Pending = "pending";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public static readonly string[] All = [Pending, Approved, Rejected];
}

public static class CardApprovalTypes
{
    public static readonly string[] All = ["open", "renew", "upgrade", "transfer", "leave", "extend", "refund"];
}

public static class ShiftNames
{
    public const string Morning = "morning";
    public const string Evening = "evening";
    public const string Night = "night";
    public static readonly string[] All = [Morning, Evening, Night];
}

public static class ShiftStatuses
{
    public const string Open = "open";
    public const string Closed = "closed";
}

public static class AttendanceStatuses
{
    public const string Present = "present";
    public const string Late = "late";
    public const string Leave = "leave";
    public static readonly string[] All = [Present, Late, Leave];
}

public static class MaintenanceKinds
{
    public const string Repair = "repair";
    public const string Maintain = "maintain";
    public static readonly string[] All = [Repair, Maintain];
}

public static class MaintenanceStatuses
{
    public const string Open = "open";
    public const string Doing = "doing";
    public const string Done = "done";
    public static readonly string[] All = [Open, Doing, Done];
}

public static class TicketStatuses
{
    public const string Open = "open";
    public const string Processing = "processing";
    public const string Closed = "closed";
    public static readonly string[] All = [Open, Processing, Closed];
}
