param([switch]$LoginStartup)
$ErrorActionPreference = 'Stop'
$folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'CodexResetWatch'
$program = Join-Path $folder 'CodexResetWatch.exe'
$source = Join-Path $PSScriptRoot 'bin\CodexResetWatch.exe'
if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { & (Join-Path $PSScriptRoot 'build.ps1') }
if (Get-Process -Name CodexResetWatch -ErrorAction SilentlyContinue) { throw 'Please exit Codex Reset Watch from its tray menu before updating.' }
[void][System.IO.Directory]::CreateDirectory($folder)
Copy-Item -LiteralPath $source -Destination $program
if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $program).Hash) { throw 'Copy failed' }
$shell = New-Object -ComObject WScript.Shell
function Add-ResetWatchLink([string]$Parent,[string]$Params) {
    $path = Join-Path $Parent 'Codex 重置提醒.lnk'
    $shortcut = $shell.CreateShortcut($path)
    if ((Test-Path -LiteralPath $path) -and $shortcut.TargetPath -ne $program) { throw "Another app uses $path" }
    $shortcut.TargetPath = $program
    $shortcut.WorkingDirectory = $folder
    $shortcut.Arguments = $Params
    $shortcut.IconLocation = $program + ',0'
    $shortcut.Description = 'Codex 重置预告与重置卡发放提醒'
    $shortcut.Save()
    $saved = $shell.CreateShortcut($path)
    if ($saved.TargetPath -ne $program -or $saved.Arguments -ne $Params) { throw 'Shortcut was not saved correctly' }
    Write-Output $path
}
Add-ResetWatchLink ([Environment]::GetFolderPath('Programs')) ''
if ($LoginStartup) { Add-ResetWatchLink ([Environment]::GetFolderPath('Startup')) '--background' }
$proc = Start-Process -FilePath $program -ArgumentList '--background' -WorkingDirectory $folder -WindowStyle Hidden -PassThru
Start-Sleep -Seconds 3
if ($proc.HasExited) { throw 'Unexpected startup failure. Check watch.log.' }
$proc | Select-Object Id,ProcessName,Path,StartTime
