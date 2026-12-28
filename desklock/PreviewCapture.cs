using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace DeskLock
{
    public static class PreviewCapture
    {
        public static string CaptureVirtualDesktop(string presetId)
        {
            try
            {
                if (!Directory.Exists(PresetStore.PreviewsDir))
                    Directory.CreateDirectory(PresetStore.PreviewsDir);

                Rectangle bounds = SystemInformation.VirtualScreen;
                if (bounds.Width <= 0 || bounds.Height <= 0)
                    return null;

                string outPath = Path.Combine(PresetStore.PreviewsDir, presetId + ".png");

                using (var fullBmp = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(fullBmp))
                    {
                        g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
                    }

                    int maxW = 960;
                    int targetW = Math.Min(maxW, bounds.Width);
                    int targetH = Math.Max(1, (int)Math.Round(bounds.Height * ((double)targetW / bounds.Width)));

                    using (var thumb = new Bitmap(targetW, targetH, PixelFormat.Format24bppRgb))
                    {
                        using (var tg = Graphics.FromImage(thumb))
                        {
                            tg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            tg.SmoothingMode = SmoothingMode.HighQuality;
                            tg.DrawImage(fullBmp, 0, 0, targetW, targetH);
                        }
                        thumb.Save(outPath, ImageFormat.Png);
                    }
                }

                return outPath;
            }
            catch
            {
                return null;
            }
        }
    }
}
