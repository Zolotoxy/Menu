using Menu.Core.DataAccess;
using Menu.Core.Entities;
using Telegram.Bot.Types;
using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.Services
{
    internal class ToDoService : IToDoService
    {
        //максимальное количество задач
        public const int MAX_TASKS = 100;
        //миниимальное количество задач
        public const int MIN_TASKS = 1;
        //максимальное количество символов задачи
         public const int MAX_LENGHT_TASK = 100;
        //миниимальное количество символов задачи
        public const int MIN_LENGHT_TASK = 1;
        //Хранилище задач
        private IToDoRepository _itemRepository;

        public ToDoService(IToDoRepository itemRepository)
        {
            _itemRepository = itemRepository;
   
        }
        //Проверка на дубликаты задач
        public async Task<bool> IsDublicate(Guid userId, string name)
        {
            return await _itemRepository.ExistsByName(userId, name);
        }
        //Добавить задачу
        public async Task<ToDoItem> Add(ToDoUser user, string name, DateTime deadLine, ToDoList? list)
        {
            //Проверка на установленное количество задач
            await IsMaxCountTasks(user);

            //Проверка на установленную длинну задачи 
            await IsMaxLenghtTask(name);

            if (await IsDublicate(user.UserId, name))
            {
                throw new ArgumentException($"Задача \"{name}\" у пользователя с Id \"{user.UserId}\" существует.");
            }
            else
            {
                var item = new ToDoItem(user, name, deadLine, list);
                await _itemRepository.Add(item);
                return item;
            }
        }
        //удалить задачу по id
        public async Task Delete(Guid id)
        {
            await _itemRepository.Delete(id);
        }
        //Возвращает ToDoItem для UserId со статусом Active
        public async Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId)
        {
            return await _itemRepository.GetActiveByUserId(userId);            
        }
        //Возвращает ToDoItem для UserId с любым статусом
        public async Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId)
        {
            return await _itemRepository.GetAllByUserId(userId);
        }
        //Отметить задачу "Выполнено"
        public async Task MarkCompleted(Guid id)
        {
            var task = await Get(id);
            if (task is null)
            {
                throw new ArgumentException(nameof(task));
            }
            task.State = ToDoItemState.Completed;
            task.StateChangedAt = DateTime.UtcNow;

            await _itemRepository.Update(task);
        }
        //проверка максим кол-во задач
        public async Task IsMaxCountTasks(ToDoUser user)
        {
            var tasks = await _itemRepository.GetAllByUserId(user.UserId);
            if (tasks.Count >= MAX_TASKS)
            {
                throw new ArgumentException($"Превышено максимальное количество задач равное: {MAX_TASKS}");
            }
            //return Task.CompletedTask;
        }
        //проверка на максим длинну символов задачи
        public async Task IsMaxLenghtTask(string? task)
        {
            if (task?.Length >= MAX_LENGHT_TASK)
            {
                throw new ArgumentException($"Длинна задачи {task?.Length} превышает максимально допустимое значение {MAX_LENGHT_TASK}");
            }
        }
        //Возвращает задачу по id
        public async Task<ToDoItem?> Get(Guid id)
        {
            var item = await _itemRepository.Get(id);
            if (item is not null)
            {
                return item;
            }
            else
            {
                throw new ArgumentException($"Задачи с номером \"{id}\" не существует.");
            }
        }

        public async Task<IReadOnlyList<ToDoItem>> Find(ToDoUser user, string namePrefix)
        {
            if (user is null)
            {
                throw new ArgumentNullException(nameof(user));
            }

            return await _itemRepository.Find(user.UserId,
                                        item => item.Name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase));
        }

        public async Task<IReadOnlyList<ToDoItem>> GetByUserIdAndList(Guid userId, Guid? listId, CancellationToken ct)
        {
            var tasks = await _itemRepository.GetAllByUserId(userId);

            var filtered = listId is null
                ? tasks.Where(t => t.List is null)
                : tasks.Where(t => t.List?.Id == listId.Value);
            return filtered.ToList();
        }
    }
}
