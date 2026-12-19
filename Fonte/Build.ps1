param([string]$dest = "bin", [switch]$TestUI)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot 'Dependencias.ps1')
Push-Location -LiteralPath $PSScriptRoot
try {
$fx='C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$null=New-Item -ItemType Directory -Path "$dest\Motores" -Force
Get-ChildItem -LiteralPath .\LHM -Filter *.dll -File | Copy-Item -Destination "$dest\Motores"
Copy-Item .\PresentMon.exe,.\PresentMon-LICENSE.txt,.\LHM-LICENSE.txt "$dest\Motores"
if ((Get-FileHash -LiteralPath .\PawnIO_setup.exe).Hash -ne '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'){throw 'PawnIO inválido'}
Copy-Item .\PawnIO_setup.exe,.\Componentes.txt "$dest\Motores"
Add-Type -AssemblyName System.Drawing
$img=New-Object System.Drawing.Bitmap 64,64
$g=[System.Drawing.Graphics]::FromImage($img)
$g.SmoothingMode='AntiAlias'
$path=[System.Drawing.Drawing2D.GraphicsPath]::new()
foreach($a in @( @(1,1,180),@(37,1,270),@(37,37,0),@(1,37,90) )){$path.AddArc($a[0],$a[1],26,26,$a[2],90)}
$path.CloseFigure()
$g.FillPath([System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(92,227,191)),$path)
$pen=[System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(11,32,32),5)
$pen.LineJoin='Round'
$pen.StartCap='Round'
$pen.EndCap='Round'
$g.DrawLines($pen,[System.Drawing.Point[]]@([System.Drawing.Point]::new(10,34),[System.Drawing.Point]::new(19,34),[System.Drawing.Point]::new(26,15),[System.Drawing.Point]::new(35,49),[System.Drawing.Point]::new(42,28),[System.Drawing.Point]::new(47,34),[System.Drawing.Point]::new(54,34)))
$out=[IO.File]::Create((Join-Path $PSScriptRoot 'Pulso.ico'))
[System.Drawing.Icon]::FromHandle($img.GetHicon()).Save($out)
$out.Dispose()
$g.Dispose()
$img.Dispose()
$extra=@()
if ($TestUI) {$extra=@('/define:DIAGNOSTIC','Check.cs')}
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32icon:Pulso.ico /resource:Theme.xaml,Theme.xaml "/out:$dest\Pulso.exe" /r:System.Management.dll /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xaml.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\PresentationCore.dll" /r:LHM\LibreHardwareMonitorLib.dll @extra App.cs Setup.cs Frames.cs Overlay.cs Panel.cs Sensors.cs
if ($LASTEXITCODE -ne 0) {throw 'Erro na compilação.'}
} finally {Pop-Location}
