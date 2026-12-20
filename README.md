# Discord PTB Icon Replacer

Swap the icon of a Discord PTB install — the `DiscordPTB.exe` resources, the install-root `DiscordPTB.exe` launcher the Start menu shortcut points at, both `app.ico` files, and the tray-state PNGs Discord Desktop Core draws from — with one of 37 bundled styles or your own `.ico`.

![Discord PTB Icon Replacer main window](docs/screenshot.png)

## Download

Grab `DiscordPtbIconReplacer.exe` from the [latest release](../../releases/latest). It is a single native (NativeAOT) win-x64 binary — no .NET runtime install required.

The binary is unsigned; SmartScreen will warn the first time you run it.

## Usage

### GUI

Run the exe with no arguments.

1. The newest `%LocalAppData%\DiscordPTB\app-*\DiscordPTB.exe` is detected automatically; **Browse…** to pick another.
2. Click an icon in the gallery, or **Browse…** for a custom `.ico`.
3. **Kill, patch, and restart** — force-closes Discord PTB, replaces every icon, and starts it again through the same launcher as the Start menu shortcut.

To do it by hand instead: **Kill Discord PTB** (Discord must not be running while its files are rewritten), then **Replace icon**, then start Discord yourself.

Every changed file gets a sibling `*.icon-backup` unless you untick *Keep original backups*. **Restore backups** puts everything back.

Discord's updater replaces `DiscordPTB.exe` on each update; rerun the tool afterwards.

### Command line

```
DiscordPtbIconReplacer --detect
DiscordPtbIconReplacer --inspect <application.exe>
DiscordPtbIconReplacer --list-icons
DiscordPtbIconReplacer --kill <DiscordPTB.exe>
DiscordPtbIconReplacer --replace <application.exe> <icon.ico> [--no-backup]
DiscordPtbIconReplacer --replace-bundled <application.exe> <name> [--no-backup]
DiscordPtbIconReplacer --restore <application.exe>
```

`--replace` / `--replace-bundled` also update the install-root launcher, `app.ico`, and tray PNGs when the target is a recognised Discord PTB install; for any other PE they rewrite only `RT_ICON` / `RT_GROUP_ICON`.

## Building

Requires the .NET 10 SDK and the Visual Studio C++ build tools (for the NativeAOT linker).

```
dotnet publish -c Release -o dist
```

`dotnet build` produces a regular managed build for development.

CI (`.github/workflows/build.yml`) publishes the same binary on every push and attaches it to a GitHub Release for `v*` tags.

## License

[GPL-3.0-or-later](LICENSE).

The bundled icons come from [Ezzud/Discord-Icon-Changer](https://github.com/Ezzud/Discord-Icon-Changer) (MIT); see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). Discord names and logos belong to their respective owners.
