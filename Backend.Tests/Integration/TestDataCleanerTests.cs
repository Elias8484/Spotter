using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Integration;

// Checks that the cleanup deletes everything.
public class TestDataCleanerTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    // One row in every table.
    private static async Task FillEveryTable(TestUser user)
    {
        var bench = await CreateExerciseAsync(user, "Bench Press", "Chest");
        await SaveWorkoutAsync(user, (bench, "notes", [(80, 5), (85, 3)]));
        (await user.Client.PostAsJsonAsync("/api/exercises/saveProgram", new { name = "Push Day", exerciseIds = new[] { bench } })).EnsureSuccessStatusCode();
    }

    private Task<int> RowsOwnedBy(long userId) => QueryDbAsync(async db =>
        await db.Users.CountAsync(u => u.Id == userId)
        + await db.Exercises.CountAsync(e => e.UserId == userId)
        + await db.Workouts.CountAsync(w => w.UserId == userId)
        + await db.WorkoutEntries.CountAsync(e => db.Workouts.Any(w => w.Id == e.WorkoutId && w.UserId == userId))
        + await db.Sets.CountAsync(s => db.WorkoutEntries.Any(e => e.Id == s.WorkoutEntryId && db.Workouts.Any(w => w.Id == e.WorkoutId && w.UserId == userId)))
        + await db.Programs.CountAsync(p => p.UserId == userId)
        + await db.ProgramEntries.CountAsync(e => db.Programs.Any(p => p.Id == e.ProgramId && p.UserId == userId)));

    [Fact]
    public async Task DeleteUsers_RemovesEverythingTheUserCreated()
    {
        var user = await CreateUserAsync();
        await FillEveryTable(user);
        // user + exercise + workout + entry + 2 sets + program + program entry
        Assert.Equal(8, await RowsOwnedBy(user.Id));

        await TestDataCleaner.DeleteUsersAsync(Factory.Services, [user.Id]);

        Assert.Equal(0, await RowsOwnedBy(user.Id));
    }

    [Fact]
    public async Task DeleteUsers_LeavesOtherUsersDataAlone()
    {
        var deleted = await CreateUserAsync();
        var kept = await CreateUserAsync();
        await FillEveryTable(deleted);
        await FillEveryTable(kept);

        await TestDataCleaner.DeleteUsersAsync(Factory.Services, [deleted.Id]);

        Assert.Equal(8, await RowsOwnedBy(kept.Id));
    }
}
