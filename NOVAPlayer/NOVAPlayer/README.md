# NOVA Player (v0.1)

## Get the installer
1. Create a GitHub repository and upload everything in this folder, including the hidden `.github` folder.
2. Open Actions > Build installer and wait for the run to finish.
3. Download the NOVAPlayer-Setup artifact and run the .exe.

To build locally: install the .NET 10 SDK, then `dotnet run -p:Platform=x64`.

## Using it
Right-click the video for speed, tracks, subtitles and screenshots. Cast lists devices on your Wi-Fi.
Casting uses LibVLC's built-in Chromecast output. Unsupported codecs may be transcoded (more CPU),
subtitle behaviour while casting varies, and the network must be set to Private.

## Not yet included
Library and thumbnails, playlist editor, equalizer, A-B loop, video crop/rotate, settings and themes,
mini-player, file associations, auto-update, portable mode, tests, MVVM project split, Serilog.
