using Menu.Core.Entities;
using Menu.Core.Services;
using System;
using System.Collections.Generic;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace Menu.TelegramBot.Scenarios
{
    internal class AddTaskScenario : IScenario
    {
        private const string UserKey = "ToDoUser";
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
                        if (!context.Data.TryGetValue(UserKey, out var value) || value is not ToDoUser user)
                        {
                            throw new InvalidOperationException("В контексте сценария нет пользователя.");
                        }

                        string? name = update.Message.Text;

                        await _itemService.Add(user, name);

                        return ScenarioResult.Completed;
                    }
                default:
                    throw new InvalidOperationException($"Неизвестный шаг сценария: {context.CurrentStep}");

            }
        }
    }
}
