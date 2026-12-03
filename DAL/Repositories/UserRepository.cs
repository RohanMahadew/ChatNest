using DLL.Engines.Interfaces;
using DLL.Models;
using DLL.Repositories.Interfaces;
using Microsoft.Data.SqlClient;

namespace DAL.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly ISqlConnectionEngine _sqlConnection;

        public UserRepository(ISqlConnectionEngine sqlConnection)
        {
            _sqlConnection = sqlConnection;
        }

        public async Task<User?> FindUserByIdAsync(int userId)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "SELECT Id, UserName, Email, PasswordHash, DateOfBirth, CreatedAt, UpdatedAt FROM Users WHERE Id = @UserId";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserId", userId);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapUserFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        public async Task<User?> FindUserByUserNameAsync(string userName)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "SELECT Id, UserName, Email, PasswordHash, DateOfBirth, CreatedAt, UpdatedAt FROM Users WHERE UserName = @UserName";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserName", userName);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapUserFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        public async Task<User?> FindUserByUserNameOrEmailAsync(string userName, string email)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "SELECT Id, UserName, Email, PasswordHash, DateOfBirth, CreatedAt, UpdatedAt FROM Users WHERE UserName = @UserName OR Email = @Email";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserName", userName);
                    command.Parameters.AddWithValue("@Email", email);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            return MapUserFromReader(reader);
                        }
                    }
                }

                return null;
            }
        }

        public async Task<List<User>> SearchUsersByUserNameOrEmailAsync(string searchQuery, int excludedUserId)
        {
            var users = new List<User>();

            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = "SELECT Id, UserName FROM dbo.Users WHERE (UserName LIKE @SearchPattern OR Email LIKE @SearchPattern) AND Id <> @ExcludedUserId ORDER BY UserName";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.Add("@SearchPattern", System.Data.SqlDbType.NVarChar, 322).Value = $"%{searchQuery}%";
                    command.Parameters.AddWithValue("@ExcludedUserId", excludedUserId);

                    using (var reader = await command.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            users.Add(new User
                            {
                                Id = reader.GetInt32(0),
                                UserName = reader.GetString(1)
                            });
                        }
                    }
                }
            }

            return users;
        }

        public async Task<bool> StoreAsync(User user)
        {
            using (var connection = await _sqlConnection.GetConnectionAsync())
            {
                const string query = @"
                INSERT INTO Users 
                (UserName, Email, PasswordHash, DateOfBirth, CreatedAt, UpdatedAt) 
                VALUES 
                (@UserName, @Email, @PasswordHash, @DateOfBirth, @CreatedAt, @UpdatedAt)";

                using (var command = new SqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@UserName", user.UserName);
                    command.Parameters.AddWithValue("@Email", user.Email);
                    command.Parameters.AddWithValue("@PasswordHash", user.PasswordHash);
                    command.Parameters.AddWithValue("@DateOfBirth", user.DateOfBirth);
                    command.Parameters.AddWithValue("@CreatedAt", user.CreatedAt);
                    command.Parameters.AddWithValue("@UpdatedAt", user.UpdatedAt);

                    var result = await command.ExecuteNonQueryAsync();
                    return result > 0;
                }
            }
        }

        private static User MapUserFromReader(SqlDataReader reader)
        {
            return new User(
                id: (int)reader["Id"],
                userName: (string)reader["UserName"],
                email: (string)reader["Email"],
                passwordHash: (string)reader["PasswordHash"],
                dateOfBirth: DateOnly.FromDateTime((DateTime)reader["DateOfBirth"]),
                createdAt: (DateTime)reader["CreatedAt"],
                updatedAt: (DateTime)reader["UpdatedAt"]
            );
        }
    }
}
