using System.Security.Claims;
using Backend.Data;
using Backend.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;

namespace Backend.Tests.Unit;

public sealed class UnitTestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public AppDbContext Context { get; }

    public UnitTestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        Context = new AppDbContext(_options);
        Context.Database.EnsureCreated();
    }

    // A new context, to check what was really saved.
    public AppDbContext Fresh() => new(_options);

    // Makes the controller act as if this user is logged in.
    public static T As<T>(T controller, long userId) where T : ControllerBase
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) },
        };
        return controller;
    }

    public User AddUser(string username = "lifter")
    {
        var user = new User { FullName = "Test User", Username = username, PasswordHash = "x", CreatedAt = DateTime.UtcNow };
        Context.Users.Add(user);
        Context.SaveChanges();
        return user;
    }

    public Exercise AddExercise(long userId, string name, string muscleGroup, bool isDeleted = false)
    {
        var exercise = new Exercise { UserId = userId, Name = name, MuscleGroup = muscleGroup, IsDeleted = isDeleted, CreatedAt = DateTime.UtcNow };
        Context.Exercises.Add(exercise);
        Context.SaveChanges();
        return exercise;
    }

    // Adds a workout directly, so the test can pick the date.
    public Workout AddWorkout(long userId, DateTime createdAt, params (Exercise exercise, (double kg, int reps)[] sets)[] entries)
    {
        var workout = new Workout { UserId = userId, Name = "seeded", CreatedAt = createdAt };
        Context.Workouts.Add(workout);
        Context.SaveChanges();

        foreach (var (exercise, sets) in entries)
        {
            var entry = new WorkoutEntry { WorkoutId = workout.Id, ExerciseId = exercise.Id };
            Context.WorkoutEntries.Add(entry);
            Context.SaveChanges();
            foreach (var (kg, reps) in sets)
                Context.Sets.Add(new Set { WorkoutEntryId = entry.Id, Kg = kg, Reps = reps });
        }
        Context.SaveChanges();
        return workout;
    }

    // Reads the body of an Ok(...) result as JSON.
    public static JToken Body(IActionResult result)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        return JToken.FromObject(ok.Value!);
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
