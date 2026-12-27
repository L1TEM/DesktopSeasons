Wseasons

Animated weather, desktop pets and an optional paw cursor for Windows 10/11.

Run the Windows x64 release:
  Extract the entire ZIP into one folder and open Wseasons.exe.
  The self-contained package includes the .NET runtime.
  Closing the menu leaves Wseasons running. Use the tray menu to exit.

The five weather effects use Direct3D 11 on compatible x64 devices.
Keep Wseasons.Graphics.dll next to the executable. If hardware acceleration
is unavailable the overlays fall back to WPF. See Gpu/README.md for details.
Click or drag a pet to interact with it. You can turn interaction off.
Launching a second copy brings the existing menu back.

Build on Windows with .NET 8 SDK, MSVC x64 and Windows SDK (fxc):
  For a WPF-only build without C++ tools, append -p:BuildWeatherGpu=false.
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
