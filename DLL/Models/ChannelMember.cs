using DLL.Models.Enums;

namespace DLL.Models
{
    public sealed record ChannelMember(int UserId, string UserName, ChannelRole Role);
}

