using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace CityHelper.Tools.PiggViewer.Core;

/// <summary>The texture option flags stored in a .texture header (an int at offset 16), in the game's bit order (as GetTex lists them).</summary>
[Flags]
public enum TextureFlags : uint
{
    None = 0,
    Fade = 1u << 0,
    TrueColor = 1u << 1,
    Trilinear = 1u << 2,
    Dual = 1u << 4,
    ClampS = 1u << 6,
    ClampT = 1u << 7,
    MirrorS = 1u << 9,
    MirrorT = 1u << 10,
    Replaceable = 1u << 11,
    BumpMap = 1u << 12,
    RepeatS = 1u << 13,
    RepeatT = 1u << 14,
    CubeMap = 1u << 15,
    NoMip = 1u << 16,
    Jpeg = 1u << 17,
    NoDither = 1u << 18,
    NoColl = 1u << 19,
    SurfaceSlick = 1u << 20,
    SurfaceIcy = 1u << 21,
    SurfaceBouncy = 1u << 22,
    Border = 1u << 23,
    OldTint = 1u << 24,
    DoubleFusion = 1u << 25,
    PointSample = 1u << 26,
    NormalMap = 1u << 27,
    SpecInAlpha = 1u << 28,
    FallbackForceOpaque = 1u << 29,
}

/// <summary>The flag and fade fields of the 32-byte .texture header: flags at 16, close / far fade (floats) at 20 and 24.</summary>
public static class TextureHeaderFields
{
    private const int FlagsOffset = 16;
    private const int FadeOffset = 20;

    public static TextureFlags ReadFlags(ReadOnlySpan<byte> header) =>
        header.Length >= 32 ? (TextureFlags)BinaryPrimitives.ReadUInt32LittleEndian(header[FlagsOffset..]) : TextureFlags.None;

    /// <summary>The (close, far) fade values; only meaningful when the Fade flag is set.</summary>
    public static (float Close, float Far) ReadFade(ReadOnlySpan<byte> header) =>
        header.Length >= 32
            ? (BitConverter.ToSingle(header[FadeOffset..]), BitConverter.ToSingle(header[(FadeOffset + 4)..]))
            : (0f, 0f);

    /// <summary>Names of the set flags, e.g. "NormalMap, SpecInAlpha, NoDither".</summary>
    public static IReadOnlyList<string> Names(TextureFlags flags)
    {
        var names = new List<string>();
        foreach (var flag in Enum.GetValues<TextureFlags>())
            if (flag != TextureFlags.None && flags.HasFlag(flag))
                names.Add(flag.ToString());
        return names;
    }
}
