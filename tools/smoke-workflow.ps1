# Établi - fumée 2 : reprise d'un flux existant.
# Relance l'application sur le bac à sable créé par smoke-wizard.ps1
# (chemin mémorisé dans tools\smoke-last.txt) : déverrouillage DPAPI
# silencieux, connexion, fenêtre principale, rafraîchissement (F5),
# bascule plein écran, fermeture propre. Pilotage clavier uniquement.
# Usage : powershell -ExecutionPolicy Bypass -File tools\smoke-workflow.ps1
param([string]$Exe = (Join-Path $PSScriptRoot '..\dist\Etabli.exe'),
      [string]$Password = 'EtFume-2025')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Microsoft.VisualBasic, System.Windows.Forms
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices; using System.Collections.Generic;
public class WEnum {
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lp);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  delegate bool EnumProc(IntPtr h, IntPtr lp);
  public static List<string> List(uint target) {
    var res = new List<string>();
    EnumWindows((h, lp) => {
      uint pid; GetWindowThreadProcessId(h, out pid);
      if (pid == target) {
        var t = new StringBuilder(256); GetWindowText(h, t, 256);
        res.Add(h.ToString() + "|" + t.ToString() + "|" + IsWindowVisible(h));
      }
      return true;
    }, IntPtr.Zero);
    return res;
  }
}
'@

if (-not (Test-Path $Exe)) { throw "Exécutable introuvable : $Exe" }
$last = Join-Path $PSScriptRoot 'smoke-last.txt'
if (-not (Test-Path $last)) { throw "Lancez d'abord tools\smoke-wizard.ps1" }
$root = (Get-Content $last -First 1).Trim()
$data = Join-Path $root 'data'
if (-not (Test-Path (Join-Path $data 'key.etk'))) { throw "bac à sable introuvable : $root" }

function Esc([string]$s) {
  $out = ''
  foreach ($c in $s.ToCharArray()) {
    if ('+^%~(){}[]'.IndexOf($c) -ge 0) { $out += '{' + $c + '}' } else { $out += $c }
  }
  return $out
}
function Send([string]$s) { [System.Windows.Forms.SendKeys]::SendWait($s) }
function Wait-VisibleWindow($p, [int]$seconds, [string]$titleFragment, [string]$exclude = '') {
  $deadline = (Get-Date).AddSeconds($seconds)
  do {
    Start-Sleep -Milliseconds 400
    foreach ($w in [WEnum]::List($p.Id)) {
      $parts = $w.Split('|')
      if ($parts[2] -eq 'True' -and $parts[1].Length -gt 0) {
        if ($exclude -ne '' -and $parts[1].Contains($exclude)) { continue }
        if ($titleFragment -eq '' -or $parts[1].Contains($titleFragment)) { return $parts[0] }
      }
    }
  } while ((Get-Date) -lt $deadline -and -not $p.HasExited)
  if ($p.HasExited) { throw 'le processus s''est fermé de manière inattendue' }
  throw "fenêtre attendue introuvable (recherche : '$titleFragment')"
}

# pointe la configuration de démarrage vers le bac à sable (avec sauvegarde)
$realRoot = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Etabli'
$realCfg = Join-Path $realRoot 'boot.cfg'
$cfgBackup = Join-Path $root 'boot.cfg.bak2'
$cfgExisted = Test-Path $realCfg
if ($cfgExisted) { Copy-Item $realCfg $cfgBackup -Force }
New-Item -ItemType Directory -Force -Path $realRoot | Out-Null
Set-Content -Path $realCfg -Value ('datafolder=' + $data) -Encoding ASCII

$p = $null
try {
  $before = @(Get-ChildItem $data -Recurse -File).Count
  $p = Start-Process -FilePath $Exe -PassThru
  $null = Wait-VisibleWindow $p 30 'Connexion'
  [Microsoft.VisualBasic.Interaction]::AppActivate($p.Id) | Out-Null
  Start-Sleep -Milliseconds 600

  # déverrouillage DPAPI silencieux -> écran de connexion (focus mot de passe)
  Send ((Esc $Password) + '{ENTER}')

  # fenêtre principale (l'écran de connexion a un autre titre)
  $null = Wait-VisibleWindow $p 30 'tabli' 'Connexion'
  Start-Sleep -Milliseconds 2000
  Write-Host 'Fenêtre principale ouverte.'

  # rafraîchissement clavier, bascule plein écran et retour
  Send '{F5}'; Start-Sleep -Milliseconds 500
  Send '{F11}'; Start-Sleep -Milliseconds 500
  Send '{F11}'; Start-Sleep -Milliseconds 500

  $null = $p.CloseMainWindow()
  if (-not $p.WaitForExit(30)) { $p.Kill(); throw "l'application ne s'est pas fermée en 30 s" }
  Write-Host ("Code de sortie : " + $p.ExitCode)

  $after = @(Get-ChildItem $data -Recurse -File).Count
  Write-Host ("Fichiers dans le dossier de données : $before -> $after")
  if ($after -lt $before) { throw 'des fichiers ont disparu du dossier de données' }
  Write-Host 'FUMÉE FLUX : OK'
  exit 0
}
finally {
  if ($p -and -not $p.HasExited) { try { $p.Kill() } catch { } }
  # restaure la configuration de démarrage réelle
  if ($cfgExisted) { Copy-Item $cfgBackup $realCfg -Force }
  elseif (Test-Path $realCfg) { Remove-Item $realCfg -Force }
}
