# StillNotch

StillNotch is a small Windows 11 desktop overlay. Click the black clock pill to switch Windows and supported apps between dark and light mode. The panel also opens Windows' Night light and color settings. Click outside or press Escape to collapse it.

## Run it

Put StillNotch.exe in a folder you can write to and open it. Select **Quit** in the expanded panel to close the app. The executable is portable and runs as your user. Changes to Windows' theme persist after the app closes.

## Updates

StillNotch checks its configured public GitHub release channel at launch and every four hours. It downloads newer versions in the background and checks their GitHub SHA-256 digest. Select **Restart to update** to install immediately, or **Quit** to install when closing. Once the channel has its first release, use **Check for updates** to check manually.

The release workflow builds a numbered release when app source changes land on main. Its executable checks releases from that repository. The local build defaults to madmathus/StillNotch.

## Build

Run `./build.ps1` in PowerShell on Windows with .NET Framework 4.8 or newer. The build produces `dist/StillNotch.exe` using Windows' bundled C# compiler. For a different public repository, pass `-Repository owner/repo`. Pass `-Repository ''` for a standalone build.

