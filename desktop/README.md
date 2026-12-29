# Wordwell for Windows

The Windows app includes a floating dictionary and a full desktop view. Both use the bundled English dictionary and work offline.

## Run

1. Download the x64 or ARM64 ZIP from the latest GitHub release.
2. Extract it to a permanent folder and run `Wordwell.exe`.
3. Press **Ctrl + W** to open quick search. Type a word, use the arrow keys and Enter to select a suggestion, and press Esc to close.
4. Select **Expand** in the popup to open the full Wordwell desktop app with the current word. Search, browse A–Z, save words, listen to pronunciation, and change themes there.

The tray menu also offers **Open Wordwell**. Closing the full window keeps Wordwell running in the tray.

Right-click the tray icon and select **Change shortcut** to choose modifiers and a key. The picker can reset to Ctrl + W. Global shortcuts can override other apps' shortcuts, including the usual Ctrl + W close-tab command. If the chosen shortcut is already registered, Wordwell tries Ctrl + Alt + W at startup. If both are unavailable, use the tray menu to open search or choose another shortcut.

The tray menu also offers **Start with Windows**. This is off by default and applies to the current user. To remove Wordwell, turn off startup, exit it from the tray, and delete the extracted folder.

The executable is self-contained and unsigned. Windows may display a SmartScreen warning. Source code is in the `desktop/` folder of this repository.

## Build

Install the .NET 10 SDK on Windows. From the repository root, run:

```powershell
dotnet publish desktop/WordwellDesktop.csproj -c Release -r win-x64 --self-contained true -o dist/win-x64
dotnet publish desktop/WordwellDesktop.csproj -c Release -r win-arm64 --self-contained true -o dist/win-arm64
```

The project embeds the dictionary data and WordNet license from the website. The generated executable is a single file. The app registers a global hotkey using the Windows API and stores the shortcut preference under the current user's registry settings.
