using TodoListApp.Core;
using TodoListApp.Core.Entities;
using TodoListApp.Core.Repositories.Interfaces;

namespace TodoListApp.API.DataAccess.Sqlite;

public sealed class SqliteJobItemRepository(
    IDapperDatabaseAccess database,
    ILogger<SqliteJobItemRepository> logger) : IJobItemRepository
{
    private static readonly string UpsertSql = """
        INSERT INTO job_item
            (id, employeer_id, title, description, website, is_completed, is_payed, price, start_date, end_date)
        VALUES
            (@id, @employeer_id, @title, @description, @website, @is_completed, @is_payed, @price, @start_date, @end_date)
        ON CONFLICT(id) DO UPDATE SET
            employeer_id = excluded.employeer_id,
            title = excluded.title,
            description = excluded.description,
            website = excluded.website,
            is_completed = excluded.is_completed,
            is_payed = excluded.is_payed,
            price = excluded.price,
            start_date = excluded.start_date,
            end_date = excluded.end_date
        """;

    public async Task<int> AddOrUpdateJobItem(JobItemEntity entity)
    {
        entity.start_date = entity.start_date.ToUniversalTime();
        if (entity.end_date.HasValue)
            entity.end_date = entity.end_date.Value.ToUniversalTime();

        if (entity.id <= 0)
        {
            return await database.ExecuteScalarAsync<int>("""
                INSERT INTO job_item
                    (employeer_id, title, description, website, is_completed, is_payed, price, start_date, end_date)
                VALUES
                    (@employeer_id, @title, @description, @website, @is_completed, @is_payed, @price, @start_date, @end_date)
                RETURNING id
                """, entity);
        }

        var oldItem = await GetJobItem(entity.id);
        var statements = new List<SqlStatement> { new(UpsertSql, entity) };

        if (oldItem is not null)
        {
            foreach (var (propertyName, newValue) in PropertyComparisonHelper.GetDifferentProperties(entity, oldItem))
            {
                logger.LogTrace("Изменение задачи {jobTitle}: {propertyName} -> {newValue}",
                    entity.title, propertyName, newValue);
                statements.Add(new SqlStatement("""
                    INSERT INTO job_item_history (job_item_id, property_name, new_value)
                    VALUES (@job_item_id, @property_name, @new_value)
                    """, new { job_item_id = entity.id, property_name = propertyName, new_value = newValue }));
            }
        }

        await database.ExecuteInTransactionAsync(statements);
        return entity.id;
    }

    public Task DeleteJobItem(int id) =>
        database.ExecuteAsync("DELETE FROM job_item WHERE id = @id", new { id });

    public Task<List<JobItemEntity>> GetAllJobItems(int employeer_id) =>
        database.GetListAsync<JobItemEntity>("""
            SELECT * FROM job_item
            WHERE employeer_id = @employeer_id
              AND strftime('%Y', start_date) >= CAST(strftime('%Y', 'now') AS INTEGER) - 1
            ORDER BY start_date DESC
            """, new { employeer_id });

    public Task<List<JobItemHistoryEntity>> GetHistoryChangesForJobItem(int job_item_id) =>
        database.GetListAsync<JobItemHistoryEntity>("""
            SELECT * FROM job_item_history
            WHERE job_item_id = @job_item_id
            ORDER BY date_time DESC, history_id DESC
            """, new { job_item_id });

    public Task<JobItemEntity> GetJobItem(int id) =>
        database.GetSingleAsync<JobItemEntity>("SELECT * FROM job_item WHERE id = @id", new { id });
}