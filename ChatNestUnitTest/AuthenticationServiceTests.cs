using BLL.Models.Requests;
using BLL.Services;
using DLL.Models;
using DLL.Repositories.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Moq;
using System.Security.Claims;

namespace ChatNestUnitTest
{
    [TestClass]
    public sealed class AuthenticationServiceTests
    {
        private Mock<IUserRepository> _userRepositoryMock = null!;
        private Mock<IHttpContextAccessor> _httpContextAccessorMock = null!;
        private Mock<IAuthenticationService> _aspNetAuthServiceMock = null!;
        private BLL.Services.AuthenticationService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _userRepositoryMock = new Mock<IUserRepository>();
            _httpContextAccessorMock = new Mock<IHttpContextAccessor>();
            _aspNetAuthServiceMock = new Mock<IAuthenticationService>();

            var serviceProviderMock = new Mock<IServiceProvider>();
            serviceProviderMock
                .Setup(sp => sp.GetService(typeof(IAuthenticationService)))
                .Returns(_aspNetAuthServiceMock.Object);

            var httpContext = new DefaultHttpContext
            {
                RequestServices = serviceProviderMock.Object
            };
            _httpContextAccessorMock.Setup(a => a.HttpContext).Returns(httpContext);

            _sut = new BLL.Services.AuthenticationService(_httpContextAccessorMock.Object, _userRepositoryMock.Object);
        }

        [TestMethod]
        public async Task RegisterAsync_ExistingUserName_ThrowsInvalidOperationException()
        {
            var existing = new User(1, "Alice", "other@example.com", "hash", new DateOnly(1995, 1, 1));
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync(existing);

            var request = new StoreUserRequest("alice@example.com", "alice", new DateOnly(1995, 1, 1), "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                StringAssert.Contains(ex.Message, "Username already exists.");
                Assert.DoesNotContain("Email already in use.", ex.Message);
            }

            _userRepositoryMock.Verify(r => r.StoreAsync(It.IsAny<User>()), Times.Never);
        }

        [TestMethod]
        public async Task RegisterAsync_ExistingEmail_ThrowsInvalidOperationException()
        {
            var existing = new User(1, "other", "ALICE@example.com", "hash", new DateOnly(1995, 1, 1));
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync(existing);

            var request = new StoreUserRequest("alice@example.com", "alice", new DateOnly(1995, 1, 1), "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.DoesNotContain("Username already exists.", ex.Message);
                StringAssert.Contains(ex.Message, "Email already in use.");
            }
        }

        [TestMethod]
        public async Task RegisterAsync_ExistingUserNameAndEmail_ThrowsCombinedMessage()
        {
            var existing = new User(1, "alice", "alice@example.com", "hash", new DateOnly(1995, 1, 1));
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync(existing);

            var request = new StoreUserRequest("alice@example.com", "alice", new DateOnly(1995, 1, 1), "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("Username already exists. Email already in use.", ex.Message);
            }
        }

        [TestMethod]
        public async Task RegisterAsync_StoreFails_ThrowsInvalidOperationException()
        {
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync((User?)null);
            _userRepositoryMock
                .Setup(r => r.StoreAsync(It.IsAny<User>()))
                .ReturnsAsync(false);

            var request = new StoreUserRequest("alice@example.com", "alice", new DateOnly(1995, 1, 1), "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("Failed to create user.", ex.Message);
            }
        }

        [TestMethod]
        public async Task RegisterAsync_CreatedUserNotReloaded_ThrowsInvalidOperationException()
        {
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync((User?)null);
            _userRepositoryMock
                .Setup(r => r.StoreAsync(It.IsAny<User>()))
                .ReturnsAsync(true);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync((User?)null);

            var request = new StoreUserRequest("alice@example.com", "alice", new DateOnly(1995, 1, 1), "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("User was created but could not be retrieved.", ex.Message);
            }
        }

