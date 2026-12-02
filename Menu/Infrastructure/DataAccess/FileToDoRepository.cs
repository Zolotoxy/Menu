using Menu.Core.DataAccess;
using Menu.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Menu.Infrastructure.DataAccess
{
    internal class FileToDoRepository : IToDoRepository
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            //для руских символов
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        private readonly string? _baseFolder;
        public FileToDoRepository(string? baseFolder)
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
        private string GetFilePath(Guid id) => Path.Combine(_baseFolder, $"{id}.json");

        public async Task<int> CountActive(Guid userId)
        {
            int count = 0;
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoItem? item = await ReadItemAsync(file);
                if (item is not null &&
                    item.User.UserId == userId &&
                    item.State == ToDoItemState.Active)
                {
                    count++;
                }
            }
            return count;

        }

        public Task Delete(Guid id)
        {
            File.Delete(GetFilePath(id));
            return Task.CompletedTask;
        }

        public async Task<bool> ExistsByName(Guid userId, string name)
        {
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoItem? item = await ReadItemAsync(file);
                if (item is not null &&
                    item.User.UserId == userId &&
                    item.Name == name)
                {
                    return true;
                }
            }
            return false;
        }

        public Task Add(ToDoItem item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return SaveItemAsync(item);
        }

        public async Task<IReadOnlyList<ToDoItem>> Find(Guid userId, Func<ToDoItem, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var result = new List<ToDoItem>();
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoItem? item = await ReadItemAsync(file);
                if(item is not null &&
                    item.User.UserId == userId &&
                    predicate (item))
                {
                    result.Add(item);
                }
            }
            return result;
        }

        public async Task<ToDoItem?> Get(Guid id)
        {
            string path = GetFilePath(id);
            if (!File.Exists(path))
            {
                return null;
            }
            return await ReadItemAsync(path);
        }

        public async Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId)
        {
            var result = new List<ToDoItem>();
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoItem? item = await ReadItemAsync(file);

                if (item is not null &&
                    item.User.UserId == userId &&
                    item.State == ToDoItemState.Active)
                {
                    result.Add(item);
                }
            }
            return result;
        }

        public async Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId)
        {
            var result = new List<ToDoItem>();
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoItem? item = await ReadItemAsync(file);

                if (item is not null && item.User.UserId == userId)
                {
                    result.Add(item);
                }
            }
            return result;
        }

        public Task Update(ToDoItem? item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return SaveItemAsync(item);
        }
        private static async Task<ToDoItem?> ReadItemAsync(string path)
        {
            string json = await File.ReadAllTextAsync(path);
            return JsonSerializer.Deserialize<ToDoItem?>(json, JsonOptions);
        }
        private async Task SaveItemAsync (ToDoItem item)
        {
            string path = GetFilePath(item.Id);
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(item, JsonOptions);

            //если приложение упадёт во время записи, старый файл останется целым
            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, path, true);
        }
    }
}
