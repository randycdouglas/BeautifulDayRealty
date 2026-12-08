using SkiaSharp;

namespace BeautifulDay.Tests;

public static class TestImages
{
    /// <summary>A picture with a red square in the top-left corner on a blue-green gradient, so orientation and resizing are visible.</summary>
    public static byte[] Make(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Jpeg, int quality = 90)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(width, height), [new SKColor(0, 90, 160), new SKColor(40, 160, 90)], SKShaderTileMode.Clamp);
            using var paint = new SKPaint { Shader = shader };
            canvas.DrawRect(0, 0, width, height, paint);
            using var red = new SKPaint { Color = new SKColor(255, 0, 0) };
            canvas.DrawRect(0, 0, Math.Max(8, width / 10), Math.Max(8, height / 10), red);
        }
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, quality).ToArray();
    }

    /// <summary>Inserts an EXIF block (orientation and a camera name) right after the JPEG start marker.</summary>
    public static byte[] WithExif(byte[] jpeg, int orientation, string make = "SECRETCAMERA")
    {
        var makeBytes = System.Text.Encoding.ASCII.GetBytes(make + "\0");
        var tiff = new List<byte>();
        tiff.AddRange("II"u8.ToArray()); tiff.AddRange(new byte[] { 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00 });
        tiff.AddRange(new byte[] { 0x02, 0x00 }); // two entries
        // Orientation: tag 0x0112, SHORT, count 1, value inline.
        tiff.AddRange(new byte[] { 0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, (byte)orientation, 0x00, 0x00, 0x00 });
        // Make: tag 0x010F, ASCII, count n, offset to the string after the IFD (8 + 2 + 24 + 4 = 38).
        tiff.AddRange(new byte[] { 0x0F, 0x01, 0x02, 0x00 }); tiff.AddRange(BitConverter.GetBytes(makeBytes.Length)); tiff.AddRange(BitConverter.GetBytes(38));
        tiff.AddRange(new byte[] { 0, 0, 0, 0 }); // next IFD
        tiff.AddRange(makeBytes);
        var payload = new List<byte>("Exif\0\0"u8.ToArray());
        payload.AddRange(tiff);
        var length = payload.Count + 2;
        var result = new List<byte> { 0xFF, 0xD8, 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) };
        result.AddRange(payload);
        result.AddRange(jpeg.Skip(2));
        return result.ToArray();
    }

    /// <summary>A small PNG whose header claims a size far beyond the pixel limit (CRC repaired), to test the megapixel guard without allocating it.</summary>
    public static byte[] PngClaiming(int width, int height)
    {
        var png = Make(16, 16, SKEncodedImageFormat.Png);
        void Put(int offset, int value) { png[offset] = (byte)(value >> 24); png[offset + 1] = (byte)(value >> 16); png[offset + 2] = (byte)(value >> 8); png[offset + 3] = (byte)value; }
        Put(16, width); Put(20, height);
        var crc = Crc32(png.AsSpan(12, 17));
        Put(29, unchecked((int)crc));
        return png;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return ~crc;
    }
}