        [TestMethod]
        public async Task RegisterAsync_NoHttpContext_ThrowsInvalidOperationException()
        {
            var dob = new DateOnly(1995, 1, 1);
            var created = new User(12, "alice", "alice@example.com", "hashed", dob);
            _httpContextAccessorMock.Setup(a => a.HttpContext).Returns((HttpContext)null!);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync((User?)null);
            _userRepositoryMock
                .Setup(r => r.StoreAsync(It.IsAny<User>()))
                .ReturnsAsync(true);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync(created);

            var request = new StoreUserRequest("alice@example.com", "alice", dob, "Secret123!");

            try
            {
                await _sut.RegisterAsync(request);
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("No active HTTP context is available.", ex.Message);
            }
        }

        [TestMethod]
        public async Task RegisterAsync_ValidRequest_StoresUserSignsInAndReturnsDTO()
        {
            var dob = new DateOnly(1995, 5, 10);
            User? storedUser = null;
            var createdUser = new User(42, "alice", "alice@example.com", "stored-hash", dob);

            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameOrEmailAsync("alice", "alice@example.com"))
                .ReturnsAsync((User?)null);
            _userRepositoryMock
                .Setup(r => r.StoreAsync(It.IsAny<User>()))
                .Callback<User>(u => storedUser = u)
                .ReturnsAsync(true);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync(createdUser);

            ClaimsPrincipal? signedInPrincipal = null;
            _aspNetAuthServiceMock
                .Setup(a => a.SignInAsync(
                    It.IsAny<HttpContext>(),
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    It.IsAny<ClaimsPrincipal>(),
                    It.IsAny<AuthenticationProperties?>()))
                .Callback<HttpContext, string?, ClaimsPrincipal, AuthenticationProperties?>((_, _, p, _) => signedInPrincipal = p)
                .Returns(Task.CompletedTask);

            var request = new StoreUserRequest("alice@example.com", "alice", dob, "Secret123!");

            var result = await _sut.RegisterAsync(request);

            Assert.IsNotNull(storedUser);
            Assert.AreEqual("alice", storedUser.UserName);
            Assert.AreEqual("alice@example.com", storedUser.Email);
            Assert.AreEqual(dob, storedUser.DateOfBirth);
            Assert.IsFalse(string.IsNullOrWhiteSpace(storedUser.PasswordHash));
            Assert.AreNotEqual("Secret123!", storedUser.PasswordHash);

            Assert.AreEqual(42, result.Id);
            Assert.AreEqual("alice", result.UserName);
            Assert.AreEqual("alice@example.com", result.Email);
            Assert.AreEqual(dob, result.DateOfBirth);

            Assert.IsNotNull(signedInPrincipal);
            Assert.AreEqual(CookieAuthenticationDefaults.AuthenticationScheme, signedInPrincipal.Identity?.AuthenticationType);
            Assert.AreEqual("42", signedInPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            Assert.AreEqual("alice", signedInPrincipal.FindFirst(ClaimTypes.Name)?.Value);
            Assert.AreEqual("alice@example.com", signedInPrincipal.FindFirst(ClaimTypes.Email)?.Value);
        }

        [TestMethod]
        public async Task LoginAsync_UserNotFound_ThrowsUnauthorizedAccessException()
        {
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("unknown"))
                .ReturnsAsync((User?)null);

