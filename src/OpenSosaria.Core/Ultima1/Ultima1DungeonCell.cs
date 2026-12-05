namespace OpenSosaria.Core;

/// <summary>One cell of an Ultima I dungeon floor: geometry, creature (-1 for none), fixture and creature HP.</summary>
public readonly record struct Ultima1DungeonCell(ushort Geometry, short CreatureIndex, ushort Fixture, ushort HitPoints);
