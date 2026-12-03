using DLL.Models.Enums;
using DLL.Models.Interfaces;

namespace DLL.Models
{
    public class Channel : ITimestampedEntity
    {
        public Channel(ChannelType type) : this(string.Empty, type)
        {
        }

        public Channel(string uuid, ChannelType type)
        {
            Uuid = uuid;
            Type = type;
        }

        public Channel(int id, string uuid, ChannelType type, string? name, DateTime createdAt, DateTime updatedAt)
        {
            Id = id;
            Uuid = uuid;
            Type = type;
            Name = name;
            CreatedAt = createdAt;
            UpdatedAt = updatedAt;
        }

        public int Id { get; set; }
        public string Uuid { get; set; }
        public ChannelType Type { get; set; }
        public string? Name { get; set; }
        public DateTime CreatedAt { get; }
        public DateTime UpdatedAt { get; }

    }
}
