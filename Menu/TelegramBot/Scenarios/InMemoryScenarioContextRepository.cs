using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Scenarios
{
    public class InMemoryScenarioContextRepository : IScenarioContextRepository
    {
        private Dictionary<long, ScenarioContext> _sc = new Dictionary<long, ScenarioContext>();
        //Получить контекст пользователя
        public Task<ScenarioContext?> GetContext(long userId, CancellationToken ct)
        {
            throw new NotImplementedException();
        }
        //Сбросить (очистить) контекст пользователя
        public Task ResetContext(long userId, CancellationToken ct)
        {
            throw new NotImplementedException();
        }
        //Задать контекст пользователя
        public Task SetContext(long userId, ScenarioContext context, CancellationToken ct)
        {
            _sc.Add(userId, context);
            return Task.CompletedTask;
        }
    }
}
