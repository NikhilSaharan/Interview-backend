using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace NijexExe.Native;

public static class ScreenCaptureHelper
{
    public static string CaptureOptimizedScreen()
    {
        try
        {
            Rectangle bounds = Screen.PrimaryScreen?.Bounds ?? Screen.AllScreens[0].Bounds;
            using var rawBitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(rawBitmap))
            {
                g.CopyFromScreen(bounds.X, bounds.Y, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }

            int targetWidth = bounds.Width;
            int targetHeight = bounds.Height;
            if (targetWidth > 1600)
            {
                targetHeight = (int)(targetHeight * (1600.0 / targetWidth));
                targetWidth = 1600;
            }

            using var scaledBitmap = new Bitmap(targetWidth, targetHeight);
            using (var g2 = Graphics.FromImage(scaledBitmap))
            {
                g2.InterpolationMode = InterpolationMode.HighQualityBilinear;
                g2.DrawImage(rawBitmap, 0, 0, targetWidth, targetHeight);
            }

            using var ms = new MemoryStream();
            var encoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
            if (encoder != null)
            {
                using var encoderParams = new EncoderParameters(1);
                encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 75L);
                scaledBitmap.Save(ms, encoder, encoderParams);
            }
            else
            {
                scaledBitmap.Save(ms, ImageFormat.Jpeg);
            }

            return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ScreenCaptureHelper Error] {ex.Message}");
            return string.Empty;
        }
    }
}
