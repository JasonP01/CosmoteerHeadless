# Installs or updates the server. Started by install.bat. In order, it:
#   1. looks for a new version on GitHub, and lets that version's installer do the rest if there is one
#   2. installs the server mod
#   3. finds Cosmoteer through Steam, or asks for its Bin folder
#   4. copies the game into the Cosmoteer folder next to this script, for the server alone
# It only reads your own game and never opens your saves. The steps are at the bottom of this file.

param(
    # Use this game folder instead of looking in Steam: install.bat -Game "D:\Games\Cosmoteer"
    [string]$Game
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = "Tls12"
Add-Type -AssemblyName System.IO.Compression.FileSystem

# "owner/name" of the repo whose latest release holds CosmoteerServer.zip. Empty uses the copy next to this script.
$ServerRepo = "JasonP01/CosmoteerHeadless"

$Root = $PSScriptRoot
$ConfigFile = "$Root\config.xml"
$Config = @{ ServerVersion = "" }
$ServerGame = "$Root\Cosmoteer"

function Read-Config {
    if (!(Test-Path -LiteralPath $ConfigFile)) { return }
    $saved = ([xml](Get-Content -LiteralPath $ConfigFile -Raw -Encoding UTF8)).Project.PropertyGroup
    foreach ($key in @($Config.Keys)) { if ($saved.$key) { $Config[$key] = $saved.$key } }
}

function Save-Config {
    $lines = $Config.Keys | Sort-Object | ForEach-Object { "    <$_>$([Security.SecurityElement]::Escape($Config[$_]))</$_>" }
    [IO.File]::WriteAllText($ConfigFile, "<Project>`r`n  <PropertyGroup>`r`n$($lines -join "`r`n")`r`n  </PropertyGroup>`r`n</Project>`r`n")
}

function Get-Release($repo) {
    Invoke-RestMethod "https://api.github.com/repos/$repo/releases/latest"
}

# Downloads a release zip, checks it against GitHub's SHA256 and returns the folder it was extracted to.
function Expand-Asset($release, $name) {
    $asset = $release.assets | Where-Object name -eq $name
    if (!$asset) { throw "Release $($release.tag_name) has no $name." }

    $temp = "$Root\.download"
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
    New-Item -ItemType Directory $temp | Out-Null

    Write-Host "Downloading $name $($release.tag_name) ($([math]::Round($asset.size / 1MB, 1)) MB)..."
    # Invoke-WebRequest can't save to a path containing brackets.
    (New-Object Net.WebClient).DownloadFile($asset.browser_download_url, "$temp\$name")
    # Get-FileHash is missing when this is started from a PowerShell 7 terminal.
    $sha = [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([IO.File]::ReadAllBytes("$temp\$name"))).Replace("-", "")
    if ($asset.digest -and $asset.digest -ne "sha256:$sha") {
        throw "$name doesn't match its published checksum. Run the installer again."
    }
    [IO.Compression.ZipFile]::ExtractToDirectory("$temp\$name", "$temp\files")
    "$temp\files"
}

# Renaming first fails cleanly, with nothing half-replaced, if the server is still running.
function Switch-Folder($new, $target) {
    $old = "$target.old"
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force }
    if (Test-Path -LiteralPath $target) {
        try { [IO.Directory]::Move($target, $old) }
        catch { throw "Can't replace $target. Stop the server, then run the installer again." }
    }
    [IO.Directory]::Move($new, $target)
    if (Test-Path -LiteralPath $old) { Remove-Item -LiteralPath $old -Recurse -Force }
}

# Up to v0.2 the server ran through CosmoteerLoader, with its mod inside the game copy.
function Remove-OldFiles($mod) {
    if (!(Test-Path -LiteralPath "$mod\0Harmony.dll")) { return }
    foreach ($old in "$Root\Loader", "$ServerGame\Standard Mods\CosmoteerServer") {
        if (!(Test-Path -LiteralPath "$old\CosmoteerLoader.exe") -and !(Test-Path -LiteralPath "$old\CosmoteerServer.dll")) { continue }
        try {
            # Fails without removing anything if an old server is still running from there.
            [IO.Directory]::Move($old, "$old.old")
            Remove-Item -LiteralPath "$old.old" -Recurse -Force
        }
        catch { Write-Warning "$old isn't needed any more, but couldn't be removed: $_" }
    }
}

