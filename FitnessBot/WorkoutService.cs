using System.Diagnostics;
using System.Text;
using ClosedXML.Excel;
using FitnessBot.Models;
using Telegram.Bot;

namespace FitnessBot.Services
{
    public class WorkoutService
    {
        private readonly MessageService _messageService;
        private readonly DatabaseService _databaseService;
        private readonly Dictionary<long, Workout> _sessions;
        private readonly Dictionary<long, DateTime> _lastShownWeek;

        public WorkoutService(MessageService messageService, DatabaseService databaseService)
        {
            _messageService = messageService;
            _databaseService = databaseService;
            _sessions = new Dictionary<long, Workout>();
            _lastShownWeek = new Dictionary<long, DateTime>();
        }

        public async Task<bool> IsNewUser(long chatId)
        {
            return !await _databaseService.UserSettingsExistsAsync(chatId);
        }

        public async Task RegisterNewUser(long chatId)
        {
            await _databaseService.RegisterUserAsync(chatId);
        }

        public async Task<int> GetUserDefaultReps(long chatId)
        {
            var settings = await _databaseService.GetUserSettingsAsync(chatId);
            return settings.DefaultReps;
        }

        public void StartSession(long chatId, Workout session)
        {
            session.UserId = chatId;
            _sessions[chatId] = session;
        }

        public Workout? GetSession(long chatId)
        {
            return _sessions.TryGetValue(chatId, out var session) ? session : null;
        }

        public bool HasActiveSession(long chatId)
        {
            return _sessions.ContainsKey(chatId);
        }

        public void EndSession(long chatId)
        {
            _sessions.Remove(chatId);
        }

        public void ResetSession(long chatId)
        {
            if (_sessions.ContainsKey(chatId))
            {
                _sessions.Remove(chatId);
            }
        }

        public async Task SaveWorkoutAsync(ITelegramBotClient botClient, long chatId, Workout session, CancellationToken cancellationToken)
        {
            await _messageService.DeleteTemporaryMessagesAsync(chatId, session, cancellationToken);
            await _databaseService.SaveWorkoutAsync(session);
        }

        public string ShowCurrentWorkoutAsync(ITelegramBotClient botClient, Workout session, CancellationToken cancellationToken)
        {
            if (!session.Exercises.Any())
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            builder.AppendLine("📅 Текущая тренировка:\n");
            builder.AppendLine($"⏱ Длительность: {session.EndTime - session.StartTime}");
            foreach (var exercise in session.Exercises.OrderBy(e => e.OrderNumber))
            {
                builder.AppendLine($"\n🏋️ {exercise.Name}");
                foreach (var set in exercise.Sets.OrderBy(s => s.SetNumber))
                {
                    builder.AppendLine($"- {set.Reps} х {set.Weight} кг");
                }
                builder.AppendLine();
            }
            return builder.ToString();
        }

        public async Task<string> GetLastWorkoutDetailsAsync(long chatId, CancellationToken cancellationToken, string? currentExerciseName = null)
        {
            var lastWorkout = await _databaseService.GetWorkoutsByWeekAsync(chatId, DateTime.Now.AddDays(-7))
                .ContinueWith(t => t.Result.OrderByDescending(w => w.StartTime).FirstOrDefault());

            if (lastWorkout == null)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            builder.AppendLine("📅 Прошлая тренировка:");
            builder.AppendLine($"⏱ Длительность: {lastWorkout.EndTime - lastWorkout.StartTime}");
            foreach (var exercise in lastWorkout.Exercises.OrderBy(e => e.OrderNumber))
            {
                if (currentExerciseName == null || exercise.Name.Equals(currentExerciseName, StringComparison.OrdinalIgnoreCase))
                {
                    builder.AppendLine($"\n🏋️ {exercise.Name}");
                    foreach (var set in exercise.Sets.OrderBy(s => s.SetNumber))
                    {
                        builder.AppendLine($"- {set.Reps} х {set.Weight} кг");
                    }
                    builder.AppendLine();
                }
            }
            return builder.ToString();
        }

        public async Task<string> ShowWorkoutHistoryAsync(ITelegramBotClient botClient, long chatId, CancellationToken cancellationToken)
        {
            var startOfWeek = GetLastShownWeek(chatId).Date;
            var workouts = await _databaseService.GetWorkoutsByWeekAsync(chatId, startOfWeek);

            if (!workouts.Any())
            {
                return $"Нет тренировок за неделю, начиная с {startOfWeek:dd.MM.yyyy}";
            }

            var builder = new StringBuilder();
            builder.AppendLine($"Тренировки за неделю с {startOfWeek:dd.MM.yyyy}:\n");
            foreach (var workout in workouts.OrderBy(w => w.StartTime))
            {
                builder.AppendLine($"📅 Тренировка от {workout.StartTime:dd.MM.yyyy HH:mm}:");
                builder.AppendLine($"⏱ Длительность: {workout.EndTime - workout.StartTime}");
                foreach (var exercise in workout.Exercises.OrderBy(e => e.OrderNumber))
                {
                    builder.AppendLine($"\n🏋️ {exercise.Name}");
                    foreach (var set in exercise.Sets.OrderBy(s => s.SetNumber))
                    {
                        builder.AppendLine($"- {set.Reps} х {set.Weight} кг");
                    }
                    builder.AppendLine();
                }
                builder.AppendLine();
            }
            return builder.ToString();
        }

