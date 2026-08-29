using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

var app = builder.Build();
app.UseCors();

// ВНИМАНИЕ: впиши свой пароль от PostgreSQL!
string connString = "Host=localhost;Username=postgres;Password=YOUR_PASSWORD;Database=office_db";

// 1. Авторизация
app.MapPost("/api/login", (LoginRequestModel req) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = "SELECT id, name, role FROM users WHERE login = @login AND password = @password";
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("login", req.Login);
                cmd.Parameters.AddWithValue("password", req.Password);
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return Results.Ok(new 
                        { 
                            Id = reader.GetInt32(0), 
                            Name = reader.GetString(1), 
                            Role = reader.GetString(2) 
                        });
                    }
                    else
                    {
                        return Results.Unauthorized();
                    }
                }
            }
        }
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 2. Статистика продуктивности
app.MapGet("/api/stats", () => 
{
    var statsList = new List<object>();
    try 
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = @"
                SELECT users.name, COUNT(office_tasks.id) AS completed_tasks
                FROM users
                JOIN office_tasks ON users.id = office_tasks.assignee_id
                WHERE office_tasks.status = 'Done'
                GROUP BY users.name
                ORDER BY completed_tasks DESC;";

            using (var cmd = new NpgsqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    statsList.Add(new { Name = reader.GetString(0), TaskCount = reader.GetInt64(1) });
                }
            }
        }
        return Results.Ok(statsList);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 3. Профиль сотрудника
app.MapGet("/api/employee/{id}", (int id) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            
            string name = "";
            string role = "";
            decimal salary = 0;
            
            string userSql = "SELECT name, role, salary FROM users WHERE id = @id";
            using (var cmd = new NpgsqlCommand(userSql, conn))
            {
                cmd.Parameters.AddWithValue("id", id);
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        name = reader.GetString(0);
                        role = reader.GetString(1);
                        salary = reader.GetDecimal(2);
                    }
                    else return Results.NotFound();
                }
            }
            
            var tasks = new List<object>();
            string taskSql = "SELECT id, title, status FROM office_tasks WHERE assignee_id = @id";
            using (var cmd = new NpgsqlCommand(taskSql, conn))
            {
                cmd.Parameters.AddWithValue("id", id);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        tasks.Add(new { 
                            Id = reader.GetInt32(0), 
                            Title = reader.GetString(1), 
                            Status = reader.GetString(2) 
                        });
                    }
                }
            }
            
            return Results.Ok(new { Name = name, Role = role, Salary = salary, Tasks = tasks });
        }
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 4. Обновление статуса задачи (сотрудник)
app.MapPost("/api/update-task-status", (TaskUpdateModel model) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = "UPDATE office_tasks SET status = @status WHERE id = @id";
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("status", model.NewStatus);
                cmd.Parameters.AddWithValue("id", model.TaskId);
                cmd.ExecuteNonQuery();
            }
        }
        return Results.Ok(new { success = true });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 5. Изменение зарплаты (босс)
app.MapPost("/api/update-salary", (SalaryUpdateModel model) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = "UPDATE users SET salary = @salary WHERE id = @id";
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("salary", model.NewSalary);
                cmd.Parameters.AddWithValue("id", model.EmployeeId);
                int rows = cmd.ExecuteNonQuery();
                if (rows > 0) return Results.Ok(new { message = "Зарплата успешно обновлена" });
                else return Results.BadRequest(new { message = "Сотрудник не найден" });
            }
        }
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 6. Получить совещания
app.MapGet("/api/meetings", () =>
{
    var meetings = new List<object>();
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = "SELECT topic, meeting_time FROM meetings ORDER BY meeting_time ASC";
            using (var cmd = new NpgsqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    meetings.Add(new { Topic = reader.GetString(0), Time = reader.GetDateTime(1) });
                }
            }
        }
        return Results.Ok(meetings);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 7. Создать совещание (босс)
app.MapPost("/api/create-meeting", (MeetingCreateModel model) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            string sql = "INSERT INTO meetings (topic, meeting_time, organizer_id) VALUES (@topic, @time, @organizerId)";
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("topic", model.Topic);
                cmd.Parameters.AddWithValue("time", model.MeetingTime);
                cmd.Parameters.AddWithValue("organizerId", model.OrganizerId);
                cmd.ExecuteNonQuery();
            }
        }
        return Results.Ok(new { message = "Совещание успешно создано" });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 8. Назначить новую задачу (босс)
app.MapPost("/api/create-task", (TaskCreateModel model) =>
{
    try
    {
        using (var conn = new NpgsqlConnection(connString))
        {
            conn.Open();
            // Новая задача всегда создается в статусе 'To Do'
            string sql = "INSERT INTO office_tasks (title, status, assignee_id) VALUES (@title, 'To Do', @assigneeId)";
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("title", model.Title);
                cmd.Parameters.AddWithValue("assigneeId", model.AssigneeId);
                cmd.ExecuteNonQuery();
            }
        }
        return Results.Ok(new { message = "Задача успешно назначена" });
    }
    catch (Exception ex)
    {
        // Перехват исключения внешнего ключа (если ID сотрудника не существует)
        if (ex.Message.Contains("violates foreign key constraint"))
        {
            return Results.BadRequest(new { message = "Сотрудник с таким ID не найден" });
        }
        return Results.Problem(ex.Message);
    }
});

app.Run();

// Модели
public record LoginRequestModel(string Login, string Password);
public record TaskUpdateModel(int TaskId, string NewStatus);
public record SalaryUpdateModel(int EmployeeId, decimal NewSalary);
public record MeetingCreateModel(string Topic, DateTime MeetingTime, int OrganizerId);
public record TaskCreateModel(string Title, int AssigneeId);
