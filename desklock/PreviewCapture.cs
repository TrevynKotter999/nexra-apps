using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace DeskLock
{
    public static class PreviewCapture
    {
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

                int canvasW = 1200;
                int pad = 36;
                double scale = (canvasW - pad * 2) / totalW;
                int canvasH = Math.Max(420, Math.Min(820, (int)Math.Round(totalH * scale) + pad * 2));
                scale = Math.Min((canvasW - pad * 2) / totalW, (canvasH - pad * 2) / totalH);

                double offsetX = (canvasW - totalW * scale) / 2.0;
                double offsetY = (canvasH - totalH * scale) / 2.0;

                using (var bmp = new Bitmap(canvasW, canvasH, PixelFormat.Format24bppRgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    g.Clear(Color.FromArgb(10, 10, 13));

                    using (var monitorBg = new SolidBrush(Color.FromArgb(20, 21, 26)))
                    using (var monitorPrimaryBg = new SolidBrush(Color.FromArgb(24, 25, 32)))
                    using (var taskbarBg = new SolidBrush(Color.FromArgb(14, 14, 18)))
                    using (var borderPen = new Pen(Color.FromArgb(72, 72, 84), 2f))
                    using (var primaryPen = new Pen(Color.FromArgb(220, 220, 230), 2.5f))
                    using (var labelFont = new Font("Segoe UI", 10f, FontStyle.Bold))
                    using (var labelBrush = new SolidBrush(Color.FromArgb(160, 160, 175)))
                    {
                        int idx = 1;
                        foreach (var m in monitors)
                        {
                            float rx = (float)(offsetX + (m.X - minX) * scale);
                            float ry = (float)(offsetY + (m.Y - minY) * scale);
                            float rw = (float)Math.Max(60, m.Width * scale);
                            float rh = (float)Math.Max(40, m.Height * scale);

                            g.FillRectangle(m.IsPrimary ? monitorPrimaryBg : monitorBg, rx, ry, rw, rh);

                            // Subtle taskbar strip at bottom of each monitor
                            float tbH = Math.Max(10f, rh * 0.045f);
                            g.FillRectangle(taskbarBg, rx, ry + rh - tbH, rw, tbH);

                            g.DrawRectangle(m.IsPrimary ? primaryPen : borderPen, rx, ry, rw, rh);

                            string mLabel = m.IsPrimary
                                ? string.Format("Monitor {0} (Primary) · {1}×{2}", idx, m.Width, m.Height)
                                : string.Format("Monitor {0} · {1}×{2}", idx, m.Width, m.Height);
                            g.DrawString(mLabel, labelFont, labelBrush, rx, ry - 20);
                            idx++;
                        }
                    }

                    // Draw every desktop icon/app at its exact virtual coordinate
                    if (icons != null && icons.Count > 0)
                    {
                        using (var iconTileBrush = new SolidBrush(Color.FromArgb(235, 235, 242)))
                        using (var iconInnerBrush = new SolidBrush(Color.FromArgb(180, 162, 136)))
                        using (var iconBorderPen = new Pen(Color.FromArgb(90, 90, 102), 1f))
                        using (var textFont = new Font("Segoe UI", 6.8f, FontStyle.Regular))
                        using (var textBrush = new SolidBrush(Color.FromArgb(230, 230, 236)))
                        {
                            float tileSize = Math.Max(12f, Math.Min(20f, (float)(44 * scale)));
                            var sf = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };

                            foreach (var ic in icons)
                            {
                                float ix = (float)(offsetX + (ic.X - minX) * scale);
                                float iy = (float)(offsetY + (ic.Y - minY) * scale);

                                // Clamp slightly inside canvas
                                if (ix < 4 || iy < 4 || ix > canvasW - 20 || iy > canvasH - 20)
                                    continue;

                                float cx = ix + tileSize * 0.5f;
                                g.FillRectangle(iconTileBrush, ix, iy, tileSize, tileSize);
                                g.FillRectangle(iconInnerBrush, ix + 2, iy + 2, Math.Max(4, tileSize - 4), Math.Max(3, tileSize * 0.35f));
                                g.DrawRectangle(iconBorderPen, ix, iy, tileSize, tileSize);

                                string name = ic.Name ?? "";
                                if (name.Length > 9) name = name.Substring(0, 8) + "…";
                                var layoutRect = new RectangleF(cx - 24, iy + tileSize + 2, 48, 13);
                                g.DrawString(name, textFont, textBrush, layoutRect, sf);
                            }
                        }
                    }

                    bmp.Save(outPath, ImageFormat.Png);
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
