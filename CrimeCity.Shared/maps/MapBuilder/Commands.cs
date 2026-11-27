using CrimeCity.Shared.Maps;

namespace CrimeCity.Shared.Data;

public interface IBuilderCommand
{
    public void Execute();
    public void Undo();
}


public readonly record struct ModifyTile : IBuilderCommand
{
    public readonly CoordinateRange Coords;
    public readonly TerrainType Info;
    public void Execute()
    {
        Console.WriteLine($"Executed Modify Tile Command.");
    }
    public void Undo() { }
}
