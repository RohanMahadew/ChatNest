using Microsoft.Data.SqlClient;

namespace DLL.Engines.Interfaces
{
    public interface ISqlConnectionEngine
    {
        Task<SqlConnection> GetConnectionAsync();
    }
}
