Desktop Seasons

A WPF desktop overlay application for animated weather and a pixel cat.

Requirements:
- Windows 10/11
- .NET 8 SDK

Build:
  dotnet build -c Release

Publish self-contained (Windows x64):
  dotnet publish -c Release -r win-x64 --self-contained true

Assets are embedded as WPF resources under Assets/.
Settings are stored in %AppData%\DesktopSeasons\settings.json.

Fixes in this package:
- Persist selected weather effect, enabled state, styles and cat state.
- Restore effect state on startup.
- Pause animation also pauses Pixel Cat.
- Low-resource mode lowers Pixel Cat's update frequency.
- Validate and safely write settings; keep a backup of malformed settings.
- Embed PixelCat.png so it is available in published builds.