            try
            {
                await _sut.LoginAsync(new AuthenticateUserRequest("unknown", "Secret123!"));
                Assert.Fail("Expected UnauthorizedAccessException was not thrown.");
            }
            catch (UnauthorizedAccessException ex)
            {
                Assert.AreEqual("Invalid username or password.", ex.Message);
            }
        }

        [TestMethod]
        public async Task LoginAsync_WrongPassword_ThrowsUnauthorizedAccessException()
        {
            var hash = BCrypt.Net.BCrypt.HashPassword("CorrectPassword!", 4);
            var user = new User(7, "alice", "alice@example.com", hash, new DateOnly(1995, 5, 10));
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync(user);

            try
            {
                await _sut.LoginAsync(new AuthenticateUserRequest("alice", "WrongPassword!"));
                Assert.Fail("Expected UnauthorizedAccessException was not thrown.");
            }
            catch (UnauthorizedAccessException ex)
            {
                Assert.AreEqual("Invalid username or password.", ex.Message);
            }

            _aspNetAuthServiceMock.Verify(
                a => a.SignInAsync(It.IsAny<HttpContext>(), It.IsAny<string?>(), It.IsAny<ClaimsPrincipal>(), It.IsAny<AuthenticationProperties?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task LoginAsync_NoHttpContext_ThrowsInvalidOperationException()
        {
            var hash = BCrypt.Net.BCrypt.HashPassword("Secret123!", 4);
            var user = new User(7, "alice", "alice@example.com", hash, new DateOnly(1995, 5, 10));
            _httpContextAccessorMock.Setup(a => a.HttpContext).Returns((HttpContext)null!);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync(user);

            try
            {
                await _sut.LoginAsync(new AuthenticateUserRequest("alice", "Secret123!"));
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("No active HTTP context is available.", ex.Message);
            }
        }

        [TestMethod]
        public async Task LoginAsync_ValidCredentials_SignsInAndReturnsUserDTO()
        {
            var dob = new DateOnly(1995, 5, 10);
            var hash = BCrypt.Net.BCrypt.HashPassword("Secret123!", 4);
            var user = new User(7, "alice", "alice@example.com", hash, dob);
            _userRepositoryMock
                .Setup(r => r.FindUserByUserNameAsync("alice"))
                .ReturnsAsync(user);

            ClaimsPrincipal? signedInPrincipal = null;
            _aspNetAuthServiceMock
                .Setup(a => a.SignInAsync(
                    It.IsAny<HttpContext>(),
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    It.IsAny<ClaimsPrincipal>(),
                    It.IsAny<AuthenticationProperties?>()))
                .Callback<HttpContext, string?, ClaimsPrincipal, AuthenticationProperties?>((_, _, p, _) => signedInPrincipal = p)
                .Returns(Task.CompletedTask);

            var result = await _sut.LoginAsync(new AuthenticateUserRequest("alice", "Secret123!"));

            Assert.AreEqual(7, result.Id);
            Assert.AreEqual("alice", result.UserName);
            Assert.AreEqual("alice@example.com", result.Email);
            Assert.AreEqual(dob, result.DateOfBirth);
            Assert.IsNotNull(signedInPrincipal);
            Assert.AreEqual("7", signedInPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value);
            Assert.AreEqual("alice", signedInPrincipal.FindFirst(ClaimTypes.Name)?.Value);
            Assert.AreEqual("alice@example.com", signedInPrincipal.FindFirst(ClaimTypes.Email)?.Value);
        }

        [TestMethod]
        public async Task SignOutUserAsync_NoHttpContext_ThrowsInvalidOperationException()
        {
            _httpContextAccessorMock.Setup(a => a.HttpContext).Returns((HttpContext)null!);

            try
            {
                await _sut.SignOutUserAsync();
                Assert.Fail("Expected InvalidOperationException was not thrown.");
            }
            catch (InvalidOperationException ex)
            {
                Assert.AreEqual("No active HTTP context is available.", ex.Message);
            }
        }

        [TestMethod]
        public async Task SignOutUserAsync_ActiveHttpContext_SignsOutAndReturnsTrue()
        {
            _aspNetAuthServiceMock
                .Setup(a => a.SignOutAsync(
                    It.IsAny<HttpContext>(),
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    It.IsAny<AuthenticationProperties?>()))
                .Returns(Task.CompletedTask);

            var result = await _sut.SignOutUserAsync();

            Assert.IsTrue(result);
            _aspNetAuthServiceMock.Verify(
                a => a.SignOutAsync(
                    It.IsAny<HttpContext>(),
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    It.IsAny<AuthenticationProperties?>()),
                Times.Once);
        }
    }
}

