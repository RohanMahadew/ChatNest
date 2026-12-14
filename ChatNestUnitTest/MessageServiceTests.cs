using BLL.Models.DTOs;
using BLL.Services;
using BLL.Services.Interfaces;
using DLL.Models;
using DLL.Models.Enums;
using DLL.Repositories.Interfaces;
using Moq;

namespace ChatNestUnitTest
{
    [TestClass]
    public sealed class MessageServiceTests
    {
        private Mock<IChannelService> _channelServiceMock = null!;
        private Mock<IMessageRepository> _messageRepositoryMock = null!;
        private Mock<IUserRepository> _userRepositoryMock = null!;
        private MessageService _sut = null!;

        private static readonly DateTime T1 = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime T2 = new(2026, 1, 1, 10, 5, 0, DateTimeKind.Utc);

        [TestInitialize]
        public void Setup()
        {
            _channelServiceMock = new Mock<IChannelService>(MockBehavior.Strict);
            _messageRepositoryMock = new Mock<IMessageRepository>(MockBehavior.Strict);
            _userRepositoryMock = new Mock<IUserRepository>(MockBehavior.Strict);
            _sut = new MessageService(
                _channelServiceMock.Object,
                _messageRepositoryMock.Object,
                _userRepositoryMock.Object);
        }

        private static ChannelMembership MakeMembership(
            int channelId,
            string uuid,
            ChannelType type,
            ChannelRole role) =>
            new(new Channel(channelId, uuid, type, "Channel", T1, T1), role);

        private static User MakeUser(int id, string name) =>
            new(id, name, $"{name}@example.com", "hash", new DateOnly(1995, 1, 1));

        #region SendMessageAsync

        [TestMethod]
        [DataRow(0, "Hello")]
        [DataRow(-1, "Hello")]
        [DataRow(1, "")]
        [DataRow(1, "   ")]
        [DataRow(1, null)]
        public async Task SendMessageAsync_InvalidInput_ThrowsArgumentException(int senderUserId, string? content)
        {
            try
            {
                await _sut.SendMessageAsync(Guid.NewGuid().ToString("D"), senderUserId, content!);
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _channelServiceMock.VerifyNoOtherCalls();
                _messageRepositoryMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task SendMessageAsync_ContentExceeds4000Chars_ThrowsArgumentException()
        {
            try
            {
                await _sut.SendMessageAsync(Guid.NewGuid().ToString("D"), 1, new string('a', 4001));
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _channelServiceMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task SendMessageAsync_UserNotMember_ReturnsNullWithoutStoring()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelServiceMock
                .Setup(c => c.GetChatMembershipForUserAsync(uuid, 1))
                .ReturnsAsync((ChannelMembership?)null);

            var result = await _sut.SendMessageAsync(uuid, 1, "Hello");

            Assert.IsNull(result);
            _messageRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task SendMessageAsync_StoreReturnsNull_ReturnsNull()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelServiceMock
                .Setup(c => c.GetChatMembershipForUserAsync(uuid, 1))
                .ReturnsAsync(MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Member));
            _messageRepositoryMock
                .Setup(m => m.StoreAsync(It.IsAny<Message>()))
                .ReturnsAsync((Message?)null);

            var result = await _sut.SendMessageAsync(uuid, 1, "Hello");

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task SendMessageAsync_ValidMessage_TrimsStoresAndReturnsDTO()
        {
            var uuid = Guid.NewGuid().ToString("D");
            Message? storedInput = null;
            var storedOutput = new Message(99, 1, 10, MessageStatus.Send, "Hello world", T1, T1);

            _channelServiceMock
                .Setup(c => c.GetChatMembershipForUserAsync(uuid, 1))
                .ReturnsAsync(MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Admin));
            _messageRepositoryMock
                .Setup(m => m.StoreAsync(It.IsAny<Message>()))
                .Callback<Message>(msg => storedInput = msg)
                .ReturnsAsync(storedOutput);
            _userRepositoryMock
                .Setup(u => u.FindUserByIdAsync(1))
                .ReturnsAsync(MakeUser(1, "alice"));

            var result = await _sut.SendMessageAsync(uuid, 1, "  Hello world  ");

            Assert.IsNotNull(storedInput);
            Assert.AreEqual(1, storedInput.UserId);
            Assert.AreEqual(10, storedInput.ChannelId);
            Assert.AreEqual(MessageStatus.Send, storedInput.MessageStatus);
            Assert.AreEqual("Hello world", storedInput.Content);

            Assert.IsNotNull(result);
            Assert.AreEqual(99, result.Id);
            Assert.AreEqual("alice", result.SenderName);
            Assert.AreEqual("Admin", result.SenderRole);
            Assert.AreEqual("Hello world", result.Content);
            Assert.IsFalse(result.IsEdited);
        }

        [TestMethod]
        public async Task SendMessageAsync_SenderNotFound_UsesFallbackSenderName()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var storedOutput = new Message(50, 7, 10, MessageStatus.Send, "Hi", T1, T1);

            _channelServiceMock
                .Setup(c => c.GetChatMembershipForUserAsync(uuid, 7))
                .ReturnsAsync(MakeMembership(10, uuid, ChannelType.Direct, ChannelRole.DirectMessage));
            _messageRepositoryMock
                .Setup(m => m.StoreAsync(It.IsAny<Message>()))
                .ReturnsAsync(storedOutput);
            _userRepositoryMock
                .Setup(u => u.FindUserByIdAsync(7))
                .ReturnsAsync((User?)null);

            var result = await _sut.SendMessageAsync(uuid, 7, "Hi");

            Assert.IsNotNull(result);
            Assert.AreEqual("User 7", result.SenderName);
            Assert.AreEqual("DirectMessage", result.SenderRole);
        }

        #endregion

        #region GetMessagesForChannelAsync

        [TestMethod]
        public async Task GetMessagesForChannelAsync_UserNotMember_ReturnsEmpty()
        {
            var uuid = Guid.NewGuid().ToString("D");
            _channelServiceMock
                .Setup(c => c.GetChatMembershipForUserAsync(uuid, 1))
                .ReturnsAsync((ChannelMembership?)null);

            var result = await _sut.GetMessagesForChannelAsync(uuid, 1);

            Assert.IsEmpty(result);
            _messageRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task GetMessagesForChannelAsync_OrdersMessagesResolvesUniqueSendersAndMapsRoles()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Member);
            var messages = new List<Message?>
            {
                new(3, 2, 10, MessageStatus.Send, "Third", T2, T2),
                null,
                new(2, 1, 10, MessageStatus.Read, "Second", T1, T2),
                new(1, 1, 10, MessageStatus.Send, "First", T1, T1)
            };

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByChannelAsync(10)).ReturnsAsync(messages);
            _userRepositoryMock.Setup(u => u.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _userRepositoryMock.Setup(u => u.FindUserByIdAsync(2)).ReturnsAsync(MakeUser(2, "bob"));
            _channelServiceMock
                .Setup(c => c.GetChannelMembersAsync(uuid, 1))
                .ReturnsAsync([new ChannelMemberDTO(1, "alice", "SuperAdmin", 5)]);

            var result = await _sut.GetMessagesForChannelAsync(uuid, 1);

            Assert.HasCount(3, result);
            Assert.AreEqual(1, result[0].Id);
            Assert.AreEqual("First", result[0].Content);
            Assert.AreEqual("alice", result[0].SenderName);
            Assert.AreEqual("SuperAdmin", result[0].SenderRole);
            Assert.IsFalse(result[0].IsEdited);

            Assert.AreEqual(2, result[1].Id);
            Assert.IsTrue(result[1].IsEdited);

            Assert.AreEqual(3, result[2].Id);
            Assert.AreEqual("bob", result[2].SenderName);
            Assert.IsNull(result[2].SenderRole);

            _userRepositoryMock.Verify(u => u.FindUserByIdAsync(1), Times.Once);
            _userRepositoryMock.Verify(u => u.FindUserByIdAsync(2), Times.Once);
        }

