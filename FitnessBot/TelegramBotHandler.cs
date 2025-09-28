using System;
using System.Text.RegularExpressions;
using System.Threading;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using FitnessBot.Services;
using FitnessBot.Models;

namespace FitnessBot.Handlers
{
    public class TelegramBotHandler
    {
        private readonly ITelegramBotClient _botClient;
        private readonly WorkoutService _workoutService;
        private readonly MessageService _messageService;
        private readonly UserStateService _userStateService;

        public TelegramBotHandler(ITelegramBotClient botClient, WorkoutService workoutService, MessageService messageService, UserStateService userStateService)
        {
            _botClient = botClient;
            _workoutService = workoutService;
            _messageService = messageService;
            _userStateService = userStateService;
        }

        public void Start()
        {
            var cts = new CancellationTokenSource();
            var receiverOptions = new ReceiverOptions { AllowedUpdates = { } };
            _botClient.StartReceiving(
                updateHandler: HandleUpdateAsync,
                errorHandler: HandleErrorAsync,
                receiverOptions: receiverOptions,
                cancellationToken: cts.Token);
            Logger.Message("Бот запущен", MessageType.Info);
        }

        private async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
        {
            try
            {
                if (update.Type == UpdateType.Message && update.Message != null)
                {
                    var message = update.Message;
                    var chatId = message.Chat.Id;
                    var messageText = message.Text?.Trim() ?? "";

                    if (messageText == "/start" && await _workoutService.IsNewUser(chatId))
                    {
                        await _workoutService.RegisterNewUser(chatId);
                        _workoutService.ResetSession(chatId);
                        await _messageService.SendMessageAsync(
                            chatId,
                            "Привет! 👋 Я твой помощник для записи тренировок в зале! 🏋️\n\n" +
                            "Я помогу фиксировать упражнения, подходы и веса, а также покажу историю тренировок и экспортирую данные в Excel.\n" +
                            "По умолчанию установлено:\n" +
                            "- 3 тренировки в неделю (для показа прошлой тренировки).\n" +
                            "- 10 повторений в подходе (для быстрого ввода).\n\n" +
                            "Как вводить подходы:\n" +
                            "- Только вес, например: 50 (используется стандартное число повторений).\n" +
                            "- Повторения и вес, например: 10 50.\n" +
                            "- Для изменения последнего подхода добавь *, например: 10 50*.\n\n" +
                            "Команды:\n" +
                            "- /setdefalutreps — изменить стандартное число повторений.\n" +
                            "- /setworkoutsperweek — изменить количество тренировок в неделю.\n" +
                            "- /exporttoexcel — скачать историю тренировок в Excel.\n\n" +
                            "Нажми кнопку ниже, чтобы начать тренировку! 🚀",
                            replyMarkup: _messageService.GetActionMenuInline(),
                            cancellationToken: cancellationToken);
                    }
                    else if (messageText == "/start" && !await _workoutService.IsNewUser(chatId))
                    {
                        _workoutService.ResetSession(chatId);
                        await _messageService.SendMessageAsync(
                            chatId,
                            "С возвращением, спортсмен! 💪 Готов к новой тренировке?\n\n" +
                            "Нажми кнопку ниже, чтобы начать, или используй команды:\n" +
                            "- /setdefalutreps — изменить стандартное число повторений.\n" +
                            "- /setworkoutsperweek — изменить количество тренировок в неделю.\n" +
                            "- /exporttoexcel — скачать историю тренировок в Excel.",
                            replyMarkup: _messageService.GetActionMenuInline(),
                            cancellationToken: cancellationToken);
                    }
                    else if (_workoutService.HasActiveSession(chatId))
                    {
                        var workoutSession = _workoutService.GetSession(chatId);

                        if (workoutSession == null) throw new Exception();

                        if (!workoutSession.IsWaitingForSet)
                        {
                            if (string.IsNullOrWhiteSpace(messageText))
                            {
                                await _messageService.SendMessageAsync(
                                    chatId,
                                    "Название упражнения не может быть пустым. 😔\n\n" +
                                    "Введи название упражнения, например: Жим лежа.\n" +
                                    "Или нажми кнопку «Отменить упражнение», чтобы вернуться назад.",
                                    replyMarkup: _messageService.GetExerciseMenu(isStartExercise: true),
                                    session: workoutSession,
                                    cancellationToken: cancellationToken);
                            }
                            else
                            {
                                workoutSession.CurrentExercise = messageText;
                                workoutSession.CurrentSets = new List<Set>();
                                workoutSession.ExerciseStartTime = DateTime.Now;
                                workoutSession.IsWaitingForSet = true;

                                var lastWorkoutDetails = await _workoutService.GetLastWorkoutDetailsAsync(chatId, cancellationToken, messageText);
                                var messageTextResponse = $"Упражнение «{messageText}» добавлено! 💪\n\n" +
                                                         "Теперь введи данные подхода";

                                if (!string.IsNullOrEmpty(lastWorkoutDetails))
                                    messageTextResponse = lastWorkoutDetails + "\n\n" + messageTextResponse;

                                await _messageService.SendMessageAsync(
                                    chatId,
                                    messageTextResponse,
                                    replyMarkup: await _messageService.GetNthLastExerciseNames(chatId, workoutSession),
                                    session: workoutSession,
                                    cancellationToken: cancellationToken);
                            }
                        }
                        else
                        {
                            if (Regex.IsMatch(messageText, @"^\d+(?:\.\d+)?\s*\*?\s*$") || Regex.IsMatch(messageText, @"^\d+\s+\d+(?:\.\d+)?\s*\*?\s*$"))
                            {
                                bool modifyPrevious = messageText.EndsWith("*");
                                string cleanMessage = modifyPrevious ? messageText.TrimEnd('*').Trim() : messageText;

                                if (Regex.IsMatch(cleanMessage, @"^\d+(?:\.\d+)?$"))
                                {
                                    double weight = double.Parse(cleanMessage, System.Globalization.CultureInfo.InvariantCulture);

                                    if (modifyPrevious && workoutSession.CurrentSets.Any())
                                    {
                                        var lastSet = workoutSession.CurrentSets.Last();
                                        lastSet.Weight = weight;

                                        await _messageService.SendMessageAsync(
                                            chatId,
                                            $"Последний подход изменен: {lastSet.Reps} повторений, {weight} кг! ✏️\n\n" +
                                            "Введи данные следующего подхода или нажми «Завершить упражнение».",
                                            replyMarkup: _messageService.GetExerciseMenu(),
                                            session: workoutSession,
                                            cancellationToken: cancellationToken);
                                    }
                                    else
                                    {
                                        workoutSession.CurrentSets.Add(new Set
                                        {
                                            Reps = await _workoutService.GetUserDefaultReps(chatId),
                                            Weight = weight,
                                            WorkoutId = workoutSession.WorkoutId,
                                            OrderNumber = workoutSession.Exercises.Count + 1,
                                            SetNumber = workoutSession.CurrentSets.Count + 1
                                        });

                                        await _messageService.SendMessageAsync(
                                            chatId,
                                            $"Подход записан: {await _workoutService.GetUserDefaultReps(chatId)} х {weight} кг! 🎉\n\n" +
                                            "Введи данные следующего подхода или нажми «Завершить упражнение».",
                                            replyMarkup: _messageService.GetExerciseMenu(),
                                            session: workoutSession,
                                            cancellationToken: cancellationToken);
                                    }
                                }
                                else
                                {
                                    var match = Regex.Match(cleanMessage, @"^(\d+)\s+(\d+(?:\.\d+)?)\s*$");
                                    var reps = int.Parse(match.Groups[1].Value);
                                    var weight = double.Parse(match.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);

                                    if (modifyPrevious && workoutSession.CurrentSets.Any())
                                    {
                                        var lastSet = workoutSession.CurrentSets.Last();
                                        lastSet.Reps = reps;
                                        lastSet.Weight = weight;

                                        await _messageService.SendMessageAsync(
                                            chatId,
                                            $"Последний подход изменен: {reps} х {weight} кг! ✏️\n\n" +
                                            "Введи данные следующего подхода или нажми «Завершить упражнение».",
                                            replyMarkup: _messageService.GetExerciseMenu(),
                                            session: workoutSession,
                                            cancellationToken: cancellationToken);
                                    }
                                    else
                                    {
                                        workoutSession.CurrentSets.Add(new Set
                                        {
                                            Reps = reps,
                                            Weight = weight,
                                            WorkoutId = workoutSession.WorkoutId,
                                            OrderNumber = workoutSession.Exercises.Count + 1,
                                            SetNumber = workoutSession.CurrentSets.Count + 1
                                        });

                                        await _messageService.SendMessageAsync(
                                            chatId,
                                            $"Подход записан: {reps} х {weight} кг! 🎉\n\n" +
                                            "Введи данные следующего подхода или нажми «Завершить упражнение»..",
                                            replyMarkup: _messageService.GetExerciseMenu(),
                                            session: workoutSession,
                                            cancellationToken: cancellationToken);
                                    }
                                }
                            }
                            else
                            {
                                await _messageService.SendMessageAsync(
                                    chatId,
                                    "Неправильный формат данных. 😔\n\n" +
                                    "Введи:\n" +
                                    "- Только вес, например: `50`.\n" +
                                    "- Повторения и вес, например: `10 50`.\n" +
                                    "- Для изменения последнего подхода добавь `*`, например: `10 50*`.\n\n" +
                                    "Попробуй снова или нажми «Завершить упражнение».",
                                    replyMarkup: _messageService.GetExerciseMenu(),
                                    session: workoutSession,
                                    cancellationToken: cancellationToken);
                            }
                        }
                    }
                    else if (messageText == "/setdefalutreps")
                    {
                        _userStateService.SetState(chatId, UserInputState.AwaitingDefaultReps);
                        await _messageService.SendMessageAsync(
                            chatId,
                            "Введи новое стандартное количество повторений для подходов (целое число больше 0).",
                            cancellationToken: cancellationToken);
                    }
                    else if (messageText == "/setworkoutsperweek")
                    {
                        _userStateService.SetState(chatId, UserInputState.AwaitingWorkoutsPerWeek);
                        await _messageService.SendMessageAsync(
                            chatId,
                            "Введи количество тренировок в неделю (от 1 до 7).",
                            cancellationToken: cancellationToken);
                    }
                    else
                    {
                        var currentState = _userStateService.GetState(chatId);

                        switch (currentState)
                        {
                            case UserInputState.AwaitingDefaultReps:
                                if (int.TryParse(messageText, out int defaultReps) && defaultReps > 0)
                                {
                                    await _workoutService.SetDefaultRepsAsync(botClient, chatId, defaultReps, cancellationToken);
                                    _userStateService.ResetState(chatId);
                                    await _messageService.SendMessageAsync(
                                        chatId,
                                        $"Готово! Теперь стандартное количество повторений: {defaultReps}. 🎉\n\n" +
                                        "Используй команду /start, чтобы начать тренировку, или другие команды для настроек.",
                                        cancellationToken: cancellationToken);
                                }
                                else
                                {
                                    await _messageService.SendMessageAsync(
                                        chatId,
                                        "Ошибка. 😔 Введи целое число больше 0.",
                                        cancellationToken: cancellationToken);
                                }
                                break;

                            case UserInputState.AwaitingWorkoutsPerWeek:
                                if (int.TryParse(messageText, out int workoutsPerWeek) && workoutsPerWeek is > 0 and <= 7)
                                {
                                    await _workoutService.SetWorkoutsPerWeekAsync(botClient, chatId, workoutsPerWeek, cancellationToken);
                                    _userStateService.ResetState(chatId);
                                    await _messageService.SendMessageAsync(
                                        chatId,
                                        $"Готово! Теперь количество тренировок в неделю: {workoutsPerWeek}. 🎉\n\n" +
                                        "Используй команду /start, чтобы начать тренировку, или другие команды для настроек.",
                                        cancellationToken: cancellationToken);
                                }
                                else
                                {
                                    await _messageService.SendMessageAsync(
                                        chatId,
                                        "Ошибка. 😔 Введи число от 1 до 7.",
                                        cancellationToken: cancellationToken);
                                }
                                break;

                            case UserInputState.None:
                                if (messageText.ToLower() == "/exporttoexcel")
                                {
                                    var excelData = await _workoutService.ExportWorkoutsToExcelAsync(chatId);
                                    await using var stream = new MemoryStream(excelData);
                                    await botClient.SendDocument(
                                        chatId: chatId,
                                        document: InputFile.FromStream(stream, "Тренировки.xlsx"),
                                        caption: "Вот твои тренировки в формате Excel! 📊",
                                        cancellationToken: cancellationToken);
                                }
                                else
                                {
                                    await _messageService.SendMessageAsync(
                                        chatId,
                                        "Извини, я не понял твою команду. 😔\n\n" +
                                        "Доступные команды:\n" +
                                        "- /start - открыть меню.\n" +
                                        "- /setdefalutreps — установить стандартное число повторений.\n" +
                                        "- /setworkoutsperweek — установить количество тренировок в неделю.\n" +
                                        "- /exporttoexcel — скачать историю тренировок в Excel.",
                                        cancellationToken: cancellationToken);
                                }
                                break;
                        }
                    }
                }
                else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery != null)
                {
                    var callbackQuery = update.CallbackQuery;
                    if (callbackQuery.Message == null) return;
                    var chatId = callbackQuery.Message.Chat.Id;
                    var data = callbackQuery.Data;

                    Workout? workoutSession = _workoutService.HasActiveSession(chatId) ? _workoutService.GetSession(chatId) : null;

                    if (data == "start_workout")
                    {
                        await HandleStartWorkout(chatId, cancellationToken);
                    }
                    else if (data == "history")
                    {
                        string message = await _workoutService.ShowWorkoutHistoryAsync(botClient, chatId, cancellationToken);
                        await _messageService.SendMessageAsync(
                            chatId,
                            message,
                            replyMarkup: _messageService.GetWeeklyNavigation(chatId),
                            cancellationToken: cancellationToken);
                    }
                    else if (data == "finish_exercise" && _workoutService.HasActiveSession(chatId))
                    {
                        await _messageService.DeleteTemporaryMessagesAsync(chatId, workoutSession, cancellationToken);
                        await HandleFinishExercise(chatId, workoutSession, cancellationToken);
                    }
                    else if (data == "finish_workout" && _workoutService.HasActiveSession(chatId))
                    {
                        await _messageService.DeleteTemporaryMessagesAsync(chatId, workoutSession, cancellationToken);
                        await HandleFinishWorkout(chatId, workoutSession, cancellationToken);
                    }
                    else if (data == "cancel_workout" && _workoutService.HasActiveSession(chatId))
                    {
                        await _messageService.DeleteTemporaryMessagesAsync(chatId, workoutSession, cancellationToken);
                        _workoutService.EndSession(chatId);
                        await _messageService.SendMessageAsync(
                            chatId,
                            "Тренировка отменена. 😊\n\n" +
                            "Когда будешь готов, начни новую, нажав «Начать тренировку» или используя `/start`.",
                            replyMarkup: _messageService.GetActionMenuInline(),
                            cancellationToken: cancellationToken);
                    }
                    else if (data == "cancel_exercise" && _workoutService.HasActiveSession(chatId))
                    {
                        await _messageService.DeleteTemporaryMessagesAsync(chatId, workoutSession, cancellationToken);
                        await HandleCancelExercise(chatId, workoutSession, cancellationToken);
                    }
                    else if (data == "prev_week" || data == "next_week")
                    {
                        var currentWeek = _workoutService.GetLastShownWeek(chatId);
                        currentWeek = data == "prev_week" ? currentWeek.AddDays(-7) : currentWeek.AddDays(7);
                        _workoutService.SetLastShownWeek(chatId, currentWeek);

                        string message = await _workoutService.ShowWorkoutHistoryAsync(botClient, chatId, cancellationToken);
                        await _messageService.SendMessageAsync(
                            chatId,
                            message,
                            replyMarkup: _messageService.GetWeeklyNavigation(chatId),
                            cancellationToken: cancellationToken);
                    }
                    await botClient.AnswerCallbackQuery(callbackQuery.Id, cancellationToken: cancellationToken);
                }
            }
            catch (Exception ex)
            {
                if (update.Message != null)
                {
                    await _messageService.SendMessageAsync(
                        update.Message.Chat.Id,
                        "Ой, что-то пошло не так! 😔\n\n" +
                        "Попробуй снова или начни новую тренировку с помощью `/start`.",
                        replyMarkup: _messageService.GetActionMenuInline(),
                        cancellationToken: cancellationToken);
                }
                Console.WriteLine($"Ошибка: {ex.Message}");
            }
        }

