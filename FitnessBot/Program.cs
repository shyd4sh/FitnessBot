using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Telegram.Bot;
using FitnessBot.Handlers;
using FitnessBot.Services;

namespace FitnessBot
{
    class Program
    {
        static async Task Main()
        {
            try
            {
                var services = new ServiceCollection();
                ConfigureServices(services);
                var serviceProvider = services.BuildServiceProvider();

                using (var scope = serviceProvider.CreateScope())
                {
                    var context = scope.ServiceProvider.GetRequiredService<DataContext>();
                    context.Database.EnsureCreated();
                }

                var botHandler = serviceProvider.GetRequiredService<TelegramBotHandler>();
                botHandler.Start();

                await Task.Delay(-1, CancellationToken.None);
            }
            catch (Exception ex)
            {
                Logger.Message($"Ошибка при запуске бота: {ex.Message}", MessageType.Error);
                Console.ReadKey();
            }
        }

        private static void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<ITelegramBotClient>(sp => new TelegramBotClient(AppConfig.BotToken));
            services.AddDbContext<DataContext>(options => options.UseSqlite($"Data Source={AppConfig.DbPath}"));
            services.AddSingleton<DatabaseService>();
            services.AddSingleton<MessageService>();
            services.AddSingleton<WorkoutService>();
            services.AddSingleton<TelegramBotHandler>();
            services.AddSingleton<UserStateService>();
        }
    }
}