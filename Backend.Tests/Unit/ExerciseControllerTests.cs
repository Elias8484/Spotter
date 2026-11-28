using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ExerciseController;

namespace Backend.Tests.Unit;

// Unit tests for ExerciseController
public class ExerciseControllerTests : IDisposable
{
    private readonly UnitTestDb _db = new();
    private readonly long _me;
    private readonly long _someoneElse;

    public ExerciseControllerTests()
    {
        _me = _db.AddUser("me").Id;
        _someoneElse = _db.AddUser("someone_else").Id;
    }

    public void Dispose() => _db.Dispose();

    private ExerciseController As(long userId) => UnitTestDb.As(new ExerciseController(_db.Context), userId);

    // ---- Exercise library ----

    [Fact]
    public async Task GetExercises_ReturnsOnlyMyExercises_ThatAreNotDeleted()
    {
        _db.AddExercise(_me, "Bench Press", "Chest");
        _db.AddExercise(_me, "Old Curl", "Biceps", isDeleted: true);
        _db.AddExercise(_someoneElse, "Their Squat", "Quads");

        var body = UnitTestDb.Body(await As(_me).GetExercises());

        Assert.Equal(["Bench Press"], body.Select(e => e["Name"]!.ToString()));
    }

    [Fact]
    public async Task CreateExercise_SavesItForTheCurrentUser()
    {
        await As(_me).CreateExercise(new CreateExerciseRequest("Dips", "Triceps"));

        var saved = await _db.Fresh().Exercises.SingleAsync();
        Assert.Equal(("Dips", "Triceps", _me, false), (saved.Name, saved.MuscleGroup, saved.UserId, saved.IsDeleted));
    }

    [Fact]
    public async Task DeleteExercise_OnlyMarksItDeleted_SoOldWorkoutsKeepTheirName()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");

        var result = await As(_me).DeleteExercise(bench.Id);

