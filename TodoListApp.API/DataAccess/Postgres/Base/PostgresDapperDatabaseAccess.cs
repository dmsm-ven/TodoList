using Dapper;
using Npgsql;
using System.Data;
using TodoListApp.Core.Repositories.Interfaces;

namespace TodoListApp.Core.Repositories.Postgres.Base;

public class PostgresDapperDatabaseAccess : IDapperDatabaseAccess
{
    private readonly string connectionString;

    public PostgresDapperDatabaseAccess(string connectionString) => this.connectionString = connectionString;

    public void Execute(string sql, object? parameters = null)
    {
        using IDbConnection connection = new NpgsqlConnection(connectionString);
        connection.Open();
        connection.Execute(sql, parameters);
    }

    public async Task ExecuteAsync(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync(sql, parameters);
    }

    public async Task<T> ExecuteScalarAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(connectionString);

        await connection.OpenAsync();
        return (await connection.ExecuteScalarAsync<T>(sql, parameters))!;
    }

    public async Task ExecuteInTransactionAsync(IEnumerable<SqlStatement> statements)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (var statement in statements)
            await connection.ExecuteAsync(statement.Sql, statement.Parameters, transaction);
        await transaction.CommitAsync();
    }

    public List<T> GetList<T>(string sql, object? parameters = null)
    {
        using IDbConnection connection = new NpgsqlConnection(connectionString);
        connection.Open();
        return connection.Query<T>(sql, parameters).ToList();
    }

    public async Task<List<T>> GetListAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return (await connection.QueryAsync<T>(sql, parameters)).ToList();
    }

    public T GetSingle<T>(string sql, object? parameters = null)
    {
        using IDbConnection connection = new NpgsqlConnection(connectionString);
        connection.Open();
        return connection.QuerySingleOrDefault<T>(sql, parameters) ?? default!;
    }

    public async Task<T> GetSingleAsync<T>(string sql, object? parameters = null)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<T>(sql, parameters) ?? default!;
    }
}