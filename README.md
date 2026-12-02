# Grabber

A friendly window for [yt-dlp](https://github.com/yt-dlp/yt-dlp). Paste a link, hit Download, and get an MP4,
an MP3 and a PNG thumbnail from YouTube and 1,000+ other sites.

**Download:** [downloads.armeniabot.com](https://downloads.armeniabot.com) (Windows 10 or 11)

## First launch

Grabber.exe is a single file with nothing to install. The first time it opens, it offers to download the free
tools it drives (about 250 MB, one time):

- **yt-dlp**, the downloader
- **FFmpeg**, which merges and converts video and audio
- **Deno**, which runs the JavaScript checks YouTube now requires

They go in `%LOCALAPPDATA%\Grabber`, along with Grabber's settings. Nothing is installed system-wide and no admin
rights are needed. To run it portably instead (e.g. from a USB stick), put an empty `portable.txt` next to
Grabber.exe and it keeps everything in that folder.

The exe isn't code-signed, so Windows SmartScreen may say "Windows protected your PC". Click **More info**, then
**Run anyway**.

## Features

- Video: H.264 MP4 that plays and edits anywhere, highest-resolution MP4 (4K+), or untouched MKV, with a quality cap
- Audio: MP3, M4A, Opus, WAV or FLAC, with cover art and tags
- Thumbnail (PNG), English subtitles (.srt), whole playlists, SponsorBlock cutting
- Sign in via Firefox (or a cookies.txt file) for age-restricted and members-only videos
- Real progress bar, Stop/resume, and an Activity log with tips when something goes wrong
- Updates yt-dlp on launch, with a Nightly channel for the newest YouTube fixes

## If something breaks

YouTube changes things often. Click **Update yt-dlp** first; still broken, switch to **Nightly** in Settings.
For "Sign in to confirm you're not a bot", log into YouTube in Firefox and set **Sign in via** to Firefox.

## Uninstall

Delete Grabber.exe and the `%LOCALAPPDATA%\Grabber` folder. Your downloads aren't touched.

## Building

Every push to `main` builds Grabber.exe on GitHub Actions and publishes it as the latest release, so
`https://github.com/benpaq/grabber/releases/latest/download/Grabber.exe` is always the newest build.

To build locally on Windows, run `build.bat`. It uses the C# compiler that ships with Windows (.NET Framework 4.x),
so there's nothing to install.

- `src/MainForm.cs` - the main window and download logic
- `src/ArgBuilder.cs` - turns the window's options into yt-dlp command lines
- `src/Tools.cs` - downloads yt-dlp, FFmpeg and Deno, and runs them
- `src/Theme.cs`, `src/Controls.cs`, `src/Dialogs.cs` - the dark look and custom controls
- `src/SettingsForm.cs`, `src/Settings.cs` - settings window and storage
