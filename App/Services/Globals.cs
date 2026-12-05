global using AniObject = Kavita.AniListNet.Objects;
global using AniList = Kavita.AniListNet.Objects;

public static class Globals
{
    public static event Action<string>? Error;

    public static void RaiseError(string message)
    {
        Error?.Invoke(message);
    }
}