        private async Task HandleStartWorkout(long chatId, CancellationToken cancellationToken)
        {
            if (_workoutService.HasActiveSession(chatId))
            {
                var workoutSession = _workoutService.GetSession(chatId);
                await _messageService.SendMessageAsync(
                    chatId,
                    "У тебя уже идет тренировка! 🏋️\n\n" +
                    "Заверши текущую, нажав «Завершить тренировку», или отменить ее, нажав «Отменить тренировку».",
                    replyMarkup: _messageService.GetExerciseMenu(isStartExercise: true),
                    session: workoutSession,
                    cancellationToken: cancellationToken);
                return;
            }

            var newSession = new Workout
            {
                WorkoutId = Guid.NewGuid().ToString(),
                UserId = chatId,
                StartTime = DateTime.Now,
                Exercises = new List<Exercise>(),
                IsWaitingForSet = false
            };
            _workoutService.StartSession(chatId, newSession);

            var lastWorkoutDetails = await _workoutService.GetLastWorkoutDetailsAsync(chatId, cancellationToken);
            if (!string.IsNullOrEmpty(lastWorkoutDetails))
            {
                await _messageService.SendMessageAsync(
                    chatId,
                    lastWorkoutDetails,
                    replyMarkup: await _messageService.GetNthLastExerciseNames(chatId, newSession),
                    session: newSession,
                    cancellationToken: cancellationToken,
                    isRemoveMsg: false);
            }

            await _messageService.SendMessageAsync(
                chatId,
                "Тренировка началась! 🚀\n\n" +
                "Введи название первого упражнения.\n" +
                "Или нажми «Отменить тренировку», если передумал.",
                replyMarkup: _messageService.GetExerciseMenu(isStartExercise: true),
                session: newSession,
                cancellationToken: cancellationToken);
        }

