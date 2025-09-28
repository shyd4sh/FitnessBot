using FitnessBot.Models;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace FitnessBot.Services
{
    public class DatabaseService
    {
        private readonly DataContext _context;

        public DatabaseService(DataContext context)
        {
            _context = context;
        }

        public async Task SaveWorkoutAsync(Workout workout)
        {
            await _context.Workouts.AddAsync(workout);
            await _context.SaveChangesAsync();
        }

        public async Task<List<string>> GetNthLastExerciseNames(long userId)
        {
            var lastWorkout = await _context.Workouts
                .Where(w => w.UserId == userId)
                .OrderByDescending(w => w.StartTime)
                .Include(w => w.Exercises)
                .FirstOrDefaultAsync();

            return lastWorkout?.Exercises.Select(e => e.Name).Distinct().ToList() ?? new List<string>();
        }

        public async Task<List<Workout>> GetWorkoutsByWeekAsync(long userId, DateTime? startOfWeek = null)
        {
            List<Workout> workouts;
            if (startOfWeek == null)
            {
                workouts = await _context.Workouts
                    .Where(w => w.UserId == userId)
                    .Include(w => w.Exercises)
                    .ThenInclude(e => e.Sets)
                    .ToListAsync();
            }
            else
            {
                var endOfWeek = startOfWeek?.AddDays(7);
                workouts = await _context.Workouts
                    .Where(w => w.UserId == userId && w.StartTime >= startOfWeek && w.StartTime < endOfWeek)
                    .Include(w => w.Exercises)
                    .ThenInclude(e => e.Sets)
                    .ToListAsync();
            }
            Console.WriteLine($"GetWorkoutsByWeekAsync: Retrieved {workouts.Count} workouts for user {userId}, startOfWeek: {startOfWeek:yyyy-MM-dd}");
            return workouts;
        }

        public async Task<UserSettings> GetUserSettingsAsync(long userId)
        {
            var settings = await _context.UserSettings
                .FirstOrDefaultAsync(u => u.UserId == userId);

            if (settings == null)
            {
                settings = new UserSettings
                {
                    UserId = userId,
                    DefaultReps = 10,
                    WorkoutsPerWeek = 3,
                    FirstSeen = DateTime.Now
                };
                await _context.UserSettings.AddAsync(settings);
                await _context.SaveChangesAsync();
            }

            return settings;
        }

        public async Task UpdateUserSettingsAsync(UserSettings settings)
        {
            _context.UserSettings.Update(settings);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> UserSettingsExistsAsync(long userId)
        {
            return await _context.UserSettings.AnyAsync(u => u.UserId == userId);
        }

        public async Task RegisterUserAsync(long userId)
        {
            if (!await UserSettingsExistsAsync(userId))
            {
                var settings = new UserSettings
                {
                    UserId = userId,
                    DefaultReps = 10,
                    WorkoutsPerWeek = 3,
                    FirstSeen = DateTime.Now
                };
                await _context.UserSettings.AddAsync(settings);
                await _context.SaveChangesAsync();
            }
        }
    }
}