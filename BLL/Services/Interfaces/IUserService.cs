using BLL.Models.DTOs;

namespace BLL.Services.Interfaces
{
    public interface IUserService
    {
        Task<List<UserDTO>> SearchUsersAsync(string searchQuery, int excludedUserId);
    }
}
