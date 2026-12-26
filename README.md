# NowTrax

Now-playing banners for Windows, styled after video games, consoles and launchers. When a song starts, its title, artist and cover appear on screen.

> **Unofficial, free fan project.** Not affiliated with or endorsed by Electronic Arts or the makers of any other game, console or program mentioned here. All names and trademarks belong to their owners.

## Install

1. Download the latest `.zip` from [Releases](../../releases) and extract it.
2. Open `NowTrax.exe`. Keep the `styles` and `fonts` folders next to it.
3. Play a song.

You need Windows 10 (version 1903 or later) or Windows 11. NowTrax works with Spotify, browsers and any player that supports the Windows media controls. There is no login.

The app is not signed, so Windows may show a warning. Choose **More info**, then **Run anyway**.

## Use

- **Change style:** double-click the NowTrax icon near the clock and pick a style. It plays on screen right away.
- **Adjust it:** each style has its own position, size and duration.
- **Match your game:** choose **Synced with the game** and the banner switches style when you open a supported game.
- **Show the current song again:** press `Ctrl+Alt+M`.
- **Pause or exit:** right-click the icon.

## Something not working?

- **No banner in a game:** set the game to borderless window. In exclusive full screen, Windows can hide the banner.
- **"No styles found":** `NowTrax.exe` was moved without its `styles` and `fonts` folders.
- **Anything else:** look at `log.txt` in `%AppData%\NowTrax`. Your settings are there too.

## Make your own style

A style is a JSON file, with no code to write. The [style guide](src/NowTrax/styles/GUIDE.md) has a small example to copy.

## Build

With the .NET SDK 8 or later:

    dotnet build src/NowTrax -c Release

The app is in `src/NowTrax/bin/Release/net48`.

To add a language, copy a file in `src/NowTrax/Assets/Lang` and add its code to `Languages` in `Core/T.cs`.

## License

The code is under the [MIT License](LICENSE).

The fonts keep their own licenses, found in [`fonts/licenses`](src/NowTrax/fonts/licenses): Apache 2.0 for Permanent Marker, SIL Open Font License for the others. `TPMission.ttf` was drawn for this project. The other `TP*.ttf` files and `TraxPopCondensed.ttf` are renamed versions of open fonts, most of them cut down: Archivo Narrow, Arimo, Balthazar, Barlow Condensed, Bebas Neue, Cardo, Cinzel, Courier Prime, EB Garamond, Istok Web, Jost, M PLUS 1p, Michroma, Minecraft-Font, Nunito, Open Sans, Patrick Hand, Philosopher, Quattrocento, Saira and VT323.
