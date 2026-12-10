namespace OpenSosaria.Data;

/// <summary>
/// The pieces of the lines the Vitesse program prints in flight (docs/re/ultima1/space-flight.md, "Vitesse flight
/// lines"), read from the player's program file. Each piece is the text between the program's line breaks.
/// </summary>
public enum Ultima1IigsFlightLine
{
    // Top-view arrow names (program table 863a) and front-view arrow names (8851), in key order up, down, right, left.
    Thrust, Retro, Clockwise, CounterClockwise, Climb, Dive, Right, Left,
    // Command names from the shared key table (c3a3) that the flight loops echo.
    Pass, Attack, Board, Cast, Drop, Enter, Fire, Get, HyperJump, InformAndSearch, Klimb, Noise, Open, Quit, Ready,
    Steal, Transact, Unlock, View, Exit, Ztats, Music, Help,
    // The shared key lookup's refusal (b2c2) and the sound and music toggles (b07c, b084).
    Unrecognized, ToggleOn, ToggleOff,
    // The character the refusal (b342) prints after a command name, the operand of its load at b346.
    QuestionMark,
    // Countdown and lift-off (071c9, 07297).
    CountdownSeparator, LiftedOff,
    // Command lines.
    NoFuel, DriftForever, HyperJumpFrontOnly, HyperJumpFrontOnlySecond, SectorScan, ViewDocked, ViewDockedSecond,
    Speed, Center, Hit, StillSpaceAce, SpaceAceFirst, SpaceAceSecond, SpaceAceThird, NotEnoughFuel,
    HyperJumpUnderway, Lightspeed, HyperJumpCompleted, EnemiesRemain, EnemiesRemainSecond,
    // Events.
    StarMelt, Crunch, ShieldDrained, Docked, DockingFee, DockingFeeSecond, DockingFeeThird, Vacuum, VacuumSecond,
    ChooseShip, ShipPrefix, ShipSuffix, PortUnavailable, HeatShield, HeatShieldSecond, Landed, AlienFires, PlayerHit,
    // Port names (table 85fb), in key order down, left, up, right.
    PortBottom, PortLeft, PortTop, PortRight
}
