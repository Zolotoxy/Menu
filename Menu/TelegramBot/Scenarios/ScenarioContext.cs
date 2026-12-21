using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;

namespace Menu.TelegramBot.Scenarios
{
    public class ScenarioContext
    {
        //Id пользователя в Telegram
        public long UserId { get; set; }
        public ScenarioType CurrentScenario { get; set; }
        //Текущий шаг сценария
        public string? CurrentStep { get; set; }
        //Дополнительная информация, необходимая для работы сценария
        public Dictionary<string, object> Data { get; set; }
        public ScenarioContext(ScenarioType scenario)
        {
            CurrentScenario = scenario;
            Data = new Dictionary<string, object>();
        }
    }
}
