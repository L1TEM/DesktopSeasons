Desktop Seasons UI update

Replace MainWindow.xaml and MainWindow.xaml.cs with these files.

Changes:
- Minimize button now genuinely minimizes to the taskbar (OnStateChanged no longer hides the window).
- Close button has a red hover state and tooltip; its existing behavior is to hide the app to tray.
- Added Developer: @L1TEM under the version info.
- Refined title-bar button sizing, colors, and hover/pressed states.

Build with: dotnet build
