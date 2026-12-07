using System.Diagnostics;

namespace RakuHon;

internal static class Log
{
    [Conditional("DEBUG")]
    public static void Info(string message) => Debug.WriteLine(message);

    [Conditional("DEBUG")]
    public static void Error(string message) => Debug.WriteLine($"[ERROR] {message}");
}