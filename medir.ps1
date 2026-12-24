# Mide el consumo de Notch.exe: arranque, reposo, actividad y si la memoria crece.
# Uso: powershell -ExecutionPolicy Bypass -File medir.ps1 -Exe <ruta a Notch.exe> [-Fase todo|base|arranque|reposo|actividad|largo] [-Segundos 300]
# Escribe una línea JSON por muestra en medidas.jsonl (junto al script) y un resumen al final.
# Se ejecuta con prioridad baja para no cargar el equipo; Notch va con su prioridad normal.
param(
  [Parameter(Mandatory)][string]$Exe,
  [string]$Fase = 'todo',
  [int]$Segundos = 300,
  [int]$Repeticiones = 5
)
$ErrorActionPreference = 'Stop'
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'
$salida = Join-Path $PSScriptRoot 'medidas.jsonl'
$nucleos = [Environment]::ProcessorCount

function Anotar($obj) { ($obj | ConvertTo-Json -Compress) | Add-Content $salida -Encoding utf8; $obj }

function Cerrar-Notch { Get-Process Notch -ErrorAction Ignore | Stop-Process -Force; Start-Sleep 2 }

function Gpu-De([int]$id) {
  # Suma de los motores 3D de la GPU de ese proceso, en %. Por CIM: Get-Counter cambia de nombre con el idioma de Windows
  try {
    $s = Get-CimInstance Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine -ErrorAction Stop | Where-Object { $_.Name -like "pid_$($id)_*engtype_3D" }
    [math]::Round(($s | Measure-Object UtilizationPercentage -Sum).Sum, 2)
  } catch { $null }
}

function Muestras([string]$nombre, [int]$segs, [int]$cada = 10, [scriptblock]$mientras = $null) {
  $p = Get-Process Notch -ErrorAction Ignore | Select-Object -First 1
  if (-not $p) { throw 'Notch no está abierto' }
  $cpu0 = $p.TotalProcessorTime.TotalSeconds; $t0 = Get-Date; $previo = $cpu0; $tprev = $t0
  $fin = $t0.AddSeconds($segs)
  while ((Get-Date) -lt $fin) {
    if ($mientras) { & $mientras }
    Start-Sleep $cada
    $p.Refresh()
    $ahora = Get-Date; $cpu = $p.TotalProcessorTime.TotalSeconds
    $pct = [math]::Round(100 * ($cpu - $previo) / (($ahora - $tprev).TotalSeconds * $nucleos), 3)
    Anotar ([ordered]@{ fase = $nombre; t = [math]::Round(($ahora - $t0).TotalSeconds); cpu_s = [math]::Round($cpu - $cpu0, 3);
      cpu_pct = $pct; ws_mb = [math]::Round($p.WorkingSet64 / 1MB, 1); privada_mb = [math]::Round($p.PrivateMemorySize64 / 1MB, 1);
      gpu_pct = (Gpu-De $p.Id); handles = $p.HandleCount; hilos = $p.Threads.Count }) | Out-Null
    $previo = $cpu; $tprev = $ahora
  }
  $p.Refresh()
  [pscustomobject]@{ fase = $nombre; segundos = $segs; cpu_s = [math]::Round($p.TotalProcessorTime.TotalSeconds - $cpu0, 2)
    cpu_pct_medio = [math]::Round(100 * ($p.TotalProcessorTime.TotalSeconds - $cpu0) / ($segs * $nucleos), 3)
    ws_mb = [math]::Round($p.WorkingSet64 / 1MB, 1); privada_mb = [math]::Round($p.PrivateMemorySize64 / 1MB, 1) }
}

function Abrir-Notch {
  $reloj = [Diagnostics.Stopwatch]::StartNew()
  $p = Start-Process $Exe -PassThru
  # La ventana del notch no cuenta como principal (ShowInTaskbar=False): se espera a que se vea la que se llama "Notch"
  while (-not [Ventanas]::Visible($p.Id, 'Notch') -and $reloj.Elapsed.TotalSeconds -lt 30) { Start-Sleep -Milliseconds 50 }
  $ventana = $reloj.Elapsed.TotalMilliseconds
  # "Listo": la CPU deja de subir (menos de 20 ms de procesador en 500 ms)
  $antes = $p.TotalProcessorTime.TotalMilliseconds
  do { Start-Sleep -Milliseconds 500; $p.Refresh(); $d = $p.TotalProcessorTime.TotalMilliseconds - $antes; $antes = $p.TotalProcessorTime.TotalMilliseconds } while ($d -gt 20 -and $reloj.Elapsed.TotalSeconds -lt 30)
  [pscustomobject]@{ ventana_ms = [math]::Round($ventana); listo_ms = [math]::Round($reloj.Elapsed.TotalMilliseconds - 500); cpu_arranque_s = [math]::Round($p.TotalProcessorTime.TotalSeconds, 2) }
}

