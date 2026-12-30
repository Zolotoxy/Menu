using Menu.Core.Entities;
using Menu.Core.Services;
using Menu.TelegramBot.Dto;
using Menu.TelegramBot.Scenarios;
using System;
using System.Collections.Generic;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;
using static System.Console;


namespace Menu.TelegramBot
{

    internal class UpdateHandler : IUpdateHandler
    {
        //флаг старта программы
        private bool _start = true;
        //отображение команд без авторизации
        const string NOT_NAME = "Введите пожалуйста команду из списка ниже: \n/start\n/help\n/info\n/exit\n";
        //отображение команд после авторизации
        const string IS_NAME = "введите пожалуйста команду из списка ниже: \n/start\n/help\n/info\n/exit\n/addtask\n/show\n/removetask\n/completetask\n/report\n/find";
        //Хранилище пользователей
        private IUserService _userService;
        //Хранилище задач
        private IToDoService _itemService;
        //
        private IToDoListService _listService;
        private readonly CancellationTokenSource _cts;
        //Статистика пользователя по задачам
        private IToDoReportService _reportService;
        //_cmd[0] -команда, _cmd[1] -аргумент
        private string[]? _cmd;
        //Логика работы сценариев
        private IEnumerable<IScenario> _scenarios;
        //Репозиторий, отвечает за доступ к контекстам пользователей
        private IScenarioContextRepository _contextRepository;

        //Конструктор
        public UpdateHandler(IUserService userService, IToDoService itemService, IToDoReportService reportService, IToDoListService listService,
                            IEnumerable<IScenario> scenarios, IScenarioContextRepository contextRepository, CancellationTokenSource cts)
        {
            _userService = userService;
            _itemService = itemService;
            _reportService = reportService;
            _listService = listService;
            _scenarios = scenarios;
            _contextRepository = contextRepository;
            _cts = cts;
        }
        public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {
            //Выбирает метод в зависимости от того что пришло с Telegram (сообщение или нажатие кнопки на клавиатуре inline) или метод по умолчанию
            await (update switch
            {
                { Message: { } message } => OnMessage(botClient, update, message, ct),
                { CallbackQuery: { } callbackQuery } => OnCallbackQuery(botClient, update, callbackQuery, ct),
                //метод по умолчанию
                _ => OnUnknown(update)
            });
        }
        //метод по умолчанию
        private Task OnUnknown(Update update)
        {
            return Task.CompletedTask;
        }
        /// <summary>
        /// Обработка нажития кнопок клавиатуры inline
        /// </summary>
        private async Task OnCallbackQuery(ITelegramBotClient botClient, Update update, CallbackQuery callbackQuery, CancellationToken ct)
        {

            if (string.IsNullOrWhiteSpace(callbackQuery.Data))
            {
                //нажатие кнопки обработано, и перестаёт крутиться индикатор загрузки на кнопке.
                await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: ct);
                return;
            }
            //проверка пользователя
            var user = await _userService.GetUser(callbackQuery.From.Id);

            if (user is null)
            {
                //нажатие кнопки обработано, и вывод текста
                await botClient.AnswerCallbackQuery(callbackQuery.Id, "Сначала выполните команду /start", cancellationToken: ct);
                return;
            }
            // Если у пользователя запущен сценарий — передаём CallbackQuery в него
            var context = await _contextRepository.GetContext(callbackQuery.From.Id, ct);

            if (context is not null)
            {
                var chat = callbackQuery.Message?.Chat;

                await ProcessScenario(botClient, context, update, ct);

                var currentContext = await _contextRepository.GetContext(callbackQuery.From.Id, ct);

                if (currentContext is null && chat is not null)
                {
                    //Сценарий завершился - возвращаем обычу клавиатуру
                    await SendMainKeyboardAsync(botClient, chat, callbackQuery.From.Id, ct);
                }

                return;
            }
            var dto = CallbackDto.FromString(callbackQuery.Data);

