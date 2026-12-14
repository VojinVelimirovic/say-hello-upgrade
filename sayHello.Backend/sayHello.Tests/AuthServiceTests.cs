using System.IdentityModel.Tokens.Jwt;
using AutoMapper;
using sayHello.api;
using sayHello.Business;
using sayHello.Business.Services;
using sayHello.DTOs.Authentication;
using sayHello.Mappers;
using Xunit;
using Microsoft.Extensions.Logging.Abstractions;

namespace sayHello.Tests;

public class AuthServiceTests : IClassFixture<TestDb>
{
    private const string Pw = "Secret123!";
    private readonly TestDb _db;

    public AuthServiceTests(TestDb db) => _db = db;

    private AuthService CreateService()
    {
        var jwt = new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SignKey = new string('k', 64),
            AccessTokenLifetimeMinutes = 15,
            RefreshTokenLifetimeDays = 7
        };
        var mapper = new MapperConfiguration(c => c.AddProfile<UserMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        return new AuthService(jwt, _db.CreateContext(), mapper);
    }

    [Fact]
    public async Task Login_HashedPassword_ReturnsTokensForThatUser()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));

        var result = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw));

        Assert.NotNull(result.AccessToken);
        Assert.NotNull(result.RefreshToken);
        Assert.Equal(user.UserId, result.user.UserId);

        var token = new JwtSecurityTokenHandler().ReadJwtToken(result.AccessToken);
        var idClaim = token.Claims.Single(c => c.Type == "nameid" || c.Type.EndsWith("/nameidentifier"));
        Assert.Equal(user.UserId.ToString(), idClaim.Value);
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsNull()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));

        var result = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, "wrong-password"));

        Assert.Null(result.AccessToken);
        Assert.Null(result.user);
    }

    [Fact]
    public async Task Login_UnknownEmail_ReturnsNull()
    {
        var result = await CreateService().AuthenticateAsync(new AuthRequestDto("nobody@test.local", Pw));

        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task Login_StoredHashUsedAsPassword_ReturnsNull()
    {
        var hash = PasswordHelper.Hash(Pw);
        var user = _db.AddUser(hash);

        var result = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, hash));

        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task Login_LegacyPlaintextPassword_SucceedsAndIsUpgradedToHash()
    {
        var user = _db.AddUser("legacyPass1");

        var first = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, "legacyPass1"));

        Assert.NotNull(first.AccessToken);
        Assert.True(PasswordHelper.IsHash(_db.GetUser(user.UserId).Password));

        var second = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, "legacyPass1"));
        Assert.NotNull(second.AccessToken);
    }

    [Fact]
    public async Task Login_DeletedUser_ReturnsNull()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), isDeleted: true);

        var result = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw));

        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task Login_UnconfirmedEmail_CorrectPassword_Throws()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), emailConfirmed: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw)));

        Assert.Equal("EMAIL_NOT_CONFIRMED", ex.Message);
    }

    [Fact]
    public async Task Login_UnconfirmedEmail_WrongPassword_ReturnsNullWithoutRevealingState()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), emailConfirmed: false);

        var result = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, "wrong-password"));

        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task RefreshToken_CanBeUsedOnlyOnce()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var login = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw));

        var first = await CreateService().RefreshTokenAsync(login.RefreshToken);
        var second = await CreateService().RefreshTokenAsync(login.RefreshToken);

        Assert.NotNull(first.AccessToken);
        Assert.Null(second.AccessToken);
    }

    [Fact]
    public async Task RefreshToken_AfterRevoke_CannotBeUsed()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var login = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw));

        await CreateService().RevokeRefreshTokenAsync(user.Email);
        var result = await CreateService().RefreshTokenAsync(login.RefreshToken);

        Assert.Null(result.AccessToken);
    }

    [Fact]
    public async Task RefreshToken_DeletedUser_ReturnsNull()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var login = await CreateService().AuthenticateAsync(new AuthRequestDto(user.Email, Pw));

        _db.MarkDeleted(user.UserId);
        var result = await CreateService().RefreshTokenAsync(login.RefreshToken);

        Assert.Null(result.AccessToken);
    }
}