using Menu.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.DataAccess
{
    internal interface IToDoRepository
    {
        //Возвращает все задачи ToDoItem для UserId
        public Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId);
        //Возвращает ToDoItem для UserId со статусом Active
        public Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId);
        //Возвращает задачи пользователя которые удовлетворяют предикату
        public Task<IReadOnlyList<ToDoItem>> Find(Guid userId, Func<ToDoItem, bool> predicate);
        //Возвращает задачу по id
        public Task<ToDoItem?> Get(Guid id);
        //Добавление задачи 
        public Task Add(ToDoItem item);
        //Обносление задачи
        public Task Update(ToDoItem? item);
        //удаление задачи
        public Task Delete(Guid id);
        //Проверяет есть ли задача с таким именем у пользователя
        public Task<bool> ExistsByName(Guid userId, string name);
        //Возвращает количество активных задач у пользователя
        public Task<int> CountActive(Guid userId);
        
    }
}
