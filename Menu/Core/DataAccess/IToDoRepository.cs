using Menu.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.DataAccess
{
    internal interface IToDoRepository
    {
        //Возвращает все задачи ToDoItem для UserId
        Task<IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId);
        //Возвращает ToDoItem для UserId со статусом Active
        Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId);
        //Возвращает задачи пользователя которые удовлетворяют предикату
        Task<IReadOnlyList<ToDoItem>> Find(Guid userId, Func<ToDoItem, bool> predicate);
        //Возвращает задачу по id
        Task<ToDoItem?> Get(Guid id);
        //Добавление задачи 
        Task Add(ToDoItem item);
        //Обносление задачи
        Task Update(ToDoItem? item);
        //удаление задачи
        Task Delete(Guid id);
        //Проверяет есть ли задача с таким именем у пользователя
        Task<bool> ExistsByName(Guid userId, string name);
        //Возвращает количество активных задач у пользователя
        Task<int> CountActive(Guid userId);
        
    }
}
