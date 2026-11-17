namespace MYG.VisionQC.Core.Io;

/// <summary>Station output state (SPEC S1).</summary>
public sealed record Outputs(bool Lamp, bool Piston, bool Stamp, bool Aux);

/// <summary>Maps <see cref="Outputs"/> to bit-packed bytes for byte-oriented devices.</summary>
public static class OutputBitMap
{
    /// <summary>
    /// Builds a byte where bit <paramref name="lampBit"/> = Lamp, etc. Bit indexes outside 0..7 are rejected.
    /// </summary>
    public static byte ToByte(Outputs o, int lampBit, int pistonBit, int stampBit, int auxBit)
    {
        byte value = 0;
        if (o.Lamp) value |= Bit(lampBit, nameof(lampBit));
        if (o.Piston) value |= Bit(pistonBit, nameof(pistonBit));
        if (o.Stamp) value |= Bit(stampBit, nameof(stampBit));
        if (o.Aux) value |= Bit(auxBit, nameof(auxBit));
        return value;
    }

    private static byte Bit(int index, string paramName)
    {
        if (index < 0 || index > 7)
            throw new ArgumentOutOfRangeException(paramName, index, "Bit index must be 0..7.");
        return (byte)(1 << index);
    }
}
