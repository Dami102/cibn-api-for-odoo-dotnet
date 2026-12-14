using BCrypt.Net;

namespace Cibn.Api.Security;

/// <summary>
/// bcrypt with a cost factor of 10, the same as the original <c>bcryptjs</c> usage. Hashes are standard
/// <c>$2a$/$2b$</c> bcrypt strings, so hashes written by the Node API verify here and vice versa.
/// </summary>
public static class PasswordHasher
{
    public const int WorkFactor = 10;

    public static string Hash(string plainText) => BCrypt.Net.BCrypt.HashPassword(plainText, WorkFactor);

    public static bool Verify(string plainText, string hash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(plainText, hash);
        }
        catch (Exception ex) when (ex is SaltParseException or ArgumentException)
        {
            // A malformed, empty or missing stored hash is simply "not a match" (bcryptjs behaves the same way).
            return false;
        }
    }
}
