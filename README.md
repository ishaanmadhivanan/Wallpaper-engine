# Drift | Wallpaper Engine

A portable animated wallpaper player for Windows 11 x64, built with C# and WPF.

## Run

Build the app using the steps below, then open `outputs\Drift-1.1.exe`. Choose one of three animated scenes or drop a local video, GIF or image onto the window. Click **Set wallpaper**. Close the window to keep playing in the tray. Use **Restore desktop** to remove the wallpaper, or **Quit** to exit.

Drift targets the primary screen. Video format support depends on Windows codecs. Start with an H.264 MP4. Steam Workshop projects are unsupported. Recent file paths stay in the local app data folder.

## Build

Use Windows PowerShell with .NET Framework 4.8 installed. Run the following from the repository root.

```powershell
.\build.ps1
```

The executable is written to outputs. No package downloads are required.

## Desktop compatibility

Version 1.1 uses a transparent WPF child window on Windows 11 raised desktops and checks the stacking order against the Explorer icon and wallpaper layers. The classic layout uses WorkerW. This integration depends on undocumented Explorer behavior and may change with Windows updates. The attachment check cannot guarantee that the compositor displays every frame.

