using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Backend.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Backend.Tests.Unit;

// Unit tests for AuthController (in-memory database)
public class AuthControllerTests : IDisposable
{
    private readonly UnitTestDb _db = new();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-secret-key-that-is-at-least-32-characters",
            ["Jwt:Issuer"] = "unit-issuer",
            ["Jwt:Audience"] = "unit-audience",
        }).Build();
        _controller = new AuthController(_db.Context, config);
    }

    public void Dispose() => _db.Dispose();

    private Task<IActionResult> Register(string username = "lifter", string password = "Secret123") =>
        _controller.Register(new AuthController.RegisterRequest("Test User", username, password));

    [Fact]
    public async Task Register_StoresAHashedPassword_NotThePlainText()
    {
        await Register(password: "Secret123");

        var user = await _db.Fresh().Users.SingleAsync();
        Assert.NotEqual("Secret123", user.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("Secret123", user.PasswordHash));
    }

    [Fact]
    public async Task Register_ReturnsTheUser_WithoutThePasswordHash()
    {
        var body = UnitTestDb.Body(await Register());

        Assert.Equal("lifter", body["Username"]!.ToString());
        Assert.Null(body["PasswordHash"]);
    }

    [Fact]
    public async Task Register_ReturnsConflict_WhenTheUsernameIsTaken()
    {
        await Register("lifter");

        var result = await Register("lifter");

        Assert.IsType<ConflictObjectResult>(result);
        Assert.Equal(1, await _db.Fresh().Users.CountAsync());
    }

    [Fact]
    public async Task Login_ReturnsAJwt_ForTheRightUser()
    {
        await Register("lifter", "Secret123");

        var body = UnitTestDb.Body(await _controller.Login(new AuthController.LoginRequest("lifter", "Secret123")));

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(body["token"]!.ToString());
        var userId = (await _db.Fresh().Users.SingleAsync()).Id;
        Assert.Equal(userId.ToString(), jwt.Claims.Single(c => c.Type == ClaimTypes.NameIdentifier).Value);
        Assert.Equal("unit-issuer", jwt.Issuer);
        Assert.Contains("unit-audience", jwt.Audiences);
        Assert.True(jwt.ValidTo > DateTime.UtcNow.AddDays(29));
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_ForAWrongPassword()
    {
        await Register("lifter", "Secret123");

        var result = await _controller.Login(new AuthController.LoginRequest("lifter", "WrongPassword"));

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Fact]
    public async Task Login_ReturnsUnauthorized_ForAnUnknownUser()
    {
        var result = await _controller.Login(new AuthController.LoginRequest("nobody", "Secret123"));

        Assert.IsType<UnauthorizedObjectResult>(result);
    }
}