        private async Task HandleCancelExercise(long chatId, Workout? workoutSession, CancellationToken cancellationToken)
        {
            if (workoutSession == null)
                return;

            workoutSession.CurrentExercise = string.Empty;
            workoutSession.CurrentSets = new List<Set>();
            workoutSession.ExerciseStartTime = null;
            workoutSession.IsWaitingForSet = false;

            await _messageService.SendMessageAsync(
                chatId,
                "Упражнение отменено! 😊\n\n" +
                "Введи название нового упражнения.\n" +
                "Или нажми «Завершить тренировку», чтобы закончить.",
                replyMarkup: await _messageService.GetNthLastExerciseNames(chatId, workoutSession),
                session: workoutSession,
                cancellationToken: cancellationToken);

            await _messageService.SendMessageAsync(
                chatId,
                "Что дальше? Введи новое упражнение или заверши тренировку.",
                replyMarkup: workoutSession.Exercises.Count > 0 ? _messageService.GetWorkoutMenu(isHaveExercise: true) : _messageService.GetWorkoutMenu(),
                session: workoutSession,
                cancellationToken: cancellationToken);
        }

        private async Task HandleFinishExercise(long chatId, Workout? workoutSession, CancellationToken cancellationToken)
        {
            if (workoutSession == null)
                return;

            workoutSession.Exercises.Add(new Exercise
            {
                WorkoutId = workoutSession.WorkoutId,
                OrderNumber = workoutSession.Exercises.Count + 1,
                Name = workoutSession.CurrentExercise,
                StartTime = workoutSession.ExerciseStartTime ?? DateTime.Now,
                EndTime = DateTime.Now,
                Sets = workoutSession.CurrentSets
            });
            workoutSession.CurrentExercise = string.Empty;
            workoutSession.CurrentSets = new List<Set>();
            workoutSession.ExerciseStartTime = null;
            workoutSession.IsWaitingForSet = false;

            await _messageService.SendMessageAsync(
                chatId,
                "Упражнение завершено! 🎉\n\n" +
                "Введи название следующего упражнения.\n" +
                "Или нажми «Завершить тренировку», чтобы закончить.",
                replyMarkup: await _messageService.GetNthLastExerciseNames(chatId, workoutSession),
                session: workoutSession,
                cancellationToken: cancellationToken);

            await _messageService.SendMessageAsync(
                chatId,
                "Продолжаем? Введи новое упражнение или заверши тренировку.",
                replyMarkup: workoutSession.Exercises.Count > 0 ? _messageService.GetWorkoutMenu(isHaveExercise: true) : _messageService.GetWorkoutMenu(),
                session: workoutSession,
                cancellationToken: cancellationToken);
        }

