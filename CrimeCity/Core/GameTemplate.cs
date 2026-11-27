using CrimeCity.Shared.Maps;
using CrimeCity.Shared.Utils;
using CrimeCity.World;

namespace CrimeCity;

public static class GameTemplate
{
    /// <summary>Registers the game's own services. The scoped ones belong to one play session: the main menu opens a scope when a game starts and the game disposes it when it ends, so every session gets fresh maps, physics and entities.</summary>
    public static void AddGameTemplate(IServiceCollection services)
    {
        services.AddScoped<MapManager>();
        services.AddScoped<MapLoader>();
        services.AddScoped<PhysicsSystem>();
        services.AddScoped<IdAllocator>();
        services.AddScoped<GameEntityManager>();
    }
}
