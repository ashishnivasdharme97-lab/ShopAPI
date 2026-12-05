using System.Security.Cryptography;
using System.Text;
using ShopAPI.Models;

namespace ShopAPI.Services;

internal static class UserPasswordVerifier
{
    public static bool Verify(
        User user,
        string password,
        out bool needsRehash)
    {
        var passwordHash = !string.IsNullOrWhiteSpace(user.PasswordHash)
            ? user.PasswordHash
            : user.Password;

        if (passwordHash.StartsWith("$2a$", StringComparison.Ordinal) ||
            passwordHash.StartsWith("$2b$", StringComparison.Ordinal) ||
            passwordHash.StartsWith("$2y$", StringComparison.Ordinal))
        {
            needsRehash = false;
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }

        var storedPassword = Encoding.UTF8.GetBytes(passwordHash);
        var providedPassword = Encoding.UTF8.GetBytes(password);
        var verified = CryptographicOperations.FixedTimeEquals(
            storedPassword,
            providedPassword);

        needsRehash = verified;
        return verified;
    }
}
