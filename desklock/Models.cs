using System;
using System.Collections.Generic;

namespace DeskLock
{
    public class LayoutPreset
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string CreatedAt { get; set; }
        public string UpdatedAt { get; set; }
        public string PreviewImagePath { get; set; }
        public bool IncludeMonitors { get; set; }
        public bool IncludeIcons { get; set; }
        public bool IncludeWindows { get; set; }
        public List<MonitorConfig> Monitors { get; set; }
        public List<DesktopIconInfo> Icons { get; set; }
        public List<WindowLayoutInfo> Windows { get; set; }

        public LayoutPreset()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            IncludeMonitors = true;
            IncludeIcons = true;
            IncludeWindows = true;
            Monitors = new List<MonitorConfig>();
            Icons = new List<DesktopIconInfo>();
            Windows = new List<WindowLayoutInfo>();
        }
    }

    public class MonitorConfig
    {
        public string DeviceName { get; set; }
        public string MonitorId { get; set; }
        public string FriendlyName { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Frequency { get; set; }
        public int Orientation { get; set; }
        public bool IsPrimary { get; set; }
    }

    public class DesktopIconInfo
    {
        public string Name { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    public class WindowLayoutInfo
    {
        public string ProcessName { get; set; }
        public string Title { get; set; }
        public int Left { get; set; }
        public int Top { get; set; }
        public int Right { get; set; }
        public int Bottom { get; set; }
        public int ShowCmd { get; set; }
    }

    public class AppSettings
    {
        public bool AutoCheckUpdates { get; set; }
        public bool ShortcutsCreated { get; set; }
        public bool LightMode { get; set; }

        public AppSettings()
        {
            AutoCheckUpdates = true;
            ShortcutsCreated = false;
            LightMode = false;
        }
    }

    public class UpdateManifest
    {
        public string version { get; set; }
        public string downloadUrl { get; set; }
        public string notes { get; set; }
    }
}
