using DLL.Models;

namespace DLL.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<User?> FindUserByIdAsync(int userId);
        Task<User?> FindUserByUserNameAsync(string userName);
        Task<User?> FindUserByUserNameOrEmailAsync(string userName, string email);
        Task<List<User>> SearchUsersByUserNameOrEmailAsync(string searchQuery, int excludedUserId);
        Task<bool> StoreAsync(User user);
    }
}
