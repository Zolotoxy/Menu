using Menu.Core.DataAccess;
using Menu.Core.Entities;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Menu.Infrastructure.DataAccess
{
    internal sealed class FileToDoRepository : IToDoRepository, IDisposable
    {
        //сохранение индекса для быстрого нахождения файла и папки
        private readonly Dictionary<Guid, Guid> _index;
        //настройка сериализации
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            //для руских символов
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };
        //базовый путь к папке дял задач и пользователя
        private readonly string _baseFolder;
        //блокировщик файла
        private readonly SemaphoreSlim _fileLock = new(1, 1);
        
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
            //первая прогрузка файлов и папок
            _index = LoadOrBuildIndex();
        }
        //получить путь папки пользователя
        private string GetUserFolder(Guid userId) => Path.Combine(_baseFolder, userId.ToString());
        //получить путь папки задач пользователя
        private string GetItemPath(Guid userId, Guid itemId) => Path.Combine(GetUserFolder(userId), $"{itemId}.json");
        //получить путь папки задач пользователя
        private string GetItemPath(ToDoItem item) => GetItemPath(item.User.UserId, item.Id);
        //получить путь папки для индекса
        private string GetIndexPath() => Path.Combine(_baseFolder, "index.json");
        //счётчик активных задач пользователя
        public async Task<int> CountActive(Guid userId)
        {
            await _fileLock.WaitAsync();
            try
            {
                int count = 0;
                foreach (string file in EnumerateUserFiles(userId))
                {
                    ToDoItem? item = await ReadItemAsync(file);
                    if (item is not null &&
                        item.State == ToDoItemState.Active)
                    {
                        count++;
                    }
                }
                return count;
            }
            finally
            {
                _fileLock.Release();
            }
        }
        //удаление задачи пользователя
        public async Task Delete(Guid id)
        {
            await _fileLock.WaitAsync();
            try
            {
                if (!_index.TryGetValue(id, out Guid userId))
                {
                    return;
                }

                File.Delete(GetItemPath(userId, id));

                _index.Remove(id);
                await SaveIndexAsync();
            }
            finally
            {
                _fileLock.Release();
            }
            
        }
        //проверка на существующую задачу у пользователя
        public async Task<bool> ExistsByName(Guid userId, string name)
        {
            await _fileLock.WaitAsync();
            try
            {
                foreach (string file in EnumerateUserFiles(userId))
                {
                    ToDoItem? item = await ReadItemAsync(file);
                    if (item is not null &&
                        item.Name == name)
                    {
                        return true;
                    }
                }
                return false;
            }
            finally
            {
                _fileLock.Release();
            } 
        }
        //добавить задачу пользователю
        public async Task Add(ToDoItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            await _fileLock.WaitAsync();
            try
            {
                await SaveItemAsync(item);

                _index[item.Id] = item.User.UserId;
                await SaveIndexAsync();
            }
            finally
            {
                _fileLock.Release();
            }
            

        }
        //сохранить индекс
        private async Task SaveIndexAsync()
        {
            string path = GetIndexPath();
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(_index, JsonOptions);

            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        //поиск 
        public async Task<IReadOnlyList<ToDoItem>> Find(Guid userId, Func<ToDoItem, bool> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);

            var items = await GetAllByUserId(userId);
            return items.Where(predicate).ToList();
        }
        //получить задачу пользователя по id задачи
        public async Task<ToDoItem?> Get(Guid id)
        {
            await _fileLock.WaitAsync();
            try
            {
                if (!_index.TryGetValue(id, out Guid userId))
                {
                    return null;
                }

                string path = GetItemPath(userId, id);

                return File.Exists(path) ? await ReadItemAsync(path) : null;
            }
            finally
            {
                _fileLock.Release();
            }
        }
        //получить список активных задач пользователя
        public async Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId)
        {
            await _fileLock.WaitAsync();
            try
            {
                var result = new List<ToDoItem>();
                foreach (string file in EnumerateUserFiles(userId))
                {
                    ToDoItem? item = await ReadItemAsync(file);

                    if (item is not null &&
                        item.State == ToDoItemState.Active)
                    {
                        result.Add(item);
                    }
                }
                return result;
            }
            finally
            {
                _fileLock.Release();
            }
            
        }
        //получить список всех задач пользователя
        public async Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId)
        {
            await _fileLock.WaitAsync();
            try
            {
                var result = new List<ToDoItem>();
                foreach (string file in EnumerateUserFiles(userId))
                {
                    ToDoItem? item = await ReadItemAsync(file);

                    if (item is not null)
                    {
                        result.Add(item);
                    }
                }
                return result;
            }
            finally
            {
                _fileLock.Release();
            }
            
        }
        //обновить задачу пользователя
        public async Task Update(ToDoItem? item)
        {
            ArgumentNullException.ThrowIfNull(item);

            await _fileLock.WaitAsync();
            try
            {
                // Если пользователь изменился — удаляем старый файл из старой папки.
                if (_index.TryGetValue(item.Id, out Guid oldUserId) &&
                    oldUserId != item.User.UserId)
                {
                    File.Delete(GetItemPath(oldUserId, item.Id));
                }

                await SaveItemAsync(item);

                _index[item.Id] = item.User.UserId;
                await SaveIndexAsync();
            }
            finally
            {
                _fileLock.Release();
            }
            
        }
        //прочитать задачу с папки
        private static async Task<ToDoItem?> ReadItemAsync(string path)
        {
            string json = await File.ReadAllTextAsync(path);
            return JsonSerializer.Deserialize<ToDoItem>(json, JsonOptions);
        }
        //сохранить задачу в папке
        private async Task SaveItemAsync (ToDoItem item)
        {
            //получаем путь и имя папки
            string userFolder = GetUserFolder(item.User.UserId);
            //создаём папку
            Directory.CreateDirectory(userFolder);

            string path = GetItemPath(item);
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(item, JsonOptions);

            //если приложение упадёт во время записи, старый файл останется целым
            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        //получить список папок пользователей
        private IEnumerable<string> EnumerateUserFiles(Guid userId)
        {
            string folder = GetUserFolder(userId);

            return Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder, "*.json")
                : Array.Empty<string>();
        }
        //считать или создать индекс с диска
        private Dictionary<Guid, Guid> LoadOrBuildIndex()
        {
            string path = GetIndexPath();
            if (File.Exists(path))
            {
                try
                {
                    string json = File.ReadAllText(path);
                    var loaded = JsonSerializer.Deserialize<Dictionary<Guid, Guid>>(json, JsonOptions);

                    if (loaded is not null)
                    {
                        return loaded;
                    }
                }
                catch (JsonException)
                {
                    //файл битый, перестроим ниже
                }
            }
            var rebuild = BuildIndex();
            SaveIndex(rebuild);
            return rebuild;
        }
        //сохранить индекс на диске
        private void SaveIndex(Dictionary<Guid, Guid> rebuild)
        {
            string path = GetIndexPath();
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(rebuild, JsonOptions);

            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        //считать и наполнить индекс с диска
        private Dictionary<Guid, Guid> BuildIndex()
        {
            var index = new Dictionary<Guid, Guid>();
            foreach (string userFolder in Directory.EnumerateDirectories(_baseFolder))
            {
                string folderName = Path.GetFileName(userFolder);

                //страховка если в папке окажутся другие файлы а не падать
                if (!Guid.TryParse(folderName, out Guid userId))
                {
                    continue; //пропускаем не папки пользователя
                }
                foreach (string file in Directory.EnumerateFiles(userFolder, "*.json"))
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);

                    //страховка если в папке окажутся другие файлы а не падать
                    if (!Guid.TryParse(fileName, out Guid itemId))
                    {
                        continue; //на всякий случай
                    }
                    index[itemId] = userId;
                }
            }

            return index;
        }

        public void Dispose() => _fileLock.Dispose();
    }
}
