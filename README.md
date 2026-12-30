# Drift • Live wallpapers

[**Download for Mac · Apple Silicon**](https://github.com/ishaanmadhivanan/Wallpaper-engine/releases/download/v1.16/Drift-Mac-Apple-Silicon.zip) · [**Download for Windows · x64**](https://github.com/ishaanmadhivanan/Wallpaper-engine/releases/download/v1.16/Drift-1.16.exe)

## Mac preview · M1 and later, macOS 13+

Unzip the download, move **Drift** into Applications and open it. Pick a local MP4, MOV or photo. Use **≋ Drift** in the menu bar to switch wallpapers, adjust the clock, fit the picture, pause playback or restore your desktop. Drift remembers your last selection and can cover the main display or all connected displays.

The optional audio visualizer requests macOS capture permission. It processes system audio locally and stores no recordings. Leave it off to use the wallpaper without capture access.

The Mac build is ad-hoc signed and has no Apple notarization. If macOS blocks it, review the source and build locally with Xcode Command Line Tools using `bash build-mac.sh`. Find the app under `outputs`.

Mac uses video playback for Red Warbler and Lonely Cat. The interactive mobile scene controls are Windows-only. Artwork and wallpaper videos are separate from this repository.

### Export Red Warbler for Mac

On Windows with FFmpeg installed, run `.\build-export.ps1`, then `.\outputs\Export.exe "path\to\scene.mpkg" "path\to\ffmpeg.exe" "Red Warbler Calm.mp4"`. Append `nvenc` for compatible NVIDIA hardware. This creates a silent 40-second 1080p60 video using the calm dragon and blade settings. Transfer the MP4 to your Mac and select it in Drift.

## Windows · 1.16


A portable animated wallpaper player for Windows 11 x64, built with C# and WPF.

## Run

Build the app using the steps below, then open `outputs\Drift-1.16.exe`. Choose one of four animated scenes or drop a local video, GIF or image onto the window. Click **Set wallpaper**. Close the window to keep playing in the tray. Use **Restore desktop** to remove the wallpaper, or **Quit** to exit.

Video format support depends on Windows codecs. Start with an H.264 MP4. Click **Scan Steam Workshop** to find downloaded Wallpaper Engine Video projects. You can also drop the project folder or project.json onto Drift. The scan reads local Steam library metadata only. It does not subscribe, download or copy files. Unsubscribing can remove the video. Scene, Web and Application projects require Wallpaper Engine. Recent file paths stay in the local app data folder.

## Lonely Cat 120 video

Keep the separately provided Lonely Cat 120.mp4 beside Drift-1.16.exe. Drift preselects that file at startup. Click Set wallpaper. This H.264 video was converted offline from the silent 50 fps DesktopHut Lonely Cat Chill wallpaper using bidirectional optical flow at 2560 × 1440. The file has 1140 frames and runs for 9.5 seconds. Interpolation may introduce small artifacts. The original 4K file remains separate.

The player recognizes this filename for a local 24-hour clock, date, and spectrum. These are rendered live using DirectComposition and the Windows audio output, with no microphone or saved audio. Mute controls wallpaper sound only. The clock and spectrum update during playback and stop when playback pauses. The control window holds a still preview when the same video is playing on the desktop. The title measures successful swap-chain submissions. Windows may display fewer frames. Hardware-capable Media Foundation playback is required for overlays.

## Lonely Cat

Choose **Lonely Cat** in the library for an original Drift scene with a local clock and an audio spectrum. While animating, the scene analyzes Windows playback in memory. It saves no audio and uses no microphone. The **Lonely Cat · Steam** button opens [the original Workshop listing](https://steamcommunity.com/sharedfiles/filedetails/?id=3299228616). The original project, artwork and music are separate and are not included.

## Mobile scenes

Open a local .mpkg file from a trusted creator. Drift recognizes the Red Warbler mobile export named 红鸾樱落.mpkg in the current user's Downloads folder and preselects it if present. Keep that file in place. The artwork is separate from the executable and source archive.

This experimental renderer targets PKGM0018, LZ4-compressed ETC2 RGBA8 textures and planar MDLV0019 meshes with MDLA0005 tracks. It reads data only. No project scripts or shaders are executed. Drift has its own versions of these effects: water waves, foliage sway, shake, twirl, pulse, opacity, tint, hue shift and simple audio bars. Layer positions, depth, keyframes, masks and particles come from the file. Unknown effects are skipped, so other projects may look different from the original or fail to open. Desktop .pkg files are unsupported.

Some parts of a scene rely on files that ship with Wallpaper Engine and not with the scene. Drift draws its own petals, fog and light, and uses Windows fonts for the clocks. The mobile export has no music files.

Red Warbler starts with a 120 fps desktop target when plugged in and 30 fps when launched on battery. The 120 setting requests the high-performance graphics adapter. Changing to a lower setting selects the default adapter. Each screen has a separate rendering thread capped to the selected target or display refresh, whichever is lower. A 59 Hz mode is treated as 60. The title shows successful DXGI frame submissions per second and the target for each active mobile scene. The compositor can drop frames after submission. This is not a measure of physical panel scanout. The preview is limited to 60 fps. The original bone animation is interpolated from its 30 fps keys.

### Customize

Select a scene and click **Customize**. Changes apply at once to the preview and the desktop, and are saved for that wallpaper.

- **Red Warbler → Scene → Dragon attack loop** starts off. The dragon, crane and katana move gently through their idle poses. The blade stays on screen and its flames, reflection and optional audio bars skip the attack fades. Enable **Dragon attack loop** to restore the original chase. With the attack off, **Flowing motion** controls the idle dragon and the flow effects. The setting applies to this wallpaper only.
- **Scene** has the backgrounds, your own background picture, petals, smoke, flames, mouse petals, flowing motion and mouse depth.
- **Clock** has eight styles in two corners, colors, 12-hour time and seconds.
- **Music** and **Bottom bars** set the bars that follow the PC's sound.
- **Text** shows your own words.

Drag a clock or text in the preview to move it. **Reset all** goes back to the wallpaper's defaults.

The music bars read the level of whatever the PC is playing. The sound is measured in memory and is never recorded or sent. The capture runs only while a scene that uses it is playing. Turn it off with **React to PC sound**. Mouse effects read the cursor position only.

Red Warbler by 熠烛, original art by 是扶苏吖. Creator page https://www.bilibili.com/video/BV1TE421j7hn/

## Display menu

Choose a mode and click **Set wallpaper** to apply it.

- **Duplicate on all** starts a separate player on each active screen. Each copy fits its own monitor. Displays showing the same video share one decoder, so they stay in step.
- **Span across all** draws one scene across the bounding rectangle of the extended desktop. Match the monitor positions in Windows Display settings for best results. Parts of that rectangle may be off-screen when heights differ.
- **Display 1, Display 2, …** sets only the named monitor. Repeat for each screen to use different scenes. Switching from span ends the shared scene. **Restore desktop** clears all screens.

The app checks for display changes while running. Layout and playback selections last until you quit. If another version is active, quit it from the tray before launching this build.

## Build

Use Windows PowerShell with .NET Framework 4.8 installed. Run the following from the repository root.

```powershell
.\build.ps1
```

The executable is written to outputs. No package downloads are required.

## Performance and verification

While moving or resizing the control window, Drift holds built-in scene and GIF frames and defers display checks. Video playback continues. Windows controls window movement independently of the wallpaper frame rate. Eco targets 10 fps. Choose 15, 30, 60 or 120 fps for smoother built-in scenes. Actual frame rates depend on Windows, display refresh and rendering load. It does not change the frame rate of imported media. The preview pauses while the same file is running on the desktop, and is unloaded while the window is hidden. The title shows approximate process CPU use across all logical processors, excluding GPU and compositor costs. Auto-pause checks the foreground window against each display independently. In span mode a single foreground window must cover the whole canvas.

Mobile scenes use Direct3D 11 and DirectComposition for both the desktop and the preview. Windows' software renderer is the fallback. The app compiles its own fixed shaders locally. It does not run imported shader code. It runs without elevation and leaves the saved Windows wallpaper intact. For built-in scenes the app compares a few exposed desktop pixels to the expected sky gradient after applying the scene. It stores no screenshots. This test checks color only, not motion. The integration depends on undocumented Explorer behavior.

## Memory

Measured on an HP Envy laptop with a 2560 x 1600 120 Hz panel and a 2560 x 1440 60 Hz monitor, both playing with the window hidden. Values are private working set, the number Task Manager shows. The 1.7 test ran with a larger surface for the second monitor, so the gap is partly due to that.

| Wallpaper | 1.7 | 1.9 |
| --- | --- | --- |
| Red Warbler, 120 and 60 fps | 1,081 MB | 173 MB |
| 8K photo | 1,071 MB | 233 MB |
| GIF | 1,479 to 3,005 MB | 327 MB |
| 4K 60 fps video | 2,443 MB | about 335 MB |


- Mobile scene textures are decoded a few rows at a time, compressed to BC7 and handed to the GPU. No decoded copy stays in system memory. Small layers that BC7 would visibly change stay uncompressed.
- Displays showing the same scene share one Direct3D device and one set of textures.
- Scene textures drop to half or quarter size when the largest connected display cannot show the extra detail. Photos and GIFs are decoded at the size they appear on each display.
- The scene preview uses the same textures as the desktop.
- Effects run in one pass per layer, so they need no extra full-screen buffers.
- Desktop photos, GIFs and videos are drawn into one swap chain per display. Videos use Media Foundation with hardware decoding, and displays showing the same video share one decoder. A 4K 60 fps test video reached about 59 fps on both displays. If Media Foundation cannot open a file, Drift falls back to the WPF player, which needs more memory.
