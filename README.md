# Cosmoteer Server

Runs Cosmoteer as a campaign co-op server on Windows. It opens a LAN lobby on start and is controlled from its console window or the game chat. Players don't need to install anything.

Built for Cosmoteer **0.30.4c**. You need your own copy of the game; no game files are included here.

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
- **Saving a big campaign still stops the round** for a few seconds.
- **Big explosions still slow the game down.**
- **It's built for one version of the game.** After a Cosmoteer update it may not work until there's a new release.
- **Windows only.**

## Install

You need 64-bit Windows 10 or 11, Cosmoteer 0.30.4c and about 3 GB of free space. You don't need .NET or a mod loader.

1. Download `CosmoteerServer.zip` from the [latest release](../../releases/latest).
2. Right-click the zip, choose **Extract All…** and pick a new folder for the server, such as `C:\CosmoteerServer`. Don't use your Cosmoteer folder.
3. Open that folder and double-click `install.bat`. If Windows shows a blue "Windows protected your PC" window, click **More info → Run anyway**.
4. It shows where it found Cosmoteer. Press Enter to use that, or paste the path of your game folder. It then makes a separate copy of the game for the server (about 2 GB).
5. When it says `Installed in …`, press any key to close it.

## Start the server

1. Double-click `run-server.bat`. If Windows Firewall asks, click **Allow**, or nobody else can join.
2. Wait for `LAN lobby open`. The first start builds a cache and can take 5 minutes or more; later ones take about half a minute.
3. Join it from the game (see below) and set your player to ready.
4. Type `play` in the server's console window and press Enter.
5. When you're done, type `stop`. It saves and closes the server. Closing the window yourself skips the save.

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
| `.\install.bat -Game "C:\path\to\Cosmoteer"` | Same, with the game folder given; also refreshes the server's copy of the game |
| `.\run-server.bat` | Start the server |
| `.\run-server.bat -ShowWindow` | Start it with the game window visible too |

## Join the server

Players use the normal game and don't install anything. Start the server before opening **MULTIPLAYER** in a game on the same PC, or the server can't use its usual port.

- **Same PC or same network:** choose **MULTIPLAYER → L.A.N.**, pick the server's game and join. If it isn't listed, use **Connect via I.P.** with the server PC's local address, which `ipconfig` shows as "IPv4 Address".
- **Over the internet:** in the router of the server's network, forward **UDP port 35862** to the server PC. Players then choose **MULTIPLAYER → Connect via I.P.** and enter that network's public IP address.

## Use an existing save

1. In your normal game's save folder, `%USERPROFILE%\Saved Games\Cosmoteer\<number>\Saved Games`, copy the `.savedgame` file.
2. Paste it into `CosmoteerData\Saved Games` in the server's folder.
3. In the server's lobby, type `listsaves`, then `loadsave <number>`. Once everyone is ready, type `play`.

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

## Update

Type `stop` in the server, then run `install.bat` again. Your saves and settings stay.

- **After a Cosmoteer update**, wait for a server release that supports it, then run `.\install.bat -Game "C:\path\to\Cosmoteer"` so the server's copy of the game is updated too.
- **Coming from v0.2 or older**, Windows Firewall asks once more, because the server now starts the game directly. Run `install.bat` a second time to remove the old loader files.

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

Install the .NET 10 SDK, run `install.bat` once so there's a copy of the game to build against, then run `build.bat`. `dist\CosmoteerServer.zip` is the file for a release. It includes [Harmony](https://github.com/pardeike/Harmony) (MIT licence), the library that lets the server change how the game works while it runs.

The files in `Optimisations` are also available as a separate mod for players, [Cosmoteer Optimisations](https://github.com/JasonP01/CosmoteerOptimisations). To shrink a big campaign save, there's [Cosmoteer Save Trimmer](https://github.com/JasonP01/CosmoteerSaveTrimmer). The server doesn't need either of them.

This is an unofficial project and isn't affiliated with Walternate Realities.
