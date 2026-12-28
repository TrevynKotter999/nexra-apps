using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace DeskLock
{
    public static class PreviewCapture
    {
        private const int SPI_GETDESKWALLPAPER = 0x0073;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(int uiAction, int uiParam, StringBuilder pvParam, int fWinIni);

        private static string GetWallpaperPath()
        {
            try
            {
                var sb = new StringBuilder(512);
                if (SystemParametersInfo(SPI_GETDESKWALLPAPER, sb.Capacity, sb, 0))
                {
                    string p = sb.ToString().TrimEnd('\0');
                    if (!string.IsNullOrWhiteSpace(p) && File.Exists(p))
                        return p;
                }
            }
            catch { }
            return null;
        }

        private static Dictionary<string, string> BuildDesktopFileMap()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var dirs = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
            };

            foreach (var dir in dirs)
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (var file in Directory.GetFiles(dir))
                    {
                        string nameWithExt = Path.GetFileName(file);
                        string nameNoExt = Path.GetFileNameWithoutExtension(file);
                        if (!map.ContainsKey(nameNoExt)) map[nameNoExt] = file;
                        if (!map.ContainsKey(nameWithExt)) map[nameWithExt] = file;
                    }
                    foreach (var sub in Directory.GetDirectories(dir))
                    {
                        string folderName = Path.GetFileName(sub);
                        if (!map.ContainsKey(folderName)) map[folderName] = sub;
                    }
                }
                catch { }
            }
            return map;
        }

        public static string RenderDesktopPreview(string presetId, List<MonitorConfig> monitors, List<DesktopIconInfo> icons)
        {
            try
            {
                if (!Directory.Exists(PresetStore.PreviewsDir))
                    Directory.CreateDirectory(PresetStore.PreviewsDir);

                if (monitors == null || monitors.Count == 0)
                    return null;

                string outPath = Path.Combine(PresetStore.PreviewsDir, presetId + ".png");

                int minX = monitors.Min(m => m.X);
                int minY = monitors.Min(m => m.Y);
                int maxX = monitors.Max(m => m.X + Math.Max(1, m.Width));
                int maxY = monitors.Max(m => m.Y + Math.Max(1, m.Height));

                double totalW = Math.Max(1, maxX - minX);
                double totalH = Math.Max(1, maxY - minY);

                int canvasW = 1920;
                int pad = 54;
                double scale = (canvasW - pad * 2) / totalW;
                int canvasH = Math.Max(640, Math.Min(1200, (int)Math.Round(totalH * scale) + pad * 2));
                scale = Math.Min((canvasW - pad * 2) / totalW, (canvasH - pad * 2) / totalH);

                double offsetX = (canvasW - totalW * scale) / 2.0;
                double offsetY = (canvasH - totalH * scale) / 2.0;

                string wpPath = GetWallpaperPath();
                Image wpImg = null;
                if (wpPath != null)
                {
                    try { wpImg = Image.FromFile(wpPath); } catch { wpImg = null; }
                }

                var desktopMap = BuildDesktopFileMap();

                try
                {
                    using (var bmp = new Bitmap(canvasW, canvasH, PixelFormat.Format24bppRgb))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                        g.Clear(Color.FromArgb(10, 10, 13));

                        using (var monitorBg = new SolidBrush(Color.FromArgb(20, 21, 26)))
                        using (var wpTint = new SolidBrush(Color.FromArgb(75, 0, 0, 0)))
                        using (var taskbarBg = new SolidBrush(Color.FromArgb(210, 14, 14, 18)))
                        using (var borderPen = new Pen(Color.FromArgb(80, 80, 92), 2.5f))
                        using (var primaryPen = new Pen(Color.FromArgb(235, 235, 245), 3f))
                        using (var labelFont = new Font("Segoe UI", 14f, FontStyle.Bold))
                        using (var labelBrush = new SolidBrush(Color.FromArgb(190, 190, 205)))
                        {
                            int idx = 1;
                            foreach (var m in monitors)
                            {
                                float rx = (float)(offsetX + (m.X - minX) * scale);
                                float ry = (float)(offsetY + (m.Y - minY) * scale);
                                float rw = (float)Math.Max(80, m.Width * scale);
                                float rh = (float)Math.Max(50, m.Height * scale);

                                g.FillRectangle(monitorBg, rx, ry, rw, rh);

                                if (wpImg != null)
                                {
                                    var state = g.Save();
                                    g.SetClip(new RectangleF(rx, ry, rw, rh));
                                    double imgRatio = (double)wpImg.Width / wpImg.Height;
                                    double boxRatio = rw / rh;
                                    float dw = rw, dh = rh, dx = rx, dy = ry;
                                    if (imgRatio > boxRatio)
                                    {
                                        dw = (float)(rh * imgRatio);
                                        dx = rx - (dw - rw) / 2f;
                                    }
                                    else
                                    {
                                        dh = (float)(rw / imgRatio);
                                        dy = ry - (dh - rh) / 2f;
                                    }
                                    g.DrawImage(wpImg, dx, dy, dw, dh);
                                    g.FillRectangle(wpTint, rx, ry, rw, rh);
                                    g.Restore(state);
                                }

                                float tbH = Math.Max(14f, rh * 0.045f);
                                g.FillRectangle(taskbarBg, rx, ry + rh - tbH, rw, tbH);
                                g.DrawRectangle(m.IsPrimary ? primaryPen : borderPen, rx, ry, rw, rh);

                                string mLabel = m.IsPrimary
                                    ? string.Format("Monitor {0} (Primary) · {1}×{2}", idx, m.Width, m.Height)
                                    : string.Format("Monitor {0} · {1}×{2}", idx, m.Width, m.Height);
                                g.DrawString(mLabel, labelFont, labelBrush, rx, ry - 28);
                                idx++;
                            }
                        }

                        if (icons != null && icons.Count > 0)
                        {
                            using (var fallbackBrush = new SolidBrush(Color.FromArgb(230, 230, 238)))
                            using (var fallbackBorder = new Pen(Color.FromArgb(100, 100, 115), 1.5f))
                            using (var textBg = new SolidBrush(Color.FromArgb(155, 10, 10, 14)))
                            using (var textFont = new Font("Segoe UI", 9f, FontStyle.Regular))
                            using (var textBrush = new SolidBrush(Color.White))
                            {
                                float iconSz = Math.Max(22f, Math.Min(34f, (float)(64 * scale)));
                                var sf = new StringFormat
                                {
                                    Alignment = StringAlignment.Center,
                                    Trimming = StringTrimming.EllipsisCharacter
                                };

                                foreach (var ic in icons)
                                {
                                    float ix = (float)(offsetX + (ic.X - minX) * scale);
                                    float iy = (float)(offsetY + (ic.Y - minY) * scale);
                                    if (ix < 4 || iy < 4 || ix > canvasW - 24 || iy > canvasH - 24)
                                        continue;

                                    float cx = ix + iconSz * 0.5f;
                                    bool drewIcon = false;

                                    string targetFile;
                                    if (!string.IsNullOrEmpty(ic.Name) && desktopMap.TryGetValue(ic.Name, out targetFile) && File.Exists(targetFile))
                                    {
                                        try
                                        {
                                            using (var ico = Icon.ExtractAssociatedIcon(targetFile))
                                            {
                                                if (ico != null)
                                                {
                                                    using (var icoBmp = ico.ToBitmap())
                                                    {
                                                        g.DrawImage(icoBmp, ix, iy, iconSz, iconSz);
                                                        drewIcon = true;
                                                    }
                                                }
                                            }
                                        }
                                        catch { }
                                    }

                                    if (!drewIcon)
                                    {
                                        g.FillRectangle(fallbackBrush, ix, iy, iconSz, iconSz);
                                        g.DrawRectangle(fallbackBorder, ix, iy, iconSz, iconSz);
                                    }

                                    string name = ic.Name ?? "";
                                    if (name.Length > 12) name = name.Substring(0, 11) + "…";
                                    var labelRect = new RectangleF(cx - 38, iy + iconSz + 2, 76, 18);
                                    g.FillRectangle(textBg, cx - 36, iy + iconSz + 2, 72, 16);
                                    g.DrawString(name, textFont, textBrush, labelRect, sf);
                                }
                            }
                        }

                        bmp.Save(outPath, ImageFormat.Png);
                    }
                }
                finally
                {
                    if (wpImg != null) wpImg.Dispose();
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
