using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Integration;

public class ExerciseApiTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private static async Task<List<string>> LibraryNames(TestUser user)
    {
        var library = await user.Client.GetFromJsonAsync<JsonElement>("/api/exercises/getExercises");
        return library.EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();
    }

    [Fact]
    public async Task CreatedExercise_ShowsUpInMyLibrary_ButNotInSomeoneElses()
    {
        var me = await CreateUserAsync();
        var someoneElse = await CreateUserAsync();

        await CreateExerciseAsync(me, "Bench Press", "Chest");

        Assert.Equal(["Bench Press"], await LibraryNames(me));
        Assert.Empty(await LibraryNames(someoneElse));
    }

    [Fact]
    public async Task DeletedExercise_LeavesTheLibrary_ButStaysInTheDatabaseForOldWorkouts()
    {
        var me = await CreateUserAsync();
        var benchId = await CreateExerciseAsync(me, "Bench Press", "Chest");

        var res = await me.Client.DeleteAsync($"/api/exercises/deleteExercise/{benchId}");

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Empty(await LibraryNames(me));
        Assert.True(await QueryDbAsync(db => db.Exercises.Where(e => e.Id == benchId).Select(e => e.IsDeleted).SingleAsync()));
    }

    [Fact]
    public async Task DeletingSomeoneElsesExercise_ReturnsNotFound()
    {
        var me = await CreateUserAsync();
        var someoneElse = await CreateUserAsync();
        var theirId = await CreateExerciseAsync(someoneElse, "Squat", "Quads");

        var res = await me.Client.DeleteAsync($"/api/exercises/deleteExercise/{theirId}");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal(["Squat"], await LibraryNames(someoneElse));
    }
}
