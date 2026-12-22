namespace OpenSosaria.Core;

/// <summary>Routines used by more than one command.</summary>
public sealed partial class Ultima3Session
{
    private const byte Refused = 0xFE;
    private const ushort Escape = 0x011B, Up = 0x4800, Down = 0x5000, Right = 0x4D00, Left = 0x4B00;

    /// <summary>Asks for a party member. Zero means nobody: Escape, 0 or an empty slot.</summary>
    private async Task<int> ReadPlayer() => (await ReadPlayerSlot()).Player;

    /// <summary>As <see cref="ReadPlayer"/>, with the number that was typed, whose slot may be empty.</summary>
    private async Task<(int Player, int Typed)> ReadPlayerSlot()
    {
        var keys = "1234"[..Math.Clamp((int)Party.Size, 1, Ultima3Party.MaximumMembers)] + EscapeLetter;
        while (true)
        {
            var key = await ReadKey(Ultima3Input.Choice, keys);
            if (key == Escape)
            {
                Write("\n");
                return (0, 0);
            }
            var player = (byte)((byte)key - '0');
            if (player > Ultima3Party.MaximumMembers)
            {
                Sound(Refused);
                continue;
            }
            Write(((char)('0' + player)).ToString());
            var typed = player;
            if (player > 0 && Party.Members[player - 1].Record[0] == 0)
            {
                player = 0;
                Print(text["no-one-there"]);
                Sound(Refused);
            }
            Write("\n");
            return (player, typed);
        }
    }

    /// <summary>Asks for a direction. Escape gives no movement, which the caller refuses.</summary>
    private async Task<(int X, int Y)> ReadDirection()
    {
        while (true)
        {
            switch (await ReadKey(Ultima3Input.Direction))
            {
                case Up: Print(text["north"]); return (0, -1);
                case Down: Print(text["south"]); return (0, 1);
                case Right: Print(text["east"]); return (1, 0);
                case Left: Print(text["west"]); return (-1, 0);
                case Escape: Write("\n"); return (0, 0);
                default: Sound(Refused); break;
            }
        }
    }

    /// <summary>Takes packed decimal hit points. Returns true if the member dies.</summary>
    private bool Damage(Ultima3Character member, byte amount)
    {
        var borrow = false;
        var low = Ultima3Bcd.Subtract((byte)member.HitPoints, amount, ref borrow);
        var high = Ultima3Bcd.Subtract((byte)(member.HitPoints >> 8), 0, ref borrow);
        member.HitPoints = (ushort)(high << 8 | low);
        if (borrow)
        {
            member.Status = Ultima3Character.Dead;
            member.HitPoints = 0;
            SaveAfterLoss();
        }
        ReportStatus();
        return borrow;
    }

    private bool AnyoneActive => Party.Members.Any(member => member.IsActive);
}
