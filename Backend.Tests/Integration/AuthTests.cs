using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Backend.Tests.Integration;

public class AuthTests(DatabaseFixture fixture) : IntegrationTest(fixture)
{
    [Fact]
    public async Task Register_ReturnsTheNewUser_WithoutThePasswordHash()
    {
        var username = TestDataCleaner.NewUsername();
        var res = await Factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { fullName = "Test User", username, password = Password });

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await ReadJson(res);
        TrackUser(body.GetProperty("id").GetInt64());
        Assert.Equal(username, body.GetProperty("username").GetString());
        Assert.False(body.TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task Register_ReturnsConflict_WhenTheUsernameIsTaken()
    {
        var existing = await CreateUserAsync();

        var res = await Factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { fullName = "Test User", username = existing.Username, password = Password });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsAToken_ThatOpensProtectedEndpoints()
    {
        var user = await CreateUserAsync();

        var res = await user.Client.GetAsync("/api/exercises/getExercises");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_WithAWrongPassword()
    {
        var user = await CreateUserAsync();

        var res = await Factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = user.Username, password = "WrongPassword" });

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/exercises/getExercises")]
    [InlineData("GET", "/api/exercises/getPrograms")]
    [InlineData("GET", "/api/exercises/getLastExerciseData/1")]
    [InlineData("POST", "/api/exercises/saveWorkout")]
    [InlineData("DELETE", "/api/exercises/deleteExercise/1")]
    [InlineData("GET", "/api/workouts/getHistory?pastWorkoutQuantity=5")]
    [InlineData("GET", "/api/workouts/getWorkout/1")]
    public async Task ProtectedEndpoints_ReturnUnauthorized_WithoutAValidToken(string method, string path)
    {
        var anonymous = Factory.CreateClient();
        var forged = Factory.CreateClient();
        forged.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");

        var withoutToken = await anonymous.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));
        var withBadToken = await forged.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, withoutToken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withBadToken.StatusCode);
    }
}
