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
    public class DeleteListScenario : IScenario
    {
        private const string UserKey = "ToDoUser";
        private const string ListKey = "ToDoList";
        private readonly IUserService _userService;
        private readonly IToDoListService _listService;
        private readonly IToDoService _itemService;
        public DeleteListScenario(IUserService userService, IToDoListService listService, IToDoService itemService)
        {
            _userService = userService ?? throw new ArgumentNullException(nameof(userService));
            _listService = listService ?? throw new ArgumentNullException(nameof(listService));
            _itemService = itemService ?? throw new ArgumentNullException(nameof(itemService));
        }
        //Проверяет, может ли текущий сценарий обрабатывать указанный тип сценария.
        //Используется для определения подходящего обработчика в системе сценариев.
        public bool CanHandle(ScenarioType scenario) => scenario == ScenarioType.DeleteList;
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
                // Сценарий только запущен — показываем списки для удаления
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

                        var lists = await _listService.GetUserLists(user.UserId, ct);
                        if (lists.Count == 0)
                        {
                            await botClient.SendMessage(chat, "У вас нет списков для удаления.", cancellationToken: ct);

                            return ScenarioResult.Completed;
                        }

                        var rows = new List<InlineKeyboardButton[]>();

                        foreach (var list in lists)
                        {
                            rows.Add(new[]
                            {
                                InlineKeyboardButton.WithCallbackData(list.Name, new ToDoListCallbackDto
                                                                                        {
                                                                                            Action = "deletelist",
                                                                                            ToDoListId = list.Id
                                                                                        }.ToString())
                            });
                        }
                        context.Data[UserKey] = user;
                        context.CurrentStep = "Approve";

                        await botClient.SendMessage(chat, "Выберете список для удаления:", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: ct);

                        return ScenarioResult.Transition;
                    }
                // Пользователь выбрал список — просим подтверждение
                case "Approve":
                    {
                        var callback = update.CallbackQuery;

                        if (callback?.Data is null || callback.Message?.Chat is not { } chat)
                        {
                            return ScenarioResult.Transition;
                        }

                        if (!context.Data.TryGetValue(UserKey, out var userObj) || userObj is not ToDoUser user)
                        {
                            await botClient.AnswerCallbackQuery(callback.Id, "Пользователь не найден", cancellationToken: ct);

                            return ScenarioResult.Completed;
                        }

                        var dto = ToDoListCallbackDto.FromString(callback.Data);

                        if (dto.ToDoListId is not Guid listId)
                        {
                            await botClient.AnswerCallbackQuery(callback.Id, "Список не выбран", cancellationToken: ct);

                            return ScenarioResult.Transition;
                        }
                        
                        var list = await _listService.Get(listId, ct);

                        if (list is null || list.User?.UserId != user.UserId)
                        {
                            await botClient.AnswerCallbackQuery(callback.Id, "Список не найден", cancellationToken: ct);

                            await botClient.SendMessage(chat, "Список не найден. Начните заново: /show", cancellationToken: ct);

                            return ScenarioResult.Completed;
                        }

                        context.Data[ListKey] = list;

                        var keyboard = new[]
                        {
                            new[]
                            {
                                InlineKeyboardButton.WithCallbackData("✅Да", "yes"),
                                InlineKeyboardButton.WithCallbackData("❌Нет", "no")
                            }
                        };

                        await botClient.SendMessage(chat, $"Подтверждаете удаление списка {list.Name} и всех его задач", replyMarkup: new InlineKeyboardMarkup(keyboard), cancellationToken: ct);

                        await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

                        context.CurrentStep = "Delete";

                        return ScenarioResult.Transition;
                    }
                // Пользователь нажал Да или Нет
                case "Delete":
                    {
                        var callback = update.CallbackQuery;

                        if (callback?.Data is null ||  callback.Message?.Chat is not { } chat)
                        {
                            return ScenarioResult.Completed;
                        }
                        if (callback.Data == "yes")
                        {
                            if(!context.Data.TryGetValue(UserKey, out var userObj) ||  userObj is not ToDoUser user 
                                ||
                               !context.Data.TryGetValue(ListKey, out var listObj) || listObj is not ToDoList list)
                            {
                                await botClient.SendMessage(chat, "Не удалось восстановить данные. Начните заново: /show", cancellationToken: ct);

                                await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

                                return ScenarioResult.Completed;
                            }

                            var tasks = await _itemService.GetByUserIdAndList(user.UserId, list.Id, ct);

                            foreach (var task in tasks)
                            {
                                await _itemService.Delete(task.Id);
                            }

                            await _listService.Delete(list.Id, ct);

                            await botClient.SendMessage(chat, $"Список \"{list.Name}\" и все его задачи удалены.", cancellationToken: ct);
                        }
                        else if (callback.Data == "no")
                        {
                            await botClient.SendMessage(chat, "Удаление отменено.", cancellationToken: ct);
                        }

                        await botClient.AnswerCallbackQuery(callback.Id, cancellationToken: ct);

                        return ScenarioResult.Completed;
                    }
                default:
                    throw new InvalidOperationException($"Неизвестный шаг сценария: {context.CurrentStep}");

            }
        }
    }
}
