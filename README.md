# V2A · Video to Audio

[![Download Latest Release](https://img.shields.io/badge/Download_Latest_Release-238636?style=for-the-badge&logo=github&logoColor=white)](https://github.com/islandcleaner/V2A/releases/latest)

V2A is a lightweight Windows app that lets you **listen before you save**. Keep the whole soundtrack or pick out a single line of dialogue without opening a separate audio editor. Your video stays on your computer.

## How to use V2A

1. Click **Choose video** and open a file.
2. Press **Space** to play or pause. Click anywhere on the waveform to jump to that point.
3. Drag the blue handles to select a clip, or leave them in place for the whole track. Press **Space** to hear your selection.
4. Choose **MP3** for a smaller file or **WAV** for uncompressed audio. Click **Extract audio** and choose where to save it.

## Supported formats

| Open a video | Save audio |
| --- | --- |
| MP4, MKV, MOV, WebM, AVI, M4V, MTS, M2TS, FLV, WMV, MPG, MPEG, TS | MP3 (320 kbps) or WAV (PCM) |

## Getting started

This repository contains the source code. To run V2A, build it using the instructions below.

<details>
<summary>Build V2A on 64-bit Windows</summary>

Use PowerShell with .NET Framework 4.8 and the [WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) installed.

Create a folder named `bin` next to `src`. Place the following five files directly inside it.

1. Download a [Windows x64 FFmpeg essentials build](https://www.gyan.dev/ffmpeg/builds/). Copy `ffmpeg.exe` and `ffprobe.exe` from its bin folder.
2. Download the [Microsoft.Web.WebView2 1.0.3537.50 NuGet package](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3537.50) and unpack the .nupkg as a ZIP archive. Copy `Microsoft.Web.WebView2.Core.dll` and `Microsoft.Web.WebView2.WinForms.dll` from `lib/net462/`, plus the x64 `WebView2Loader.dll` from `runtimes/win-x64/native/`.

From the repository root, build and launch the app.

```powershell
.\src\build.ps1
.\V2A.exe
```

Keep the bin folder next to V2A.exe. The build script generates the app icon. To run the tests, use `.\src\test.ps1` in an interactive Windows desktop session. Tests generate media in the build folder.

### Dependencies

FFmpeg, FFprobe and WebView2 are downloaded separately and remain under their respective licenses.

</details>
