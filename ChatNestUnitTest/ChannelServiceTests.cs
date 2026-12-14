using BLL.Services;
using DLL.Models;
using DLL.Models.Enums;
using DLL.Repositories.Interfaces;
using Moq;

namespace ChatNestUnitTest
{
    [TestClass]
    public sealed class ChannelServiceTests
    {
        private Mock<IChannelRepository> _channelRepositoryMock = null!;
        private Mock<IUserRepository> _userRepositoryMock = null!;
        private ChannelService _sut = null!;

        private static readonly DateTime FixedTime = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [TestInitialize]
        public void Setup()
        {
            _channelRepositoryMock = new Mock<IChannelRepository>(MockBehavior.Strict);
            _userRepositoryMock = new Mock<IUserRepository>(MockBehavior.Strict);
            _sut = new ChannelService(_channelRepositoryMock.Object, _userRepositoryMock.Object);
        }

        private static User MakeUser(int id, string name) =>
            new(id, name, $"{name}@example.com", "hash", new DateOnly(1995, 1, 1));

        private static Channel MakeChannel(int id, string uuid, ChannelType type, string? name = null) =>
            new(id, uuid, type, name, FixedTime, FixedTime);

        #region Direct Chats

        [TestMethod]
        [DataRow(0, 2)]
        [DataRow(-1, 2)]
        [DataRow(1, 0)]
        [DataRow(1, -3)]
        [DataRow(5, 5)]
        public async Task StartDirectChatAsync_InvalidOrSameUsers_ThrowsArgumentException(int currentUserId, int targetUserId)
        {
            try
            {
                await _sut.StartDirectChatAsync(currentUserId, targetUserId);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _userRepositoryMock.VerifyNoOtherCalls();
                _channelRepositoryMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task StartDirectChatAsync_TargetUserMissing_ThrowsInvalidOperationException()
        {
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(2)).ReturnsAsync((User?)null);

            try
            {
                await _sut.StartDirectChatAsync(1, 2);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("One or both users could not be found.", ex.Message);
            }
        }

        [TestMethod]
        public async Task StartDirectChatAsync_RepositoryReturnsNull_ThrowsInvalidOperationException()
        {
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(2)).ReturnsAsync(MakeUser(2, "bob"));
            _channelRepositoryMock
                .Setup(r => r.GetOrCreateDirectChannelAsync(It.IsAny<Channel>(), It.IsAny<ChannelUser>(), It.IsAny<ChannelUser>()))
                .ReturnsAsync((Channel?)null);

            try
            {
                await _sut.StartDirectChatAsync(1, 2);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("This direct chat is blocked or could not be created.", ex.Message);
            }
        }

        [TestMethod]
        public async Task StartDirectChatAsync_ValidUsers_CreatesDirectChannelAndReturnsTargetUserName()
        {
            var channelUuid = Guid.NewGuid().ToString("D");
            Channel? capturedChannel = null;
            ChannelUser? capturedFirst = null;
            ChannelUser? capturedSecond = null;

            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(2)).ReturnsAsync(MakeUser(2, "bob"));
            _channelRepositoryMock
                .Setup(r => r.GetOrCreateDirectChannelAsync(It.IsAny<Channel>(), It.IsAny<ChannelUser>(), It.IsAny<ChannelUser>()))
                .Callback<Channel, ChannelUser, ChannelUser>((c, u1, u2) =>
                {
                    capturedChannel = c;
                    capturedFirst = u1;
                    capturedSecond = u2;
                })
                .ReturnsAsync(MakeChannel(10, channelUuid, ChannelType.Direct));

            var result = await _sut.StartDirectChatAsync(1, 2);

            Assert.IsNotNull(capturedChannel);
            Assert.IsTrue(Guid.TryParse(capturedChannel.Uuid, out _));
            Assert.AreEqual(ChannelType.Direct, capturedChannel.Type);
            Assert.IsNotNull(capturedFirst);
            Assert.AreEqual(1, capturedFirst.UserId);
            Assert.AreEqual(ChannelRole.DirectMessage, capturedFirst.ChannelRole);
            Assert.IsNotNull(capturedSecond);
            Assert.AreEqual(2, capturedSecond.UserId);
            Assert.AreEqual(ChannelRole.DirectMessage, capturedSecond.ChannelRole);

