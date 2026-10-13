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
        (PtComplete, "核销私教")
    ];
}
