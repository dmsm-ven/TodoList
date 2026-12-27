using Dapper;
using Npgsql;
using TodoListApp.API.DataAccess.Sqlite;
using TodoListApp.Core.Entities;
using TodoListApp.Core.Repositories.Interfaces;

if (args.Length < 2)
{
    Console.WriteLine("Использование:");
    Console.WriteLine("  TodoListApp.DbMigration <PostgreSQL connection string> <путь к todolist.db>");
    return 2;
}

var connectionString = args[0];
var sqlitePath = Path.GetFullPath(args[1]);

Console.WriteLine($"Источник: PostgreSQL");
Console.WriteLine($"Назначение: {sqlitePath}");
Console.WriteLine("Сначала будут прочитаны данные источника. SQLite будет изменена только после подтверждения.");

try
{
    await using var postgres = new NpgsqlConnection(connectionString);
    await postgres.OpenAsync();

    var employeers = (await postgres.QueryAsync<EmployeerEntity>("SELECT * FROM employeer ORDER BY id")).AsList();
    var jobs = (await postgres.QueryAsync<JobItemEntity>("SELECT * FROM job_item ORDER BY id")).AsList();
    var history = (await postgres.QueryAsync<JobItemHistoryEntity>("SELECT * FROM job_item_history ORDER BY history_id")).AsList();
    var payments = (await postgres.QueryAsync<EmployeerPaymentEntity>("SELECT * FROM employeer_payment ORDER BY id")).AsList();
    var logs = (await postgres.QueryAsync<LogEntryEntity>("SELECT * FROM log_entry ORDER BY id")).AsList();
    var users = (await postgres.QueryAsync<AppUserEntity>("SELECT * FROM app_user ORDER BY id")).AsList();

    Console.WriteLine();
    Console.WriteLine("Найдено записей в PostgreSQL:");
    Console.WriteLine($"  Заказчики: {employeers.Count}");
    Console.WriteLine($"  Задачи: {jobs.Count}");
    Console.WriteLine($"  История изменений: {history.Count}");
    Console.WriteLine($"  Платежи: {payments.Count}");
    Console.WriteLine($"  Записи журнала: {logs.Count}");
    Console.WriteLine($"  Пользователи: {users.Count}");

    // Проверяем внешние связи до подтверждения и до любых изменений SQLite.
    var employeerIds = employeers.Select(x => x.id).ToHashSet();
    var jobIds = jobs.Select(x => x.id).ToHashSet();

    var orphanJobs = jobs
        .Where(x => !employeerIds.Contains(x.employeer_id))
        .ToList();
    var orphanPayments = payments
        .Where(x => !employeerIds.Contains(x.employeer_id))
        .ToList();
    var orphanHistory = history
        .Where(x => !jobIds.Contains(x.job_item_id))
        .ToList();

    if (orphanJobs.Count > 0 || orphanPayments.Count > 0 || orphanHistory.Count > 0)
    {
        Console.Error.WriteLine();
        Console.Error.WriteLine("Обнаружены записи с отсутствующими родительскими объектами.");
        Console.Error.WriteLine("SQLite не изменялась. Исправь связи в PostgreSQL или согласуй пропуск этих записей.");

        if (orphanJobs.Count > 0)
        {
            Console.Error.WriteLine($"\nЗадачи без заказчика: {orphanJobs.Count}");
            foreach (var item in orphanJobs.Take(50))
                Console.Error.WriteLine($"  job_item.id={item.id}, employeer_id={item.employeer_id}");
            if (orphanJobs.Count > 50)
                Console.Error.WriteLine($"  ... и ещё {orphanJobs.Count - 50}");
        }

        if (orphanPayments.Count > 0)
        {
            Console.Error.WriteLine($"\nПлатежи без заказчика: {orphanPayments.Count}");
            foreach (var item in orphanPayments.Take(50))
                Console.Error.WriteLine($"  employeer_payment.id={item.id}, employeer_id={item.employeer_id}");
            if (orphanPayments.Count > 50)
                Console.Error.WriteLine($"  ... и ещё {orphanPayments.Count - 50}");
        }

        if (orphanHistory.Count > 0)
        {
            Console.Error.WriteLine($"\nЗаписи истории без задачи: {orphanHistory.Count}");
            foreach (var item in orphanHistory.Take(50))
                Console.Error.WriteLine($"  job_item_history.history_id={item.history_id}, job_item_id={item.job_item_id}");
            if (orphanHistory.Count > 50)
                Console.Error.WriteLine($"  ... и ещё {orphanHistory.Count - 50}");
        }

        return 3;
    }

    if (employeers.Count + jobs.Count + history.Count + payments.Count + logs.Count + users.Count == 0)
    {
        Console.Error.WriteLine("Все таблицы пусты. Возможно, подключение выполнено не к той базе. SQLite не изменялась.");
        return 2;
    }

    Console.WriteLine();
    Console.WriteLine("ВНИМАНИЕ: данные в целевой SQLite базе будут заменены данными PostgreSQL.");
    Console.Write("Для продолжения введите YES: ");
    if (!string.Equals(Console.ReadLine(), "YES", StringComparison.Ordinal))
    {
        Console.WriteLine("Миграция отменена. SQLite не изменялась.");
        return 1;
    }

    IDapperDatabaseAccess sqlite = new SqliteDapperDatabaseAccess(sqlitePath);
    var statements = new List<SqlStatement>
    {
        new("DELETE FROM log_entry"),
        new("DELETE FROM job_item_history"),
        new("DELETE FROM employeer_payment"),
        new("DELETE FROM job_item"),
        new("DELETE FROM employeer"),
        new("DELETE FROM app_user")
    };

    statements.AddRange(employeers.Select(x => new SqlStatement("""
        INSERT INTO employeer (id, name, icon, email, phone_number, created)
        VALUES (@id, @name, @icon, @email, @phone_number, @created)
        """, x)));

    statements.AddRange(jobs.Select(x => new SqlStatement("""
        INSERT INTO job_item
            (id, employeer_id, title, description, website, is_completed, is_payed, price, start_date, end_date)
        VALUES
            (@id, @employeer_id, @title, @description, @website, @is_completed, @is_payed, @price, @start_date, @end_date)
        """, x)));

    statements.AddRange(history.Select(x => new SqlStatement("""
        INSERT INTO job_item_history (history_id, job_item_id, date_time, property_name, new_value)
        VALUES (@history_id, @job_item_id, @date_time, @property_name, @new_value)
        """, x)));

    statements.AddRange(payments.Select(x => new SqlStatement("""
        INSERT INTO employeer_payment (id, employeer_id, transfer_arrival_date, amount)
        VALUES (@id, @employeer_id, @transfer_arrival_date, @amount)
        """, x)));

    statements.AddRange(logs.Select(x => new SqlStatement("""
        INSERT INTO log_entry (id, date_time, client_ip, path, message)
        VALUES (@id, @date_time, @client_ip, @path, @message)
        """, x)));

    statements.AddRange(users.Select(x => new SqlStatement("""
        INSERT INTO app_user (id, name, password)
        VALUES (@id, @name, @password)
        """, x)));

    await sqlite.ExecuteInTransactionAsync(statements);

    Console.WriteLine();
    Console.WriteLine("Миграция завершена успешно:");
    Console.WriteLine($"  Заказчики: {employeers.Count}");
    Console.WriteLine($"  Задачи: {jobs.Count}");
    Console.WriteLine($"  История изменений: {history.Count}");
    Console.WriteLine($"  Платежи: {payments.Count}");
    Console.WriteLine($"  Записи журнала: {logs.Count}");
    Console.WriteLine($"  Пользователи: {users.Count}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Ошибка миграции: " + ex);
    return 1;
}