using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

// Fills the local database with a user, exercises, a program and some finished workouts.
// The username and password come from .env (SEED_USERNAME, SEED_PASSWORD, SEED_FULL_NAME).
public static class DevSeed
{
    // The seeded exercises.
    private static readonly (string Name, string MuscleGroup)[] Exercises =
    [
        ("Bench Press", "Chest"),
        ("Incline Dumbbell Press", "Chest"),
        ("Overhead Press", "Shoulders"),
        ("Lateral Raise", "Shoulders"),
        ("Triceps Pushdown", "Triceps"),
        ("Pull-up", "Back"),
        ("Barbell Row", "Back"),
        ("Barbell Curl", "Biceps"),
        ("Squat", "Quads"),
        ("Romanian Deadlift", "Hamstrings"),
        ("Hip Thrust", "Glutes"),
        ("Calf Raise", "Calves"),
        ("Plank", "Core"),
    ];

    // Seed programs.
    private static readonly (string Name, string[] Exercises)[] Programs =
    [
        ("Push Day", ["Bench Press", "Incline Dumbbell Press", "Overhead Press", "Lateral Raise", "Triceps Pushdown"]),
    ];

    // Seed finisheded workouts.
    private static readonly (string Name, int DaysAgo, (string Exercise, (double Kg, int Reps)[] Sets)[] Exercises)[] Workouts =
    [
        ("Seed: Push Day 1", 9,
        [
            ("Bench Press", [(80, 5), (80, 5), (80, 5)]),
            ("Incline Dumbbell Press", [(26, 10), (26, 10)]),
            ("Overhead Press", [(50, 6), (50, 6)]),
            ("Lateral Raise", [(10, 12), (10, 12)]),
            ("Triceps Pushdown", [(25, 12), (25, 12)]),
        ]),
        ("Seed: Pull Day", 7,
        [
            ("Pull-up", [(10, 6), (10, 6), (10, 5)]),
            ("Barbell Row", [(70, 8), (70, 8), (70, 8)]),
            ("Barbell Curl", [(30, 10), (30, 10)]),
        ]),
        ("Seed: Leg Day", 5,
        [
            ("Squat", [(100, 5), (100, 5), (100, 5)]),
            ("Romanian Deadlift", [(90, 8), (90, 8)]),
            ("Hip Thrust", [(120, 10), (120, 10)]),
            ("Calf Raise", [(60, 12), (60, 12), (60, 12)]),
        ]),
        ("Seed: Push Day 2", 2,
        [
            ("Bench Press", [(82.5, 5), (82.5, 5), (82.5, 4)]),
            ("Incline Dumbbell Press", [(28, 10), (28, 9)]),
            ("Overhead Press", [(52.5, 6), (52.5, 5)]),
            ("Lateral Raise", [(10, 14), (10, 12)]),
            ("Triceps Pushdown", [(27.5, 12), (27.5, 10)]),
        ]),
    ];

    public static async Task RunAsync(IServiceProvider services, IConfiguration config, IHostEnvironment env)
    {
        if (!env.IsDevelopment())
            throw new InvalidOperationException("Seeding is only allowed in Development.");

        var username = config["SEED_USERNAME"];
        var password = config["SEED_PASSWORD"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Set SEED_USERNAME and SEED_PASSWORD in .env (see .env.example).");

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var summary = await SeedAsync(db, username, password, config["SEED_FULL_NAME"] ?? username);
        Console.WriteLine(summary);
    }

    public static async Task<string> SeedAsync(AppDbContext db, string username, string password, string fullName)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);
        var userCreated = user == null;
        if (user == null)
        {
            user = new User { Username = username, CreatedAt = DateTime.UtcNow };
            db.Users.Add(user);
        }
        user.FullName = fullName;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
        await db.SaveChangesAsync();

        var existing = await db.Exercises
            .Where(e => e.UserId == user.Id && !e.IsDeleted)
            .Select(e => e.Name)
            .ToListAsync();
        var newExercises = Exercises
            .Where(e => !existing.Contains(e.Name))
            .Select(e => new Exercise { UserId = user.Id, Name = e.Name, MuscleGroup = e.MuscleGroup, CreatedAt = DateTime.UtcNow })
            .ToList();
        db.Exercises.AddRange(newExercises);
        await db.SaveChangesAsync();

        var exerciseIds = await db.Exercises
            .Where(e => e.UserId == user.Id && !e.IsDeleted)
            .ToDictionaryAsync(e => e.Name, e => e.Id);
        var existingPrograms = await db.Programs.Where(p => p.UserId == user.Id).Select(p => p.Name).ToListAsync();

        var programsAdded = 0;
        foreach (var (name, exerciseNames) in Programs.Where(p => !existingPrograms.Contains(p.Name)))
        {
            var unknown = exerciseNames.Where(n => !exerciseIds.ContainsKey(n)).ToList();
            if (unknown.Count > 0)
                throw new InvalidOperationException($"Program \"{name}\" uses exercises that are not seeded: {string.Join(", ", unknown)}");

            var program = new Models.Program { UserId = user.Id, Name = name, CreatedAt = DateTime.UtcNow };
            db.Programs.Add(program);
            await db.SaveChangesAsync();
            db.ProgramEntries.AddRange(exerciseNames.Select(n => new ProgramEntry { ProgramId = program.Id, ExerciseId = exerciseIds[n] }));
            await db.SaveChangesAsync();
            programsAdded++;
        }

        var existingWorkouts = await db.Workouts.Where(w => w.UserId == user.Id).Select(w => w.Name).ToListAsync();
        var workoutsAdded = 0;
        foreach (var (name, daysAgo, exercises) in Workouts.Where(w => !existingWorkouts.Contains(w.Name)))
        {
            var unknown = exercises.Select(e => e.Exercise).Where(n => !exerciseIds.ContainsKey(n)).ToList();
            if (unknown.Count > 0)
                throw new InvalidOperationException($"Workout \"{name}\" uses exercises that are not seeded: {string.Join(", ", unknown)}");

            var sets = exercises.SelectMany(e => e.Sets).ToList();
            var workout = new Workout
            {
                UserId = user.Id,
                Name = name,
                CreatedAt = DateTime.UtcNow.AddDays(-daysAgo),
                TotalExercises = exercises.Length,
                TotalSets = sets.Count,
                TotalReps = sets.Sum(s => s.Reps),
                TotalKg = sets.Sum(s => s.Kg * s.Reps),
            };
            db.Workouts.Add(workout);
            await db.SaveChangesAsync();

            foreach (var (exerciseName, exerciseSets) in exercises)
            {
                var entry = new WorkoutEntry { WorkoutId = workout.Id, ExerciseId = exerciseIds[exerciseName] };
                db.WorkoutEntries.Add(entry);
                await db.SaveChangesAsync();
                foreach (var (kg, reps) in exerciseSets)
                {
                    db.Sets.Add(new Set { WorkoutEntryId = entry.Id, Kg = kg, Reps = reps });
                    await db.SaveChangesAsync();
                }
            }
            workoutsAdded++;
        }

        return $"Seeded user \"{username}\" ({(userCreated ? "created" : "already existed, password updated")}): " +
               $"{newExercises.Count} exercise(s), {programsAdded} program(s) and {workoutsAdded} workout(s) added.";
    }
}