        public DateTime GetLastShownWeek(long chatId)
        {
            return _lastShownWeek.TryGetValue(chatId, out var week) ? week : DateTime.Now.Date;
        }

        public void SetLastShownWeek(long chatId, DateTime week)
        {
            _lastShownWeek[chatId] = week.Date;
        }

        //    public async Task<byte[]> ExportWorkoutsToExcelAsync(long userId)
        //    {
        //        var workouts = (await _databaseService.GetWorkouts(userId))
        //            .GroupBy(w => new { w.Date.Date, w.WorkoutId })
        //            .OrderBy(g => g.Key.Date);

        //        using (var workbook = new XLWorkbook())
        //        {
        //            var worksheet = workbook.Worksheets.Add("Тренировки");
        //            worksheet.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFFFF");

        //            int row = 1;
        //            int column = 1;

        //            foreach (var workout in workouts)
        //            {
        //                var workoutRecords = workout.ToList();

        //                worksheet.Range(row, column, row + 1, column).Merge();
        //                worksheet.Cell(row, column).Value = $"Тренировка от {workout.Key.Date.ToString("yyyy-MM-dd")}";
        //                worksheet.Cell(row, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        //                worksheet.Cell(row, column).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        //                worksheet.Cell(row, column).Style.Fill.BackgroundColor = XLColor.FromHtml("#DDD9C4");
        //                worksheet.Cell(row, column).Style.Font.Bold = true;
        //                worksheet.Cell(row, column).Style.Font.FontSize = 14;

        //                worksheet.Column(column).Width = 60;
        //                worksheet.Row(row).Height = 30;

        //                for (int i = 1; i < 5; i++)
        //                {
        //                    worksheet.Cell(row, column + i).Value = $"Подход {i}";
        //                    worksheet.Cell(row, column + i).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        //                    worksheet.Cell(row, column + i).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        //                    worksheet.Cell(row, column + i).Style.Font.Bold = true;
        //                    worksheet.Cell(row, column + i).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

        //                    worksheet.Cell(row + 1, column + i).Value = "Повторения/Вес";
        //                    worksheet.Cell(row + 1, column + i).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        //                    worksheet.Cell(row + 1, column + i).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        //                    worksheet.Cell(row + 1, column + i).Style.Font.Bold = true;
        //                    worksheet.Cell(row + 1, column + i).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

        //                    worksheet.Column(column + i).Width = 20;
        //                }

        //                var exercises = workoutRecords
        //                .GroupBy(w => w.Exercise)
        //                .OrderBy(g => g.Key);

        //                int tempRow = row + 2;
        //                foreach (var exercise in exercises)
        //                {
        //                    worksheet.Cell(tempRow, column).Value = exercise.Key;

        //                    int tempColumn = column + 1;
        //                    foreach (var set in exercise.OrderBy(s => s.SetNumber))
        //                    {
        //                        worksheet.Cell(tempRow, tempColumn).Value = $"{set.Reps}/{set.Weight}кг";
        //                        worksheet.Cell(tempRow, tempColumn).Style.Border.LeftBorder = XLBorderStyleValues.Thick;
        //                        worksheet.Cell(tempRow, tempColumn).Style.Border.RightBorder = XLBorderStyleValues.Thick;
        //                        worksheet.Cell(tempRow, tempColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        //                        worksheet.Cell(tempRow, tempColumn).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        //                        tempColumn++;
        //                    }
        //                    tempRow++;
        //                }
        //                row += exercises.Count() + 2;
        //                worksheet.Range(row, column, row + 1, column + 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#000000");
        //                worksheet.Range(row, column, row + 1, column + 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

        //                row += 2;
        //            }

        //            using (var stream = new MemoryStream())
        //            {
        //                workbook.SaveAs(stream);
        //                return stream.ToArray();
        //            }
        //        }
        //    }

