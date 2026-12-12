using System.Security.Cryptography;
using System.Text;

namespace sayHello.Business;

public static class PasswordHelper
{
    public static string Hash(string password) =>
        BCrypt.Net.BCrypt.HashPassword(password, workFactor: 11);

    public static bool IsHash(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length == 60 &&
        (value.StartsWith("$2a$") || value.StartsWith("$2b$") || value.StartsWith("$2y$"));

    // Supports legacy plaintext values so existing accounts keep working until their first login.
    public static bool Verify(string password, string stored)
    {
        if (IsHash(stored)) return BCrypt.Net.BCrypt.Verify(password, stored);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes(stored));
    }
}