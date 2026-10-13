using Gym.Application.Abstractions;
using Gym.Domain.Members;

namespace Gym.Application.Common;

public static class MemberMapper
{
    public static string DisplayPhone(Member member, ITenantContext tenant, IPhoneProtector phones)
    {
        string plain;
        try
        {
            plain = phones.Decrypt(member.PhoneEnc);
        }
        catch (Exception)
        {
            return "****";
        }

        return tenant.HasPermission(PermissionCodes.MemberViewSensitive) ? plain : PhoneMask.Apply(plain);
    }
}