function Total-Cpu([int]$segs) {
  # Uso total del equipo, para comparar con y sin la barra (por CIM, como la GPU)
  $v = 1..$segs | ForEach-Object { (Get-CimInstance Win32_PerfFormattedData_PerfOS_Processor -Filter "Name='_Total'").PercentProcessorTime; Start-Sleep 1 }
  [math]::Round(($v | Measure-Object -Average).Average, 2)
}

function Aviso([int]$n) {
  # Notificación de Windows desde PowerShell (la recoge el panel de avisos de Notch)
  [Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
  $xml = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText02)
  $xml.GetElementsByTagName('text').Item(0).AppendChild($xml.CreateTextNode("Prueba $n")) | Out-Null
  $xml.GetElementsByTagName('text').Item(1).AppendChild($xml.CreateTextNode('Medida de Notch')) | Out-Null
  $app = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
  [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($app).Show([Windows.UI.Notifications.ToastNotification]::new($xml))
}

Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Ventanas {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  delegate bool Enum(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(Enum f, IntPtr l);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  public static bool Visible(int pid, string titulo) {
    bool hay = false;
    EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p); if (p != pid || !IsWindowVisible(h)) return true;
      var s = new System.Text.StringBuilder(64); GetWindowText(h, s, 64); if (s.ToString() == titulo) { hay = true; return false; } return true; }, IntPtr.Zero);
    return hay; }
}
'@

$resumen = @{}
try {
if ($Fase -in 'todo', 'base') {
  Cerrar-Notch
  $resumen.base_cpu_total_pct = (1..$Repeticiones | ForEach-Object { Total-Cpu 30 })
}
if ($Fase -in 'todo', 'arranque') {
  $resumen.arranque = 1..$Repeticiones | ForEach-Object { Cerrar-Notch; Abrir-Notch }
}
if ($Fase -in 'todo', 'reposo') {
  if (-not (Get-Process Notch -ErrorAction Ignore)) { Abrir-Notch | Out-Null }
  Start-Sleep 20
  $resumen.reposo = Muestras 'reposo' $Segundos
  $resumen.con_notch_cpu_total_pct = (1..$Repeticiones | ForEach-Object { Total-Cpu 30 })
}
if ($Fase -in 'todo', 'actividad') {
  if (-not (Get-Process Notch -ErrorAction Ignore)) { Abrir-Notch | Out-Null; Start-Sleep 20 }
  $n = 0
  $resumen.avisos = Muestras 'avisos' 120 5 { $script:n++; Aviso $script:n }
  # Ventanas sencillas de WinForms (el Bloc de notas de Windows 11 es de la tienda y no da su ventana)
  $forma = 'Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; $f.Text = ''Prueba de ventanas''; $f.ShowDialog()'
  $blocs = 1..4 | ForEach-Object { Start-Process powershell -ArgumentList '-NoProfile', '-WindowStyle', 'Hidden', '-Command', $forma -PassThru }
  Start-Sleep 4
  foreach ($b in $blocs) { $b.Refresh() }
  $resumen.ventanas = Muestras 'ventanas' 120 2 { foreach ($b in $blocs) { $b.Refresh(); if ($b.MainWindowHandle -ne 0) { [Ventanas]::SetForegroundWindow($b.MainWindowHandle) | Out-Null }; Start-Sleep -Milliseconds 400 } }
  $blocs | Stop-Process -Force
}
if ($Fase -eq 'largo') {
  if (-not (Get-Process Notch -ErrorAction Ignore)) { Abrir-Notch | Out-Null }
  $resumen.largo = Muestras 'largo' $Segundos 60
}
} finally { $resumen | ConvertTo-Json -Depth 4 }
