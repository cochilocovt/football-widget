# Builds from source, then installs for the current user. Run "install.ps1 -Uninstall" to remove.
# People who only download FootballWidget.exe do not need this script; they just double-click the exe.
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot\build.ps1"
$verb = if ($Uninstall) { '--uninstall' } else { '--install' }
(Start-Process "$PSScriptRoot\FootballWidget.exe" $verb -PassThru).WaitForExit()
"Done: $verb"
