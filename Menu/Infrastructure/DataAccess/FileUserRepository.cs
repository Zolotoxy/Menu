using Menu.Core.DataAccess;
using Menu.Core.Entities;
using Menu.Core.Services;
using System;
using System.Collections.Generic;
using System.Reflection.Metadata.Ecma335;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Telegram.Bot.Types;

namespace Menu.Infrastructure.DataAccess
{
    internal sealed class FileUserRepository : IUserRepository
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            //для руских символов
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        private readonly string? _baseFolder;
        private string GetFilePath(Guid userId) => Path.Combine(_baseFolder, $"{userId}.json");
        public FileUserRepository(string baseFolder)
        {
            //Проверка на корректность
            if (string.IsNullOrWhiteSpace(baseFolder))
            {
                throw new ArgumentException("Не задан путь к папке с задачами.", nameof(baseFolder));
            }
            _baseFolder = baseFolder;
            //создаём папку а если создана то нет
            Directory.CreateDirectory(_baseFolder);
        }

        public Task Add(ToDoUser user)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SaveUserAsync(user);
        }

        public async Task<ToDoUser?> GetUser(Guid userId)
        {
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoUser? user = await ReadUserAsync(file);
                if (user is not null &&
                    user.UserId == userId)
                {
                    return user;
                }
            }
            return null;
        }

        public async Task<ToDoUser?> GetUserByTelegramUserId(long telegramUserId)
        {
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoUser? user = await ReadUserAsync(file);
                if (user is not null &&
                    user.TelegramUserId == telegramUserId)
                {
                    return user;
                }
            }
            return null;
        }
        private static async Task<ToDoUser?> ReadUserAsync(string path)
        {
            string json = await File.ReadAllTextAsync(path);
            return JsonSerializer.Deserialize<ToDoUser?>(json, JsonOptions);
        }
        private async Task SaveUserAsync(ToDoUser user)
        {
            string path = GetFilePath(user.UserId);
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(user, JsonOptions);

            //если приложение упадёт во время записи, старый файл останется целым
            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, path, true);
        }
    }
}
