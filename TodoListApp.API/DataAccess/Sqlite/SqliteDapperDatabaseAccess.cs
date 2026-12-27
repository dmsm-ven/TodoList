using Dapper;
using Microsoft.Data.Sqlite;
using System.Data;
using System.Globalization;
using TodoListApp.Core.Repositories.Interfaces;

namespace TodoListApp.API.DataAccess.Sqlite;

/// <summary>Открывает короткоживущие SQLite-соединения и создаёт схему при первом запуске.</summary>
public sealed class SqliteDapperDatabaseAccess : IDapperDatabaseAccess
{
    private sealed class SqliteDateTimeOffsetHandler : SqlMapper.TypeHandler<DateTimeOffset>
    {
        public override DateTimeOffset Parse(object value) =>
            DateTimeOffset.Parse(
                Convert.ToString(value, CultureInfo.InvariantCulture)!,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal);

        public override void SetValue(IDbDataParameter parameter, DateTimeOffset value) =>
            parameter.Value = value.ToString("O", CultureInfo.InvariantCulture);
    }

    private sealed class SqliteDateTimeHandler : SqlMapper.TypeHandler<DateTime>
    {
        public override DateTime Parse(object value) =>
            DateTime.Parse(
                Convert.ToString(value, CultureInfo.InvariantCulture)!,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind);

        public override void SetValue(IDbDataParameter parameter, DateTime value) =>
            parameter.Value = value.ToString("O", CultureInfo.InvariantCulture);
    }

    static SqliteDapperDatabaseAccess()
    {
        // SQLite возвращает TEXT, тогда как PostgreSQL provider возвращает типизированные даты.
        // Явно преобразуем текстовые даты для всех SQLite-репозиториев.
        SqlMapper.AddTypeHandler(new SqliteDateTimeOffsetHandler());
        SqlMapper.AddTypeHandler(new SqliteDateTimeHandler());
    }

    private readonly string connectionString;

    public SqliteDapperDatabaseAccess(string databasePath)
    {
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            ForeignKeys = true,
            Pooling = true
        }.ToString();

        InitializeDatabase();
    }

    private SqliteConnection CreateConnection() => new(connectionString);

    private void InitializeDatabase()
    {
        using var connection = CreateConnection();
        connection.Open();
        connection.Execute("""
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;

            CREATE TABLE IF NOT EXISTS employeer (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                icon TEXT NOT NULL DEFAULT '',
                email TEXT NOT NULL DEFAULT '',
                phone_number TEXT NOT NULL DEFAULT '',
                created TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS job_item (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                employeer_id INTEGER NOT NULL,
                title TEXT NOT NULL,
                description TEXT NULL,
                website TEXT NULL,
                is_completed INTEGER NOT NULL DEFAULT 0,
                is_payed INTEGER NOT NULL DEFAULT 0,
                price TEXT NOT NULL DEFAULT '0',
                start_date TEXT NOT NULL,
                end_date TEXT NULL,
                FOREIGN KEY (employeer_id) REFERENCES employeer(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS job_item_history (
                history_id INTEGER PRIMARY KEY AUTOINCREMENT,
                job_item_id INTEGER NOT NULL,
                date_time TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ','now')),
                property_name TEXT NOT NULL,
                new_value TEXT NOT NULL,
                FOREIGN KEY (job_item_id) REFERENCES job_item(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS employeer_payment (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                employeer_id INTEGER NOT NULL,
                transfer_arrival_date TEXT NOT NULL,
                amount TEXT NOT NULL,
                FOREIGN KEY (employeer_id) REFERENCES employeer(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS log_entry (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                date_time TEXT NOT NULL,
                client_ip TEXT NOT NULL DEFAULT '',
                path TEXT NOT NULL DEFAULT '',
                message TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS app_user (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL UNIQUE,
                password TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_job_item_employeer_start_date ON job_item(employeer_id, start_date);
            CREATE INDEX IF NOT EXISTS ix_job_item_history_job_item_date ON job_item_history(job_item_id, date_time);
            CREATE INDEX IF NOT EXISTS ix_employeer_payment_employeer_date ON employeer_payment(employeer_id, transfer_arrival_date);
            CREATE INDEX IF NOT EXISTS ix_log_entry_date_time ON log_entry(date_time);
            """);
    }

    public void Execute(string sql, object? parameters = null)
    {
        using var connection = CreateConnection();
        connection.Open();
        connection.Execute(sql, parameters);
    }

    public async Task ExecuteAsync(string sql, object? parameters = null)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, parameters);
    }

    public async Task<T> ExecuteScalarAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        return (await connection.ExecuteScalarAsync<T>(sql, parameters))!;
    }

    public async Task ExecuteInTransactionAsync(IEnumerable<SqlStatement> statements)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var statementNumber = 0;
        foreach (var statement in statements)
        {
            statementNumber++;
            try
            {
                await connection.ExecuteAsync(statement.Sql, statement.Parameters, transaction);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Ошибка выполнения SQL-операции #{statementNumber}: {statement.Sql}",
                    ex);
            }
        }

        await transaction.CommitAsync();
    }

    public List<T> GetList<T>(string sql, object? parameters = null)
    {
        using var connection = CreateConnection();
        connection.Open();
        return connection.Query<T>(sql, parameters).ToList();
    }

    public async Task<List<T>> GetListAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        return (await connection.QueryAsync<T>(sql, parameters)).ToList();
    }

    public T GetSingle<T>(string sql, object? parameters = null)
    {
        using var connection = CreateConnection();
        connection.Open();
        return connection.QuerySingleOrDefault<T>(sql, parameters) ?? default!;
    }

    public async Task<T> GetSingleAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<T>(sql, parameters) ?? default!;
    }
}