using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Scenarios
{
    public class InMemoryScenarioContextRepository : IScenarioContextRepository
    {
        private Dictionary<long, ScenarioContext> _contexts = new Dictionary<long, ScenarioContext>();
        //Получить контекст пользователя
        public Task<ScenarioContext?> GetContext(long userId, CancellationToken ct)
        {
            _contexts.TryGetValue(userId, out var context);
            return Task.FromResult(context);
        }
        //Сбросить (очистить) контекст пользователя
        public Task ResetContext(long userId, CancellationToken ct)
        {
            _contexts.Remove(userId);
            return Task.CompletedTask;
        }
        //Задать контекст пользователя
        public Task SetContext(long userId, ScenarioContext context, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(context);

            _contexts.Add(userId, context);
            return Task.CompletedTask;
        }
    }
}
