using BLL.Services;
using DLL.Models;
using DLL.Repositories.Interfaces;
using Moq;

namespace ChatNestUnitTest
{
    [TestClass]
    public sealed class UserServiceTests
    {
        private Mock<IUserRepository> _userRepositoryMock = null!;
        private UserService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _userRepositoryMock = new Mock<IUserRepository>(MockBehavior.Strict);
            _sut = new UserService(_userRepositoryMock.Object);
        }

        [TestMethod]
        [DataRow("")]
        [DataRow("   ")]
        [DataRow(null)]
-
        public async Task SearchUsersAsync_EmptyOrWhitespaceQuery_ReturnsEmptyWithoutCallingRepository(string? query)
        {
            var result = await _sut.SearchUsersAsync(query!, excludedUserId: 1);

            Assert.IsEmpty(result);
            _userRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task SearchUsersAsync_QueryExceedingMaxLength_ReturnsEmptyWithoutCallingRepository()
        {
            var longQuery = new string('a', 321);

            var result = await _sut.SearchUsersAsync(longQuery, excludedUserId: 1);

            Assert.IsEmpty(result);
            _userRepositoryMock.VerifyNoOtherCalls();
        }

        [TestMethod]
        public async Task SearchUsersAsync_QueryAtMaxLength_CallsRepository()
        {
            var maxQuery = new string('a', 320);
            _userRepositoryMock
                .Setup(r => r.SearchUsersByUserNameOrEmailAsync(maxQuery, 5))
                .ReturnsAsync([]);

            var result = await _sut.SearchUsersAsync(maxQuery, excludedUserId: 5);

            Assert.IsEmpty(result);
            _userRepositoryMock.Verify(r => r.SearchUsersByUserNameOrEmailAsync(maxQuery, 5), Times.Once);
        }

        [TestMethod]
        public async Task SearchUsersAsync_ValidQuery_TrimsQueryAndMapsUsersToDTOs()
        {
            var dob = new DateOnly(1995, 6, 15);
            var users = new List<User>
            {
                new(2, "alice", "alice@example.com", "hash1", dob),
                new(3, "alex", "alex@example.com", "hash2", new DateOnly(1998, 1, 20))
            };
            _userRepositoryMock
                .Setup(r => r.SearchUsersByUserNameOrEmailAsync("al", 1))
                .ReturnsAsync(users);

            var result = await _sut.SearchUsersAsync("  al  ", excludedUserId: 1);

            Assert.HasCount(2, result);
            Assert.AreEqual(2, result[0].Id);
            Assert.AreEqual("alice", result[0].UserName);
            Assert.AreEqual("alice@example.com", result[0].Email);
            Assert.AreEqual(dob, result[0].DateOfBirth);
            Assert.AreEqual(3, result[1].Id);
            Assert.AreEqual("alex", result[1].UserName);
            _userRepositoryMock.Verify(r => r.SearchUsersByUserNameOrEmailAsync("al", 1), Times.Once);
        }
    }
}

