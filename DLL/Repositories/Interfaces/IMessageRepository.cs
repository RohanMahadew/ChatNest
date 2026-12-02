using DLL.Models;

namespace DLL.Repositories.Interfaces
{
    public interface IMessageRepository
    {
        Task<Message?> FindByIdAsync(int messageId);
        Task<List<Message?>> FindByChannelAsync(int channelId);
        Task<Message?> StoreAsync(Message message);
        Task<Message?> UpdateAsync(Message message);
        Task<bool> DeleteAsync(int messageId);
    }
}
