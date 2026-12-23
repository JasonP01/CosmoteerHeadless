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

1. Download `CosmoteerServer.zip` from the [latest release](../../releases/latest) and extract it into the folder where the server should live.
2. Run `install.bat`. It finds Cosmoteer in your Steam libraries or asks where it is, then makes a separate copy for the server (about 2 GB).
3. Run `run-server.bat`. If Windows Firewall asks, allow it, or nobody else can join.

The first start builds a cache and can take several minutes. The server has no game window, only the console. To see the game too, start it with the window; everything else works the same:

```powershell
.\run-server.bat -ShowWindow
```

To update the server, stop it and run `install.bat` again. Coming from v0.2 or older, Windows Firewall asks once more, because the server now starts the game directly. After a Cosmoteer update, refresh the server's copy of the game too:

```powershell
.\install.bat -Game "C:\path\to\Cosmoteer"
```

## Use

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

Stop the server with `stop`. Closing the console window skips the save.

To make a player an admin, have them type `!claim <code>` in the game chat, with the admin code shown in the console. Each code works once. After that, any admin can add others with `!admin <player name>`. Admins are cleared when they leave or the server restarts.

## Good to know

- In career, everyone shares Player 1 with the host.
- The server runs its own copy of the game in `Cosmoteer`, and keeps saves, settings and logs in `CosmoteerData`. Your normal game and saves are left alone.
- The server uses UDP ports 35862 and 35863.
- It doesn't need a mod loader. .NET loads the server's DLL into its copy of the game at startup, and no game files are changed.
- Normal mods work on the server. Mods that bring their own DLL don't, because those need a mod loader.

## Build

Install the .NET 10 SDK, run `install.bat` once so there's a copy of the game to build against, then run `build.bat`. `dist\CosmoteerServer.zip` is the file for a release. It includes [Harmony](https://github.com/pardeike/Harmony) (MIT licence), the library that lets the server change how the game works while it runs.

The files in `Optimisations` are also available as a separate mod for players, [Cosmoteer Optimisations](https://github.com/JasonP01/CosmoteerOptimisations). To shrink a big campaign save, there's [Cosmoteer Save Trimmer](https://github.com/JasonP01/CosmoteerSaveTrimmer). The server doesn't need either of them.

This is an unofficial project and isn't affiliated with Walternate Realities.
