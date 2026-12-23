param(
    [switch]$ShowWindow,
    [string]$Data,
    [Parameter(ValueFromRemainingArguments)][string[]]$GameArgs
)

# Not a param default: $PSScriptRoot is empty there in Windows PowerShell, which puts the data in C:\CosmoteerData.
if (!$Data) { $Data = "$PSScriptRoot\CosmoteerData" }
$Loader = "$PSScriptRoot\Loader\CosmoteerLoader.exe"
$Game = "$PSScriptRoot\Cosmoteer"
if (!(Test-Path -LiteralPath "$Game\Bin\Cosmoteer.dll") -or !(Test-Path -LiteralPath $Loader)) {
    Write-Host "Run install.bat first." -ForegroundColor Red
    exit 1
}

New-Item -ItemType Directory -Force $Data | Out-Null
$Data = (Get-Item -LiteralPath $Data).FullName.TrimEnd("\")
$Mod = "$Game\Standard Mods\CosmoteerServer"

# Get-FileHash is missing when this is started from a PowerShell 7 terminal.
function Get-Hash([byte[]]$bytes) {
    [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($bytes)).Replace("-", "")
}
function Get-TextHash($text) { Get-Hash ([Text.Encoding]::UTF8.GetBytes($text)) }

# Copies the mod into the server's own game copy and approves that exact DLL, as the Mods menu would.
function Update-Mod {
    $source = "$PSScriptRoot\dist\CosmoteerServer", "$PSScriptRoot\CosmoteerServer" |
        Where-Object { Test-Path -LiteralPath "$_\CosmoteerServer.dll" } | Select-Object -First 1
    if (!$source) { throw "CosmoteerServer.dll is missing. Run install.bat again." }

    New-Item -ItemType Directory -Force $Mod, "$Data\ApprovedCodeMods" | Out-Null
    foreach ($file in "CosmoteerServer.dll", "mod.rules") { Copy-Item -LiteralPath "$source\$file" "$Mod\$file" -Force }

    $hash = Get-Hash ([IO.File]::ReadAllBytes("$Mod\CosmoteerServer.dll"))
    $fingerprint = Get-TextHash ('[{"RelativePath":"CosmoteerServer.dll","Name":"CosmoteerServer","Hash":"' + $hash + '"}]')
    [IO.File]::WriteAllText("$Data\ApprovedCodeMods\$(Get-TextHash $Mod)", $fingerprint)
}

# The game only loads mods listed in EnabledMods. Other entries are kept, apart from older installs of this mod.
function Enable-Mod {
    $file = "$Data\settings.rules"
    $entry = "`"$($Mod.Replace("\", "/"))`""
    if (!(Test-Path -LiteralPath $file)) {
        [IO.File]::WriteAllText($file, @"
GameSettings
{
	EnabledMods
	[
		$entry
	]
	AutoDisableMods = false
}
Window
{
	WindowedSize
	{
		X = 1024
		Y = 720
	}
	Mode = ResizableWindow
}
"@)
        return
    }

    $text = [IO.File]::ReadAllText($file)
    $new = $text -replace '(?m)^(\s*AutoDisableMods\s*=\s*)true', '${1}false'
    $list = [regex]::Match($new, '\bEnabledMods\s*\[((?:"[^"]*"|[^"\]])*)\]')
    if ($list.Success) {
        # The game writes paths without spaces unquoted.
        $kept = [regex]::Matches($list.Groups[1].Value, '"[^"]*"|[^"\r\n,;]+') | ForEach-Object { $_.Value.Trim() } |
            Where-Object { $_ -and $_ -notmatch '[\\/](CosmoteerServer|Campaign Server)"?$' }
        $new = $new.Remove($list.Index, $list.Length)
        $at = $list.Index
    }
    elseif ($new -match '\bEnabledMods\b') { throw "Can't read EnabledMods in $file." }
    else {
        $kept = @()
        $at = [regex]::Match($new, 'GameSettings\s*\{\s*').Length + [regex]::Match($new, 'GameSettings\s*\{\s*').Index
        $new = $new.Insert($at, "`n`t")
    }
    $entries = (@($kept) + $entry | Where-Object { $_ } | ForEach-Object { "`t`t$_" }) -join "`n"
    $new = $new.Insert($at, "EnabledMods`n`t[`n$entries`n`t]")
    if ($new -ne $text) { [IO.File]::WriteAllText($file, $new) }
}

$env:COSMOTEER_LOADER_START_DIRECTORY = $Data
$env:COSMOTEER_LOADER_GAME_RESOURCES = $Game
$env:DOTNET_ReadyToRun = "0"
# 256 MB (hex) between garbage collections; the default of a few MB makes saves of big rounds much slower.
$env:DOTNET_GCgen0size = "0x10000000"
if (!$ShowWindow) { $GameArgs = @($GameArgs) + "--headless" }

Write-Host "Starting the server. Type 'help' for commands and 'stop' to save and exit. Closing this window skips the save."
if (!(Test-Path -LiteralPath "$Game\Caches")) { Write-Host "The first start builds a cache and can take several minutes." }
Push-Location -LiteralPath $Data
try {
    do {
        Remove-Item -LiteralPath "$Data\restart.flag" -ErrorAction SilentlyContinue
        Update-Mod
        Enable-Mod
        # Piping makes PowerShell wait for the windowed exe.
        # Without the GPU flag, the first run on a new machine relaunches itself and ends up in the loader's own menu.
        & $Loader --host-managed-game "$Game\Bin\Cosmoteer.dll" --nosteam --rootsavepath $Data --no-auto-high-perf-gpu --no-audio @GameArgs | Out-Host
    } while (Test-Path -LiteralPath "$Data\restart.flag")
}
catch {
    Write-Host $_ -ForegroundColor Red
    exit 1
}
finally { Pop-Location }
