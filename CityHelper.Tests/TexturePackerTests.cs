using System.Buffers.Binary;
using System.Text;
using CityHelper.Tools.PiggViewer.Core;
using CityHelper.Tools.PiggViewer.ViewModels;
using Xunit;

namespace CityHelper.Tests;

public class TexturePackerTests
{
    /// <summary>A 32-byte texture header plus the name, with the flag and fade fields set.</summary>
    private static byte[] Header(TextureFlags flags, float close = 0, float far = 0)
    {
        var header = new byte[32];
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(16), (uint)flags);
        BitConverter.GetBytes(close).CopyTo(header, 20);
        BitConverter.GetBytes(far).CopyTo(header, 24);
        Encoding.ASCII.GetBytes("TX2").CopyTo(header, 29);
        return header.Concat(Encoding.ASCII.GetBytes("texture_library/test.tga\0")).ToArray();
    }

    /// <summary>An uncompressed A8R8G8B8 .dds of one flat color (no mip levels stored).</summary>
    private static byte[] FlatArgb8888(int size, byte b, byte g, byte r, byte a = 255)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("DDS "));
        w.Write(124);
        w.Write(0x0000100F);
        w.Write(size);
        w.Write(size);
        w.Write(size * 4);
        w.Write(0);
        w.Write(1);
        for (int i = 0; i < 11; i++) w.Write(0);
        w.Write(32);
        w.Write(0x41);                        // RGB | ALPHAPIXELS
        w.Write(0);
        w.Write(32);
        w.Write(0x00FF0000); w.Write(0x0000FF00); w.Write(0x000000FF); w.Write(unchecked((int)0xFF000000));
        w.Write(0x1000);
        for (int i = 0; i < 4; i++) w.Write(0);
        for (int i = 0; i < size * size; i++) { w.Write(b); w.Write(g); w.Write(r); w.Write(a); }
        return ms.ToArray();
    }

    /// <summary>The first pixel (BGRA) of the mip block's level number <paramref name="level"/> (0 = the 8x8 level).</summary>
    private static byte[] MipPixel(byte[] texture, int level)
    {
        var parts = TexturePacker.Split(texture);
        var block = parts.MipBlock!;
        int offset = 16;
        for (int i = 0, side = 8; i < level; i++, side = Math.Max(1, side / 2))
            offset += side * side * 4;
        return block.AsSpan(offset, 4).ToArray();
    }

    [Fact]
    public void Flags_and_fade_are_read_from_the_header_and_named()
    {
        var header = Header(TextureFlags.NormalMap | TextureFlags.SpecInAlpha | TextureFlags.Fade, 0.75f, 0.25f);

        var flags = TextureHeaderFields.ReadFlags(header);
        var (close, far) = TextureHeaderFields.ReadFade(header);

        Assert.Equal(0x18000001u, (uint)flags);
        Assert.Equal((0.75f, 0.25f), (close, far));
        Assert.Equal(new[] { "Fade", "NormalMap", "SpecInAlpha" }, TextureHeaderFields.Names(flags));
    }

    [Fact]
    public void The_game_values_for_a_normal_map_and_a_clamped_texture_name_the_right_flags()
    {
        Assert.Equal(new[] { "NoDither", "NormalMap", "SpecInAlpha" }, TextureHeaderFields.Names((TextureFlags)0x18040000));
        Assert.Equal(new[] { "ClampS", "ClampT" }, TextureHeaderFields.Names((TextureFlags)0xC0));
    }

    [Fact]
    public void Editing_a_normal_map_or_a_fade_texture_gives_a_note_and_a_plain_one_does_not()
    {
        Assert.Contains("DXT5nm", TexturePreviewViewModel.Notes(TextureFlags.NormalMap));
        Assert.Contains("faded", TexturePreviewViewModel.Notes(TextureFlags.Fade));
        Assert.Equal("", TexturePreviewViewModel.Notes(TextureFlags.ClampS));
    }

    [Fact]
    public void Fade_ratios_start_at_full_color_and_never_grow()
    {
        var none = TexturePacker.FadeRatios(64, 64, 1f, 1f);
        Assert.Equal(7, none.Length);
        Assert.All(none, r => Assert.Equal(1f, r));

        var fading = TexturePacker.FadeRatios(64, 64, 1f, 0f);
        Assert.Equal(1f, fading[0]);
        for (int i = 1; i < fading.Length; i++)
            Assert.True(fading[i] <= fading[i - 1]);
        Assert.True(fading[^1] < 0.5f);
    }

    [Fact]
    public void An_uncompressed_32_bit_image_gets_a_raw_mip_block_with_the_game_format_code()
    {
        var image = FlatArgb8888(64, 10, 20, 30);

        var block = TexturePacker.BuildMipBlock(image);

        Assert.NotNull(block);
        Assert.Equal(16, BinaryPrimitives.ReadInt32LittleEndian(block));
        Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(4)));
        Assert.Equal(8, BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(8)));
        Assert.Equal(7, BinaryPrimitives.ReadInt32LittleEndian(block.AsSpan(12)));
        Assert.Equal(16 + (64 + 16 + 4 + 1) * 4, block.Length);                // 8x8, 4x4, 2x2, 1x1 as BGRA
        Assert.Equal(new byte[] { 10, 20, 30, 255 }, block.AsSpan(16, 4).ToArray());
    }

    [Fact]
    public void Packing_an_uncompressed_image_with_a_mip_block_works_and_other_formats_still_fail_clearly()
    {
        var texture = TexturePacker.Pack(Header(TextureFlags.None), new byte[] { 1 }, FlatArgb8888(64, 1, 2, 3));
        Assert.NotNull(TexturePacker.Split(texture).MipBlock);

        var bad = FlatArgb8888(64, 1, 2, 3);
        BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(92), 0x0000F800);    // R5G6B5-style mask: not supported
        BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(88), 16);
        var ex = Assert.Throws<InvalidDataException>(() => TexturePacker.Pack(Header(TextureFlags.None), new byte[] { 1 }, bad));
        Assert.Contains("A8R8G8B8", ex.Message);
    }

    [Fact]
    public void A_fade_texture_has_its_small_mip_levels_pulled_toward_grey_and_a_plain_one_does_not()
    {
        var image = FlatArgb8888(64, 200, 200, 200);

        var plain = TexturePacker.Pack(Header(TextureFlags.None, 0.5f, 0.5f), new byte[] { 1 }, image);
        var faded = TexturePacker.Pack(Header(TextureFlags.Fade, 0.5f, 0.5f), new byte[] { 1 }, image);

        Assert.Equal(200, MipPixel(plain, 0)[0]);
        Assert.Equal(200, MipPixel(plain, 3)[0]);
        var first = MipPixel(faded, 0)[0];          // the 8x8 level: partly faded
        var last = MipPixel(faded, 3)[0];           // the 1x1 level: faded most
        Assert.InRange(first, 129, 199);
        Assert.True(last < first && last >= 128, $"{first} then {last}");
        Assert.Equal(255, MipPixel(faded, 0)[3]);   // alpha is not faded
    }
}
