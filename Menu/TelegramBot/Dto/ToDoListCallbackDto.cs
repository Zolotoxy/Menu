using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Dto
{
    public class ToDoListCallbackDto : CallbackDto
    {
        public Guid? ToDoListId { get; set; }
        //На вход принимает строку ввида "{action}|{toDoListId}|{prop2}...". Нужно создать ToDoListCallbackDto с Action = action и ToDoListId = toDoListId.
        public static new ToDoListCallbackDto FromString(string input)
        {
            var parts = input.Split('|');
            Guid? listId = null;
            if (parts.Length > 1 && Guid.TryParse(parts[1], out var parsedId))
            {
                listId = parsedId;
            }

            return new ToDoListCallbackDto
            {
                Action = parts[0],
                ToDoListId = listId
            };
        }
        //переопределить метод.Он должен возвращать $"{base.ToString()}|{ToDoListId}"
        public override string ToString()
        {
            return $"{base.ToString()}|{ToDoListId}";
        }
    }
}
