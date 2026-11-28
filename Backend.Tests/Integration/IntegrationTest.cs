using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Backend.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests.Integration;

public record TestUser(long Id, string Username, string Password, HttpClient Client);

// Base class for integration tests. Users created in a test are deleted after it.
[Collection(DatabaseCollection.Name)]
public abstract class IntegrationTest : IAsyncLifetime
{
    protected const string Password = "TestPassword123";

    protected readonly CustomWebApplicationFactory Factory;
    private readonly List<long> _createdUserIds = [];

    protected IntegrationTest(DatabaseFixture fixture) => Factory = fixture.Factory;

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => TestDataCleaner.DeleteUsersAsync(Factory.Services, _createdUserIds);

    // For tests that register a user themselves, so it still gets deleted.
    protected void TrackUser(long userId) => _createdUserIds.Add(userId);

    // Creates and logs in a new user.
    protected async Task<TestUser> CreateUserAsync()
    {
        var username = TestDataCleaner.NewUsername();
        var client = Factory.CreateClient();

        var register = await client.PostAsJsonAsync("/api/auth/register", new { fullName = "Integration Test", username, password = Password });
        register.EnsureSuccessStatusCode();
        var id = (await ReadJson(register)).GetProperty("id").GetInt64();
        TrackUser(id);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { username, password = Password });
        login.EnsureSuccessStatusCode();
        var token = (await ReadJson(login)).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return new TestUser(id, username, Password, client);
    }

    protected static async Task<long> CreateExerciseAsync(TestUser user, string name, string muscleGroup)
    {
        var res = await user.Client.PostAsJsonAsync("/api/exercises/createNewExercise", new { name, muscleGroup });
        res.EnsureSuccessStatusCode();
        return (await ReadJson(res)).GetProperty("id").GetInt64();
    }

    // Saves a workout. Each exercise is (id, notes, sets).
    protected static async Task<HttpResponseMessage> SaveWorkoutAsync(TestUser user, params (long exerciseId, string? notes, (double kg, int reps)[] sets)[] exercises)
    {
        return await user.Client.PostAsJsonAsync("/api/exercises/saveWorkout", new
        {
            name = "My Workout",
            exercises = exercises.Select(e => new
            {
                exerciseId = e.exerciseId,
                notes = e.notes,
                sets = e.sets.Select(s => new { kg = s.kg, reps = s.reps }),
            }),
        });
    }

    // Id of the user's newest workout.
    protected static async Task<long> LatestWorkoutIdAsync(TestUser user)
    {
        var history = await user.Client.GetFromJsonAsync<JsonElement>("/api/workouts/getHistory?pastWorkoutQuantity=1");
        return history[0].GetProperty("id").GetInt64();
    }

    // Reads directly from the database.
    protected async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected static async Task<JsonElement> ReadJson(HttpResponseMessage res) =>
        await res.Content.ReadFromJsonAsync<JsonElement>();
}