        private async Task HandleFinishWorkout(long chatId, Workout? workoutSession, CancellationToken cancellationToken)
        {
            if (workoutSession == null)
                return;

            if (!workoutSession.Exercises.Any())
            {
                await _messageService.SendMessageAsync(
                    chatId,
                    "Тренировка пока пустая. 😔\n\n" +
                    "Добавь хотя бы одно упражнение с подходами или нажми «Отменить тренировку».",
                    replyMarkup: _messageService.GetExerciseMenu(isStartExercise: true),
                    session: workoutSession,
                    cancellationToken: cancellationToken);
            }
            else
            {
                if (workoutSession.CurrentSets.Any() && !string.IsNullOrEmpty(workoutSession.CurrentExercise))
                {
                    workoutSession.Exercises.Add(new Exercise
                    {
                        WorkoutId = workoutSession.WorkoutId,
                        OrderNumber = workoutSession.Exercises.Count + 1,
                        Name = workoutSession.CurrentExercise,
                        StartTime = workoutSession.ExerciseStartTime ?? DateTime.Now,
                        EndTime = DateTime.Now,
                        Sets = workoutSession.CurrentSets
                    });
                }
                workoutSession.EndTime = DateTime.Now;
                await _workoutService.SaveWorkoutAsync(_botClient, chatId, workoutSession, cancellationToken);
                var workoutDetails = _workoutService.ShowCurrentWorkoutAsync(_botClient, workoutSession, cancellationToken);

                if (!string.IsNullOrEmpty(workoutDetails))
                {
                    await _messageService.SendMessageAsync(
                        chatId,
                        workoutDetails,
                        cancellationToken: cancellationToken);
                }

                _workoutService.EndSession(chatId);
                await _messageService.SendMessageAsync(
                    chatId,
                    "Отличная тренировка, молодец! 🎉\n\n" +
                    "Твоя тренировка сохранена. Возвращайся когда будешь готов к новой!",
                    replyMarkup: _messageService.GetActionMenuInline(),
                    cancellationToken: cancellationToken);
            }
        }

        private static Task HandleErrorAsync(ITelegramBotClient botClient, Exception ex, CancellationToken cancellationToken)
        {
            Console.WriteLine($"Ошибка в опросе: {ex.Message}");
            return Task.CompletedTask;
        }
    }
}