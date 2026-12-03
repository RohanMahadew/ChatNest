using BLL.Models.DTOs;
using BLL.Services.Interfaces;
using DLL.Repositories.Interfaces;

namespace BLL.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _repository;

        public UserService(IUserRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<UserDTO>> SearchUsersAsync(string searchQuery, int excludedUserId)
        {
            if (string.IsNullOrWhiteSpace(searchQuery) || searchQuery.Length > 320)
            {
                return [];
            }

            var users = await _repository.SearchUsersByUserNameOrEmailAsync(searchQuery.Trim(), excludedUserId);
            return users.Select(user => new UserDTO(user.Id, user.UserName, user.Email, user.DateOfBirth)).ToList();
        }
    }
}
