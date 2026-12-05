param(
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA "Programs\StatsWindows"),
    [switch]$ResetSettings,
    [switch]$NoLaunch
)

$ErrorActionPreference = "Stop"
$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$projPath = Join-Path $scriptRoot "src\Stats.App\Stats.App.csproj"
$version = "1.0.0"

function Stop-StatsAndDriver([string]$TargetDir) {
    # 1. Stop running Stats process
    $procs = Get-Process -Name "Stats" -ErrorAction SilentlyContinue
    if ($procs) {
        $procs | ForEach-Object { $_.CloseMainWindow() | Out-Null }
        Start-Sleep -Milliseconds 400
        Get-Process -Name "Stats" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 400
    }

    # 2. Unload LibreHardwareMonitor kernel driver (R0Stats / Stats.sys) if still running
    $driverNames = New-Object System.Collections.Generic.HashSet[string] ([StringComparer]::OrdinalIgnoreCase)
    [void]$driverNames.Add("R0Stats")
    try {
        $found = Get-CimInstance Win32_SystemDriver -ErrorAction SilentlyContinue |
            Where-Object { $_.PathName -like "*Stats.sys*" -or $_.Name -eq "R0Stats" }
        foreach ($d in $found) { [void]$driverNames.Add($d.Name) }
    } catch {}

    foreach ($svc in $driverNames) {
        & sc.exe query $svc *> $null
        if ($LASTEXITCODE -eq 0) {
            Write-Host "==> Stopping hardware monitor driver service ($svc)..." -ForegroundColor Cyan
            & sc.exe stop $svc *> $null
            Start-Sleep -Milliseconds 300
            & sc.exe delete $svc *> $null
            Start-Sleep -Milliseconds 300
        }
    }
}

Write-Host "==> Stopping existing Stats instances..." -ForegroundColor Cyan
Stop-StatsAndDriver $InstallDir

if (Test-Path $InstallDir) {
    Write-Host "==> Cleaning previous installation at $InstallDir..." -ForegroundColor Cyan
    Get-ChildItem -Path $InstallDir -Force -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction Stop
        } catch {
            if ($_.Name -ieq "Stats.sys") {
                Write-Warning "Skipping locked driver file Stats.sys (run as Administrator to remove it cleanly)."
            } else {
                throw
            }
        }
    }
}
New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null

Write-Host "==> Publishing Stats for Windows (Release, win-x64)..." -ForegroundColor Cyan
dotnet publish $projPath -c Release -r win-x64 --self-contained false -o $InstallDir /p:DebugType=None /p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

$exePath = Join-Path $InstallDir "Stats.exe"
if (-not (Test-Path $exePath)) {
    throw "Published executable not found at $exePath"
}

# Create uninstaller script inside install directory (unloads R0Stats driver cleanly too)
$uninstallScript = Join-Path $InstallDir "uninstall.ps1"
$uninstallBody = @"
`$ErrorActionPreference = 'SilentlyContinue'
Get-Process -Name 'Stats' | Stop-Process -Force
Start-Sleep -Milliseconds 400
& sc.exe stop R0Stats *> `$null
Start-Sleep -Milliseconds 300
& sc.exe delete R0Stats *> `$null
Start-Sleep -Milliseconds 300
Remove-Item -Path "`$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Stats.lnk" -Force
Remove-Item -Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Stats.lnk') -Force
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'StatsWindows'
Remove-Item -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\StatsWindows' -Recurse -Force
Start-Process powershell -WindowStyle Hidden -ArgumentList "-NoProfile -Command `"Start-Sleep 1; Remove-Item -LiteralPath '$InstallDir' -Recurse -Force`""
"@
Set-Content -Path $uninstallScript -Value $uninstallBody -Encoding UTF8

# Create Start Menu & Desktop shortcuts
Write-Host "==> Creating Start Menu and Desktop shortcuts..." -ForegroundColor Cyan
$wsh = New-Object -ComObject WScript.Shell

$startMenuLnk = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Stats.lnk"
$sc1 = $wsh.CreateShortcut($startMenuLnk)
$sc1.TargetPath = $exePath
$sc1.WorkingDirectory = $InstallDir
$sc1.IconLocation = "$exePath,0"
$sc1.Description = "Stats for Windows - System Monitor"
$sc1.Save()

$desktopLnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "Stats.lnk"
$sc2 = $wsh.CreateShortcut($desktopLnk)
$sc2.TargetPath = $exePath
$sc2.WorkingDirectory = $InstallDir
$sc2.IconLocation = "$exePath,0"
$sc2.Description = "Stats for Windows - System Monitor"
$sc2.Save()

# Register in Windows Settings -> Installed Apps (Add/Remove Programs)
Write-Host "==> Registering in Windows Installed Apps..." -ForegroundColor Cyan
$uninstReg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\StatsWindows"
New-Item -Path $uninstReg -Force | Out-Null
$sizeKb = [int][Math]::Ceiling(((Get-ChildItem -Path $InstallDir -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1KB)
Set-ItemProperty -Path $uninstReg -Name "DisplayName" -Value "Stats for Windows"
Set-ItemProperty -Path $uninstReg -Name "DisplayVersion" -Value $version
Set-ItemProperty -Path $uninstReg -Name "Publisher" -Value "Stats for Windows (inspired by exelban/stats)"
Set-ItemProperty -Path $uninstReg -Name "DisplayIcon" -Value "$exePath,0"
Set-ItemProperty -Path $uninstReg -Name "InstallLocation" -Value $InstallDir
Set-ItemProperty -Path $uninstReg -Name "EstimatedSize" -Value $sizeKb -Type DWord
Set-ItemProperty -Path $uninstReg -Name "NoModify" -Value 1 -Type DWord
Set-ItemProperty -Path $uninstReg -Name "NoRepair" -Value 1 -Type DWord
Set-ItemProperty -Path $uninstReg -Name "UninstallString" -Value "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`""

# Update Start-at-login registry entry if already enabled
$runReg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (Get-ItemProperty -Path $runReg -Name "StatsWindows" -ErrorAction SilentlyContinue) {
    Set-ItemProperty -Path $runReg -Name "StatsWindows" -Value "`"$exePath`""
}

if ($ResetSettings) {
    $cfgFile = Join-Path $env:APPDATA "StatsWindows\settings.json"
    if (Test-Path $cfgFile) { Remove-Item $cfgFile -Force }
}

Write-Host "==> Installed successfully to: $InstallDir" -ForegroundColor Green
Write-Host "    Start Menu : $startMenuLnk"
Write-Host "    Desktop    : $desktopLnk"

if (-not $NoLaunch) {
    Write-Host "==> Launching Stats for Windows..." -ForegroundColor Cyan
    Start-Process -FilePath $exePath -WorkingDirectory $InstallDir
}
