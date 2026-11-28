using Microsoft.AspNetCore.Mvc;

namespace Backend.Tests.Unit;

// Unit tests for WorkoutsController (in-memory database, no HTTP).
public class WorkoutsControllerTests : IDisposable
{
    private readonly UnitTestDb _db = new();
    private readonly long _me;
    private readonly long _someoneElse;

    public WorkoutsControllerTests()
    {
        _me = _db.AddUser("me").Id;
        _someoneElse = _db.AddUser("someone_else").Id;
    }

    public void Dispose() => _db.Dispose();

    private WorkoutsController As(long userId) => UnitTestDb.As(new WorkoutsController(_db.Context), userId);

    private static DateTime Day(int day) => new(2026, 11, day, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task GetHistory_ReturnsNewestFirst_AndPagesWithOffset()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var w1 = _db.AddWorkout(_me, Day(1), (bench, [(80, 5)]));
        var w3 = _db.AddWorkout(_me, Day(3), (bench, [(80, 5)]));
        var w2 = _db.AddWorkout(_me, Day(2), (bench, [(80, 5)]));

        var page1 = UnitTestDb.Body(await As(_me).GetHistory(pastWorkoutQuantity: 2, offset: 0));
        var page2 = UnitTestDb.Body(await As(_me).GetHistory(pastWorkoutQuantity: 2, offset: 2));

        Assert.Equal([w3.Id, w2.Id], page1.Select(w => (long)w["Id"]!));
        Assert.Equal([w1.Id], page2.Select(w => (long)w["Id"]!));
    }

    [Fact]
    public async Task GetHistory_AddsUpSetsPerMuscleGroup()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var flyes = _db.AddExercise(_me, "Flyes", "Chest");
        var squat = _db.AddExercise(_me, "Squat", "Quads");
        _db.AddWorkout(_me, Day(1),
            (bench, [(80, 5), (80, 5), (80, 5)]),
            (flyes, [(20, 12), (20, 12)]),
            (squat, [(100, 5)]));

        var body = UnitTestDb.Body(await As(_me).GetHistory(pastWorkoutQuantity: 10));

        var groups = body.Single()["MuscleGroups"]!
            .ToDictionary(g => g["MuscleGroup"]!.ToString(), g => (int)g["Sets"]!);
        Assert.Equal(new Dictionary<string, int> { ["Chest"] = 5, ["Quads"] = 1 }, groups);
    }

    [Fact]
    public async Task GetHistory_ReturnsOnlyMyWorkouts()
    {
        var bench = _db.AddExercise(_someoneElse, "Bench Press", "Chest");
        _db.AddWorkout(_someoneElse, Day(1), (bench, [(80, 5)]));

        var body = UnitTestDb.Body(await As(_me).GetHistory(pastWorkoutQuantity: 10));

        Assert.Empty(body);
    }

    [Fact]
    public async Task GetWorkout_ReturnsEveryExerciseWithItsSets()
    {
        var bench = _db.AddExercise(_me, "Bench Press", "Chest");
        var squat = _db.AddExercise(_me, "Squat", "Quads");
        var workout = _db.AddWorkout(_me, Day(1), (bench, [(80, 5), (85, 3)]), (squat, [(100, 5)]));

        var body = UnitTestDb.Body(await As(_me).GetWorkout((int)workout.Id));

        var exercises = body["Exercises"]!.ToDictionary(
            e => e["Name"]!.ToString(),
            e => e["Sets"]!.Select(s => ((double)s["Kg"]!, (int)s["Reps"]!)).ToList());
        Assert.Equal([(80.0, 5), (85.0, 3)], exercises["Bench Press"]);
        Assert.Equal([(100.0, 5)], exercises["Squat"]);
    }

    [Fact]
    public async Task GetWorkout_ReturnsNotFound_ForSomeoneElsesWorkout()
    {
        var bench = _db.AddExercise(_someoneElse, "Bench Press", "Chest");
        var theirs = _db.AddWorkout(_someoneElse, Day(1), (bench, [(80, 5)]));

        var result = await As(_me).GetWorkout((int)theirs.Id);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task GetWorkout_ReturnsNotFound_ForAnIdThatDoesNotExist()
    {
        Assert.IsType<NotFoundResult>(await As(_me).GetWorkout(999_999));
    }
}