            Assert.AreEqual(10, result.Id);
            Assert.AreEqual(channelUuid, result.Uuid);
            Assert.AreEqual("Direct", result.Type);
            Assert.AreEqual("bob", result.Name);
        }

        [TestMethod]
        public async Task GetDirectChatsForUserAsync_ReturnsMappedChannelDTOs()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindDirectChannelsForUserAsync(1))
                .ReturnsAsync([MakeChannel(10, uuid, ChannelType.Direct, "bob")]);

            var result = await _sut.GetDirectChatsForUserAsync(1);

            Assert.HasCount(1, result);
            Assert.AreEqual(10, result[0].Id);
            Assert.AreEqual(uuid, result[0].Uuid);
            Assert.AreEqual("bob", result[0].Name);
            Assert.AreEqual("Direct", result[0].Type);
        }

        [TestMethod]
        public async Task GetDirectChatForUserAsync_FoundAndNotFound_ReturnsExpectedDTO()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindDirectChannelForUserAsync(uuid, 1))
                .ReturnsAsync(MakeChannel(10, uuid, ChannelType.Direct, "bob"));
            _channelRepositoryMock
                .Setup(r => r.FindDirectChannelForUserAsync("missing", 1))
                .ReturnsAsync((Channel?)null);

            var found = await _sut.GetDirectChatForUserAsync(uuid, 1);
            var missing = await _sut.GetDirectChatForUserAsync("missing", 1);

            Assert.IsNotNull(found);
            Assert.AreEqual("bob", found.Name);
            Assert.IsNull(missing);
        }

        [TestMethod]
        public async Task BlockDirectChatAsync_InvalidInput_ReturnsFalseWithoutCallingRepository()
        {
            Assert.IsFalse(await _sut.BlockDirectChatAsync(Guid.NewGuid().ToString("D"), 0));
            Assert.IsFalse(await _sut.BlockDirectChatAsync("not-a-guid", 1));
            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task BlockDirectChatAsync_ValidInput_NormalizesUuidAndDelegates()
        {
            var guid = Guid.NewGuid();
            var normalized = guid.ToString("D");
            _channelRepositoryMock
                .Setup(r => r.BlockDirectChannelAsync(normalized, 1))
                .ReturnsAsync(true);

            var result = await _sut.BlockDirectChatAsync(guid.ToString("N").ToUpperInvariant(), 1);

            Assert.IsTrue(result);
            _channelRepositoryMock.Verify(r => r.BlockDirectChannelAsync(normalized, 1), Times.Once);
        }

        #endregion

        #region Groups & Invitations

        [TestMethod]
        [DataRow(0, "Valid Group")]
        [DataRow(1, "")]
        [DataRow(1, "   ")]
        [DataRow(1, null)]
        public async Task CreatePrivateGroupAsync_InvalidInput_ThrowsArgumentException(int creatorId, string? name)
        {
            try
            {
                await _sut.CreatePrivateGroupAsync(creatorId, name!);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _userRepositoryMock.VerifyNoOtherCalls();
                _channelRepositoryMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task CreatePrivateGroupAsync_NameExceeding50Chars_ThrowsArgumentException()
        {
            try
            {
                await _sut.CreatePrivateGroupAsync(1, new string('x', 51));
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _userRepositoryMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task CreatePrivateGroupAsync_CreatorNotFound_ThrowsInvalidOperationException()
        {
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync((User?)null);

            try
            {
                await _sut.CreatePrivateGroupAsync(1, "Dev Team");
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("The creator could not be found.", ex.Message);
            }
        }

        [TestMethod]
        public async Task CreatePrivateGroupAsync_RepositoryReturnsNull_ThrowsInvalidOperationException()
        {
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _channelRepositoryMock
                .Setup(r => r.CreatePrivateGroupAsync(It.IsAny<Channel>(), 1))
                .ReturnsAsync((Channel?)null);

            try
            {
                await _sut.CreatePrivateGroupAsync(1, "Dev Team");
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("The private group could not be created.", ex.Message);
            }
        }

        [TestMethod]
        public async Task CreatePrivateGroupAsync_ValidInput_TrimsNameAndReturnsSuperAdminDTO()
        {
            var uuid = Guid.NewGuid().ToString("D");
            Channel? passedChannel = null;

            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _channelRepositoryMock
                .Setup(r => r.CreatePrivateGroupAsync(It.IsAny<Channel>(), 1))
                .Callback<Channel, int>((c, _) => passedChannel = c)
                .ReturnsAsync(MakeChannel(20, uuid, ChannelType.Private, "Dev Team"));

            var result = await _sut.CreatePrivateGroupAsync(1, "  Dev Team  ");

            Assert.IsNotNull(passedChannel);
            Assert.AreEqual("Dev Team", passedChannel.Name);
            Assert.AreEqual(ChannelType.Private, passedChannel.Type);
            Assert.AreEqual(20, result.Id);
            Assert.AreEqual(uuid, result.Uuid);
            Assert.AreEqual("Dev Team", result.Name);
            Assert.AreEqual("SuperAdmin", result.Role);
            Assert.AreEqual("Private", result.Type);
        }

        [TestMethod]
        public async Task GetPrivateGroupsForUserAsync_NonPositiveUserId_ReturnsEmpty()
        {
            var result = await _sut.GetPrivateGroupsForUserAsync(0);

            Assert.IsEmpty(result);
            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task GetPrivateGroupsForUserAsync_FiltersOnlyVisibleGroupRoles()
        {
            var memberships = new List<ChannelMembership>
            {
                new(MakeChannel(1, Guid.NewGuid().ToString("D"), ChannelType.Private, "InvitedGroup"), ChannelRole.Invited),
                new(MakeChannel(2, Guid.NewGuid().ToString("D"), ChannelType.Private, "MemberGroup"), ChannelRole.Member),
                new(MakeChannel(3, Guid.NewGuid().ToString("D"), ChannelType.Private, "AdminGroup"), ChannelRole.Admin),
                new(MakeChannel(4, Guid.NewGuid().ToString("D"), ChannelType.Public, "SuperAdminGroup"), ChannelRole.SuperAdmin),
                new(MakeChannel(5, Guid.NewGuid().ToString("D"), ChannelType.Private, "BlockedGroup"), ChannelRole.Blocked),
                new(MakeChannel(6, Guid.NewGuid().ToString("D"), ChannelType.Private, "BannedGroup"), ChannelRole.Banned),
                new(MakeChannel(7, Guid.NewGuid().ToString("D"), ChannelType.Direct, "Direct"), ChannelRole.DirectMessage)
            };
            _channelRepositoryMock
                .Setup(r => r.FindPrivateGroupsForUserAsync(1))
                .ReturnsAsync(memberships);

            var result = await _sut.GetPrivateGroupsForUserAsync(1);

            Assert.HasCount(4, result);
            CollectionAssert.AreEquivalent(
                new[] { "InvitedGroup", "MemberGroup", "AdminGroup", "SuperAdminGroup" },
                result.Select(g => g.Name).ToArray());
            Assert.AreEqual("Public", result.Single(g => g.Name == "SuperAdminGroup").Type);
        }

        [TestMethod]
        public async Task GetPrivateGroupForUserAsync_InvalidOrHiddenRole_ReturnsNull()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindPrivateGroupForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(5, uuid, ChannelType.Private, "Secret"), ChannelRole.Blocked));

            Assert.IsNull(await _sut.GetPrivateGroupForUserAsync(uuid, 0));
            Assert.IsNull(await _sut.GetPrivateGroupForUserAsync("invalid", 1));
            Assert.IsNull(await _sut.GetPrivateGroupForUserAsync(uuid, 1));
        }

        [TestMethod]
        public async Task GetPrivateGroupForUserAsync_VisibleRole_ReturnsGroupChannelDTO()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindPrivateGroupForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(5, uuid, ChannelType.Private, "Core"), ChannelRole.Admin));

            var result = await _sut.GetPrivateGroupForUserAsync(uuid, 1);

            Assert.IsNotNull(result);
            Assert.AreEqual(5, result.Id);
            Assert.AreEqual("Core", result.Name);
            Assert.AreEqual("Admin", result.Role);
        }

        [TestMethod]
        public async Task InviteUserToPrivateGroupAsync_InvalidInputOrMissingTarget_ReturnsFalse()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(2)).ReturnsAsync((User?)null);

            Assert.IsFalse(await _sut.InviteUserToPrivateGroupAsync(uuid, 0, 2));
            Assert.IsFalse(await _sut.InviteUserToPrivateGroupAsync(uuid, 1, 0));
            Assert.IsFalse(await _sut.InviteUserToPrivateGroupAsync(uuid, 2, 2));
            Assert.IsFalse(await _sut.InviteUserToPrivateGroupAsync("bad-guid", 1, 2));
            Assert.IsFalse(await _sut.InviteUserToPrivateGroupAsync(uuid, 1, 2));

            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task InviteUserToPrivateGroupAsync_ValidInput_DelegatesToRepository()
        {
            var guid = Guid.NewGuid();
            var normalized = guid.ToString("D");
            _userRepositoryMock.Setup(r => r.FindUserByIdAsync(2)).ReturnsAsync(MakeUser(2, "bob"));
            _channelRepositoryMock
                .Setup(r => r.InviteUserToPrivateGroupAsync(normalized, 1, 2))
                .ReturnsAsync(true);

            var result = await _sut.InviteUserToPrivateGroupAsync(guid.ToString("N"), 1, 2);

            Assert.IsTrue(result);
            _channelRepositoryMock.Verify(r => r.InviteUserToPrivateGroupAsync(normalized, 1, 2), Times.Once);
        }

        [TestMethod]
        public async Task RespondToPrivateGroupInvitationAsync_InvalidInputOrUndefinedAction_ReturnsFalse()
        {
            var uuid = Guid.NewGuid().ToString("D");

            Assert.IsFalse(await _sut.RespondToPrivateGroupInvitationAsync(uuid, 0, GroupInvitationAction.Join));
            Assert.IsFalse(await _sut.RespondToPrivateGroupInvitationAsync(uuid, 1, (GroupInvitationAction)99));
            Assert.IsFalse(await _sut.RespondToPrivateGroupInvitationAsync("bad-guid", 1, GroupInvitationAction.Block));
            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        [DataRow(GroupInvitationAction.Join)]
        [DataRow(GroupInvitationAction.Deny)]
        [DataRow(GroupInvitationAction.Block)]
        public async Task RespondToPrivateGroupInvitationAsync_ValidAction_DelegatesToRepository(GroupInvitationAction action)
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.RespondToPrivateGroupInvitationAsync(uuid, 1, action))
                .ReturnsAsync(true);

            var result = await _sut.RespondToPrivateGroupInvitationAsync(uuid, 1, action);

            Assert.IsTrue(result);
            _channelRepositoryMock.Verify(r => r.RespondToPrivateGroupInvitationAsync(uuid, 1, action), Times.Once);
        }

        #endregion

        #region Membership, Moderation, Visibility, Public Groups

        [TestMethod]
        [DataRow(ChannelType.Direct, ChannelRole.DirectMessage, true)]
        [DataRow(ChannelType.Direct, ChannelRole.Blocked, false)]
        [DataRow(ChannelType.Private, ChannelRole.Member, true)]
        [DataRow(ChannelType.Private, ChannelRole.Admin, true)]
        [DataRow(ChannelType.Private, ChannelRole.SuperAdmin, true)]
        [DataRow(ChannelType.Private, ChannelRole.Invited, false)]
        [DataRow(ChannelType.Private, ChannelRole.Blocked, false)]
        [DataRow(ChannelType.Private, ChannelRole.Banned, false)]
        [DataRow(ChannelType.Public, ChannelRole.Member, true)]
        [DataRow(ChannelType.Public, ChannelRole.Blocked, false)]
        public async Task GetChatMembershipAndChannelForUserAsync_ChecksActiveRoleByChannelType(
            ChannelType type,
            ChannelRole role,
            bool expectedActive)
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindChatChannelForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(9, uuid, type, "Room"), role));

            var membership = await _sut.GetChatMembershipForUserAsync(uuid, 1);
            var dto = await _sut.GetChatChannelForUserAsync(uuid, 1);

            if (expectedActive)
            {
                Assert.IsNotNull(membership);
                Assert.IsNotNull(dto);
                Assert.AreEqual(9, dto.Id);
            }
            else
            {
                Assert.IsNull(membership);
                Assert.IsNull(dto);
            }
        }

        [TestMethod]
        public async Task GetChannelMembersAsync_UserNotActiveMember_ReturnsEmpty()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindChatChannelForUserAsync(uuid, 1))
                .ReturnsAsync((ChannelMembership?)null);

            var result = await _sut.GetChannelMembersAsync(uuid, 1);

            Assert.IsEmpty(result);
            _channelRepositoryMock.Verify(r => r.FindChannelMembersAsync(It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task GetChannelMembersAsync_ActiveMember_MapsChannelMemberDTOs()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindChatChannelForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(15, uuid, ChannelType.Private, "Group"), ChannelRole.Member));
            _channelRepositoryMock
                .Setup(r => r.FindChannelMembersAsync(15))
                .ReturnsAsync([
                    new ChannelMember(1, "alice", ChannelRole.Member),
                    new ChannelMember(2, "bob", ChannelRole.SuperAdmin)
                ]);

            var result = await _sut.GetChannelMembersAsync(uuid, 1);

            Assert.HasCount(2, result);
            Assert.AreEqual("alice", result[0].UserName);
            Assert.AreEqual("Member", result[0].Role);
            Assert.AreEqual((int)ChannelRole.Member, result[0].RoleId);
            Assert.AreEqual("SuperAdmin", result[1].Role);
            Assert.AreEqual((int)ChannelRole.SuperAdmin, result[1].RoleId);
        }

        [TestMethod]
        public async Task GetUserRoleInChannelAsync_InvalidIds_ReturnsNull_ValidIds_Delegates()
        {
            Assert.IsNull(await _sut.GetUserRoleInChannelAsync(0, 1));
            Assert.IsNull(await _sut.GetUserRoleInChannelAsync(1, 0));

            _channelRepositoryMock
                .Setup(r => r.FindUserRoleInChannelAsync(10, 2))
                .ReturnsAsync(ChannelRole.Admin);

            var role = await _sut.GetUserRoleInChannelAsync(10, 2);

            Assert.AreEqual(ChannelRole.Admin, role);
        }

        [TestMethod]
        public async Task GroupModerationMethods_InvalidInputs_ReturnFalseWithoutCallingRepository()
        {
            var uuid = Guid.NewGuid().ToString("D");

            Assert.IsFalse(await _sut.PromoteGroupMemberAsync(uuid, 0, 2));
            Assert.IsFalse(await _sut.PromoteGroupMemberAsync(uuid, 2, 2));
            Assert.IsFalse(await _sut.DemoteGroupMemberAsync("bad", 1, 2));
            Assert.IsFalse(await _sut.RemoveGroupMemberAsync(uuid, 1, 0));
            Assert.IsFalse(await _sut.BlockGroupMemberAsync(uuid, 3, 3));
            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task GroupModerationMethods_ValidInputs_DelegateCorrectRolesAndActions()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock.Setup(r => r.UpdateGroupMemberRoleAsync(uuid, 1, 2, ChannelRole.Admin)).ReturnsAsync(true);
            _channelRepositoryMock.Setup(r => r.UpdateGroupMemberRoleAsync(uuid, 1, 2, ChannelRole.Member)).ReturnsAsync(true);
            _channelRepositoryMock.Setup(r => r.RemoveGroupMemberAsync(uuid, 1, 2)).ReturnsAsync(true);
            _channelRepositoryMock.Setup(r => r.BlockGroupMemberAsync(uuid, 1, 2)).ReturnsAsync(true);

            Assert.IsTrue(await _sut.PromoteGroupMemberAsync(uuid, 1, 2));
            Assert.IsTrue(await _sut.DemoteGroupMemberAsync(uuid, 1, 2));
            Assert.IsTrue(await _sut.RemoveGroupMemberAsync(uuid, 1, 2));
            Assert.IsTrue(await _sut.BlockGroupMemberAsync(uuid, 1, 2));
        }

        [TestMethod]
        public async Task ToggleGroupVisibilityAsync_NotSuperAdmin_ReturnsNull()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindPrivateGroupForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(5, uuid, ChannelType.Private, "Group"), ChannelRole.Admin));

            var result = await _sut.ToggleGroupVisibilityAsync(uuid, 1);

            Assert.IsNull(result);
            _channelRepositoryMock.Verify(r => r.SetGroupVisibilityAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<ChannelType>()), Times.Never);
        }

        [TestMethod]
        [DataRow(ChannelType.Private, ChannelType.Public)]
        [DataRow(ChannelType.Public, ChannelType.Private)]
        public async Task ToggleGroupVisibilityAsync_SuperAdmin_TogglesVisibility(ChannelType currentType, ChannelType expectedTargetType)
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelRepositoryMock
                .Setup(r => r.FindPrivateGroupForUserAsync(uuid, 1))
                .ReturnsAsync(new ChannelMembership(MakeChannel(5, uuid, currentType, "Group"), ChannelRole.SuperAdmin));
            _channelRepositoryMock
                .Setup(r => r.SetGroupVisibilityAsync(uuid, 1, expectedTargetType))
                .ReturnsAsync(expectedTargetType);

            var result = await _sut.ToggleGroupVisibilityAsync(uuid, 1);

            Assert.AreEqual(expectedTargetType, result);
            _channelRepositoryMock.Verify(r => r.SetGroupVisibilityAsync(uuid, 1, expectedTargetType), Times.Once);
        }

        [TestMethod]
        public async Task SearchPublicGroupsAsync_InvalidInput_ReturnsEmpty()
        {
            Assert.IsEmpty(await _sut.SearchPublicGroupsAsync("test", 0));
            Assert.IsEmpty(await _sut.SearchPublicGroupsAsync("   ", 1));
            Assert.IsEmpty(await _sut.SearchPublicGroupsAsync(new string('a', 321), 1));
            _channelRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task SearchPublicGroupsAsync_ValidQuery_TrimsAndMapsMatches()
        {
            var matches = new List<PublicGroupMatch>
            {
                new(MakeChannel(1, Guid.NewGuid().ToString("D"), ChannelType.Public, null), null),
                new(MakeChannel(2, Guid.NewGuid().ToString("D"), ChannelType.Public, "General"), ChannelRole.Member),
                new(MakeChannel(3, Guid.NewGuid().ToString("D"), ChannelType.Public, "BlockedRoom"), ChannelRole.Blocked)
            };
            _channelRepositoryMock
                .Setup(r => r.SearchPublicGroupsAsync("gen", 1))
                .ReturnsAsync(matches);

            var result = await _sut.SearchPublicGroupsAsync("  gen  ", 1);

            Assert.HasCount(3, result);
            Assert.AreEqual("Public group", result[0].Name);
            Assert.IsFalse(result[0].IsMember);
            Assert.AreEqual("General", result[1].Name);
            Assert.IsTrue(result[1].IsMember);
            Assert.AreEqual("BlockedRoom", result[2].Name);
            Assert.IsFalse(result[2].IsMember);
        }

        [TestMethod]
        public async Task JoinPublicGroupAsync_InvalidAndValidInputs()
        {
            Assert.IsFalse(await _sut.JoinPublicGroupAsync(Guid.NewGuid().ToString("D"), 0));
            Assert.IsFalse(await _sut.JoinPublicGroupAsync("bad-guid", 1));

            var guid = Guid.NewGuid();
            var normalized = guid.ToString("D");
            _channelRepositoryMock.Setup(r => r.JoinPublicGroupAsync(normalized, 1)).ReturnsAsync(true);

            Assert.IsTrue(await _sut.JoinPublicGroupAsync(guid.ToString("N"), 1));
        }

        #endregion
    }
}

