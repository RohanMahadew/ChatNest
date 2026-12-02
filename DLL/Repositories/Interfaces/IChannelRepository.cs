using DLL.Models;
using DLL.Models.Enums;

namespace DLL.Repositories.Interfaces
{
    public interface IChannelRepository
    {
        Task<Channel?> GetOrCreateDirectChannelAsync(Channel channel, ChannelUser firstMember, ChannelUser secondMember);
        Task<List<Channel>> FindDirectChannelsForUserAsync(int userId);
        Task<Channel?> FindDirectChannelForUserAsync(string uuid, int userId);
        Task<Channel?> CreatePrivateGroupAsync(Channel channel, int creatorId);
        Task<List<ChannelMembership>> FindPrivateGroupsForUserAsync(int userId);
        Task<ChannelMembership?> FindPrivateGroupForUserAsync(string uuid, int userId);
        Task<ChannelMembership?> FindChatChannelForUserAsync(string uuid, int userId);
        Task<bool> InviteUserToPrivateGroupAsync(string uuid, int actorUserId, int targetUserId);
        Task<bool> RespondToPrivateGroupInvitationAsync(string uuid, int userId, GroupInvitationAction action);
        Task<bool> BlockDirectChannelAsync(string uuid, int userId);
        Task<List<ChannelMember>> FindChannelMembersAsync(int channelId);
        Task<ChannelRole?> FindUserRoleInChannelAsync(int channelId, int userId);
        Task<bool> UpdateGroupMemberRoleAsync(string uuid, int actorUserId, int targetUserId, ChannelRole targetRole);
        Task<bool> RemoveGroupMemberAsync(string uuid, int actorUserId, int targetUserId);
        Task<bool> BlockGroupMemberAsync(string uuid, int actorUserId, int targetUserId);
        Task<ChannelType?> SetGroupVisibilityAsync(string uuid, int actorUserId, ChannelType targetType);
        Task<List<PublicGroupMatch>> SearchPublicGroupsAsync(string searchQuery, int userId);
        Task<bool> JoinPublicGroupAsync(string uuid, int userId);
    }
}
