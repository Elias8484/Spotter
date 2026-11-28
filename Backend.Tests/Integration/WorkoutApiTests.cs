using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Integration;

public class WorkoutApiTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task SaveWorkout_StoresTheWorkoutEntriesSetsAndTotals()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");
        var squat = await CreateExerciseAsync(me, "Squat", "Quads");

        var res = await SaveWorkoutAsync(me,
            (bench, "Paused reps", [(80, 5), (85, 3)]),
            (squat, "", [(100, 5), (0, 0)]));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var workoutId = await LatestWorkoutIdAsync(me);
        var workout = await QueryDbAsync(db => db.Workouts.SingleAsync(w => w.Id == workoutId));
        Assert.Equal((2, 3, 13.0, 80 * 5 + 85 * 3 + 100 * 5.0), (workout.TotalExercises, workout.TotalSets, workout.TotalReps, workout.TotalKg));

        var storedSets = await QueryDbAsync(db => db.Sets
            .Where(s => db.WorkoutEntries.Any(e => e.Id == s.WorkoutEntryId && e.WorkoutId == workoutId))
            .OrderBy(s => s.Id)
            .Select(s => new { s.Kg, s.Reps })
            .ToListAsync());
        Assert.Equal([(80.0, 5), (85.0, 3), (100.0, 5)], storedSets.Select(s => (s.Kg, s.Reps)));
        Assert.Equal("Paused reps", await QueryDbAsync(db => db.Exercises.Where(e => e.Id == bench).Select(e => e.Notes).SingleAsync()));
    }

    [Fact]
    public async Task SaveWorkout_WithoutNotes_StillSaves()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");

        var res = await SaveWorkoutAsync(me, (bench, null, [(80, 5)]));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(1, await QueryDbAsync(db => db.Workouts.CountAsync(w => w.UserId == me.Id)));
    }

    [Fact]
    public async Task SavedWorkout_ShowsUpInHistory_AndInTheDetailView()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");
        var flyes = await CreateExerciseAsync(me, "Flyes", "Chest");
        await SaveWorkoutAsync(me, (bench, "", [(80, 5), (80, 5)]), (flyes, "", [(20, 12)]));

        var history = await me.Client.GetFromJsonAsync<JsonElement>("/api/workouts/getHistory?pastWorkoutQuantity=5");
        var summary = Assert.Single(history.EnumerateArray());
        var chest = Assert.Single(summary.GetProperty("muscleGroups").EnumerateArray());
        Assert.Equal(("Chest", 3), (chest.GetProperty("muscleGroup").GetString(), chest.GetProperty("sets").GetInt32()));

        var detail = await me.Client.GetFromJsonAsync<JsonElement>($"/api/workouts/getWorkout/{summary.GetProperty("id").GetInt64()}");
        var names = detail.GetProperty("exercises").EnumerateArray().Select(e => e.GetProperty("name").GetString());
        Assert.Equal(["Bench Press", "Flyes"], names.Order());
    }

    [Fact]
    public async Task LastExerciseData_ReturnsTheSetsFromTheMostRecentWorkout()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");
        await SaveWorkoutAsync(me, (bench, "", [(75, 8)]));
        await SaveWorkoutAsync(me, (bench, "", [(80, 5), (85, 3)]));

        var last = await me.Client.GetFromJsonAsync<JsonElement>($"/api/exercises/getLastExerciseData/{bench}");

        var sets = last.GetProperty("sets").EnumerateArray().Select(s => (s.GetProperty("kg").GetDouble(), s.GetProperty("reps").GetInt32()));
        Assert.Equal([(80.0, 5), (85.0, 3)], sets);
    }

    [Fact]
    public async Task SomeoneElsesWorkout_ReturnsNotFound_AndIsNotInMyHistory()
    {
        var me = await CreateUserAsync();
        var someoneElse = await CreateUserAsync();
        var squat = await CreateExerciseAsync(someoneElse, "Squat", "Quads");
        await SaveWorkoutAsync(someoneElse, (squat, "", [(100, 5)]));
        var theirWorkout = await LatestWorkoutIdAsync(someoneElse);

        var detail = await me.Client.GetAsync($"/api/workouts/getWorkout/{theirWorkout}");
        var myHistory = await me.Client.GetFromJsonAsync<JsonElement>("/api/workouts/getHistory?pastWorkoutQuantity=5");

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(0, myHistory.GetArrayLength());
    }
}
