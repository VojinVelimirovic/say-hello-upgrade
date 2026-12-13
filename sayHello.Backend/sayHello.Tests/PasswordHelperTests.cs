using sayHello.Business;
using Xunit;

namespace sayHello.Tests;

public class PasswordHelperTests
{
    [Fact]
    public void Hash_ReturnsBcryptHash_NotThePlainPassword()
    {
        var hash = PasswordHelper.Hash("Secret123!");

        Assert.NotEqual("Secret123!", hash);
        Assert.True(PasswordHelper.IsHash(hash));
    }

    [Fact]
    public void Hash_SamePasswordTwice_ProducesDifferentHashes()
    {
        Assert.NotEqual(PasswordHelper.Hash("Secret123!"), PasswordHelper.Hash("Secret123!"));
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var hash = PasswordHelper.Hash("Secret123!");

        Assert.True(PasswordHelper.Verify("Secret123!", hash));
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var hash = PasswordHelper.Hash("Secret123!");

        Assert.False(PasswordHelper.Verify("secret123!", hash));
        Assert.False(PasswordHelper.Verify("", hash));
    }

    [Fact]
    public void Verify_StoredHashCannotBeUsedAsThePassword()
    {
        var hash = PasswordHelper.Hash("Secret123!");

        Assert.False(PasswordHelper.Verify(hash, hash));
    }

    [Fact]
    public void Verify_LegacyPlaintextValue_MatchesOnlyTheExactPassword()
    {
        Assert.True(PasswordHelper.Verify("oldPassword1", "oldPassword1"));
        Assert.False(PasswordHelper.Verify("oldPassword2", "oldPassword1"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("plainPassword")]
    [InlineData("$2a$11$tooShort")]
    public void IsHash_NonHashValues_ReturnsFalse(string? value)
    {
        Assert.False(PasswordHelper.IsHash(value));
    }
}