        public async Task<byte[]> ExportWorkoutsToExcelAsync(long userId)
        {
            // Получаем все тренировки
            var workouts = await _databaseService.GetWorkoutsByWeekAsync(userId);

            Console.WriteLine($"ExportWorkoutsToExcelAsync: Retrieved {workouts.Count} workouts for userId {userId}");

            // Проверка на пустые тренировки
            if (!workouts.Any())
            {
                using var workbook1 = new XLWorkbook();
                var worksheet1 = workbook1.Worksheets.Add("Тренировки");
                worksheet1.Cell(1, 1).Value = "Нет данных о тренировках";
                using var stream1 = new MemoryStream();
                workbook1.SaveAs(stream1);
                return stream1.ToArray();
            }

            // Группируем по неделям (с понедельника по воскресенье)
            var weeks = workouts
                .GroupBy(w => GetWeekStartDate(w.StartTime))
                .OrderByDescending(g => g.Key) // От текущей недели к более старым
                .ToList();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Тренировки");
            worksheet.Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFFFF");

            int column = 1;

            foreach (var week in weeks)
            {
                var weekStart = week.Key;
                var weekWorkouts = week
                    .GroupBy(w => new { Date = w.StartTime.Date, w.WorkoutId })
                    .OrderBy(g => g.Key.Date);

                // Заголовок недели
                worksheet.Range(1, column, 2, column).Merge();
                worksheet.Cell(1, column).Value = $"Неделя с {weekStart:yyyy-MM-dd}";
                worksheet.Cell(1, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                worksheet.Cell(1, column).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                worksheet.Cell(1, column).Style.Fill.BackgroundColor = XLColor.FromHtml("#DDD9C4");
                worksheet.Cell(1, column).Style.Font.Bold = true;
                worksheet.Cell(1, column).Style.Font.FontSize = 14;

                worksheet.Column(column).Width = 60;
                worksheet.Row(1).Height = 30;

                // Заголовки подходов
                for (int i = 1; i <= 4; i++)
                {
                    worksheet.Cell(1, column + i).Value = $"Подход {i}";
                    worksheet.Cell(1, column + i).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    worksheet.Cell(1, column + i).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    worksheet.Cell(1, column + i).Style.Font.Bold = true;
                    worksheet.Cell(1, column + i).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

                    worksheet.Cell(2, column + i).Value = "Повторения/Вес";
                    worksheet.Cell(2, column + i).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    worksheet.Cell(2, column + i).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    worksheet.Cell(2, column + i).Style.Font.Bold = true;
                    worksheet.Cell(2, column + i).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;

                    worksheet.Column(column + i).Width = 20;
                }

                int row = 3;
                foreach (var workout in weekWorkouts)
                {
                    // Заголовок тренировки
                    worksheet.Range(row, column, row + 1, column).Merge();
                    worksheet.Cell(row, column).Value = $"Тренировка от {workout.Key.Date:yyyy-MM-dd}";
                    worksheet.Cell(row, column).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    worksheet.Cell(row, column).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    worksheet.Cell(row, column).Style.Fill.BackgroundColor = XLColor.FromHtml("#DDD9C4");
                    worksheet.Cell(row, column).Style.Font.Bold = true;
                    worksheet.Cell(row, column).Style.Font.FontSize = 14;

                    worksheet.Row(row).Height = 30;

                    var exercises = workout
                        .SelectMany(w => w.Exercises)
                        .GroupBy(e => e.Name)
                        .OrderBy(g => g.Key);

                    int tempRow = row + 2;
                    foreach (var exercise in exercises)
                    {
                        worksheet.Cell(tempRow, column).Value = exercise.Key;

                        int tempColumn = column + 1;
                        foreach (var set in exercise.SelectMany(e => e.Sets).OrderBy(s => s.SetNumber).Take(4)) 
                        {
                            worksheet.Cell(tempRow, tempColumn).Value = $"{set.Reps}/{set.Weight}кг";
                            worksheet.Cell(tempRow, tempColumn).Style.Border.LeftBorder = XLBorderStyleValues.Thick;
                            worksheet.Cell(tempRow, tempColumn).Style.Border.RightBorder = XLBorderStyleValues.Thick;
                            worksheet.Cell(tempRow, tempColumn).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                            worksheet.Cell(tempRow, tempColumn).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                            tempColumn++;
                        }
                        tempRow++;
                    }
                    row = tempRow;
                    worksheet.Range(row, column, row + 1, column + 4).Style.Fill.BackgroundColor = XLColor.FromHtml("#000000");
                    worksheet.Range(row, column, row + 1, column + 4).Style.Border.OutsideBorder = XLBorderStyleValues.Thick;
                    row += 2;
                }

                column += 6;
            }

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        private DateTime GetWeekStartDate(DateTime date)
        {
            int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            return date.AddDays(-diff).Date;
        }

        public async Task SetDefaultRepsAsync(ITelegramBotClient botClient, long chatId, int defaultReps, CancellationToken cancellationToken)
        {
            var settings = await _databaseService.GetUserSettingsAsync(chatId);
            settings.DefaultReps = defaultReps;
            await _databaseService.UpdateUserSettingsAsync(settings);
        }

        public async Task SetWorkoutsPerWeekAsync(ITelegramBotClient botClient, long chatId, int workoutsPerWeek, CancellationToken cancellationToken)
        {
            var settings = await _databaseService.GetUserSettingsAsync(chatId);
            settings.WorkoutsPerWeek = workoutsPerWeek;
            await _databaseService.UpdateUserSettingsAsync(settings);
        }
    }
}