using System;
using Npgsql;

namespace OfficeManager
{
    class Program
    {
        static void Main(string[] args)
        {
            // Не забудь вписать свой реальный пароль!
            string connectionString = "Host=localhost;Username=postgres;Password=YOUR_PASSWORD;Database=office_db";

            try
            {
                using (var conn = new NpgsqlConnection(connectionString))
                {
                    conn.Open();
                    Console.WriteLine("--- ПРОДУКТИВНОСТЬ СОТРУДНИКОВ (Выполненные задачи) ---");

                    // Тот самый SQL-запрос, который мы тестировали
                    string sql = @"
                        SELECT users.name, COUNT(office_tasks.id) AS completed_tasks
                        FROM users
                        JOIN office_tasks ON users.id = office_tasks.assignee_id
                        WHERE office_tasks.status = 'Done'
                        GROUP BY users.name
                        ORDER BY completed_tasks DESC;";

                    using (var cmd = new NpgsqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader()) // ExecuteReader используется для получения табличных данных
                    {
                        // Цикл while крутится, пока в ответе от базы есть строки
                        while (reader.Read())
                        {
                            // Читаем колонки по их индексу (0 - имя, 1 - количество)
                            string name = reader.GetString(0);
                            long count = reader.GetInt64(1); // PostgreSQL COUNT возвращает тип bigint (long в C#)
                            
                            Console.WriteLine($"[Сотрудник]: {name} | [Сделано задач]: {count}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Произошла ошибка: {ex.Message}");
            }
        }
    }
}
