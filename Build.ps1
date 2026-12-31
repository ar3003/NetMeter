param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$refDir="${env:ProgramFiles(x86)}\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$refs='mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Xaml','System.Xml','WindowsBase','PresentationCore','PresentationFramework' | ForEach-Object {"/r:$refDir\$_.dll"}
$options=if($Test){'/main:TestUi','/out:TestUi.exe','TestUi.cs'}else{'/win32manifest:app.manifest','/out:NetMeter.exe'}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /noconfig /nostdlib /codepage:65001 /optimize+ /target:winexe /platform:anycpu /win32icon:NetMeter.ico @refs /resource:Main.xaml,Main.xaml /resource:About.xaml,About.xaml /resource:Close.xaml,Close.xaml @options Traffic.cs Main.cs Themes.cs
if($LASTEXITCODE){throw 'Compilation failed'}
