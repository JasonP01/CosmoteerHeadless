Disclaimer: This project was Assisted by Claude, all outputs were human reviewed

# Cosmoteer Server

Runs Cosmoteer as a campaign co-op server on Windows. It opens a LAN lobby on start and is controlled from its console window or the game chat. Players don't need to install anything.

Tested and working with Cosmoteer **0.30.5a**, **0.30.4c** and **0.30.3d**. Everyone in a round needs the same version. You need your own copy of the game; no game files are included here.

## Why use it

The round keeps running when the host's player isn't there, and nobody's PC has to run the game for everyone as well as play it. The server also speeds up parts of the game that slow down big campaigns:

| Measured | Normal game | Server |
| --- | --- | --- |
| Time per simulation tick with 11,000 moving items (over 33 ms, the game slows down) | 24.7 ms | about 11 ms |
| The same, while 8 ships explode among 3,000 extra items | 73–95 ms | about 61 ms |
| Sending a 7 MB save to a player 200 ms away | 21.5 s | about 4 s |
| Sending a 5 MB save to three far players (simulated) | 34 s | 2.7 s |
| Game speed with one nearby and three far players (simulated) | 72% | 99.9% |

Players on the normal game and the server stayed in sync in every test.

## Drawbacks

- **Commands can respond slower with distant players.** During lag spikes they take about half a second, up from a quarter, so that the round doesn't stutter. With three far players it can reach 0.7 seconds.
- **It needs a decent PC.** Waiting in the lobby, it uses about one CPU core and 2.6 GB of memory, and more in a big round.
- **Saving a big campaign still stops the round** for a few seconds, and for up to 10 in the heaviest test.
- **Big explosions still slow the game down.**
- **It only supports the game versions above.** After a Cosmoteer update it may not work until there's a new release.
- **Windows only.**

## Install

You need 64-bit Windows 10 or 11, one of the Cosmoteer versions above and about 3 GB of free space. You don't need .NET or a mod loader.

1. Download `CosmoteerServer.zip` from the [latest release](../../releases/latest).
2. Right-click the zip, choose **Extract All…** and pick a new folder for the server, such as `C:\CosmoteerServer`. Don't use your Cosmoteer folder.
3. Open that folder and double-click `install.bat`. If Windows shows a blue "Windows protected your PC" window, click **More info → Run anyway**.
It shows that due to the file being unsigned, signing it costs money and this is a free project
5. It finds Cosmoteer through Steam by itself. If it can't, paste the path of the game's `Bin` folder when it asks. It then makes a separate copy of the game for the server (about 2 GB). Usually located at `"C:\Program Files (x86)\Steam\steamapps\common\Cosmoteer\Bin"`
6. When it says `Installed in …`, press any key to close it.

## Start the server

1. Double-click `run-server.bat`. If Windows Firewall asks, click **Allow**, or nobody else can join.
2. Wait for `LAN lobby open`. The first start builds a cache and can take 5 minutes or more; later ones take about half a minute.
3. Join it from the game (see below) and set your player to ready.
4. For a new campaign, type `settings ship "ship name"` in the server's console window to pick the starting ship. To continue a save, see [below](#use-an-existing-save).
5. Type `play` and press Enter.
6. When you're done, type `stop`. It saves and closes the server. Closing the window yourself skips the save.

The server has no game window, only the console.

### The same from PowerShell

Install and start:

```powershell
cd "C:\CosmoteerServer"
.\install.bat
.\run-server.bat
```

| Command | What it does |
| --- | --- |
| `.\install.bat` | Install or update the server |
| `.\install.bat -Game "C:\path\to\Cosmoteer"` | Same, but copy the game from this folder instead of Steam |
| `.\run-server.bat` | Start the server |
| `.\run-server.bat -ShowWindow` | Start it with the game window visible too |

## Join the server

Players use the normal game and don't install anything. If they want smoother battles and saves on their own PC, they can add [Cosmoteer Loader](https://github.com/JasonP01/CosmoteerLoader), which brings the optimisations mod with it. Start the server before opening **MULTIPLAYER** in a game on the same PC, or the server can't use its usual port.

- **Same PC or same network:** choose **MULTIPLAYER → L.A.N.**, pick the server's game and join. If it isn't listed, use **Connect via I.P.** with the server PC's local address, which `ipconfig` shows as "IPv4 Address".
- **Over the internet:** in the router of the server's network, forward **UDP port 35862** to the server PC. Players then choose **MULTIPLAYER → Connect via I.P.** and enter that network's public IP address.

