namespace CloudPeg.Helper;

public class PixelFormatHelper
{
    public static int? GetBitDepthFromPixelFormat(string? pixelFormat)
    {
        if (string.IsNullOrWhiteSpace(pixelFormat))
            return null;

        if (pixelFormat.Contains("10"))
            return 10;

        if (pixelFormat.Contains("12"))
            return 12;

        if (pixelFormat.Contains("14"))
            return 14;

        if (pixelFormat.Contains("16"))
            return 16;

        // Most common formats like yuv420p, yuv422p, rgb24 are 8-bit
        return 8;
    }
}