function Test-ServerRunning {
    [bool](Get-Process Cosmoteer -ErrorAction SilentlyContinue | Where-Object { "$($_.Path)".StartsWith("$ServerGame\", "OrdinalIgnoreCase") })
}

function Find-LocalServer {
    "$Root\dist\CosmoteerServer", "$Root\CosmoteerServer" |
        Where-Object { Test-Path -LiteralPath "$_\CosmoteerServer.dll" } | Select-Object -First 1
}

# Downloads the latest release if it isn't installed yet, and returns its version and files.
function Get-Update($local) {
    # A dist folder means this is the source checkout, where local builds win.
    if (!$ServerRepo -or $local -eq "$Root\dist\CosmoteerServer") { return }
    try {
        $release = Get-Release $ServerRepo
        if ($local -and $Config.ServerVersion -eq $release.tag_name) {
            Write-Host "Server mod $($release.tag_name) is up to date."
            return
        }
        @{ Version = $release.tag_name; Files = Expand-Asset $release "CosmoteerServer.zip" }
    }
    catch {
        if (!$local) { throw }
        Write-Warning "Couldn't get the newest version, keeping the current one: $_"
    }
}

# A new version may install differently, so its own installer has to do it. It runs next to this one, and takes this
# one's place as the very last step. If it fails, this one stays and tries again next time.
# install.bat only starts install.ps1 and has to stay as it is: Windows reads a .bat while running it.
function Test-NewInstaller($update) {
    $update -and [IO.File]::ReadAllText("$($update.Files)\install.ps1") -cne [IO.File]::ReadAllText($PSCommandPath)
}

function Install-Server($local, $update) {
    if ($update) {
        Switch-Folder "$($update.Files)\CosmoteerServer" "$Root\CosmoteerServer"
        Copy-Item -LiteralPath "$($update.Files)\run-server.ps1", "$($update.Files)\run-server.bat" $Root -Force
        return "$Root\CosmoteerServer"
    }
    if (!$local) { throw "The CosmoteerServer folder is missing. Extract the whole zip, then run install.bat from there." }
    $local
}

# Accepts the game folder, its Bin folder, or any file inside either.
function Resolve-Game($path) {
    $path = "$path".Trim(" `t`"'")
    if ($path -notmatch '^([A-Za-z]:[\\/]|\\\\)[^<>|"?*]*$') { return }
    for ($dir = $path.Replace("/", "\").TrimEnd("\"); $dir; $dir = [IO.Path]::GetDirectoryName($dir)) {
        if ((Test-Path -LiteralPath "$dir\Bin\Cosmoteer.dll") -and (Test-Path -LiteralPath "$dir\Data")) { return $dir }
    }
}

function Get-GameVersion($folder) {
    $dll = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes("$folder\Bin\Cosmoteer.dll"))
    [regex]::Match($dll, '((?:[0-9a-z.]\0){5,12})_\0s\0t\0e\0a\0m\0').Groups[1].Value.Replace("`0", "")
}

function Get-SupportedVersions($mod) {
    $list = [regex]::Match((Get-Content -LiteralPath "$mod\mod.rules" -Raw), 'CompatibleGameVersions\s*=\s*\[([^\]]*)\]').Groups[1].Value
    [regex]::Matches($list, '[^",\s]+').Value
}

# Steam lists its library folders in one file, and has a small file per installed game (Cosmoteer is number 799600).
function Find-SteamGame {
    $steam = (Get-ItemProperty "HKCU:\Software\Valve\Steam" -ErrorAction SilentlyContinue).SteamPath
    foreach ($base in @($steam, "${env:ProgramFiles(x86)}\Steam") | Where-Object { $_ }) {
        $list = "$base\steamapps\libraryfolders.vdf"
        $libraries = @($base)
        if (Test-Path -LiteralPath $list) {
            $libraries += [regex]::Matches((Get-Content -LiteralPath $list -Raw -Encoding UTF8), '"path"\s+"([^"]+)"') |
                ForEach-Object { $_.Groups[1].Value.Replace("\\", "\") }
        }
        foreach ($library in $libraries) {
            $manifest = "$library\steamapps\appmanifest_799600.acf"
            if (!(Test-Path -LiteralPath $manifest)) { continue }
            $text = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8
            $state = [int][regex]::Match($text, '"StateFlags"\s+"(\d+)"').Groups[1].Value
            # 4 is installed; 0x700 covers an update that is running, paused or started.
            if (!($state -band 4) -or ($state -band 0x700)) { throw "Steam is still installing or updating Cosmoteer. Let it finish, then run this again." }
            $folder = [regex]::Match($text, '"installdir"\s+"([^"]+)"').Groups[1].Value
            $found = Resolve-Game "$library\steamapps\common\$folder".Replace("/", "\")
            if ($found) { return $found }
        }
    }
}

function Select-Game {
    $found = Find-SteamGame
    if ($found) {
        Write-Host "Found Cosmoteer $(Get-GameVersion $found) in Steam: $found"
        return $found
    }

    Write-Host ""
    Write-Host "Couldn't find Cosmoteer in Steam. Paste the path of the game's Bin folder, for example D:\Games\Cosmoteer\Bin"
    while ($true) {
        $found = Resolve-Game (Read-Host "Bin folder")
        if ($found) { return $found }
        Write-Host "That isn't Cosmoteer's Bin folder: it needs Cosmoteer.dll in it, and a Data folder next to it." -ForegroundColor Yellow
    }
}

# Returns Steam's copy if it's another version than the server's, and the server should switch to it.
function Find-GameUpdate($mod) {
    try { $steam = Find-SteamGame }
    catch { Write-Warning $_; return }
    if (!$steam) { return }

    $current = Get-GameVersion $ServerGame
    $new = Get-GameVersion $steam
    if (!$new -or $new -eq $current) { return }
    if ((Get-SupportedVersions $mod) -notcontains $new) {
        Write-Warning "Steam has Cosmoteer $new, which this server doesn't support yet. Keeping $current."
        return
    }
    Write-Host ""
    Write-Host "The server has Cosmoteer $current and Steam has $new. Players can only join with the server's version."
    if ((Read-Host "Press Enter to switch the server to $new, or type n to keep $current").Trim() -notmatch '^n') { $steam }
}

# The server runs its own copy, so its mod and files never show up in the game people play.
function Install-Game($mod) {
    if ($Game) {
        $source = Resolve-Game $Game
        if (!$source) { throw "No Cosmoteer installation at $Game." }
    }
    elseif ((Test-Path -LiteralPath "$ServerGame\Bin\Cosmoteer.dll") -and (Test-Path -LiteralPath "$ServerGame\Data")) {
        $source = Find-GameUpdate $mod
        if (!$source) {
            Write-Host "Using the server's game copy, Cosmoteer $(Get-GameVersion $ServerGame)."
            return
        }
    }
    else { $source = Select-Game }
    if ($source -eq $ServerGame) { return }

    # The copy gets its real name only once complete, so an interrupted one is resumed instead of used.
    # Cache entries depend on the full path, so the old ones would be useless here.
    Write-Host "Copying the game from $source (about 2 GB)..."
    robocopy $source "$ServerGame.part" /MIR /MT:8 /R:2 /W:2 /NFL /NDL /NJH /NJS /NP /XD $Root "$source\Caches" "$source\Standard Mods\CosmoteerServer" "$source\Standard Mods\Campaign Server" /XF Cosmoteer.runtimeconfig.dev.json | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Couldn't copy the game (robocopy error $LASTEXITCODE). Check the free disk space." }
    Switch-Folder "$ServerGame.part" $ServerGame
}

function Test-GameVersion($mod) {
    $version = Get-GameVersion $ServerGame
    $supported = Get-SupportedVersions $mod
    if ($version -and $supported -notcontains $version) {
        Write-Warning "Your game is $version, but this server was made for $($supported -join ', '). It may not start."
    }
}

try {
    if (Test-ServerRunning) { throw "Stop the server, then run the installer again." }
    Read-Config
    $local = Find-LocalServer
    $update = Get-Update $local
    if (Test-NewInstaller $update) {
        Write-Host "Continuing with the $($update.Version) installer..."
        $next = "$Root\install.new.ps1"
        Copy-Item -LiteralPath "$($update.Files)\install.ps1" $next -Force
        try {
            & $next @PSBoundParameters
            $result = $LASTEXITCODE
            if ($result -eq 0) { [IO.File]::Replace($next, $PSCommandPath, [NullString]::Value) }
        }
        finally { if (Test-Path -LiteralPath $next) { Remove-Item -LiteralPath $next } }
        exit $result
    }
    $mod = Install-Server $local $update
    Install-Game $mod
    Remove-OldFiles $mod
    Test-GameVersion $mod
    New-Item -ItemType Directory -Force "$Root\CosmoteerData" | Out-Null
    # Only now, so that an update that failed halfway starts over.
    if ($update) {
        $Config.ServerVersion = $update.Version
        Save-Config
    }

    Write-Host ""
    Write-Host "Installed in $Root" -ForegroundColor Green
    Write-Host "Start the server with run-server.bat. If Windows Firewall asks, allow it, or nobody else can join."
    exit 0
}
catch {
    Write-Host "Install failed: $_" -ForegroundColor Red
    exit 1
}
finally {
    if (Test-Path -LiteralPath "$Root\.download") { Remove-Item -LiteralPath "$Root\.download" -Recurse -Force }
}
