using System.Security.Cryptography;

namespace RakuHon.Server;

public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;
    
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