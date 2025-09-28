using Telegram.Bot;
using Telegram.Bot.Types.ReplyMarkups;
using FitnessBot.Models;
using Telegram.Bot.Types;

namespace FitnessBot.Services
{
    public class MessageService
    {
        private readonly ITelegramBotClient _botClient;
        private readonly DatabaseService _databaseService;

        public MessageService(ITelegramBotClient botClient, DatabaseService databaseService)
        {
            _botClient = botClient;
            _databaseService = databaseService;
        }

        public async Task SendMessageAsync(long chatId, string text, IReplyMarkup? replyMarkup = null,
                                          Workout? session = null, CancellationToken cancellationToken = default, bool isRemoveMsg = true)
        {
            var markup = replyMarkup ?? new ReplyKeyboardRemove();

            var message = await _botClient.SendMessage(
                chatId: chatId,
                text: text,
                replyMarkup: markup,
                cancellationToken: cancellationToken);

            if (session != null && isRemoveMsg)
            {
                session.TemporaryMessageIds.Add(message.MessageId);
            }
        }

        public InlineKeyboardMarkup GetExerciseMenu(bool isStartExercise = false)
        {
            var button = isStartExercise
                ? InlineKeyboardButton.WithCallbackData("Отменить упражнение ❌", "cancel_exercise")
                : InlineKeyboardButton.WithCallbackData("Завершить упражнение", "finish_exercise");
            return new InlineKeyboardMarkup(new[] { button });
        }

        public InlineKeyboardMarkup GetWorkoutMenu(bool isHaveExercise = false)
        {
            var button = isHaveExercise
                ? InlineKeyboardButton.WithCallbackData("Завершить тренировку", "finish_workout")
                : InlineKeyboardButton.WithCallbackData("Отменить тренировку", "cancel_workout");
            return new InlineKeyboardMarkup(new[] { button });
        }

        public async Task DeleteTemporaryMessagesAsync(long chatId, Workout? session, CancellationToken cancellationToken)
        {
            if (session?.TemporaryMessageIds != null)
            {
                foreach (var messageId in session.TemporaryMessageIds.ToList())
                {
                    try
                    {
                        await _botClient.DeleteMessage(chatId: chatId, messageId: messageId, cancellationToken: cancellationToken);
                        session.TemporaryMessageIds.Remove(messageId);
                    }
                    catch
                    {
                    }
                }
            }
        }

        public InlineKeyboardMarkup GetActionMenuInline()
        {
            return new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("Начать тренировку", "start_workout") },
                new[] { InlineKeyboardButton.WithCallbackData("История тренировок", "history") },
            });
        }

        public async Task<ReplyKeyboardMarkup?> GetNthLastExerciseNames(long chatId, Workout? session = null)
        {
            var exerciseNames = await _databaseService.GetNthLastExerciseNames(chatId);

            if (session?.Exercises != null)
            {
                var currentExerciseNames = session.Exercises.Select(e => e.Name).ToList();
                exerciseNames = exerciseNames.Except(currentExerciseNames).ToList();
            }

            if (!exerciseNames.Any())
            {
                return null;
            }

            return new ReplyKeyboardMarkup(
                exerciseNames.Select(name => new[] { new KeyboardButton(name) })
            )
            {
                ResizeKeyboard = true,
                OneTimeKeyboard = false
            };
        }

        public InlineKeyboardMarkup GetWeeklyNavigation(long chatId)
        {
            return new InlineKeyboardMarkup(new[]
            {
                new[] { InlineKeyboardButton.WithCallbackData("Предыдущая неделя ⬅️", "prev_week") },
                new[] { InlineKeyboardButton.WithCallbackData("Следующая неделя ➡️", "next_week") },
            });
        }
    }
}