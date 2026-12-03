using DLL.Engines.Interfaces;
using DLL.Models;
using DLL.Models.Enums;
using DLL.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace DAL.Repositories
{
    public class MessageRepository : IMessageRepository
    {
        private readonly ISqlConnectionEngine _sqlConnection;

        public MessageRepository(ISqlConnectionEngine sqlConnection)
        {
            _sqlConnection = sqlConnection;
        }

        public async Task<bool> DeleteAsync(int messageId)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "DELETE FROM Messages WHERE Id = @MessageId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@MessageId", messageId);

                    var result = await command.ExecuteNonQueryAsync();
                    return result > 0;
                }
            }
        }

        public async Task<List<Message?>> FindByChannelAsync(int channelId)
        {
            var messages = new List<Message?>();
            const string query = "SELECT Id, UserId, ChannelId, MessageStatus, Content, CreatedAt, UpdatedAt FROM Messages WHERE ChannelId = @ChannelId ORDER BY CreatedAt, Id";

            using (var connection = await _sqlConnection.GetConnectionAsync())
            using (var command = new SqlCommand(query, connection))
            {
                command.Parameters.AddWithValue("@ChannelId", channelId);

                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        messages.Add(MapMessageFromReader(reader));
                    }
                }
            }

            return messages;
        }

        public async Task<Message?> FindByIdAsync(int messageId)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "SELECT Id, UserId, ChannelId, MessageStatus, Content, CreatedAt, UpdatedAt FROM Messages WHERE Id = @MessageId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@MessageId", messageId);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapMessageFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        public async Task<Message?> StoreAsync(Message message)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = @"DECLARE @Now datetime2(7) = SYSUTCDATETIME();
                    INSERT INTO Messages
                    (UserId, ChannelId, MessageStatus, Content, CreatedAt, UpdatedAt)
                    OUTPUT INSERTED.Id, INSERTED.UserId, INSERTED.ChannelId, INSERTED.MessageStatus, INSERTED.Content, INSERTED.CreatedAt, INSERTED.UpdatedAt
                    VALUES (@UserId, @ChannelId, @MessageStatus, @Content, @Now, @Now)";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserId", message.UserId);
                    command.Parameters.AddWithValue("@ChannelId", message.ChannelId);
                    command.Parameters.AddWithValue("@MessageStatus", (int)message.MessageStatus);
                    command.Parameters.AddWithValue("@Content", message.Content);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapMessageFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        public async Task<Message?> UpdateAsync(Message message)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = @"UPDATE Messages
                    SET UserId = @UserId, ChannelId = @ChannelId, MessageStatus = @MessageStatus, Content = @Content, UpdatedAt = SYSUTCDATETIME()
                    OUTPUT INSERTED.Id, INSERTED.UserId, INSERTED.ChannelId, INSERTED.MessageStatus, INSERTED.Content, INSERTED.CreatedAt, INSERTED.UpdatedAt
                    WHERE Id = @MessageId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@MessageId", message.Id);
                    command.Parameters.AddWithValue("@UserId", message.UserId);
                    command.Parameters.AddWithValue("@ChannelId", message.ChannelId);
                    command.Parameters.AddWithValue("@MessageStatus", (int)message.MessageStatus);
                    command.Parameters.AddWithValue("@Content", message.Content);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapMessageFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        private static Message MapMessageFromReader(SqlDataReader reader)
        {
            return new Message(
                id: (int)reader["Id"],
                userId: (int)reader["UserId"],
                channelId: (int)reader["ChannelId"],
                messageStatus: (MessageStatus)(int)reader["MessageStatus"],
                content: (string)reader["Content"],
                createdAt: (DateTime)reader["CreatedAt"],
                updatedAt: (DateTime)reader["UpdatedAt"]
            );
        }
    }
}
