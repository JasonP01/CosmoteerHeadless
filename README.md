# Cosmoteer Server

Runs Cosmoteer as a campaign co-op server on Windows. It opens a LAN lobby on start and is controlled from its console window or the game chat. Players don't need to install anything.

Built for Cosmoteer **0.30.4c**. You need your own copy of the game; no game files are included here.

## Install

1. Download `CosmoteerServer.zip` from the [latest release](../../releases/latest) and extract it into the folder where the server should live.
2. Run `install.bat`. It finds Cosmoteer in your Steam libraries or asks where it is, makes a separate copy for the server (about 2 GB), then downloads [CosmoteerLoader](https://github.com/millfreedom/CosmoteerLoader).
3. Run `run-server.bat`. If Windows Firewall asks, allow it, or nobody else can join.

The first start builds a cache and can take several minutes. The server has no game window, only the console.

To update the server, stop it and run `install.bat` again. After a Cosmoteer update, refresh the server's copy of the game too:

```powershell
.\install.bat -Game "C:\path\to\Cosmoteer"
```

## Use

Type commands in the console, or in the game chat with a `!` in front. `help` lists them all.

| Command | What it does |
| --- | --- |
| `listsaves`, `loadsave <number>` | List the saves, then pick one |
| `settings [key] [value]` | Show or change the lobby settings |
| `newgame` | Clear the picked save and start fresh instead |
| `play` | Start, once every player is ready |
| `savegame [name]` | Save |
| `lobby` | Save and return to the lobby |
| `restartgame` | Save and restart the server |
| `stop` | Save and exit (console only) |

Stop the server with `stop`. Closing the console window skips the save.

To make a player an admin, have them type `!claim <code>` in the game chat, with the admin code shown in the console. Each code works once.

## Good to know

- The server runs its own copy of the game in `Cosmoteer`, and keeps saves, settings and logs in `CosmoteerData`. Your normal game and saves are left alone.
- The server uses UDP ports 35862 and 35863.
- The launcher approves the server's own DLL in CosmoteerLoader for you, so you won't see its approval prompt.

This is an unofficial project and isn't affiliated with Walternate Realities.
