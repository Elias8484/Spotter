using Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Integration;

// Deletes test users and everything they own, so tests don't see each other's data.
public static class TestDataCleaner
{
    public static string NewUsername() => "it_test_" + Guid.NewGuid().ToString("N");
    public static async Task DeleteUsersAsync(IServiceProvider services, IReadOnlyCollection<long> userIds)
    {
        if (userIds.Count == 0) return;
        var ids = userIds.Distinct().ToList();

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();

        var workoutIds = db.Workouts.Where(w => ids.Contains(w.UserId)).Select(w => w.Id);
        var programIds = db.Programs.Where(p => ids.Contains(p.UserId)).Select(p => p.Id);
        var entryIds = db.WorkoutEntries.Where(e => workoutIds.Contains(e.WorkoutId)).Select(e => e.Id);

        await db.Sets.Where(s => entryIds.Contains(s.WorkoutEntryId)).ExecuteDeleteAsync();
        await db.WorkoutEntries.Where(e => workoutIds.Contains(e.WorkoutId)).ExecuteDeleteAsync();
        await db.Workouts.Where(w => ids.Contains(w.UserId)).ExecuteDeleteAsync();
        await db.ProgramEntries.Where(e => programIds.Contains(e.ProgramId)).ExecuteDeleteAsync();
        await db.Programs.Where(p => ids.Contains(p.UserId)).ExecuteDeleteAsync();
        await db.Exercises.Where(e => ids.Contains(e.UserId)).ExecuteDeleteAsync();
        await db.Users.Where(u => ids.Contains(u.Id)).ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }
}
