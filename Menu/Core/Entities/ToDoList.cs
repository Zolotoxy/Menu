using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.Entities
{
    internal class ToDoList
    {
        public Guid Id {  get; set; }
        public string? Name { get; set; }
        public ToDoUser? User { get; set; }
        public DateTime? CreatedAt { get; set; }
    }
}
