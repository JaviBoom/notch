# Compila con el compilador que trae Windows, pasa la prueba y abre el notch. Con -SoloCompilar deja Notch.nuevo.exe y no abre nada
param([switch]$SoloCompilar)
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$meta = "$env:WINDIR\System32\WinMetadata"
$refs = "$net\WPF\PresentationFramework.dll", "$net\WPF\PresentationCore.dll", "$net\WPF\WindowsBase.dll", "$net\System.Xaml.dll",
        "$net\System.Runtime.dll", "$net\System.Runtime.WindowsRuntime.dll", "$net\System.Runtime.InteropServices.WindowsRuntime.dll",
        "$net\System.Threading.Tasks.dll", "$meta\Windows.Foundation.winmd", "$meta\Windows.Media.winmd", "$meta\Windows.Storage.winmd",
        "$meta\Windows.UI.winmd", "$meta\Windows.Graphics.winmd", "$meta\Windows.Globalization.winmd", "$meta\Windows.Data.winmd", "$meta\Windows.Devices.winmd", "$meta\Windows.Networking.winmd", "$net\System.Management.dll", "$net\System.Net.Http.dll", "$meta\Windows.ApplicationModel.winmd", "$net\WPF\UIAutomationClient.dll", "$net\WPF\UIAutomationTypes.dll"
& "$net\csc.exe" /nologo /codepage:65001 /target:winexe /optimize "/out:$PSScriptRoot\Notch.nuevo.exe" "/resource:$PSScriptRoot\Notch.xaml,Notch.xaml" "/resource:$PSScriptRoot\Aero.xaml,Aero.xaml" "/resource:$PSScriptRoot\Ajustes.xaml,Ajustes.xaml" ("logo", "general", "barra", "tiempo", "calendario" | ForEach-Object { "/resource:$PSScriptRoot\iconos\$_.png,$_.png" }) "/win32icon:$PSScriptRoot\iconos\notch.ico" ($refs | ForEach-Object { "/r:$_" }) "$PSScriptRoot\Notch.cs" "$PSScriptRoot\Iconos.cs" "$PSScriptRoot\Equipo.cs" "$PSScriptRoot\Extras.cs" "$PSScriptRoot\Agenda.cs" "$PSScriptRoot\Mezclador.cs" "$PSScriptRoot\Mesa.cs" "$PSScriptRoot\GitHub.cs" "$PSScriptRoot\Aero.cs" "$PSScriptRoot\Textos.cs" "$PSScriptRoot\Ajustes.cs" "$PSScriptRoot\Bluetooth.cs"
if ($LASTEXITCODE) { exit 1 }
if ((Start-Process "$PSScriptRoot\Notch.nuevo.exe" --prueba -Wait -PassThru).ExitCode) { 'La prueba falla'; exit 1 }
if ($SoloCompilar) { exit 0 }
# Hasta aquí sigue abierta la anterior: solo se cambia si la nueva va bien
Get-Process Notch -ErrorAction Ignore | Where-Object Path -eq "$PSScriptRoot\Notch.exe" | Stop-Process -PassThru | Wait-Process
# Windows tarda un momento en soltar el archivo de un programa recién cerrado
$copiado = $false
foreach ($i in 1..20) { try { Copy-Item "$PSScriptRoot\Notch.nuevo.exe" "$PSScriptRoot\Notch.exe" -Force -ErrorAction Stop; $copiado = $true; break } catch { Start-Sleep -Milliseconds 250 } }
if (-not $copiado) { Start-Process "$PSScriptRoot\Notch.exe"; 'No se ha podido cambiar Notch.exe: sigue la versión anterior'; exit 1 }
Remove-Item "$PSScriptRoot\Notch.nuevo.exe"
Start-Process "$PSScriptRoot\Notch.exe"
