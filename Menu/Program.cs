using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using static System.Console;
using Otus.ToDoList.ConsoleBot;
using Otus.ToDoList.ConsoleBot.Types;
using Menu.Infrastructure.DataAccess;
using Menu.Core.Services;
using Menu.TelegramBot;

namespace Menu
{
    internal class Program
    {
        static void Main(string[] args)
        {
            try
            {

                //получение токена из переменных среды
                string token = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN", EnvironmentVariableTarget.User);
                if (string.IsNullOrEmpty(token))
                {
                    Console.WriteLine("Нету токена.");
                    return;
                }
                //var botClient = new Telegram.Bot.TelegramBotClient(token);
                //var botClient = new TelegramBotClient(token);

                using var cts = new CancellationTokenSource();

                var userRepositiry = new InMemoryUserRepository();
                var itemRepository = new InMemoryToDoRepository();

                var userService = new UserService(userRepositiry);
                var itemService = new ToDoService(itemRepository);
                var reportService = new ToDoReportService(itemRepository, cts.Token);

                
                var handler = new UpdateHandler(userService, itemService, reportService, cts.Token);

                var botClient = new ConsoleBotClient();

                botClient.StartReceiving(handler, cts.Token);
            }

            catch (Exception ex)
            {
                WriteLine($"{ex.Message}; {ex?.InnerException?.Message}");
            }
        }
    }
}
