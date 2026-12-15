# Compila con el compilador que trae Windows, pasa la prueba y abre el notch
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$meta = "$env:WINDIR\System32\WinMetadata"
Get-Process Notch -ErrorAction Ignore | Where-Object Path -eq "$PSScriptRoot\Notch.exe" | Stop-Process -PassThru | Wait-Process
$refs = "$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\System.Xaml.dll",
        "$net\System.Runtime.dll", "$net\System.Runtime.WindowsRuntime.dll", "$net\System.Runtime.InteropServices.WindowsRuntime.dll",
        "$net\System.Threading.Tasks.dll", "$meta\Windows.Foundation.winmd", "$meta\Windows.Media.winmd", "$meta\Windows.Storage.winmd",
        "$meta\Windows.UI.winmd", "$meta\Windows.Devices.winmd", "$meta\Windows.Networking.winmd", "$net\System.Management.dll", "$meta\Windows.ApplicationModel.winmd", "$net\WPF\UIAutomationClient.dll", "$net\WPF\UIAutomationTypes.dll"
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /optimize "/out:$PSScriptRoot\Notch.exe" "/resource:$PSScriptRoot\Notch.xaml,Notch.xaml" ($refs | ForEach-Object { "/r:$_" }) "$PSScriptRoot\Notch.cs"
if ($LASTEXITCODE) { exit 1 }
if ((Start-Process "$PSScriptRoot\Notch.exe" --prueba -Wait -PassThru).ExitCode) { 'La prueba falla'; exit 1 }
Start-Process "$PSScriptRoot\Notch.exe"
