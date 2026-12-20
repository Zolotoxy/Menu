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
    internal class AddTaskScenario : IScenario
    {
        private const string UserKey = "ToDoUser";
        private const string NameKey = "Name";
        //Хранилище пользователей
        private IUserService _userService;
        //Хранилище задач
        private IToDoService _itemService;
        public AddTaskScenario(IUserService userService, IToDoService itemServices)
        {
            _itemService = itemServices ?? throw new ArgumentNullException(nameof(itemServices));
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
        }
        //Проверяет, может ли текущий сценарий обрабатывать указанный тип сценария.
        //Используется для определения подходящего обработчика в системе сценариев.
        public bool CanHandle(ScenarioType scenario) => scenario == ScenarioType.AddTask;

        //Обрабатывает входящее сообщение от пользователя в рамках текущего сценария.
        //Включает основную бизнес-логику
        public async Task<ScenarioResult> HandleMessageAsync(ITelegramBotClient botClient, ScenarioContext context, Update update, CancellationToken ct)
        {
            if (update.Message is null)
            {
                return ScenarioResult.Completed;
            }
            switch (context.CurrentStep)
            {
                //сценарий только начался, пользователь ещё ничего не вводил
                case null:
                    {
                        var user = await _userService.GetUser(context.UserId);
                        if (user is null)
                        {
                            await botClient.SendMessage(update.Message.Chat, "Пользователь не найден. Начните с команды /start.");
                            return ScenarioResult.Completed;
                        }
                        context.Data[UserKey] = user;
                        await botClient.SendMessage(update.Message.Chat, "Введите название задачи:");

                        context.CurrentStep = "Name";

                        return ScenarioResult.Transition;
                    }
                //бот уже попросил название задачи и ждёт его
                case "Name":
                    {
                        var name = update.Message?.Text?.Trim();

                        if (string.IsNullOrWhiteSpace(name))
                        {
                            await botClient.SendMessage(update.Message.Chat, "Введите название задачи:");
                            return ScenarioResult.Transition;
                        }

                        context.Data[NameKey] = name;
                        context.CurrentStep = "Deadline";

                        await botClient.SendMessage(update.Message.Chat, "Введите дату дедлайна в формате dd.MM.yyyy:");

                        return ScenarioResult.Transition;
                    }
                case "Deadline":
                    {
                        var text = update.Message?.Text?.Trim();
                        if (!DateTime.TryParseExact(text, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadLine))
                        {
                            await botClient.SendMessage(update.Message.Chat,"Неверный формат даты. Введите дату в формате dd.MM.yyyy:");

                            return ScenarioResult.Transition;
                        }
                        // Достаём пользователя и название, которые сохранили раньше
                        if (!context.Data.TryGetValue(UserKey, out var userObj) || userObj is not ToDoUser user ||
                            !context.Data.TryGetValue(NameKey, out var nameObj) || nameObj is not string name)
                        {
                            await botClient.SendMessage(update.Message.Chat, "Не удалось восстановить данные задачи. Начните заново: /addtask");

                            return ScenarioResult.Completed;
                        }

                        await _itemService.Add(user, name, deadLine, list);
                        await botClient.SendMessage(update.Message.Chat, $"Задача \"{name}\" добавлена. Дедлайн: {deadLine:dd.MM.yyyy}");

                        return ScenarioResult.Completed;
                    }
                default:
                    throw new InvalidOperationException($"Неизвестный шаг сценария: {context.CurrentStep}");

            }
        }
    }
}
