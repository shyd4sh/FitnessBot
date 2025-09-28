using Microsoft.EntityFrameworkCore;
using FitnessBot.Models;

namespace FitnessBot.Services
{
    public class DataContext : DbContext
    {
        public DbSet<Workout> Workouts { get; set; }
        public DbSet<Exercise> Exercises { get; set; }
        public DbSet<Set> Sets { get; set; }
        public DbSet<UserSettings> UserSettings { get; set; }

        public DataContext(DbContextOptions<DataContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Workout>(entity =>
            {
                entity.HasKey(w => w.WorkoutId);
                entity.Property(w => w.UserId).IsRequired();
                entity.Property(w => w.StartTime).IsRequired();
            });

            modelBuilder.Entity<Exercise>(entity =>
            {
                entity.HasKey(e => new { e.WorkoutId, e.OrderNumber });
                entity.Property(e => e.Name).IsRequired();
                entity.Property(e => e.StartTime).IsRequired();
                entity.HasOne<Workout>()
                      .WithMany(w => w.Exercises)
                      .HasForeignKey(e => e.WorkoutId);
            });

            modelBuilder.Entity<Set>(entity =>
            {
                entity.HasKey(s => new { s.WorkoutId, s.OrderNumber, s.SetNumber });
                entity.Property(s => s.Reps).IsRequired();
                entity.Property(s => s.Weight).IsRequired();
                entity.HasOne<Exercise>()
                      .WithMany(e => e.Sets)
                      .HasForeignKey(s => new { s.WorkoutId, s.OrderNumber });
            });

            modelBuilder.Entity<UserSettings>(entity =>
            {
                entity.HasKey(u => u.UserId);
            });
        }
    }
}