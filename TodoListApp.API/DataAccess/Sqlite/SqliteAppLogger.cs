using TodoListApp.Core.Entities;
using TodoListApp.Core.Repositories.Interfaces;

namespace TodoListApp.API.DataAccess.Sqlite;

public sealed class SqliteAppLogger(IDapperDatabaseAccess database) : IAppLogger
{
    public Task<List<LogEntryEntity>> GetLastRows(int takeCount) =>
        database.GetListAsync<LogEntryEntity>(
            "SELECT * FROM log_entry ORDER BY id DESC LIMIT @takeCount", new { takeCount });

    public Task WriteLog(string clientIp, string path, string message) =>
        database.ExecuteAsync("""
            INSERT INTO log_entry (date_time, client_ip, path, message)
            VALUES (@date_time, @client_ip, @path, @message)
            """, new
        {
            date_time = DateTime.UtcNow,
            client_ip = clientIp,
            path,
            message
        });
}