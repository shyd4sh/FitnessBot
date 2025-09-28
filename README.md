# Fitness Telegram Bot

Телеграм бот для фиксировании информации о тренировках.

## Предварительная настройка

Перед запуском проекта необходимо создать файл конфигурации `AppConfig.cs` в корневой папке:

```csharp
namespace FitnessBot
{
    public static class AppConfig
    {
        public static string BotToken => "your_bot_token";
        public static string DatabaseName => "fitness.db";
    }
}
```

**Замените `your_bot_token`** на реальный токен от BotFather  
**База данных** создастся автоматически с именем `fitness.db`  
