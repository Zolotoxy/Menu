using Menu.Core.DataAccess;
using Menu.Core.Entities;
using Menu.Core.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace Menu.TelegramBot.Scenarios
{
    public class AddListScenario : IScenario
    {
        private const string UserKey = "ToDoUser";
        private readonly IUserService _userService;
        private readonly IToDoListService _listService;
        public AddListScenario(IUserService userService, IToDoListService listService)
        {
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
            _listService = listService ?? throw new ArgumentNullException(nameof(listService));
        }
        //Проверяет, может ли текущий сценарий обрабатывать указанный тип сценария.
        //Используется для определения подходящего обработчика в системе сценариев.
        public bool CanHandle(ScenarioType scenario) => scenario == ScenarioType.AddList;
        //Обрабатывает входящее сообщение от пользователя в рамках текущего сценария.
        //Включает основную бизнес-логику
        public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient botClient, ScenarioContext context, Update update, CancellationToken ct)
        {
            if (update.Message is null && update.CallbackQuery is null)
            {
                return ScenarioResult.Completed;
            }
            switch (context.CurrentStep)
            {
                //сценарий только начался, пользователь ещё ничего не вводил
                case null:
                    {
                        var chat = update.Message?.Chat ?? update.CallbackQuery?.Message?.Chat;
                        if (chat is null)
                        {
                            return ScenarioResult.Completed;
                        }

                        var user = await _userService.GetUser(context.UserId);
                        if (user is null)
                        {
                            await botClient.SendMessage(chat, "Пользователь не найден. Начните с команды /start.", cancellationToken: ct);

                            return ScenarioResult.Completed;
                        }
                        context.Data[UserKey] = user;

                        await botClient.SendMessage(chat, "Введите название списка:", cancellationToken: ct);

                        context.CurrentStep = "Name";

                        return ScenarioResult.Transition;
                    }
                //бот уже попросил название задачи и ждёт его
                case "Name":
                    {
                        var message = update.Message;
                        var name = message?.Text?.Trim();
                        if (string.IsNullOrWhiteSpace(name))
                        {
                            await botClient.SendMessage(message?.Chat, "Введите название списка:", cancellationToken: ct);
                            return ScenarioResult.Transition;
                        }

                        // Достаём пользователя и название, которые сохранили раньше
                        if (!context.Data.TryGetValue(UserKey, out var userObj) || userObj is not ToDoUser user)
                        {
                            await botClient.SendMessage(message?.Chat, "Не удалось восстановить данные. Начните заново.", cancellationToken: ct);

                            return ScenarioResult.Completed;
                        }
                        var list = await _listService.Add(user, name, ct);

                        await botClient.SendMessage(message?.Chat, $"Список \"{list.Name}\" успешно добавлен.", cancellationToken: ct);

                        return ScenarioResult.Completed;
                    }
                default:
                    throw new InvalidOperationException($"Неизвестный шаг сценария: {context.CurrentStep}");

            }
        }
    }
}
