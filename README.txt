Wseasons

Animated weather, desktop pets and an optional paw cursor for Windows 10/11.

Run the Windows x64 release:
  Extract the entire ZIP into one folder and open Wseasons.exe.
  The self-contained package includes the .NET runtime.
  Closing the menu leaves Wseasons running. Use the tray menu to exit.

Build with the .NET 8 SDK on Windows:
  dotnet build -c Release
  dotnet publish -c Release -r win-x64 --self-contained true

Settings: %AppData%\DesktopSeasons\settings.json
Weather styles and enabled pets are restored on startup. The main switch
can restore the previous combination during the current session.
Pet drawings are built in code and require no separate sprite files.

Run the weather regression checks on Windows:
  dotnet run --project tests/WeatherChecks.csproj -c Release

The menu uses the bundled Inter typeface (Assets/Fonts/Inter-LICENSE.txt).
Assign a global menu shortcut under Settings. CPU and RAM show usage for
Wseasons itself. Monitoring stops while the menu is hidden or minimized.
