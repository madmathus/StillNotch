# StillNotch

StillNotch is a compact Windows 11 desktop overlay. Click the clock pill or press **Ctrl + Alt + Space** to open the panel. Click outside or press Escape to collapse it. The pill hides while a fullscreen app is in the foreground.

- **Media** shows the current track, cover art, and playback progress when the player shares them with Windows. The panel offers previous, play/pause, and next controls.
- **Appearance** switches Windows and supported apps between dark and light mode. The Night light switch controls the Windows setting directly on supported configurations.
- **Evening mode** is off by default. Turn it on to switch to dark at 9 PM local time and restore your previous appearance at 7 AM while StillNotch is running. A manual theme change in StillNotch takes precedence for the current evening.
- **Quick timer** offers 5, 15, and 25 minutes. The countdown takes the place of the clock and plays a Windows sound when it ends.

## Run it

Put StillNotch.exe in a folder you can write to and open it. Select **Quit** in the expanded panel to close the app. The executable is portable and runs as your user. Changes to Windows' theme persist after the app closes.

## Updates

StillNotch checks its configured public GitHub release channel at launch and every four hours. It downloads newer versions in the background and checks their GitHub SHA-256 digest. Select **Restart to update** to install immediately, or **Quit** to install when closing. Once the channel has its first release, use **Check for updates** to check manually.

The release workflow builds a numbered release when app source changes land on main. Its executable checks releases from that repository. The local build defaults to madmathus/StillNotch.

## Build

Run `./build.ps1` in PowerShell on Windows with .NET Framework 4.8 or newer. The build produces `dist/StillNotch.exe` using Windows' bundled C# compiler. For a different public repository, pass `-Repository owner/repo`. Pass `-Repository ''` for a standalone build.

Run `./check-performance.ps1` to measure collapsed idle CPU and memory on Windows. The release workflow runs this check before publishing. The check skips startup updates and scheduled theme changes so the measurement can run without changing the desktop.

The Night light switch recognizes the [Windows 11 CloudStore state format](https://github.com/kvnxiao/win-nightlight-cli/blob/main/docs/nightlight-registry-format.md). It leaves the separate temperature and schedule settings alone and reports unavailable if Windows does not expose a state it recognizes.

