using Spear.AudioSystem.OpenAl;
using CrimeCity.Classes;
using CrimeCity.Components;
using CrimeCity.Controllers;
using CrimeCity.Shared.Maps;
using CrimeCity.Shared.Utils;

namespace CrimeCity.World;

public sealed class GameEntityManager(AudioEngine audio, ITts tts, IInput input, PhysicsSystem physicsSystem, IdAllocator ids) : EntityManager(physicsSystem, ids)
{
    /// <summary>Spawns the player at the map's spawn point, with the keyboard controlling them and the listener riding on them.</summary>
    public Player SpawnPlayer(string name, Map map)
    {
        Player player = new(tts, audio)
        {
            ID = Ids.Allocate(),
            Name = name,
            Map = map,
            Transform = { Position = SpawnPoint.Find(map) },
            IsListener = true,
        };
        EntityTemplate.AddCharacterTemplate(player);
        player.Controller = new PlayerController(input);
        // Added after the template, since it looks up the rigid body and movement state the template adds.
        player.AddComponent<MovementEffectsComponent>(new MovementEffectsComponent(audio, _physicsSystem));
        Add(player, updateable: true);
        // ZeroLog takes primitives and enums but not vectors, so the coordinates go in one by one.
        Vector3 at = player.Transform.Position;
        GameLog.World.Info($"Spawned {name} at {at.X}, {at.Y}, {at.Z} on {map.Name}.");
        return player;
    }
}
