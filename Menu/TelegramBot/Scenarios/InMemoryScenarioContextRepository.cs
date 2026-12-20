using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Scenarios
{
    public class InMemoryScenarioContextRepository : IScenarioContextRepository
    {
        private ConcurrentDictionary<long, ScenarioContext> _contexts = new ConcurrentDictionary<long, ScenarioContext>();
        //Получить контекст пользователя
        public Task<ScenarioContext?> GetContext(long userId, CancellationToken ct)
        {
            _contexts.TryGetValue(userId, out var context);
            return Task.FromResult(context);
        }
        //Сбросить (очистить) контекст пользователя
        public Task ResetContext(long userId, CancellationToken ct)
        {
            _contexts.Remove(userId, out var value);
            return Task.CompletedTask;
        }
        //Задать контекст пользователя
        public Task SetContext(long userId, ScenarioContext context, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(context);

            _contexts[userId] = context;
            return Task.CompletedTask;
        }
    }
}
