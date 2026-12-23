param(
    [string]$Game,
    [string]$LoaderTag
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
[Net.ServicePointManager]::SecurityProtocol = "Tls12"
Add-Type -AssemblyName System.IO.Compression.FileSystem

# "owner/name" of the repo whose latest release holds CosmoteerServer.zip. Empty uses the copy next to this script.
$ServerRepo = "JasonP01/CosmoteerHeadless"
$LoaderRepo = "millfreedom/CosmoteerLoader"

$Root = $PSScriptRoot
$ConfigFile = "$Root\config.xml"
$Config = @{ LoaderVersion = ""; ServerVersion = "" }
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

function Get-Release($repo, $tag) {
    $which = if ($tag) { "tags/$tag" } else { "latest" }
    Invoke-RestMethod "https://api.github.com/repos/$repo/releases/$which"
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

function Install-Loader {
    $installed = Test-Path -LiteralPath "$Root\Loader\CosmoteerLoader.exe"
    try { $release = Get-Release $LoaderRepo $LoaderTag }
    catch {
        if (!$installed) { throw "Couldn't reach GitHub to get CosmoteerLoader: $_" }
        Write-Warning "Couldn't check for a newer CosmoteerLoader, keeping $($Config.LoaderVersion)."
        return
    }
    if ($installed -and $Config.LoaderVersion -eq $release.tag_name) {
        Write-Host "CosmoteerLoader $($release.tag_name) is up to date."
        return
    }

    # ARM64 Windows needs this one too: the game is x64, so the ARM64 loader refuses to host it.
    $files = Expand-Asset $release "CosmoteerLoader-win-x64.zip"
    $exe = Get-ChildItem -LiteralPath $files -Recurse -Filter CosmoteerLoader.exe | Select-Object -First 1
    if (!$exe) { throw "CosmoteerLoader.exe isn't in the downloaded zip." }
    Switch-Folder $exe.DirectoryName "$Root\Loader"
    $Config.LoaderVersion = $release.tag_name
    Save-Config
}

function Install-Server {
    $local = "$Root\dist\CosmoteerServer", "$Root\CosmoteerServer" |
        Where-Object { Test-Path -LiteralPath "$_\CosmoteerServer.dll" } | Select-Object -First 1

    # A dist folder means this is the source checkout, where local builds win.
    if ($ServerRepo -and $local -ne "$Root\dist\CosmoteerServer") {
        try {
            $release = Get-Release $ServerRepo
            if ($local -and $Config.ServerVersion -eq $release.tag_name) {
                Write-Host "Server mod $($release.tag_name) is up to date."
                return $local
            }
            $files = Expand-Asset $release "CosmoteerServer.zip"
            Switch-Folder "$files\CosmoteerServer" "$Root\CosmoteerServer"
            Copy-Item -LiteralPath "$files\install.ps1", "$files\run-server.ps1", "$files\run-server.bat" $Root -Force
            $Config.ServerVersion = $release.tag_name
            Save-Config
            return "$Root\CosmoteerServer"
        }
        catch {
            if (!$local) { throw }
            Write-Warning "Couldn't update the server mod, keeping the current one: $_"
        }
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
            $found = Resolve-Game "$library\steamapps\common\Cosmoteer".Replace("/", "\")
            if ($found) { return $found }
        }
    }
}

function Select-Game {
    if ($Game) {
        $found = Resolve-Game $Game
        if (!$found) { throw "No Cosmoteer installation at $Game." }
        return $found
    }

    $default = Find-SteamGame
    while ($true) {
        Write-Host ""
        if ($default) {
            Write-Host "Found Cosmoteer in $default"
            $answer = Read-Host "Press Enter to copy it for the server, or paste another path"
            if (!$answer.Trim()) { return $default }
        }
        else {
            Write-Host "Where is Cosmoteer? Paste the game folder, or drag Cosmoteer.exe into this window."
            $answer = Read-Host "Path"
        }
        $found = Resolve-Game $answer
        if ($found) { return $found }
        Write-Host "That isn't a Cosmoteer installation (no Bin\Cosmoteer.dll and Data folder)." -ForegroundColor Yellow
    }
}

# The server runs its own copy, so its mod and files never show up in the game people play.
function Install-Game {
    $installed = (Test-Path -LiteralPath "$ServerGame\Bin\Cosmoteer.dll") -and (Test-Path -LiteralPath "$ServerGame\Data")
    if ($installed -and !$Game) {
        Write-Host "Using the server's game copy in $ServerGame"
        return
    }
    $source = Select-Game
    if ($source -eq $ServerGame) { return }

    # A first copy gets its real name only once complete, so an interrupted one is resumed instead of used.
    # Cache entries depend on the full path, so the old ones would be useless here.
    $target = if ($installed) { $ServerGame } else { "$ServerGame.part" }
    Write-Host "Copying the game from $source (about 2 GB)..."
    robocopy $source $target /E /MT:8 /R:2 /W:2 /NFL /NDL /NJH /NJS /NP /XD $Root "$source\Caches" "$source\Standard Mods\CosmoteerServer" "$source\Standard Mods\Campaign Server" | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "Couldn't copy the game (robocopy error $LASTEXITCODE). Check the free disk space and that the server is stopped." }
    if (!$installed) { [IO.Directory]::Move($target, $ServerGame) }
}

function Test-GameVersion($mod) {
    $dll = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes("$ServerGame\Bin\Cosmoteer.dll"))
    $match = [regex]::Match($dll, '((?:[0-9a-z.]\0){5,12})_\0s\0t\0e\0a\0m\0')
    if (!$match.Success) { return }
    $version = $match.Groups[1].Value.Replace("`0", "")
    $supported = [regex]::Match((Get-Content -LiteralPath "$mod\mod.rules" -Raw), 'CompatibleGameVersions\s*=\s*\[([^\]]*)\]').Groups[1].Value
    if ($supported -notmatch "`"$([regex]::Escape($version))`"") {
        Write-Warning "Your game is $version, but this server mod was built for $supported. It may not start."
    }
}

try {
    Read-Config
    Install-Game
    Install-Loader
    $mod = Install-Server
    Test-GameVersion $mod
    New-Item -ItemType Directory -Force "$Root\CosmoteerData" | Out-Null

    Write-Host ""
    Write-Host "Installed in $Root" -ForegroundColor Green
    Write-Host "Start the server with run-server.bat. If Windows Firewall asks, allow it, or nobody else can join."
}
catch {
    Write-Host "Install failed: $_" -ForegroundColor Red
    exit 1
}
finally {
    if (Test-Path -LiteralPath "$Root\.download") { Remove-Item -LiteralPath "$Root\.download" -Recurse -Force }
}
