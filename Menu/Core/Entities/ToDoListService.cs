using Menu.Core.DataAccess;
using Menu.Core.Services;
using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.Core.Entities
{
    public class ToDoListService : IToDoListService
    {
        private const int MAX_LENGHT_NAME = 10;
        private readonly IToDoListRepository _listRepository;
        public ToDoListService(IToDoListRepository listRepository)
        {
            ArgumentNullException.ThrowIfNull(listRepository);
            _listRepository = listRepository;
        }
        public async Task<ToDoList> Add(ToDoUser user, string name, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArithmeticException("Название списка не может быть пустым.");
            }

            name = name.Trim();
            if (name.Length > MAX_LENGHT_NAME)
            {
                throw new ArgumentException("Название списка не может быть длиннее 10 символов.");
            }

            if (await _listRepository.ExistsByName(user.UserId, name, ct))
            {
                throw new ArgumentException("Список с таким названием уже существует.");
            }

            var list = new ToDoList
            {
                Id = Guid.NewGuid(),
                Name = name,
                User = user,
                CreatedAt = DateTime.Now
            };

            await _listRepository.Add(list, ct);
            return list;
        }

        public Task Delete(Guid id, CancellationToken ct)
        {
            return _listRepository.Delete(id, ct);
        }

        public Task<ToDoList?> Get(Guid id, CancellationToken ct)
        {
            return _listRepository.Get(id, ct);
        }

        public Task<IReadOnlyList<ToDoList>> GetUserLists(Guid userId, CancellationToken ct)
        {
            return _listRepository.GetByUserId(userId, ct);
        }
    }
}