        Assert.IsType<NoContentResult>(result);
        Assert.True((await _db.Fresh().Exercises.SingleAsync()).IsDeleted);
    }

    [Fact]
    public async Task DeleteExercise_ReturnsNotFound_ForSomeoneElsesExercise()
    {
        var theirs = _db.AddExercise(_someoneElse, "Their Squat", "Quads");

        var result = await As(_me).DeleteExercise(theirs.Id);

        Assert.IsType<NotFoundResult>(result);
        Assert.False((await _db.Fresh().Exercises.SingleAsync()).IsDeleted);
    }

    // ---- Saving a workout ----

    [Fact]
    public async Task SaveWorkout_SavesEntriesAndSets_AndCalculatesTotals()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var squat = _db.AddExercise(_me, "Squat", "Quads");

        await As(_me).SaveWorkout(new SaveWorkoutRequest("My Workout",
        [
            new ExerciseRequest(bench.Id, null, [new SetRequest(80, 5), new SetRequest(85, 3)]),
            new ExerciseRequest(squat.Id, null, [new SetRequest(100, 5)]),
        ]));

        var db = _db.Fresh();
        var workout = await db.Workouts.SingleAsync();
        Assert.Equal(_me, workout.UserId);
        Assert.Equal(2, workout.TotalExercises);
        Assert.Equal(3, workout.TotalSets);
        Assert.Equal(13, workout.TotalReps);
        Assert.Equal(80 * 5 + 85 * 3 + 100 * 5, workout.TotalKg);
        Assert.Equal(2, await db.WorkoutEntries.CountAsync(e => e.WorkoutId == workout.Id));
        Assert.Equal([80.0, 85.0, 100.0], await db.Sets.OrderBy(s => s.Id).Select(s => s.Kg).ToListAsync());
    }

    [Fact]
    public async Task SaveWorkout_SkipsEmptySets_AndExercisesWithOnlyEmptySets()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var squat = _db.AddExercise(_me, "Squat", "Quads");

        await As(_me).SaveWorkout(new SaveWorkoutRequest("My Workout",
        [
            new ExerciseRequest(bench.Id, null, [new SetRequest(80, 5), new SetRequest(0, 0)]),
            new ExerciseRequest(squat.Id, null, [new SetRequest(0, 0)]),
        ]));

        var db = _db.Fresh();
        var workout = await db.Workouts.SingleAsync();
        Assert.Equal(1, workout.TotalExercises);
        Assert.Equal(1, workout.TotalSets);
        Assert.Equal(1, await db.WorkoutEntries.CountAsync());
        Assert.Equal(1, await db.Sets.CountAsync());
    }

    [Fact]
    public async Task SaveWorkout_StoresTheNotesOnTheExercise()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");

        await As(_me).SaveWorkout(new SaveWorkoutRequest("My Workout",
            [new ExerciseRequest(bench.Id, "Paused reps", [new SetRequest(80, 5)])]));

        Assert.Equal("Paused reps", (await _db.Fresh().Exercises.SingleAsync()).Notes);
    }

    [Fact]
    public async Task SaveWorkout_WithoutNotes_StillSaves_AndKeepsTheOldNotes()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        await As(_me).SaveWorkout(new SaveWorkoutRequest("Day 1", [new ExerciseRequest(bench.Id, "Paused reps", [new SetRequest(80, 5)])]));

        var result = await As(_me).SaveWorkout(new SaveWorkoutRequest("Day 2", [new ExerciseRequest(bench.Id, null, [new SetRequest(82.5, 5)])]));

        Assert.IsType<OkObjectResult>(result);
        var db = _db.Fresh();
        Assert.Equal(2, await db.Sets.CountAsync());
        Assert.Equal("Paused reps", (await db.Exercises.SingleAsync()).Notes);
    }

    // ---- Last time's sets ----

    [Fact]
    public async Task GetLastExerciseData_ReturnsTheSetsFromTheMostRecentWorkout_InOrder()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        _db.AddWorkout(_me, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc), (bench, [(70, 8)]));
        _db.AddWorkout(_me, new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc), (bench, [(80, 5), (85, 3)]));
        _db.AddWorkout(_me, new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc), (bench, [(75, 6)]));

        var body = UnitTestDb.Body(await As(_me).GetLastSetsData(bench.Id));

        Assert.Equal([(80.0, 5), (85.0, 3)], body["sets"]!.Select(s => ((double)s["Kg"]!, (int)s["Reps"]!)));
    }

    [Fact]
    public async Task GetLastExerciseData_IgnoresOtherUsersWorkouts()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        _db.AddWorkout(_someoneElse, DateTime.UtcNow, (bench, [(200, 1)]));

        var body = UnitTestDb.Body(await As(_me).GetLastSetsData(bench.Id));

        Assert.Empty(body["sets"]!);
    }

    [Fact]
    public async Task GetLastExerciseData_ReturnsNoSets_WhenTheExerciseWasNeverDone()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");

        var body = UnitTestDb.Body(await As(_me).GetLastSetsData(bench.Id));

        Assert.Empty(body["sets"]!);
    }

    // ---- Programs ----

    [Fact]
    public async Task SaveProgram_SavesOneEntryPerExercise_AndGetProgramsReturnsThem()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var dips = _db.AddExercise(_me, "Dips", "Triceps");

        await As(_me).SaveProgram(new SaveProgramRequest("Push Day", [bench.Id, dips.Id]));
        var body = UnitTestDb.Body(await As(_me).GetPrograms());

        var program = Assert.Single(body);
        Assert.Equal("Push Day", program["name"]!.ToString());
        // The app expects the ids as strings.
        Assert.Equal([bench.Id.ToString(), dips.Id.ToString()], program["exercises"]!.Select(e => e.ToString()));
    }

    [Fact]
    public async Task GetPrograms_ReturnsOnlyMyPrograms()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        await As(_someoneElse).SaveProgram(new SaveProgramRequest("Their Program", [bench.Id]));

        var body = UnitTestDb.Body(await As(_me).GetPrograms());

        Assert.Empty(body);
    }

    [Fact]
    public async Task DeleteProgram_RemovesTheProgramAndItsEntries()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        await As(_me).SaveProgram(new SaveProgramRequest("Push Day", [bench.Id]));
        var programId = (await _db.Fresh().Programs.SingleAsync()).Id;

        var result = await As(_me).DeleteProgram(programId);

        Assert.IsType<OkResult>(result);
        var db = _db.Fresh();
        Assert.Equal(0, await db.Programs.CountAsync());
        Assert.Equal(0, await db.ProgramEntries.CountAsync());
    }

    [Fact]
    public async Task DeleteProgram_ReturnsNotFound_ForSomeoneElsesProgram()
    {
        var bench = _db.AddExercise(_someoneElse, "Bench Press", "Chest");
        await As(_someoneElse).SaveProgram(new SaveProgramRequest("Their Program", [bench.Id]));
        var programId = (await _db.Fresh().Programs.SingleAsync()).Id;

        var result = await As(_me).DeleteProgram(programId);

        Assert.IsType<NotFoundResult>(result);
        Assert.Equal(1, await _db.Fresh().Programs.CountAsync());
    }
}
