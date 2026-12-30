using Menu.Core.Entities;
using Menu.Core.Services;
using Menu.TelegramBot.Dto;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace Menu.TelegramBot.Scenarios
{
    internal class AddTaskScenario : IScenario
    {
        private const string NameKey = "Name";
        private const string UserKey = "ToDoUser";
        private const string DeadlineKey = "Deadline";

        //Хранилище пользователей
        private IUserService _userService;
        //Хранилище задач
        private IToDoService _itemService;
        private IToDoListService _listService;

        public AddTaskScenario(IUserService userService, IToDoService itemServices, IToDoListService listService)
        {
            _itemService = itemServices ?? throw new ArgumentNullException(nameof(itemServices));
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
            _listService = listService ?? throw new ArgumentNullException(nameof(listService));
        }
        //Проверяет, может ли текущий сценарий обрабатывать указанный тип сценария.
        //Используется для определения подходящего обработчика в системе сценариев.
        public bool CanHandle(ScenarioType scenario) => scenario == ScenarioType.AddTask;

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
                        var message = update.Message;
                        if (message is null)
                        {
                            return ScenarioResult.Completed;
                        }

                        var user = await _userService.GetUser(context.UserId);
                        if (user is null)
                        {
                            await botClient.SendMessage(message.Chat, "Пользователь не найден. Начните с команды /start.");
                            return ScenarioResult.Completed;
                        }
                        context.Data[UserKey] = user;
                        context.CurrentStep = "Name";

                        await botClient.SendMessage(message.Chat, "Введите название задачи:");

                        return ScenarioResult.Transition;
                    }
                //бот уже попросил название задачи и ждёт его
                case "Name":
                    {
                        var message = update.Message;
                        if (message is null)
                        {
                            return ScenarioResult.Transition;
                        }

                        var name = message?.Text?.Trim();

                        if (string.IsNullOrWhiteSpace(name))
                        {
                            await botClient.SendMessage(message?.Chat, "Введите название задачи:");
                            return ScenarioResult.Transition;
                        }

                        context.Data[NameKey] = name;
                        context.CurrentStep = "Deadline";

                        await botClient.SendMessage(message?.Chat, "Введите дату дедлайна в формате dd.MM.yyyy:");

                        return ScenarioResult.Transition;
                    }
                case "Deadline":
                    {
                        var message = update.Message;
                        if (message is null)
                        {
                            return ScenarioResult.Transition;
                        }

                        var text = message?.Text?.Trim();
                        if (!DateTime.TryParseExact(text, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var deadLine))
                        {
                            await botClient.SendMessage(message?.Chat,"Неверный формат даты. Введите дату в формате dd.MM.yyyy:");

                            return ScenarioResult.Transition;
                        }
                        // Достаём пользователя и название, которые сохранили раньше
                        if (!context.Data.TryGetValue(UserKey, out var userObj) || userObj is not ToDoUser user ||
                            !context.Data.TryGetValue(NameKey, out var nameObj) || nameObj is not string name)
                        {
                            await botClient.SendMessage(message?.Chat, "Не удалось восстановить данные задачи. Начните заново: /addtask");

                            return ScenarioResult.Completed;
                        }
                        //list
                        //await _itemService.Add(user, name, deadLine, null);
                        //await botClient.SendMessage(message?.Chat, $"Задача \"{name}\" добавлена. Дедлайн: {deadLine:dd.MM.yyyy}");

                        context.Data[DeadlineKey] = deadLine;

                        var lists = await _listService.GetUserLists(user.UserId, ct);

                        var rows = new List<InlineKeyboardButton[]>
                        {
                            new[]
                            {
                                InlineKeyboardButton.WithCallbackData(
                                    "📌Без списка",
                                    new ToDoListCallbackDto
                                    {
                                        Action = "list",
                                        ToDoListId = null
                                    }.ToString())
                            }
                        };

                        foreach (var list in lists)
                        {
                            rows.Add(new[]
                            {
                                InlineKeyboardButton.WithCallbackData(
                                    list.Name,
                                    new ToDoListCallbackDto
                                    {
                                        Action = "list",
                                        ToDoListId = list.Id
                                    }.ToString())
                            });
                        }
                        context.CurrentStep = "List";

                        await botClient.SendMessage(message.Chat, "Выберите список:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: ct);

                        return ScenarioResult.Transition;
                    }
                case "List":
                    {
                        var callback = update.CallbackQuery;

                        if (callback?.Data is null ||  callback.Message?.Chat is not { } chat)
                        {
                            return ScenarioResult.Transition;
                        }

                        var dto = ToDoListCallbackDto.FromString(callback.Data);

                        if (dto.Action != "list")
                        {
                            await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);
                            return ScenarioResult.Transition;
                        }

                        if (!context.Data.TryGetValue(UserKey, out var userObj) || userObj is not ToDoUser user ||
                            !context.Data.TryGetValue(NameKey, out var nameObj) || nameObj is not string name ||
                            !context.Data.TryGetValue(DeadlineKey, out var deadlineObj) || deadlineObj is not DateTime deadline)
                        {
                            await botClient.SendMessage(chat, "Не удалось восстановить данные задачи. Начните заново: /addtask", cancellationToken: ct);

                            await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);
                            return ScenarioResult.Completed;
                        }

                        ToDoList? list = null;

                        if (dto.ToDoListId is Guid listId)
                        {
                            list = await _listService.Get(listId, ct);

                            if (list is null || list.User?.UserId != user.UserId)
                            {
                                await botClient.SendMessage(chat, "Список не найден. Начните заново: /addtask", cancellationToken: ct);

                                await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);
                                return ScenarioResult.Completed;
                            }
                        }

                        await _itemService.Add(user, name, deadline, list);

                        var successText = list is null
                            ? $"Задача \"{name}\" успешно добавлена!"
                            : $"Задача \"{name}\" успешно добавлена в список {list.Name}!";

                        await botClient.SendMessage(chat, successText, cancellationToken: ct);
                        await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

                        return ScenarioResult.Completed;
                    }
                default:
                    throw new InvalidOperationException($"Неизвестный шаг сценария: {context.CurrentStep}");

            }
        }

    }
}