## Use an existing save

1. In your normal game's save folder, `%USERPROFILE%\Saved Games\Cosmoteer\<number>\Saved Games`, copy the `.savedgame` file.
2. Paste it into `CosmoteerData\Saved Games` in the server's folder.
3. In the server's lobby, type `listsaves`, then `loadsave <number>`. Once everyone is ready, type `play`.

If the save uses mods the server doesn't have, `loadsave` names them and stops. Add them first (see below); `loadsave <number> force` tries anyway, but the server may crash.

## Use mods

Every player needs the same gameplay mods as the server. Mods that bring their own DLL don't work on the server.

1. Start the server once, then `stop` it.
2. Copy each mod's folder into `CosmoteerData\Mods`. Steam Workshop mods are in `steamapps\workshop\content\799600` in your Steam library.
3. Open `CosmoteerData\settings.rules` in Notepad, find `EnabledMods` and list the folder names:

   ```text
   EnabledMods
   [
       Mods/first_mod
       Mods/2886141879
   ]
   ```

4. Start the server again.

If the server closes while starting after a Cosmoteer update, a mod may be out of date. Get its newest version, or take it off the list.

## Update

Type `stop` in the server, then run `install.bat` again. It looks for a new version first, and if there is one, that version's own installer does the rest. Your saves and settings stay.

- **After a Cosmoteer update**, let Steam finish, then run `install.bat`. If this server supports the new version, it offers to switch the server's copy of the game to it. Saves from an older version still load, but once saved in the newer one they can't go back.
- **Coming from v0.4 or older**, run `install.bat` twice this one time, because the older installer doesn't switch to the new one by itself.
- **Coming from v0.2 or older**, Windows Firewall asks once more, because the server now starts the game directly. The second `install.bat` run also removes the old loader files.

## Commands

Type commands in the console, or in the game chat with a `!` in front. `help` lists the ones you can use right now.

| Command | What it does |
| --- | --- |
| `listsaves`, `loadsave <number>` | List the saves, then pick one |
| `settings [key] [value]` | Show or change the lobby settings |
| `newgame` | Clear the picked save and start fresh instead |
| `play` | Start, once every player is ready |
| `savegame [name]` | Save |
| `lobby` | Save and return to the lobby |
| `tps` | Show the simulation speed and FPS; 30 TPS is full speed at 1x, 240 at 8x |
| `admin <player name>` | Make a player an admin |
| `unadmin` | Stop being an admin |
| `restartgame` | Save and restart the server |
| `stop` | Save and exit (console only) |

To make a player an admin, have them type `!claim <code>` in the game chat, with the admin code shown in the console. Each code works once. After that, any admin can add others with `!admin <player name>`. Admins are cleared when they leave or the server restarts.

## Good to know

- In career, everyone shares Player 1 with the host.
- The server runs its own copy of the game in `Cosmoteer`, and keeps saves, settings and logs in `CosmoteerData`. Your normal game and saves are left alone.
- The server uses UDP ports 35862 and 35863.
- It doesn't need a mod loader. .NET loads the server's DLL into its copy of the game at startup, and no game files are changed.

## Build

Install the .NET 10 SDK, run `install.bat` once so there's a copy of the game to build against, then run `build.bat`. `dist\CosmoteerServer.zip` is the file for a release. GitHub builds and publishes the releases by itself when a version tag is pushed. Releases are built against 0.30.3d (`dotnet build -c Release -p:GameDir="C:\path\to\0.30.3d"`): that gives a .NET 9 DLL, which runs on all supported versions. It includes [Harmony](https://github.com/pardeike/Harmony) (MIT licence), the library that lets the server change how the game works while it runs.

The files in `Optimisations` are also available as a separate mod for players, [Cosmoteer Optimisations](https://github.com/JasonP01/CosmoteerOptimisations), which comes with [Cosmoteer Loader](https://github.com/JasonP01/CosmoteerLoader). To shrink a big campaign save, there's [Cosmoteer Save Trimmer](https://github.com/JasonP01/CosmoteerSaveTrimmer). The server doesn't need any of them.

This is an unofficial project and isn't affiliated with Walternate Realities.
