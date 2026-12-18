using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Scenarios
{
    public enum ScenarioResult
    {
        Transition, //Переход к следующему шагу. Сообщение обработано, но сценарий еще не завершен
        Completed //Сценарий завершен
    }
}
