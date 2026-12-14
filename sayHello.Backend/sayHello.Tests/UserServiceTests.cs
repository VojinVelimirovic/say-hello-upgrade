using AutoMapper;
using FluentValidation;
using Microsoft.Extensions.Logging.Abstractions;
using sayHello.Business;
using sayHello.DTOs.User;
using sayHello.Mappers;
using sayHello.Validation;
using Xunit;

namespace sayHello.Tests;

public class UserServiceTests : IClassFixture<TestDb>
{
    private const string Pw = "Secret123!";
    private const string NewPw = "NewSecret456!";
    private readonly TestDb _db;

    public UserServiceTests(TestDb db) => _db = db;

    private UserService CreateService()
    {
        var ctx = _db.CreateContext();
        var mapper = new MapperConfiguration(c => c.AddProfile<UserMappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        var validator = new UserValidator(new UniqueValidatorService(ctx));
        return new UserService(ctx, NullLogger<UserService>.Instance, mapper, validator);
    }

    private static CreateUserDto NewDto(string email, string password) => new()
    {
        Username = "user" + Guid.NewGuid().ToString("N")[..8],
        Email = email,
        Password = password,
        ProfilePictureUrl = "/x.png",
        Status = "Offline",
        Role = "User"
    };

    private static string NewEmail() => $"{Guid.NewGuid():N}@test.local";

    // ---- registration and password change ----

    [Fact]
    public async Task AddUser_StoresHashedPassword_AndStartsUnconfirmed()
    {
        var email = NewEmail();

        await CreateService().AddUserAsync(NewDto(email, Pw));

        var stored = _db.GetUserByEmail(email);
        Assert.True(PasswordHelper.IsHash(stored.Password));
        Assert.True(PasswordHelper.Verify(Pw, stored.Password));
        Assert.False(stored.EmailConfirmed);
    }

    [Fact]
    public async Task AddUser_PasswordShorterThan8_Throws()
    {
        await Assert.ThrowsAsync<ValidationException>(
            () => CreateService().AddUserAsync(NewDto(NewEmail(), "short")));
    }

    [Fact]
    public async Task AddUser_DuplicateEmail_Throws()
    {
        var existing = _db.AddUser(PasswordHelper.Hash(Pw));

        await Assert.ThrowsAsync<ValidationException>(
            () => CreateService().AddUserAsync(NewDto(existing.Email, Pw)));
    }

    [Fact]
    public async Task ChangePassword_StoresHashOfTheNewPassword()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));

        var ok = await CreateService().ChangePassword(user.UserId, NewPw);

        var stored = _db.GetUser(user.UserId);
        Assert.True(ok);
        Assert.True(PasswordHelper.IsHash(stored.Password));
        Assert.True(PasswordHelper.Verify(NewPw, stored.Password));
        Assert.False(PasswordHelper.Verify(Pw, stored.Password));
    }

    // ---- password reset ----

    [Fact]
    public async Task CreatePasswordResetToken_StoresOnlyTheHashOfTheToken()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));

        var token = await CreateService().CreatePasswordResetTokenAsync(user.Email);

        var stored = _db.GetUser(user.UserId);
        Assert.NotNull(token);
        Assert.NotEqual(token, stored.PasswordResetTokenHash);
        Assert.Equal(64, stored.PasswordResetTokenHash!.Length);
        Assert.InRange(stored.PasswordResetTokenExpiry!.Value,
            DateTime.UtcNow.AddMinutes(50), DateTime.UtcNow.AddMinutes(61));
    }

    [Fact]
    public async Task CreatePasswordResetToken_UnknownEmail_ReturnsNull()
    {
        Assert.Null(await CreateService().CreatePasswordResetTokenAsync("nobody@test.local"));
    }

    [Fact]
    public async Task CreatePasswordResetToken_DeletedUser_ReturnsNull()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), isDeleted: true);

        Assert.Null(await CreateService().CreatePasswordResetTokenAsync(user.Email));
    }

    [Fact]
    public async Task ResetPassword_ValidToken_SetsNewHashedPasswordAndClearsToken()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var token = await CreateService().CreatePasswordResetTokenAsync(user.Email);

        var ok = await CreateService().ResetPasswordAsync(token!, NewPw);

        var stored = _db.GetUser(user.UserId);
        Assert.True(ok);
        Assert.True(PasswordHelper.IsHash(stored.Password));
        Assert.True(PasswordHelper.Verify(NewPw, stored.Password));
        Assert.False(PasswordHelper.Verify(Pw, stored.Password));
        Assert.Null(stored.PasswordResetTokenHash);
        Assert.Null(stored.PasswordResetTokenExpiry);
    }

    [Fact]
    public async Task ResetPassword_TokenCanBeUsedOnlyOnce()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var token = await CreateService().CreatePasswordResetTokenAsync(user.Email);

        Assert.True(await CreateService().ResetPasswordAsync(token!, NewPw));
        Assert.False(await CreateService().ResetPasswordAsync(token!, "Another789!"));

        Assert.True(PasswordHelper.Verify(NewPw, _db.GetUser(user.UserId).Password));
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_Fails()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var token = await CreateService().CreatePasswordResetTokenAsync(user.Email);
        _db.Modify(user.UserId, u => u.PasswordResetTokenExpiry = DateTime.UtcNow.AddMinutes(-1));

        var ok = await CreateService().ResetPasswordAsync(token!, NewPw);

        Assert.False(ok);
        Assert.True(PasswordHelper.Verify(Pw, _db.GetUser(user.UserId).Password));
    }

    [Fact]
    public async Task ResetPassword_WeakPassword_FailsAndKeepsTokenValid()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw));
        var token = await CreateService().CreatePasswordResetTokenAsync(user.Email);

        Assert.False(await CreateService().ResetPasswordAsync(token!, "short"));
        Assert.True(await CreateService().ResetPasswordAsync(token!, NewPw));
    }

    [Fact]
    public async Task ResetPassword_UnknownToken_Fails()
    {
        Assert.False(await CreateService().ResetPasswordAsync("not-a-real-token", NewPw));
    }

    // ---- email confirmation ----

    [Fact]
    public async Task CreateEmailConfirmationToken_AlreadyConfirmedUser_ReturnsNull()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), emailConfirmed: true);

        Assert.Null(await CreateService().CreateEmailConfirmationTokenAsync(user.Email));
    }

    [Fact]
    public async Task ConfirmEmail_ValidToken_ConfirmsOnlyOnce()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), emailConfirmed: false);
        var token = await CreateService().CreateEmailConfirmationTokenAsync(user.Email);

        Assert.True(await CreateService().ConfirmEmailAsync(token!));

        var stored = _db.GetUser(user.UserId);
        Assert.True(stored.EmailConfirmed);
        Assert.Null(stored.EmailConfirmationToken);
        Assert.False(await CreateService().ConfirmEmailAsync(token!));
    }

    [Fact]
    public async Task ConfirmEmail_ExpiredToken_Fails()
    {
        var user = _db.AddUser(PasswordHelper.Hash(Pw), emailConfirmed: false);
        var token = await CreateService().CreateEmailConfirmationTokenAsync(user.Email);
        _db.Modify(user.UserId, u => u.EmailConfirmationTokenExpiry = DateTime.UtcNow.AddMinutes(-1));

        Assert.False(await CreateService().ConfirmEmailAsync(token!));
        Assert.False(_db.GetUser(user.UserId).EmailConfirmed);
    }
}