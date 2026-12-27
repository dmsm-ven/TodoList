using TodoListApp.Core.Entities;
using TodoListApp.Core.Models;
using TodoListApp.Core.Repositories.Interfaces;

namespace TodoListApp.API.DataAccess.Sqlite;

public sealed class SqliteEmployeerRepository(IDapperDatabaseAccess database) : IEmployeerRepository
{
    public async Task<int> AddEmployeer(EmployeerEntity entity)
    {
        if (entity.id > 0)
        {
            await database.ExecuteAsync("""
                INSERT INTO employeer (id, name, icon, email, phone_number, created)
                VALUES (@id, @name, @icon, @email, @phone_number, @created)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name, icon = excluded.icon, email = excluded.email,
                    phone_number = excluded.phone_number, created = excluded.created
                """, entity);
            return entity.id;
        }

        return await database.ExecuteScalarAsync<int>("""
            INSERT INTO employeer (name, icon, email, phone_number, created)
            VALUES (@name, @icon, @email, @phone_number, @created)
            RETURNING id
            """, entity);
    }

    public Task DeleteEmployeer(int id) =>
        database.ExecuteAsync("DELETE FROM employeer WHERE id = @id", new { id });

    public Task<List<EmployeerEntity>> GetAllEmployeer() =>
        database.GetListAsync<EmployeerEntity>("SELECT * FROM employeer ORDER BY id");

    public Task<EmployeerEntity> GetEmployeer(int id) =>
        database.GetSingleAsync<EmployeerEntity>("SELECT * FROM employeer WHERE id = @id", new { id });

    public Task<List<EmployeerPaymentEntity>> GetAllPaymentsForEmployeer(int employeer_id) =>
        database.GetListAsync<EmployeerPaymentEntity>(
            "SELECT * FROM employeer_payment WHERE employeer_id = @employeer_id ORDER BY transfer_arrival_date",
            new { employeer_id });

    public Task AddPayment(EmployeerPaymentPayload payment) =>
        database.ExecuteAsync("""
            INSERT INTO employeer_payment (employeer_id, amount, transfer_arrival_date)
            VALUES (@employeer_id, @amount, @transfer_arrival_date)
            """, payment);
}