using System;
using System.Collections.Generic;
using System.Text;

namespace Menu.TelegramBot.Dto
{
    public class CallbackDto
    {
        //с помощью него будет определять за какое действие отвечает кнопка
        public string? Action { get; set; } = string.Empty;
        //На вход принимает строку ввида "{action}|{prop1}|{prop2}...". Нужно создать CallbackDto с Action = action.
        //Нужно учесть что в строке может не быть |, тогда всю строку сохраняем в Action.
        public static CallbackDto FromString(string input)
        {
            var parts = input.Split('|');
            return new CallbackDto
            {
                Action = parts[0]
            };
        }
        //переопределить метод. Он должен возвращать Action
        public override string ToString()
        {
            return Action;
        }

    }
}
