using Microsoft.Extensions.Hosting;

namespace RakuHon.Server;

public static class Stop
{
    public static IHostApplicationLifetime? Lifetime;

    public static void Server() => Lifetime?.StopApplication();
}