$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'obj\race-view-smoke'
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$smoke = Join-Path $output 'RaceViewSmoke.exe'
& $compiler /nologo /target:exe ('/out:' + $smoke) `
    /reference:System.Drawing.dll /reference:System.Management.dll /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll `
    ('/resource:' + (Join-Path $root 'race-schedule.json') + ',RaceSchedule') `
    ('/resource:' + (Join-Path $root 'season-schedule.json') + ',SeasonSchedule') `
    (Join-Path $root 'LauncherCore.cs') (Join-Path $root 'LauncherForm.cs') `
    (Join-Path $root 'RaceSchedule.cs') (Join-Path $root 'RaceCalendarFeed.cs') (Join-Path $root 'RaceView.cs') (Join-Path $PSScriptRoot 'RaceViewSmoke.cs')
if ($LASTEXITCODE -ne 0) { throw 'Race view smoke build failed.' }
& $smoke (Join-Path $output 'races.png')
if ($LASTEXITCODE -ne 0) { throw 'Race view smoke failed.' }
