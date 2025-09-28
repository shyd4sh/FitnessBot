using System;
using System.Collections.Generic;

namespace FitnessBot.Models
{
    public class Workout
    {
        public string WorkoutId { get; set; } = string.Empty;
        public long UserId { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public List<Exercise> Exercises { get; set; } = new List<Exercise>();
        public string CurrentExercise { get; set; } = string.Empty;
        public List<Set> CurrentSets { get; set; } = new List<Set>();
        public DateTime? ExerciseStartTime { get; set; }
        public bool IsWaitingForSet { get; set; }
        public List<int> TemporaryMessageIds { get; set; } = new List<int>();
    }

    public class Exercise
    {
        public string WorkoutId { get; set; } = string.Empty;
        public int OrderNumber { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime StartTime { get; set; }
        public DateTime? EndTime { get; set; }
        public List<Set> Sets { get; set; } = new List<Set>();
    }

    public class Set
    {
        public string WorkoutId { get; set; } = string.Empty;
        public int OrderNumber { get; set; }
        public int SetNumber { get; set; }
        public int Reps { get; set; }
        public double Weight { get; set; }
    }

    public class UserSettings
    {
        public long UserId { get; set; }
        public int DefaultReps { get; set; }
        public int WorkoutsPerWeek { get; set; }
        public DateTime? FirstSeen { get; set; }
    }
}