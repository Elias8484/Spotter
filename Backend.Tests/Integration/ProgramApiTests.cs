using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Backend.Tests.Integration;

public class ProgramApiTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    private static async Task SaveProgramAsync(TestUser user, string name, params long[] exerciseIds)
    {
        var res = await user.Client.PostAsJsonAsync("/api/exercises/saveProgram", new { name, exerciseIds });
        res.EnsureSuccessStatusCode();
    }

    private static async Task<JsonElement> ProgramsOf(TestUser user) =>
        await user.Client.GetFromJsonAsync<JsonElement>("/api/exercises/getPrograms");

    [Fact]
    public async Task SavedProgram_IsReturnedWithItsExerciseIds()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");
        var dips = await CreateExerciseAsync(me, "Dips", "Triceps");

        await SaveProgramAsync(me, "Push Day", bench, dips);

        var program = Assert.Single((await ProgramsOf(me)).EnumerateArray());
        Assert.Equal("Push Day", program.GetProperty("name").GetString());
        Assert.Equal([bench.ToString(), dips.ToString()], program.GetProperty("exercises").EnumerateArray().Select(e => e.GetString()).Order());
    }

    [Fact]
    public async Task DeletedProgram_IsGone_TogetherWithItsEntries()
    {
        var me = await CreateUserAsync();
        var bench = await CreateExerciseAsync(me, "Bench Press", "Chest");
        await SaveProgramAsync(me, "Push Day", bench);
        var programId = long.Parse((await ProgramsOf(me))[0].GetProperty("id").GetString()!);

        var res = await me.Client.DeleteAsync($"/api/exercises/deleteProgram/{programId}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(0, (await ProgramsOf(me)).GetArrayLength());
        Assert.Equal(0, await QueryDbAsync(db => db.ProgramEntries.CountAsync(e => e.ProgramId == programId)));
    }

    [Fact]
    public async Task DeletingSomeoneElsesProgram_ReturnsNotFound()
    {
        var me = await CreateUserAsync();
        var someoneElse = await CreateUserAsync();
        var squat = await CreateExerciseAsync(someoneElse, "Squat", "Quads");
        await SaveProgramAsync(someoneElse, "Leg Day", squat);
        var theirProgram = (await ProgramsOf(someoneElse))[0].GetProperty("id").GetString();

        var res = await me.Client.DeleteAsync($"/api/exercises/deleteProgram/{theirProgram}");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal(1, (await ProgramsOf(someoneElse)).GetArrayLength());
    }
}