        #endregion

        #region UpdateMessageAsync

        [TestMethod]
        public async Task UpdateMessageAsync_NonPositiveMessageId_ReturnsNullWithoutValidation()
        {
            var result = await _sut.UpdateMessageAsync(Guid.NewGuid().ToString("D"), 0, 1, "");

            Assert.IsNull(result);
            _channelServiceMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task UpdateMessageAsync_InvalidContent_ThrowsArgumentException()
        {
            try
            {
                await _sut.UpdateMessageAsync(Guid.NewGuid().ToString("D"), 5, 1, "   ");
                Assert.Fail("Expected ArgumentException was not thrown.");
            }
            catch (ArgumentException)
            {
                _channelServiceMock.VerifyNoOtherCalls();
            }
        }

        [TestMethod]
        public async Task UpdateMessageAsync_MissingOrUnauthorizedOrDifferentAuthor_ReturnsNull()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.SuperAdmin);
            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync((Message?)null);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(6)).ReturnsAsync(new Message(6, 1, 999, MessageStatus.Send, "hi", T1, T1));
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(7)).ReturnsAsync(new Message(7, 2, 10, MessageStatus.Send, "hi", T1, T1));

            Assert.IsNull(await _sut.UpdateMessageAsync(uuid, 5, 1, "edited"));
            Assert.IsNull(await _sut.UpdateMessageAsync(uuid, 6, 1, "edited"));
            Assert.IsNull(await _sut.UpdateMessageAsync(uuid, 7, 1, "edited"));
            _messageRepositoryMock.Verify(m => m.UpdateAsync(It.IsAny<Message>()), Times.Never);
        }

        [TestMethod]
        public async Task UpdateMessageAsync_UnchangedContent_ReturnsExistingWithoutCallingUpdateAsync()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Member);
            var existing = new Message(5, 1, 10, MessageStatus.Send, "Same text", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);
            _userRepositoryMock.Setup(u => u.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));

            var result = await _sut.UpdateMessageAsync(uuid, 5, 1, "  Same text  ");

            Assert.IsNotNull(result);
            Assert.AreEqual("Same text", result.Content);
            Assert.AreEqual("Member", result.SenderRole);
            _messageRepositoryMock.Verify(m => m.UpdateAsync(It.IsAny<Message>()), Times.Never);
        }

        [TestMethod]
        public async Task UpdateMessageAsync_ChangedContent_UpdatesAndReturnsEditedDTO()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Member);
            var existing = new Message(5, 1, 10, MessageStatus.Send, "Old", T1, T1);
            var updated = new Message(5, 1, 10, MessageStatus.Send, "New", T1, T2);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);
            _userRepositoryMock.Setup(u => u.FindUserByIdAsync(1)).ReturnsAsync(MakeUser(1, "alice"));
            _messageRepositoryMock
                .Setup(m => m.UpdateAsync(It.Is<Message>(msg => msg.Id == 5 && msg.Content == "New")))
                .ReturnsAsync(updated);

            var result = await _sut.UpdateMessageAsync(uuid, 5, 1, "  New  ");

            Assert.IsNotNull(result);
            Assert.AreEqual("New", result.Content);
            Assert.IsTrue(result.IsEdited);
            _messageRepositoryMock.Verify(m => m.UpdateAsync(It.IsAny<Message>()), Times.Once);
        }

        #endregion

        #region DeleteMessageAsync

        [TestMethod]
        public async Task DeleteMessageAsync_InvalidIds_ReturnsFalse()
        {
            var uuid = Guid.NewGuid().ToString("D");

            Assert.IsFalse(await _sut.DeleteMessageAsync(uuid, 5, 0));
            Assert.IsFalse(await _sut.DeleteMessageAsync(uuid, 0, 1));
            _channelServiceMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task DeleteMessageAsync_AuthorDeletingOwnMessage_DeletesAndReturnsTrue()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Direct, ChannelRole.DirectMessage);
            var existing = new Message(5, 1, 10, MessageStatus.Send, "Bye", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);
            _messageRepositoryMock.Setup(m => m.DeleteAsync(5)).ReturnsAsync(true);

            var result = await _sut.DeleteMessageAsync(uuid, 5, 1);

            Assert.IsTrue(result);
            _messageRepositoryMock.Verify(m => m.DeleteAsync(5), Times.Once);
        }

        [TestMethod]
        public async Task DeleteMessageAsync_OtherUsersMessageInDirectChannel_ReturnsFalse()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Direct, ChannelRole.DirectMessage);
            var existing = new Message(5, 2, 10, MessageStatus.Send, "Other", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);

            var result = await _sut.DeleteMessageAsync(uuid, 5, 1);

            Assert.IsFalse(result);
            _messageRepositoryMock.Verify(m => m.DeleteAsync(It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        public async Task DeleteMessageAsync_OtherUsersMessageByMember_ReturnsFalse()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.Member);
            var existing = new Message(5, 2, 10, MessageStatus.Send, "Other", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);

            var result = await _sut.DeleteMessageAsync(uuid, 5, 1);

            Assert.IsFalse(result);
            _messageRepositoryMock.Verify(m => m.DeleteAsync(It.IsAny<int>()), Times.Never);
        }

        [TestMethod]
        [DataRow(ChannelRole.Member, true)]
        [DataRow(ChannelRole.Admin, false)]
        [DataRow(ChannelRole.SuperAdmin, false)]
        public async Task DeleteMessageAsync_OtherUsersMessageByAdmin_ChecksAuthorRole(ChannelRole authorRole, bool expectedDeleted)
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Public, ChannelRole.Admin);
            var existing = new Message(5, 2, 10, MessageStatus.Send, "Other", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);
            _channelServiceMock.Setup(c => c.GetUserRoleInChannelAsync(10, 2)).ReturnsAsync(authorRole);
            if (expectedDeleted)
            {
                _messageRepositoryMock.Setup(m => m.DeleteAsync(5)).ReturnsAsync(true);
            }

            var result = await _sut.DeleteMessageAsync(uuid, 5, 1);

            Assert.AreEqual(expectedDeleted, result);
            _messageRepositoryMock.Verify(m => m.DeleteAsync(5), expectedDeleted ? Times.Once : Times.Never);
        }

        [TestMethod]
        public async Task DeleteMessageAsync_OtherUsersMessageBySuperAdmin_DeletesAndReturnsTrue()
        {
            var uuid = Guid.NewGuid().ToString("D");
            var membership = MakeMembership(10, uuid, ChannelType.Private, ChannelRole.SuperAdmin);
            var existing = new Message(5, 2, 10, MessageStatus.Send, "Other", T1, T1);

            _channelServiceMock.Setup(c => c.GetChatMembershipForUserAsync(uuid, 1)).ReturnsAsync(membership);
            _messageRepositoryMock.Setup(m => m.FindByIdAsync(5)).ReturnsAsync(existing);
            _messageRepositoryMock.Setup(m => m.DeleteAsync(5)).ReturnsAsync(true);

            var result = await _sut.DeleteMessageAsync(uuid, 5, 1);

            Assert.IsTrue(result);
            _messageRepositoryMock.Verify(m => m.DeleteAsync(5), Times.Once);
        }

        #endregion
    }
}

