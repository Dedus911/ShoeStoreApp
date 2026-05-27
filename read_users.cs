using System;
using Microsoft.Data.Sqlite;

class Program
{
    static void Main()
    {
        var connectionString = "Data Source=Data/shoe_store.db";
        
        using var connection = new SqliteConnection(connectionString);
        connection.Open();
        
        Console.WriteLine("Пользователи в системе:");
        Console.WriteLine("======================");
        
        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT u.login, u.password, u.full_name, r.role_name 
            FROM users u 
            JOIN roles r ON u.role_id = r.role_id 
            ORDER BY u.login";
        
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var login = reader.GetString(0);
            var password = reader.GetString(1);
            var fullName = reader.GetString(2);
            var role = reader.GetString(3);
            
            Console.WriteLine($"Логин: {login}");
            Console.WriteLine($"Пароль: {password}");
            Console.WriteLine($"ФИО: {fullName}");
            Console.WriteLine($"Роль: {role}");
            Console.WriteLine("---");
        }
    }
}