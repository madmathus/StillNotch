# StillNotch

StillNotch is a compact Windows 11 desktop overlay. Click the clock pill or press **Ctrl + Alt + Space** to open the panel. Click outside or press Escape to collapse it. The pill and weather widget hide while a fullscreen app or a recognized windowed game is in the foreground. Windowed detection covers Roblox, Minecraft, several other common games, and most games in standard Steam library folders.

- **Media** shows the current track, cover art, and playback progress when the player shares them with Windows. Hover over the progress line for elapsed and total time. The panel offers previous, play/pause, and next controls.
- **Appearance** switches Windows and supported apps between dark and light mode and refreshes the primary and secondary taskbars. The Night light switch controls the Windows setting directly on supported configurations. Brightness adjusts the display with the notch when its hardware exposes brightness control. Volume adjusts the default Windows playback device.
- **Weather** has a separate widget in the lower-right corner of the main display. Click it for three days of conditions, highs, lows, and rain chances. Enter a US ZIP code for local conditions. StillNotch saves the ZIP on the PC and sends it to [Zippopotam.us](https://www.zippopotam.us/) to find approximate coordinates. It sends those coordinates to [Open-Meteo](https://open-meteo.com/) for weather. The widget refreshes a saved ZIP every 20 minutes while visible.
- **Quick timer** offers 5, 15, and 25 minutes. The countdown takes the place of the clock and plays a Windows sound when it ends.
- **Macro power saver** temporarily switches to the existing Windows Power saver plan and prevents automatic sleep while it is on. Windows still manages the display timeout. Turn the mode off or quit StillNotch to restore the previous plan. If the app closes unexpectedly, the next launch attempts recovery. Roblox and macro tools keep running as usual.

## Run it

Put StillNotch.exe in a folder you can write to and open it. Select **Quit** in the expanded panel to close the app. The executable is portable and runs as your user. Changes to Windows' theme persist after the app closes.

## Updates

StillNotch checks its configured public GitHub release channel at launch and every four hours. It downloads newer versions in the background and checks their GitHub SHA-256 digest. Select **Restart to update** to install immediately, or **Quit** to install when closing. Once the channel has its first release, use **Check for updates** to check manually.

The release workflow builds a numbered release when app source changes land on main. Its executable checks releases from that repository. The local build defaults to madmathus/StillNotch.

## Build

Run `./build.ps1` in PowerShell on Windows with .NET Framework 4.8 or newer. The build produces `dist/StillNotch.exe` using Windows' bundled C# compiler. For a different public repository, pass `-Repository owner/repo`. Pass `-Repository ''` for a standalone build.

Run `./check-performance.ps1` to measure collapsed idle CPU and memory on Windows. The release workflow runs this check before publishing. The measured instance skips startup update checks. The workflow also tests downloading and installing the current public release into a disposable copy of the application.

The Night light switch recognizes the [Windows 11 CloudStore state format](https://github.com/kvnxiao/win-nightlight-cli/blob/main/docs/nightlight-registry-format.md). It leaves the separate temperature and schedule settings alone and reports unavailable if Windows does not expose a state it recognizes.

