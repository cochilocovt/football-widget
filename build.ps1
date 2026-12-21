# Compiles FootballWidget.exe with the C# compiler built into Windows. No installs needed.
$ErrorActionPreference = 'Stop'
$framework = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Web.Extensions.dll',
        'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll' |
    ForEach-Object { "/reference:$framework\$_" }

& "$framework\csc.exe" /nologo /target:winexe /optimize+ "/out:$PSScriptRoot\FootballWidget.exe" $refs "$PSScriptRoot\Model.cs" "$PSScriptRoot\FootballWidget.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
"Built $PSScriptRoot\FootballWidget.exe"
