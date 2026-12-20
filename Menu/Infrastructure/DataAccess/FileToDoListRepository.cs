using Menu.Core.DataAccess;
using Menu.Core.Entities;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Menu.Infrastructure.DataAccess
{
    public class FileToDoListRepository : IToDoListRepository
    {
        //настройка сериализации
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            //для руских символов
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        //базовый путь к папке для пользователей
        private readonly string _baseFolder;
        //получить путь к папке и файлами пользователей
        private string GetFilePath(Guid listId) => Path.Combine(_baseFolder, $"{listId}.json");
        public FileToDoListRepository(string baseFolder)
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
        public Task Add(ToDoList list, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(list);
            return SaveToDoListAsync(list, ct);
        }

        public Task Delete(Guid id, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            var path = GetFilePath(id);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
            return Task.CompletedTask;
        }

        public async Task<bool> ExistsByName(Guid userId, string name, CancellationToken ct)
        {
            var lists = await GetByUserId(userId, ct);

            return lists.Any(l => string.Equals(
                l.Name,
                name,
                StringComparison.OrdinalIgnoreCase));
        }

        public async Task<ToDoList?> Get(Guid id, CancellationToken ct)
        {
            var path = GetFilePath(id);

            if (!File.Exists(path))
            {
                return null;
            }

            return await ReadListAsync(path, ct);
        }

        public async Task<IReadOnlyList<ToDoList>> GetByUserId(Guid userId, CancellationToken ct)
        {
            var result = new List<ToDoList>();
            foreach (string file in Directory.EnumerateFiles(_baseFolder, "*.json"))
            {
                ToDoList? list = await ReadListAsync(file, ct);
                if (list is not null && list.User?.UserId == userId)
                {
                    result.Add(list);
                }
            }
            return result;
        }
        private static async Task<ToDoList?> ReadListAsync(string path, CancellationToken ct)
        {
            string json = await File.ReadAllTextAsync(path, ct);
            return JsonSerializer.Deserialize<ToDoList?>(json, JsonOptions);
        }
        private async Task SaveToDoListAsync (ToDoList list, CancellationToken ct)
        {
            string path = GetFilePath(list.Id);
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(list, JsonOptions);

            //если приложение упадёт во время записи, старый файл останется целым
            await File.WriteAllTextAsync(tempPath, json, ct);
            File.Move(tempPath, path, true);
        }
    }
}
