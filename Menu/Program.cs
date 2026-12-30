using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using static System.Console;
using Telegram.Bot;
using Telegram.Bot.Types;
using Menu.Infrastructure.DataAccess;
using Menu.Core.Services;
using Menu.TelegramBot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types.Enums;
using Menu.TelegramBot.Scenarios;
using Menu.Core.Entities;

namespace Menu
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            //получение токена из переменных среды
            var token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN", EnvironmentVariableTarget.User);
            if (string.IsNullOrEmpty(token))
            {
                Console.WriteLine("Нету токена.");
                return;
            }

            using var cts = new CancellationTokenSource();

            var botClient = new TelegramBotClient(new TelegramBotClientOptions(token));
            var receiverOptions = new ReceiverOptions
            {
                AllowedUpdates = new[]
                {
                    UpdateType.Message,
                    UpdateType.CallbackQuery

                },
                DropPendingUpdates = true
            };
            //Получение списка команд
            var commands = GetCommand();
            //отображение списка меню в телеграмме
            await botClient.SetMyCommands(commands, cancellationToken: cts.Token);

            //Формирование пути сохранения
            string todoFolder = Path.Combine(AppContext.BaseDirectory, "data", "todos");
            string userFolder = Path.Combine(AppContext.BaseDirectory, "data", "user");
            string listFolder = Path.Combine(AppContext.BaseDirectory , "data", "lists");
            //Репохитории
            var userRepository = new FileUserRepository(userFolder);
            var itemRepository = new FileToDoRepository(todoFolder);
            var listRepository = new FileToDoListRepository(listFolder);
            //Сервисы
            var userService = new UserService(userRepository);
            var itemService = new ToDoService(itemRepository);
            var reportService = new ToDoReportService(itemRepository);
            var listService = new ToDoListService(listRepository);
            //Сценарии
            var scenarios = new IScenario[]
            {
                new AddTaskScenario(userService, itemService, listService),
                new AddListScenario(userService, listService),
                new DeleteListScenario(userService, listService, itemService)
            };
            var contextRepository = new InMemoryScenarioContextRepository();

            //Обработчик
            var handler = new UpdateHandler(userService, itemService, reportService, listService, scenarios, contextRepository, cts);
            //запуск обработчика
            botClient.StartReceiving(handler, receiverOptions, cts.Token);

            try
            {
                var me = await botClient.GetMe(cts.Token);
                WriteLine($"Бот {me.FirstName} (@{me.Username}) запущен!");
                WriteLine("Нажмите клавишу A для выхода");

                while (!cts.IsCancellationRequested)
                {
                    
                    if (!Console.IsInputRedirected && Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(intercept: true);

                        if (key.Key == ConsoleKey.A)
                        {
                            WriteLine("\nЗавершение работы...");
                            cts.Cancel();
                            break;

                        }
                        var info = await botClient.GetMe(cts.Token);
                        WriteLine($"Бот: {info.FirstName} (@{info.Username}), Id={info.Id}");
                    }    
                    await Task.Delay(100, cts.Token);
                }

                //await Task.Delay(Timeout.Infinite, cts.Token);
            }
            catch (OperationCanceledException)
            {
                WriteLine("\nОтмена операций...");
            }
            catch (Exception ex)
            {
                WriteLine($"{ex.Message}; {ex?.InnerException?.Message}");
            }
            finally
            {
                cts.Cancel(); //Отменяем всё что работает
            }
        }
        //Список команд для нативного меню в телергамме
        public static BotCommand[]? GetCommand()
        {
            var commands = new[]
            {
                new BotCommand { Command = "start", Description = "Авторизация" },
                new BotCommand { Command = "help", Description = "Список команд" },
                new BotCommand { Command = "info", Description = "О программе" },
                new BotCommand { Command = "addtask", Description = "Добавить задачу" },
                new BotCommand { Command = "show", Description = "Активные задачи по спискам" },
                new BotCommand { Command = "removetask", Description = "Удалить задачу по Id" },
                new BotCommand { Command = "completetask", Description = "Завершить задачу по Id" },
                new BotCommand { Command = "report", Description = "Статистика по задачам" },
                new BotCommand { Command = "find", Description = "Поиск задач по имени: /find Купить" },
                new BotCommand { Command = "exit", Description = "Выход" },
                new BotCommand { Command = "cancel", Description = "Остановить сценарий" }
            };
            return commands;
        }
    }
}
