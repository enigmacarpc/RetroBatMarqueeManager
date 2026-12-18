# RetroBat Marquee Manager

Marquee Manager for RetroBat, strongly inspired by the original **MarqueeManager** by **Nelfe80**. 
Original Project: [https://github.com/Nelfe80/MarqueeManager](https://github.com/Nelfe80/MarqueeManager)

## Main Features

*   **Dynamic Marquee Display**: Automatically displays marquees for Systems, Collections, and Games on a second screen.
*   **Smart Composition**: If no specific marquee is found, it automatically composes one using the Game Logo + Fanart Background.
*   **Overlay Designer**: Built-in WYSIWYG editor to customize RetroAchievements overlays (DMD/MPV) and layout positions.
*   **Media Support**: Supports PNG, JPG, SVG, and MP4/Video animations via MPV.
*   **Live Real-Time Editor**: Adjust the position of your marquees directly on the screen while the game is running.
*   **User-Friendly Configuration**: Dedicated UI for easy setup.

## Configuration Menu

<a href="https://www.youtube.com/watch?v=-SxaogDx09s&t=180" target="_blank"><img src="https://github.com/user-attachments/assets/700b2c01-be18-46a3-be52-29abadbedd52" alt="RetroBatMarqueeManager"></a>

You can access the configuration interface in two ways:

1.  **From System Tray**: Right-click the RetroBat Marquee Manager icon in the taskbar and select **Configuration**.
2.  **Via Command Line**: Launch the application with the `-menu` argument:
    ```bash
    RetroBatMarqueeManager.exe -menu
    ```

> On the first run (if no `config.ini` exists), the configuration menu will open automatically.

## Overlay Designer

The manager includes a visual **Overlay Designer** to customize the appearance of RetroAchievements overlays:

1.  Open the **RetroBat Marquee Manager Launcher**.
2.  Click on **Design Overlays**.
3.  Adjust positions, sizes, colors, and font sizes for both DMD and MPV displays.
4.  Use **Live Preview** to see changes instantly on your second screen or DMD hardware.

## Live Editor Controls (In-Game)

Adjust your marquee layout instantly without leaving RetroBat.

| Action | Shortcut | Description |
| :--- | :--- | :--- |
| **Move Background** (Fanart/Video Crop) | **Ctrl** + U/J/H/K | Adjust Fanart/Crop position |
| **Move Foreground** (Logo) | **Alt** + U/J/H/K | Adjust Logo position |
| **Zoom Background** (Fanart/Video) | **Ctrl** + N / B | Zoom In / Out |
| **Scale Foreground** (Logo) | **Alt** + N / B | Scale Logo Up / Down |
| **Cycle DMD Style** | `CTRL` + `N` / `B` | Next / Back |
| **Video Adjustment Mode** | `CTRL` + `P` | Toggle video trimming mode |
| **Set Video Start** | `CTRL` + `I` | Mark trimming START point |
| **Set Video End** | `CTRL` + `O` | Mark trimming END point |
| **Exit Adjustment Mode** | `Esc` | Close editor / Stop trimming |
| **Video Editing Mode (Legacy)** | **Ctrl + V** | Toggle legacy video editing |
| **Turbo Mode** | Hold **Shift** + (Ctrl or Alt) | Move/Scale faster |
| **Save** | Automatic | Adjustments are saved per-game |

*Note: U/J/H/K map to keys: U (Up), J (Down), H (Left), K (Right).*


> [!IMPORTANT]
> **Video Regeneration Limitation**: When adjusting video crop (Ctrl+U/J/H/K), ensure the crop area stays WITHIN the video boundaries (no black bars). If you zoom out too much or move the crop area outside the video frame, the video regeneration will fail or produce unexpected results. Always keep "inside" the video content.

> [!CAUTION]
> **Editing Requirements**: Manual editing (Move/Scale/Trim) is **ONLY supported when MPV is enabled**.
> *   For **Video Trimming**: MPV is mandatory.
> *   For **Composed Images**: Manual adjustments (offsets) are only applied when displayed via MPV. If you use DMD display mode (RealDMD), manual edits to composed images will **NOT** be visible. In that case, please create a custom image file in a specific folder instead.

## Configuration (`config.ini`)

Edit `config.ini` in the plugin folder to customize behavior.

*   **General Settings**:
    *   `MarqueeWidth` / `MarqueeHeight`: Resolution of your secondary screen (e.g. 1920x360).
    *   `ScreenNumber`: Monitor index to display on (usually `2`). Set to `false` to disable MPV display entirely (only DMD).
    *   `ScreenNumber`: Monitor index to display on (usually `2`). Set to `false` to disable MPV display entirely (only DMD).
    *   `MarqueeCompose`: `true` to enable auto-composition (Fanart+Logo), `false` for simple image display.
    *   `AcceptedFormats`: List of supported file types (e.g. `mp4, png, jpg, svg`).
    *   **Hardware Acceleration** (Config.ini Only):
        *   `HwDecoding` (MPV): Video decoding (auto, d3d11va, dxva2, no).
        *   `FfmpegHwEncoding`: Video encoding for generation (nvenc, h264_amf, h264_qsv, cpu).

*   **Paths & Patterns**:
    *   `MarqueeFilePath`: Pattern to find game images (e.g. `{system_name}\{game_name}`).
    *   `SystemAliases`: Map short system names to folder names (e.g. `gc=gamecube`).
    *   **Topper Support**: If `MarqueeAutoConvert=false` and `MarqueeCompose=false`, the system will prioritize files ending in `-topper` (e.g. `game-topper.png`, `system-topper.png`) found in your configured theme folders (`logos` for systems, `images` for games). This override applies to both System and Game marquees.

*   **Scraping Settings**:
    *   `MarqueeAutoScraping`: Enable automatic media scraping. **Priority**: Scraped media takes precedence over default images found in the ROM folder.
    *   `PrioritySource`: Order of preference for scrapers (e.g. `ScreenScraper, arcadeitalia, SteamGridDB, Steam, IGDB`).
    *   **IGDB** (`[IGDB]` section, source name `IGDB`): downloads a wide **hero** from igdb.com. IGDB is run by Twitch, so you need a free Twitch application (<https://dev.twitch.tv/console>): create one, then copy its Client ID and generate a Client Secret.
        *   `IgdbClientId` and `IgdbClientSecret`: your Twitch application credentials (both required). Keep `config.ini` private, since it holds the secret.
        *   `IgdbMedia`: preference order, `artwork,screenshot` (default), `artwork`, `screenshot` or `hero`. IGDB has no separate hero type: `hero` means the best wide image (artwork first, then screenshot), the same as the default, and is just the name the other scrapers use. The widest landscape image is picked.
        *   IGDB has **no game logos**, so only the hero is saved (as `<rom>-fanart`, same folders and "never overwritten" rule as Steam/SteamGridDB). IGDB does not stop the scraper chain: a lower-priority source such as `Steam` or `SteamGridDB` can still add the logo; with no logo the system logo is used. Good fit: `PrioritySource=Steam, SteamGridDB, IGDB` (IGDB then covers console and retro games that PC stores don't have) or put `IGDB` first if you prefer its artwork for hero.
        *   Games not found are remembered in `_cache\igdb_failed.json` inside your medias folder; delete that file to retry them. Look for `[IGDB]` lines in the log.
    *   **Steam** (`[Steam]` section, source name `Steam`): no API key needed. Finds the game with Steam's public store search, then downloads its **hero** (`library_hero.jpg`) and **logo** (`logo.png`) from Steam's image CDN.
        *   `SteamMedia`: `hero,logo` (default), `hero` or `logo`.
        *   Files are staged exactly like SteamGridDB (`<rom>-fanart` and `<rom>`), so it needs the same `MarqueeCompose=true` and `ComposeMedia=fanart`. Existing files are never overwritten.
        *   Games are matched by name. Games not found are remembered in `_cache\steam_failed.json` inside your medias folder; delete that file to retry them. Look for `[Steam]` lines in the log to see what matched.
        *   Older Steam games publish artwork at the standard CDN paths; some newer ones use hashed file names that this scraper does not try, so they may log "No Hero image available on Steam's CDN" and fall back to the next scraper.
    *   **SteamGridDB** (`[SteamGridDB]` section): downloads a wide **hero** and a transparent **logo** for a game using a free personal API key (<https://www.steamgriddb.com/profile/preferences/api>).
        *   `SteamGridDbApiKey`: your API key (required).
        *   `SteamGridDbMedia`: `hero,logo` (default), `hero` or `logo`.
        *   The hero is saved as `<rom>-fanart` and the logo as `<rom>` in the same folders the Fanart + Logo composition already reads (`MarqueeImagePath\<system>\`), so the marquee is composed automatically. Requires `MarqueeCompose=true` and `ComposeMedia=fanart`. Existing files are never overwritten.
        *   Games are matched by name. Games not found are remembered in `_cache\steamgriddb_failed.json` inside your medias folder; delete that file to retry them.
    *   **Fixing a bad or missing hero/logo by hand** (Steam, IGDB, SteamGridDB):
        *   **Use your own image:** save it as `<rom>-fanart.png` (hero) and `<rom>.png` (logo) in `<medias>\<system>\` (or in RetroBat's `roms\<system>\images\` as `<rom>-fanart.*`). Existing files are never overwritten, and the composed picture is rebuilt automatically when a source image changes.
        *   **Choose another background:** select the game and press **Ctrl+Shift+R**. A window opens with thumbnails of the backgrounds SteamGridDB has for that game (needs `SteamGridDbApiKey`); click one to use it, Esc to cancel. The previous background is moved to `_cache\discarded`. If the game is not found, set `SteamGridDB=<id>` for it in `scraper_overrides.ini`.
        *   **Fix a wrong match:** edit `scraper_overrides.ini` (created next to `config.ini`). Add a section `[system\rom_name]` with `Steam=<app id>`, `IGDB=<game id>`, `SteamGridDB=<game id>` and/or `Name=<search name>`. Saving the file gives that game one fresh attempt, even after Ctrl+Shift+R or a "not found". If a wrong image is already saved, press Ctrl+Shift+R first.
        *   Typical replace flow: add the correct ID to `scraper_overrides.ini`, save, then press Ctrl+Shift+R on the game to pick a background.
        *   When SteamGridDB has staged the media for a game, lower-priority scrapers are skipped for that game.

## RetroAchievements Integration

Display live achievement progress overlays on both MPV and DMD displays.

### Supported Emulators & Modes

Full support for **Softcore** and **Hardcore** modes across the following systems:

*   **RetroArch (Libretro)**: Automatic detection via `es_launch_stdout.log` (All cores).
*   **PCSX2 (Standalone)**: Automatic detection via `emulog.txt`.
*   **DuckStation (Standalone)**: Automatic detection via `duckstation.log`.
*   **Dolphin (Standalone)**: Automatic detection via `dolphin.log`.
*   **PPSSPP (Standalone)**: Automatic detection via `log.txt`.

> **Hardcore Mode**: Automatically detects if Hardcore Mode is enabled in the emulator.
> *   Displays a distinct **"HC"** indicator on the Marquee.
> *   Validates achievements against the Hardcore leaderboard dates.
> *   Uses specific visual styling (Gold borders/overlays).

### Features

*   **Score Overlay**: Shows current points / total points (e.g. "250/1000 pts")
*   **Achievement Count**: Shows unlocked / total achievements (e.g. "5/35")
*   **Badge Ribbon**: Displays earned achievement badges in a scrolling ribbon
    *   **DMD**: Smoothly cycling achievement ribbon (automatically optimized for DMD resolution)
    *   **MPV**: High-resolution achievement ribbon (dynamically scaled for the marquee)
*   **Notifications**: Full-screen achievement unlock animations with cup + badge
*   **Scrolling Narration**: Supports long narrative text with automatic scrolling on both DMD and MPV.
*   **Auto-Refresh**: All overlays update immediately when achievements unlock
*   **Smart Cache**: Automatic cleanup of temporary files and expired preview data.

### Configuration

Add to `config.ini`:

```ini
; Generate your Web API Key at: https://retroachievements.org/settings
RetroAchievementsWebApiKey=YOUR_API_KEY_HERE

; Enable overlays (comma-separated: score,badges,count)
MarqueeRetroAchievementsOverlays=score,badges,count
```

### Display Layout

**MPV (Marquee):**
```
[5/35]                              [Score: 250/1000 pts]


          GAME LOGO


[badge][badge][badge][badge][badge]...
```

**DMD:**
- Game Start: Count 5s → Score 5s → Badge cycle
- Achievement Unlock: Cup+Badge 10s → Count 5s → Score 5s → Badge cycle (updated)

### Customization

**Fonts**: Place custom `.ttf` font in `medias/retroachievements/fonts/` for retro styling

**Badges**: 
- Unlocked badges display in color
- Locked badges display as grayscale with 50% opacity
- Badges sorted by DisplayOrder (RetroAchievements API)

**Custom Styling**:
- **DMD Narration**: Uses the same logic as scrolling text. You can customize `TextColor` and `FontSize` in the Overlay Designer (item `rp_narration`).
- **MPV Narration**: Includes a semi-transparent background box and scrolling support for long text.

### Tiered Image Resolution (Icons & Badges)

To ensure high performance and offline reliability, the manager uses a 3-tier system:
1.  **Emulator Cache**: Directly accesses images already downloaded by the emulator (e.g., PCSX2's `achievement_images` or RetroArch's `thumbnails`).
2.  **App Cache**: Stores images in `medias/retroachievements/` after the first download.
3.  **API Download**: Automatically fetches missing images from RetroAchievements.org.

## Installation
1.  Place the folder in `RetroBat\plugins\`.
2.  Enable the plugin in RetroBat settings (if applicable) or ensure it runs on startup.
3.  Check `logs/` if you encounter issues.

## Credits / Tools

This project uses the following open-source tools and APIs:

*   **MPV** (Media Player): [https://mpv.io](https://mpv.io)
*   **ImageMagick** (Image Processing): [https://imagemagick.org](https://imagemagick.org)
*   **dmd-extensions** (DMD Hardware Support by freezy): [https://github.com/freezy/dmd-extensions](https://github.com/freezy/dmd-extensions)
*   **FFmpeg** (Video Processing): [https://ffmpeg.org](https://ffmpeg.org)
*   **libzedmd** (Real DMD Support): [https://github.com/PPUC/libzedmd](https://github.com/PPUC/libzedmd)
*   **ScreenScraper**: [https://www.screenscraper.fr](https://www.screenscraper.fr)
*   **ArcadeItalia**: [http://adb.arcadeitalia.net](http://adb.arcadeitalia.net)
*   **libmpv** (Shared Library for MPV): [https://sourceforge.net/projects/mpv-player-windows/files/libmpv/](https://sourceforge.net/projects/mpv-player-windows/files/libmpv/)

## Zaccaria Pinball & Virtual DMD Setup

For users of **Zaccaria Pinball**, it is possible to create a virtual secondary screen to serve as a DMD (Dot Matrix Display).

1.  Download and install the [Virtual-Display-Driver](https://github.com/VirtualDrivers/Virtual-Display-Driver).
2.  Configure a virtual display with a resolution of **1920x1080**.
3.  Set this virtual display as a secondary screen in Windows settings.
4.  In Zaccaria Pinball, configure the DMD to display on this specific virtual screen.
5.  **RetroBat Marquee Manager** can then mirror this screen if needed, or simply let Zaccaria manage the display directly.

> [!IMPORTANT]
> If you want to **keep MPV active** (e.g. to display a Marquee on another screen) while using Zaccaria, you must ensure the "Suspend MPV" option is disabled in your configuration command.
> The command format in `config.ini` is: `command;HandleDMD;SuspendMPV`.
>
> **Default (MPV Suspended):**
> `zaccariapinball=dmdext.exe mirror --source=screen --position !POSITION! -d {DmdModel};False;True`
>
> **To Keep MPV Active (Change last value to False):**
> `zaccariapinball=dmdext.exe mirror --source=screen --position !POSITION! -d {DmdModel};False;False`

*   **Retrying missing media:** games a source could not find are remembered only until the app is closed. With `RetryMissingOnStart=true` (default, also a checkbox in the ScreenScraper tab of the menu) the saved "not found" lists (`*_failed.json`) are cleared at every app start, so games without media are searched again. With `false` they are remembered until you delete those files. Games rejected with Ctrl+Shift+R stay rejected.

*   **Hotkeys while browsing games (image marquees):**
    *   **`UseRomsFolderBackgrounds`** (`[Settings]`, default `false`): when `false` the manager never takes a background from `roms\<system>` (fanart or screenshot); backgrounds come only from the scrapers and from Ctrl+I. Logos are still taken from the roms folder. Set it to `true` to use the roms folder backgrounds described next.
    *   **Own images win:** when a game already has both a background and a logo in `roms\<system>` (`gamelist.xml`, `downloaded_images`, `images`, ...; file names are matched ignoring case, spaces and punctuation, with suffixes such as `-fanart`, `-marquee`, `-wheel`; a game with no `-fanart` falls back to its `-screenshot` as background), no scraper runs for it and no "Scraping..." screen appears. If a background is still not found the log says which similar files exist.
    *   **Ctrl+F**: change the background fit for the current game only. Each press cycles `width` -> `cover` -> `stretch` -> `contain` and back. The `BackgroundFit` setting stays the default for every other game; a game that is cycled back to the default simply uses it again. Choices are saved in `medias\_cache\bg_fit.json`.
    *   **Ctrl+D**: remove the logo drawn on top of the background (use it when the background already contains a logo). Press again to bring the logo back. The scrapers will not fetch a logo for that game while it is removed.
    *   **Ctrl+I**: opens a small question (Yes = logo, No = background) and then a file picker. A chosen logo is drawn on top of the current background; a chosen background is placed behind the current logo. The previous scraped file is moved to `_cache\discarded`. (While a video is being adjusted, Ctrl+I still sets the trim start.)
    *   **Ctrl+Shift+R**: choose another SteamGridDB background for the current game (see above).
    *   A short on-screen message confirms each action.

*   **Closing with RetroBat:** the app closes itself `RetroBatExitGraceSeconds` seconds (default 5, `0` = never) after both EmulationStation and the RetroBat launcher have closed. No separate script is needed.
*   **Own images as fallback:** when no scraper provides a background or logo, the app uses your own images from `roms\<system>` (gamelist.xml first, then `downloaded_images`, `images`, `media\...`). A missing logo is no longer replaced by the system logo; the background is shown alone.
*   **Ctrl+I** opens one small window with **Logo**, **Background** and **Cancel**, then the Explorer picker.
*   `RetroBatProcessNames` (default `emulationstation,retrobat`) lists the process names that count as "RetroBat is running". If the app does not close, remove a name that stays alive after RetroBat is closed; the log line `RetroBat processes now running:` shows what was seen.
*   **Faces stay in view** (`BackgroundAnchor=auto`, the default): when a background is taller than the marquee, the manager looks for faces (realistic, cartoon and most anime) and shows the part that contains them. With no face it uses the most detailed part, leaning toward the top. A background you moved by hand is left where you put it. The detector is a C# port of [libfacedetection](https://github.com/ShiqiYu/libfacedetection) (BSD 3-clause) and needs nothing extra installed.
*   **Animated effects** (`BackgroundEffects`, `EffectStars`, `EffectMoon`, `EffectFire` in `[Settings]`): twinkling stars, a glowing moon / big lights and flickering fire or warm lights, found automatically from the bright spots of the background. **Ctrl+E** switches them on or off for the selected game (saved per game; `BackgroundEffects` is the default for all games). The first time a game is shown with effects, a 6-second looping video is rendered next to its composed picture (a few seconds) and then reused; the logo is left untouched.
*   **Background Fit** (`BackgroundFit` in `[Settings]`, also in the menu next to Marquee Layout): `width` (default: fill the width, crop top/bottom), `cover` (fill both directions), `stretch` (exactly `MarqueeWidth` x `MarqueeHeight`, distorts the image) or `contain` (whole image visible). Applies to composed image marquees, not to generated videos; changing it rebuilds the composed pictures.
