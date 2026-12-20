using System;
using System.Collections.Generic;
using System.Data;
using System.Text;

namespace Menu.Core.Entities
{
    /// <summary>
    /// Регистрация задачи
    /// </summary>
    internal class ToDoItem
    {
        public Guid Id { get; set; }
        public ToDoUser User { get; set; }
        public string Name { get; set; }
        public DateTime CreatedAt { get; set; }
        public ToDoItemState State { get; set; }
        public DateTime? StateChangedAt { get; set; }
        public DateTime DeadLine {  get; set; }
        public ToDoList? List { get; set; }
        public ToDoItem(ToDoUser user, string name, DateTime deadLine, ToDoList? list)
        {
            Id = Guid.NewGuid();
            CreatedAt = DateTime.UtcNow;
            State = ToDoItemState.Active;

            User = user;
            Name = name;
            DeadLine = deadLine;
            List = list;
        }
    }
}
