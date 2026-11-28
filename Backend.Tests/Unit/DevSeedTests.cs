using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Unit;

// Unit tests for the seed script (in-memory database).
public class DevSeedTests : IDisposable
{
    private readonly UnitTestDb _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Seed_CreatesTheUser_WithExercisesAndAProgram()
    {
        await DevSeed.SeedAsync(_db.Context, "demo", "Password123", "Demo User");

        var db = _db.Fresh();
        var user = await db.Users.SingleAsync();
        Assert.Equal(("demo", "Demo User"), (user.Username, user.FullName));
        Assert.True(BCrypt.Net.BCrypt.Verify("Password123", user.PasswordHash));
        Assert.NotEmpty(await db.Exercises.Where(e => e.UserId == user.Id).ToListAsync());

        var program = await db.Programs.SingleAsync(p => p.UserId == user.Id);
        var entryExercises = await db.ProgramEntries.Where(e => e.ProgramId == program.Id).Select(e => e.ExerciseId).ToListAsync();
        Assert.NotEmpty(entryExercises);
        Assert.All(entryExercises, id => Assert.True(db.Exercises.Any(e => e.Id == id && e.UserId == user.Id)));
    }

    [Fact]
    public async Task Seed_CanRunTwice_WithoutDuplicates_AndUpdatesThePassword()
    {
        await DevSeed.SeedAsync(_db.Context, "demo", "OldPassword", "Demo User");
        var db = _db.Fresh();
        var exercises = await db.Exercises.CountAsync();

        await DevSeed.SeedAsync(_db.Context, "demo", "NewPassword", "Demo User");

        db = _db.Fresh();
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(exercises, await db.Exercises.CountAsync());
        Assert.Equal(1, await db.Programs.CountAsync());
        Assert.Equal(4, await db.Workouts.CountAsync());
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPassword", (await db.Users.SingleAsync()).PasswordHash));
    }

    [Fact]
    public async Task Seed_AddsFourWorkouts_WithTotalsThatMatchTheirSets()
    {
        await DevSeed.SeedAsync(_db.Context, "demo", "Password123", "Demo User");

        var db = _db.Fresh();
        var workouts = await db.Workouts.Include(w => w.WorkoutEntries).ThenInclude(e => e.Sets).ToListAsync();
        Assert.Equal(4, workouts.Count);
        Assert.Equal(4, workouts.Select(w => w.CreatedAt!.Value.Date).Distinct().Count());
        Assert.All(workouts, w =>
        {
            var sets = w.WorkoutEntries.SelectMany(e => e.Sets).ToList();
            Assert.Equal(w.WorkoutEntries.Count, w.TotalExercises);
            Assert.Equal(sets.Count, w.TotalSets);
            Assert.Equal(sets.Sum(s => s.Reps), w.TotalReps);
            Assert.Equal(sets.Sum(s => s.Kg * s.Reps), w.TotalKg);
        });
    }

    [Fact]
    public async Task Seed_MakesTheLatestWorkoutTheOneTheAppShowsAsLastTime()
    {
        await DevSeed.SeedAsync(_db.Context, "demo", "Password123", "Demo User");
        var db = _db.Fresh();
        var user = await db.Users.SingleAsync();
        var bench = await db.Exercises.SingleAsync(e => e.Name == "Bench Press");

        var controller = UnitTestDb.As(new ExerciseController(db), user.Id);
        var body = UnitTestDb.Body(await controller.GetLastSetsData(bench.Id));

        Assert.Equal([(82.5, 5), (82.5, 5), (82.5, 4)], body["sets"]!.Select(s => ((double)s["Kg"]!, (int)s["Reps"]!)));
    }
}