            switch (dto.Action)
            {
                case "show":
                    await ShowTasksByListAsync(botClient, callbackQuery, user, ct);
                    break;

                case "addlist":
                    {
                        Console.WriteLine("=== case addlist ===");
                        var chat = callbackQuery.Message?.Chat;
                        if (chat is null)
                        {
                            break;
                        }
                        var addListContext = new ScenarioContext(ScenarioType.AddList)
                        {
                            UserId = callbackQuery.From.Id
                        };
                        await ProcessScenario(botClient, addListContext, update, ct);

                        var currentContext = await _contextRepository.GetContext(callbackQuery.From.Id, ct);

                        if (currentContext is not null)
                        {
                            //Сценарий идёт - показывает клавиатуру cancel
                            await SendCancelKeyboardAsync(botClient, chat, ct);
                        }
                        else
                        {
                            //Сценарий завершился - возвращаем обычу клавиатуру
                            await SendMainKeyboardAsync(botClient, chat, callbackQuery.From.Id, ct);
                        }
                        break;
                    }
                case "deletelist":
                    {
                        var chat = callbackQuery.Message?.Chat;
                        if (chat is null)
                        {
                            break;
                        }
                        var deleteListContext = new ScenarioContext(ScenarioType.DeleteList)
                        {
                            UserId = callbackQuery.From.Id
                        };
                        await ProcessScenario(botClient, deleteListContext, update, ct);

                        var currentContext = await _contextRepository.GetContext(callbackQuery.From.Id, ct);

                        if (currentContext is not null)
                        {
                            //Сценарий идёт - показывает клавиатуру cancel
                            await SendCancelKeyboardAsync(botClient, chat, ct);
                        }
                        else
                        {
                            //Сценарий завершился - возвращаем обычу клавиатуру
                            await SendMainKeyboardAsync(botClient, chat, callbackQuery.From.Id, ct);
                        }
                        break;
                    }
            }

