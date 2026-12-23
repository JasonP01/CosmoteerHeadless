param(
    [switch]$ShowWindow,
    [string]$Data,
    [Parameter(ValueFromRemainingArguments)][string[]]$GameArgs
)

# Not a param default: $PSScriptRoot is empty there in Windows PowerShell, which puts the data in C:\CosmoteerData.
if (!$Data) { $Data = "$PSScriptRoot\CosmoteerData" }
$Game = "$PSScriptRoot\Cosmoteer"
$Server = "$PSScriptRoot\dist\CosmoteerServer", "$PSScriptRoot\CosmoteerServer" |
    Where-Object { Test-Path -LiteralPath "$_\CosmoteerServer.dll" } | Select-Object -First 1
if (!(Test-Path -LiteralPath "$Game\Bin\Cosmoteer.exe") -or !$Server) {
    Write-Host "Run install.bat first." -ForegroundColor Red
    exit 1
}

New-Item -ItemType Directory -Force $Data | Out-Null
$Data = (Get-Item -LiteralPath $Data).FullName.TrimEnd("\")

$settings = "$Data\settings.rules"
if (!(Test-Path -LiteralPath $settings)) {
    [IO.File]::WriteAllText($settings, @"
GameSettings
{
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
}

# .NET loads this DLL into the game before the game's own code runs.
$env:DOTNET_STARTUP_HOOKS = "$Server\CosmoteerServer.dll"
$env:DOTNET_ReadyToRun = "0"
# 256 MB (hex) between garbage collections; the default of a few MB makes saves of big rounds much slower.
$env:DOTNET_GCgen0size = "0x10000000"
if (!$ShowWindow) { $GameArgs = @($GameArgs) + "--headless" }

Write-Host "Starting the server. Type 'help' for commands and 'stop' to save and exit. Closing this window skips the save."
if (!(Test-Path -LiteralPath "$Game\Caches")) { Write-Host "The first start builds a cache and can take several minutes." }
Push-Location -LiteralPath $Game
try {
    do {
        Remove-Item -LiteralPath "$Data\restart.flag" -ErrorAction SilentlyContinue
        # Piping makes PowerShell wait for the windowed exe.
        # Without the GPU flag, the first run on a new machine relaunches itself outside this loop.
        & "$Game\Bin\Cosmoteer.exe" --nosteam --rootsavepath $Data --no-auto-high-perf-gpu --no-audio @GameArgs | Out-Host
    } while (Test-Path -LiteralPath "$Data\restart.flag")
    if ($LASTEXITCODE) { throw "The server stopped unexpectedly. There may be more in $Data\Logs." }
}
catch {
    Write-Host $_ -ForegroundColor Red
    exit 1
}
finally { Pop-Location }
