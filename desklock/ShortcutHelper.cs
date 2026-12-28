using System;
using System.IO;
using System.Reflection;

namespace DeskLock
{
    public static class ShortcutHelper
    {
        public static bool CreateShortcut(string shortcutPath, string targetExe, string workingDir, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return false;

                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                shortcut.TargetPath = targetExe;
                shortcut.WorkingDirectory = workingDir;
                shortcut.Description = description;
                shortcut.IconLocation = targetExe + ",0";
                shortcut.Save();
                return File.Exists(shortcutPath);
            }
            catch
            {
                return false;
            }
        }

        public static void CreateDesktopAndStartMenuShortcuts()
        {
            string exePath = Assembly.GetExecutingAssembly().Location;
            string workDir = Path.GetDirectoryName(exePath);

            string desktopLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "DeskLock.lnk"
            );
            string startMenuLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "DeskLock.lnk"
            );

            CreateShortcut(desktopLnk, exePath, workDir, "DeskLock - Desktop & Monitor Layout Presets");
            CreateShortcut(startMenuLnk, exePath, workDir, "DeskLock - Desktop & Monitor Layout Presets");
        }
    }
}
