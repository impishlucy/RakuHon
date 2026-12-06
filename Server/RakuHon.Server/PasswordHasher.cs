using System.Security.Cryptography;

namespace RakuHon.Server;

/// <summary>
/// Provides password hashing and verification functionality for authentication workflows.
/// </summary>
public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    /// <summary>
    /// Hashes the specified password using PBKDF2 with a randomly generated salt.
    /// </summary>
    /// <param name="password">The plain-text password to hash.</param>
    /// <return>A Base64-encoded string containing the salt and derived hash, or null if hashing fails.</return>
    public static string? HashPassword(string password)
    {
        if (Globals.IsDebug)
            Console.WriteLine("[PasswordHasher] Hashing password");
        
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);
        
        var hashBytes = new byte[SaltSize + HashSize];
        Array.Copy(salt, 0, hashBytes, 0, SaltSize);
        Array.Copy(hash, 0, hashBytes, SaltSize, HashSize);

        if (hashBytes.Length <= 0)
        {
            if (Globals.IsDebug)
                Console.WriteLine("[WARN] [PasswordHasher] Failed to hash password");

            return null;
        }
        
        if (Globals.IsDebug)
            Console.WriteLine("[PasswordHasher] Hashed password");
        
        return Convert.ToBase64String(hashBytes);
    }

    /// <summary>
    /// Verifies that the specified plain-text password matches the stored hashed password.
    /// </summary>
    /// <param name="password">The plain-text password to verify.</param>
    /// <param name="hashedPassword">The Base64-encoded password hash containing the salt and derived hash.</param>
    /// <return>true if the password matches the stored hash; otherwise, false.</return>
    public static bool VerifyPassword(string password, string hashedPassword)
    {
        if (Globals.IsDebug)
            Console.WriteLine("[PasswordHasher] Verifying password");
        
        var hashBytes = Convert.FromBase64String(hashedPassword);
        
        var salt = new byte[SaltSize];
        Array.Copy(hashBytes, 0, salt, 0, SaltSize);
        
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);
        
        for (int i = 0; i < HashSize; i++)
        {
            if (hashBytes[i + SaltSize] != hash[i])
            {
                if (Globals.IsDebug)
                    Console.WriteLine("[PasswordHasher] Password verification failed");

                return false;
            }
        }
        
        if (Globals.IsDebug)
            Console.WriteLine("[PasswordHasher] Password verification succeeded");
        
        return true;
    }
}