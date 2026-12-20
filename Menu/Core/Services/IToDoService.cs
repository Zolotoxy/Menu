using Menu.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.Services
{
    /// <summary>
    /// Интерфейс работы с задачами
    /// </summary>
    internal interface IToDoService
    {
        //Проверка на одинаковые задачи у пользователя
        Task<bool> IsDublicate (Guid userId, string name);
        //проверка максим кол-во задач
        Task IsMaxCountTasks(ToDoUser user);
        //проверка на максим длинну символов задачи
        Task IsMaxLenghtTask(string? task);
        //Возвращает ToDoItem для UserId с любым статусом
        Task <IReadOnlyList<ToDoItem>> GetAllByUserId(Guid userId);
        //Возвращает ToDoItem для UserId со статусом Active
        Task<IReadOnlyList<ToDoItem>> GetActiveByUserId(Guid userId);
        //Добавить задачу
        Task<ToDoItem> Add(ToDoUser user, string name, DateTime deadline, ToDoList? list);
        //Отметить задачу "Выполнено"
        Task MarkCompleted(Guid id);
        //Удалить задачу
        Task Delete(Guid id);
        //Возвращает задачу по id
        Task<ToDoItem?> Get(Guid id);
        //Возвращает все задачи пользвателя котор начинаются на namePrefix
        Task<IReadOnlyList<ToDoItem>> Find(ToDoUser user, string namePrefix);
        //Возвращает все задачи по UserId и List
        Task<IReadOnlyList<ToDoItem>> GetByUserIdAndList(Guid userId, Guid? listId, CancellationToken ct);
    }
}
