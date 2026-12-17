# Grabber

A friendly window for [yt-dlp](https://github.com/yt-dlp/yt-dlp). Paste a link, hit Download, and get an MP4,
an MP3 and a PNG thumbnail from YouTube and 1,000+ other sites.

**Download:** [downloads.armeniabot.com](https://downloads.armeniabot.com) (Windows 10 or 11)

## Install

Run **GrabberSetup.exe**. It installs Grabber for your Windows account only (no admin prompt) into
`%LOCALAPPDATA%\Programs\Grabber`, and adds a Start menu shortcut, an optional desktop shortcut and an uninstaller.

Prefer no installer? Every release also has a portable **Grabber.exe** you can run from anywhere.

## First launch

The first time Grabber opens, it offers to download the free tools it drives (about 250 MB, one time):

- **yt-dlp**, the downloader
- **FFmpeg**, which merges and converts video and audio
- **Deno**, which runs the JavaScript checks YouTube now requires

They go in `%LOCALAPPDATA%\Grabber`, along with Grabber's settings. Nothing is installed system-wide and no admin
rights are needed. To run it portably instead (e.g. from a USB stick), put an empty `portable.txt` next to
Grabber.exe and it keeps everything in that folder.

Grabber isn't code-signed yet, so Windows SmartScreen may say "Windows protected your PC". Click **More info**,
then **Run anyway**.

## Updates

Grabber checks for a new version when it starts (you can switch that off in Settings) and lights up
**Update available** at the top. **Check for updates** checks on demand. Installed copies update through the
installer; the portable exe replaces itself. Either way Grabber closes, updates and opens again.

## Features

- Video: H.264 MP4 that plays and edits anywhere, highest-resolution MP4 (4K+), or untouched MKV, with a quality cap
- Audio: MP3, M4A, Opus, WAV or FLAC, with cover art and tags
- Thumbnail (PNG), English subtitles (.srt), whole playlists, SponsorBlock cutting
- Custom file names (off by default) built from variables you drag in, with a live preview
- Sign in via Firefox (or a cookies.txt file) for age-restricted and members-only videos
- Real progress bar, Stop/resume, and an Activity log with tips when something goes wrong
- Updates yt-dlp on launch, with a Nightly channel for the newest YouTube fixes

## Custom file names

Switch on **Custom name** to name files your way. Type any text and drag variables into the box (or click one to
add it at the cursor). Variables show up as tiles inside the box; Backspace removes a whole tile and Ctrl+Z undoes.
Typing `{TITLE}`, or `TITLE` followed by a space, turns into a tile too. A preview shows what Rick Astley's
"Never Gonna Give You Up" would be saved as.

| Variable | What it is | Rick Roll example |
|---|---|---|
| `{TITLE}` | Video title | Rick Astley - Never Gonna Give You Up (Official Video) (4K Remaster) |
| `{CHANNEL}` | Channel name | Rick Astley |
| `{CHANNELID}` | Channel ID | UCuAXFkgsw1L7xaCfnd5JJOw |
| `{CHANNEL@}` | Channel @handle | @RickAstleyYT |
| `{VIDEOID}` | Video ID | dQw4w9WgXcQ |
| `{ARTIST}` | Artist (falls back to the channel) | Rick Astley |
| `{TRACK}` | Song name (falls back to the title) | Never Gonna Give You Up |
| `{DATE}` | Upload date | 2009-10-25 |
| `{YEAR}` | Upload year | 2009 |
| `{TODAY}` | Date you downloaded it | (today) |
| `{QUALITY}` | Video resolution (blank for audio) | 1080p |
| `{PLAYLIST}` | Playlist name (blank for single videos) | |
| `{INDEX}` | Position in the playlist | |
| `{SITE}` | Site it came from | Youtube |

A `/` or `\` makes folders, e.g. `{CHANNEL}/{TITLE}` puts each channel's videos in its own folder.
Characters Windows doesn't allow in file names (like `:` or `|`) become `_`.

## If something breaks

YouTube changes things often. Click **Update yt-dlp** first; still broken, switch to **Nightly** in Settings.
For "Sign in to confirm you're not a bot", log into YouTube in Firefox and set **Sign in via** to Firefox.

## Uninstall

Windows Settings > Apps > Installed apps > Grabber > Uninstall. That also removes the downloaded tools and
settings in `%LOCALAPPDATA%\Grabber`. Your downloads aren't touched. (Portable exe: delete it and that folder.)

## Building

Every push to `main` builds Grabber.exe and GrabberSetup.exe on GitHub Actions, installs, launches and uninstalls
them on the Windows runner as a smoke test, and publishes them as the latest release, so
`https://github.com/benpaq/grabber/releases/latest/download/GrabberSetup.exe` is always the newest build.

To build locally on Windows, run `build.bat`. It uses the C# compiler that ships with Windows (.NET Framework 4.x),
so there's nothing to install.

- `src/MainForm.cs` - the main window and download logic
- `src/ArgBuilder.cs` - turns the window's options into yt-dlp command lines
- `src/Tools.cs` - downloads yt-dlp, FFmpeg and Deno, and runs them
- `src/Theme.cs`, `src/Controls.cs`, `src/Dialogs.cs` - the dark look and custom controls
- `src/SettingsForm.cs`, `src/Settings.cs` - settings window and storage
- `src/Updater.cs` - Check for updates / self-update
- `src/AssemblyInfo.cs` - version and publisher details shown in the exe's Properties
- `installer/Grabber.iss` - the Inno Setup installer
