# Nexra Desk

A lightweight, black-and-white Windows utility for saving and restoring monitor layouts, desktop icon positions, and open app window placements with one-click presets.

## Features
- **Monitor Layout Presets**: Saves display positions, resolutions, refresh rates, orientation, and primary display, matching monitors by hardware ID.
- **Desktop Icon Positions**: Captures and restores exact desktop icon coordinates across monitors.
- **Open App Windows**: Optionally saves and restores open application window positions and states.
- **One-Click Apply**: Switch between setups (e.g., Mom's House / Dad's House) in a single click.

## Build (Windows .NET Framework 4.x)
```powershell
csc.exe /nologo /target:winexe /platform:x64 /optimize+ /out:"..\downloads\NexraDesk.exe" `
  /r:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationFramework.dll" `
  /r:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\PresentationCore.dll" `
  /r:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF\WindowsBase.dll" `
  /r:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Xaml.dll" `
  /r:"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Web.Extensions.dll" `
  *.cs
```