            //нажатие кнопки обработано, и перестаёт крутиться индикатор загрузки на кнопке.
            await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: ct);
        }
        /// <summary>
        /// Обработка команды Show кнопки клавиатуры inline
        /// </summary>
        private async Task ShowTasksByListAsync(ITelegramBotClient botClient, CallbackQuery callbackQuery, ToDoUser user, CancellationToken ct)
        {
            var chat = callbackQuery.Message?.Chat;
            if (chat is null)
            {
                return;
            }

            var dto = ToDoListCallbackDto.FromString(callbackQuery.Data!);

            var tasks = await _itemService.GetByUserIdAndList(
                user.UserId,
                dto.ToDoListId,
                ct);

            var activeTasks = tasks
                .Where(t => t.State == ToDoItemState.Active)
                .ToList();

            if (activeTasks.Count == 0)
            {
                await botClient.SendMessage(
                    chat,
                    "Активных задач нет",
                    cancellationToken: ct);
                return;
            }

            await botClient.SendMessage(
                chat,
                "Список активных задач:",
                cancellationToken: ct);

            var j = 1;

            foreach (var task in activeTasks)
            {
                await botClient.SendMessage(
                    chat,
                    $"{j}. {task.Name} - {task.CreatedAt} - '{task.Id}'",
                    cancellationToken: ct);

                j++;
            }
        }
        /// <summary>
        /// Обработка сообщения пришедшего с Telegram
        /// </summary>
        private async Task OnMessage(ITelegramBotClient botClient, Update update, Message message, CancellationToken ct)
        {

            if (message is null || message.From is null)
            {
                return;
            }

            var text = message.Text?.Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            try
            {
                if (_start)
                {

                    await botClient.SendMessage(update.Message?.Chat, "Здравтсвуйте! " + NOT_NAME);
                    _start = false;
                }

                var userId = message.From.Id;
                var context = await _contextRepository.GetContext(userId, ct);

                if (context is not null)
                {
                    //Если зашли в сценарий отслеживаем команду cancel
                    var command = text.Split(" ", 2)[0];
                    if (command.Equals("/cancel", StringComparison.OrdinalIgnoreCase))
                    {
                        await ExecuteCancelTasksCommand(botClient, update, ct);
                        return;
                    }

                    await ProcessScenario(botClient, context, update, ct);

                    // Если контекста больше нет — сценарий завершился, возвращаем главную клавиатуру.
                    var contextAfter = await _contextRepository.GetContext(userId, ct);
                    if (contextAfter is null)
                    {
                        await SendMainKeyboardAsync(botClient, message.Chat, userId, ct);
                    }

                    return;
                }
                await ExecuteCommand(botClient, update, ct);
            }

            catch (ArgumentException ex)
            {
                await botClient.SendMessage(update.Message?.Chat, ex.Message);
            }
        }
        /// <summary>
        /// Обработка комманд
        /// </summary>
        public async Task ExecuteCommand(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {

            var input = update.Message?.Text;

            //проверяем
            ValidateString(input);
            //разбитие строки на команду и аргумент, _cmd[0] -команда, _cmd[1] -аргумент
            _cmd = input!.Trim().Split(" ", 2);

            //авторизоваться
            switch (_cmd[0].ToLower())
            {
                //авторизация пользователя
                case "/start":
                    await ExecuteStartCommand(botClient, update);
                    break;

                //получить инструкцию как пользоваться программой
                case "/help":

                    await ExecuteHelpCommand(botClient, update, ct);
                    break;
                //получить информацию о программе
                case "/info":

                    await ExecuteInfoCommand(botClient, update);
                    break;
                //добавить задачи в список
                case "/addtask":

                    await ExecuteAddTaskCommand(botClient, update, ct);
                    return;
                //показать задачи из списка
                case "/show":

                    await ExecuteShowCommand(botClient, update, ct);
                    break;
                //удалить задачу из списка
                case "/removetask":

                    await ExecuteRemovetaskCommand(botClient, update);
                    break;
                //Найти задачу по Id
                case "/completetask":

                    await ExecuteCompletetaskCommand(botClient, update);
                    break;
                //Статистика по задачам
                case "/report":

                    await ExecuteReportTasksCommand(botClient, update);
                    break;
                //Показывает все задачи по предикату или имени
                case "/find":

                    await ExecuteFindTasksCommand(botClient, update);
                    break;
                //выход пользователя из программы
                case "/exit":

                    await botClient.SendMessage(update.Message?.Chat, "Завершаю работу. До встречи!", cancellationToken: ct);
                    _cts.Cancel();
                    return;
                //Завершить сценарий
                case "/cancel":
                    await ExecuteCancelTasksCommand(botClient, update, ct);
                    return;
                //если ввёл неправильно команду
                default:

                    await botClient.SendMessage(update.Message?.Chat, "Извините, но такой команды \"" + input + "\" не существует!");
                    break;
            }

            await botClient.SendMessage(update.Message?.Chat, "Для дальнейшей работы введите команду.");

        }
        /// <summary>
        /// Отображение главной клавиатуры
        /// </summary>
        private async Task SendMainKeyboardAsync(ITelegramBotClient botClient, Chat chat, long userId, CancellationToken ct)
        {
            var user = await _userService.GetUser(userId);

            ReplyKeyboardMarkup keyboard;
            //отображение комманд 
            if (user is null)
            {
                keyboard = new ReplyKeyboardMarkup( new[]
                {
                    new KeyboardButton[] {"/start"}
                    })
                {
                    ResizeKeyboard = true
                };
            }
            else
            {
                keyboard = new ReplyKeyboardMarkup( new[]
                {
                    new KeyboardButton[] {"/addtask"},
                    new KeyboardButton[] {"/show", "/report"}
                })
                {
                    ResizeKeyboard = true
                };
            }
            await botClient.SendMessage(chat, "Выберете команду:", replyMarkup: keyboard, cancellationToken: ct);
        }
        /// <summary>
        /// Отображение клавиатуры "Cancel" в ходе выполнения сценария
        /// </summary>
        private async Task SendCancelKeyboardAsync(ITelegramBotClient botClient, Chat chat, CancellationToken ct)
        {
            var keyboard = new ReplyKeyboardMarkup(new[]
            {
                new KeyboardButton[] { "/cancel" }
                })
            {
                ResizeKeyboard = true
            };

            await botClient.SendMessage(chat,
                "Для отмены сценария нажмите /cancel",
                replyMarkup: keyboard,
                cancellationToken: ct);
        }
        /// <summary>
        /// Проверяем что строка не null не пустая
        /// </summary>
        public void ValidateString(string? str)
        {
            if (String.IsNullOrWhiteSpace(str))
            {
                throw new ArgumentException("Некорректно введёно поле, пожалуйста попробуйте ещё раз.");
            }
        }
        /// <summary>
        /// Выполнение команды Start
        /// </summary>
        public async Task ExecuteStartCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            if (user is null)
            {
                user = await _userService.RegisterUser(update.Message.From.Id, update.Message.From.Username);
            }
            await botClient.SendMessage(update.Message?.Chat, $"\nДобро пожаловать {user.TelegramUserName} !\nУважаемый  {user.TelegramUserName} ," + IS_NAME);

        }
        /// <summary>
        /// Выполнение команды Help
        /// </summary>
        public async Task ExecuteHelpCommand(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            var name = user?.TelegramUserName ?? "Пользователь,";

            await botClient.SendMessage(update.Message?.Chat,
                $"{name}, вот список команд:\n\n" +
                "/start — регистрация и авторизация пользователя.\n" +
                "/help — показать список доступных команд.\n" +
                "/info — информация о программе.\n" +
                "/addtask — добавить задачу: ввести название, срок выполнения и выбрать список.\n" +
                "/show — показать активные задачи по выбранному списку. Также позволяет добавить или удалить список.\n" +
                "/removetask \"Id задачи\" — удалить задачу по её Id.\n" +
                "/completetask \"Id задачи\" — отметить задачу как выполненную.\n" +
                "/report — показать статистику по задачам.\n" +
                "/find \"Имя\" — найти задачи по имени.\n" +
                "/cancel — отменить текущий сценарий.\n" +
                "/exit — завершить работу.\n",
                cancellationToken: ct);
        }
        /// <summary>
        /// Выполнение команды Info
        /// </summary>
        public async Task ExecuteInfoCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            var name = user?.TelegramUserName ?? "Пользователь,";
            await botClient.SendMessage(update.Message?.Chat, name + " Версия ПО: 1.6.5; Дата создания: 10.10.2026г.\n");
        }
        /// <summary>
        /// Выполнение команды Addtask
        /// </summary>
        public async Task ExecuteAddTaskCommand(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {
            var message = update.Message;
            if (message?.From is null)
            {
                return;
            }
            var context = new ScenarioContext(ScenarioType.AddTask)
            {
                UserId = message.From.Id
            };

            await ProcessScenario(botClient, context, update, ct);

            var currentContext = await _contextRepository.GetContext(message.From.Id, ct);

            if (currentContext is not null)
            {
                //Сценарий идёт - показывает клавиатуру cancel
                await SendCancelKeyboardAsync(botClient, message.Chat, ct);
            }
            else
            {
                //Сценарий завершился - возвращаем обычу клавиатуру
                await SendMainKeyboardAsync(botClient, message.Chat, message.From.Id, ct);
            }
        }
        /// <summary>
        /// Выполнение команды Removetask
        /// </summary>
        public async Task ExecuteRemovetaskCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            //Проверка пользователя
            if (user is not null)
            {
                if (_cmd.Length >= 2)
                {
                    var tasks = await _itemService.GetAllByUserId(user.UserId);
                    //Проверка на наличие задач
                    if (tasks.Any())
                    {
                        if (!Guid.TryParse(_cmd?[1], out Guid id))
                        {
                            await botClient.SendMessage(update.Message?.Chat, $"Некорректный Id {_cmd?[1]}.");
                        }
                        else
                        {
                            //Удаление задачи с нужным id
                            await _itemService.Delete(id);
                            await botClient.SendMessage(update.Message?.Chat, $"Задача удалена.");
                        }
                    }
                    else
                    {
                        await botClient.SendMessage(update.Message?.Chat, "Вам нечего удалить, ваш список задач пуст!");
                    }
                }
                else
                {
                    await botClient.SendMessage(update.Message?.Chat, "Вы не ввели Id задачи. Повторите снова.");
                }
            }
            else
            {
                await botClient.SendMessage(update.Message?.Chat, "Вы не авторизовались, выполните сначала команду /start и повторите снова");
            }
        }
        /// <summary>
        /// Отображение задач со статусом "Актив"
        /// </summary>
        public async Task ExecuteShowCommand(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {
            var message = update.Message;
            if (message?.From is null)
            {
                return;
            }

            var user = await _userService.GetUser(update.Message.From.Id);
            //Проверка пользователя
            if (user is null)
            {
                await botClient.SendMessage(message.Chat, "Вы не авторизовались, выполните сначала команду /start и повторите снова", cancellationToken: ct);
                return;
            }

            var lists = await _listService.GetUserLists(user.UserId, ct);

            var rows = new List<InlineKeyboardButton[]>
            {
                new[]
                {
                    InlineKeyboardButton.WithCallbackData("📌Без списка", new ToDoListCallbackDto
                                                                                {
                                                                                    Action = "show",
                                                                                    ToDoListId = null
                                                                                }.ToString())
                }
            };
            foreach (var list in lists)
            {
                rows.Add(new[]
                {
                    InlineKeyboardButton.WithCallbackData(list.Name, new ToDoListCallbackDto
                                                                            {
                                                                                Action = "show",
                                                                                ToDoListId = list.Id
                                                                            }.ToString())
                });
            }
            rows.Add(new[]
            {
                InlineKeyboardButton.WithCallbackData("🆕Добавить", "addlist"),
                InlineKeyboardButton.WithCallbackData("❌Удалить", "deletelist")
            });

            await botClient.SendMessage(message.Chat, "Выберите список", replyMarkup: new InlineKeyboardMarkup(rows), cancellationToken: ct);
        }
        /// <summary>
        /// Найти задачу по ID
        /// </summary>
        public async Task ExecuteCompletetaskCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            //Проверка пользователя
            if (user is not null)
            {
                if (_cmd.Length >= 2)
                {
                    if (!Guid.TryParse(_cmd?[1], out Guid id))
                    {
                        //throw new ArgumentException($"Некорректный Id {_cmd?[1]}.");
                        await botClient.SendMessage(update.Message?.Chat, $"Некорректный Id {_cmd?[1]}.");
                    }
                    else
                    {
                        //Изменение статуса задачи на "Завершённая"
                        await _itemService.MarkCompleted(id);
                        await botClient.SendMessage(update.Message?.Chat, $"Задаче {_cmd?[1]}, присвоен статус \"Выполненная\".");
                    }
                }
                else
                {
                    await botClient.SendMessage(update.Message?.Chat, "Вы не ввели Id задачи. Повторите снова.");
                }
            }
            else
            {
                await botClient.SendMessage(update.Message?.Chat, "Вы не авторизовались, выполните сначала команду /start и повторите снова");
            }

        }
        /// <summary>
        /// Показать статистику по задачам
        /// </summary>
        public async Task ExecuteReportTasksCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            //Проверка пользователя
            if (user is not null)
            {
                var (total, completed, active, generatedAt) = await _reportService.GetUserStats(user.UserId);

                await botClient.SendMessage(update.Message?.Chat, $"Статистика по задачам на {generatedAt}. Всего: {total}; Завершённых: {completed}; Активных: {active};");
            }
            else
            {
                await botClient.SendMessage(update.Message?.Chat, "Вы не авторизовались, выполните сначала команду /start и повторите снова");
            }
        }
        /// <summary>
        /// Показывает все задачи по предикату или имени
        /// </summary>
        public async Task ExecuteFindTasksCommand(ITelegramBotClient botClient, Update update)
        {
            var user = await _userService.GetUser(update.Message.From.Id);
            //Проверка пользователя
            if (user is not null)
            {
                if (_cmd.Length >= 2)
                {
                    var tasks = await _itemService.Find(user, _cmd[1]);
                    if (tasks.Any())
                    {
                        var j = 1;
                        foreach (var t in tasks)
                        {
                            await botClient.SendMessage(update.Message?.Chat, $"{j}. ({t.State}) {t.Name} - {t.CreatedAt} - {t.Id}");
                            j++;
                        }
                    }
                    else
                    {
                        await botClient.SendMessage(update.Message?.Chat, "Ваш список задач пуст! Добавте задачи и повторите снова.");
                    }
                }
                else
                {
                    await botClient.SendMessage(update.Message?.Chat, "Вы не ввели prefix сортировки задачи. Повторите снова.");
                }
            }
            else
            {
                await botClient.SendMessage(update.Message?.Chat, "Вы не авторизовались, выполните сначала команду /start и повторите снова");
            }

        }
        /// <summary>
        /// Обработка команды "Cancel" в ходе выполнения сценария
        /// </summary>
        public async Task ExecuteCancelTasksCommand(ITelegramBotClient botClient, Update update, CancellationToken ct)
        {
            var message = update.Message;
            if (message is null || message.From is null)
            {
                return;
            }

            var userId = update.Message.From.Id;
            var context = await _contextRepository.GetContext(userId, ct);

            if (context is null)
            {
                await botClient.SendMessage(message.Chat, "Нет активного сценария", cancellationToken: ct);
            }
            else
            {
                await _contextRepository.ResetContext(userId, ct);
                await botClient.SendMessage(message.Chat, "Сценарий отменён.", cancellationToken: ct);
            }
            await SendMainKeyboardAsync(botClient, message.Chat, userId, ct);
        }
        public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
        {
            Console.WriteLine($"HandleError: {exception})");
            return Task.CompletedTask;
        }
        /// <summary>
        ///Получить текущий сценарий
        /// </summary>
        private IScenario GetScenario(ScenarioType scenario)
        {
            var result = _scenarios.FirstOrDefault(s => s.CanHandle(scenario));
            return result ?? throw new InvalidOperationException($"Сценарий {scenario} не найден.");
        }
        /// <summary>
        ///Запуск обработки текущего сценария
        /// </summary>
        private async Task ProcessScenario(ITelegramBotClient botClient, ScenarioContext context, Update update, CancellationToken ct)
        {
            var scenario = GetScenario(context.CurrentScenario);
            var result = await scenario.HandleMessageAsync(botClient, context, update, ct);
            if (result == ScenarioResult.Completed)
            {
                await _contextRepository.ResetContext(context.UserId, ct);
            }
            else
            {
                await _contextRepository.SetContext(context.UserId, context, ct);
            }
        }
    }
}
