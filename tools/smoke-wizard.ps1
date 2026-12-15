# Établi - fumée 1 : assistant de premier lancement.
# Pilote l'exécutable au clavier (SendKeys + UI Automation) :
# création du coffre dans un dossier jetable, saisie laboratoire + gérant,
# validation de la phrase de récupération (lue par UI Automation),
# fin d'assistant, connexion, fenêtre principale, fermeture propre.
# Le fichier %APPDATA%\Etabli\boot.cfg est sauvegardé puis restauré.
# Usage : powershell -ExecutionPolicy Bypass -File tools\smoke-wizard.ps1
param([string]$Exe = (Join-Path $PSScriptRoot '..\dist\Etabli.exe'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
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

$root = Join-Path $env:TEMP ('EtabliSmoke-' + [guid]::NewGuid().ToString('N').Substring(0,8))
$data = Join-Path $root 'data'
New-Item -ItemType Directory -Force -Path $data | Out-Null
Write-Host "Bac a sable : $root"

# sauvegarde de la configuration de démarrage réelle
$realRoot = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'Etabli'
$realCfg = Join-Path $realRoot 'boot.cfg'
$cfgBackup = Join-Path $root 'boot.cfg.bak'
$cfgExisted = Test-Path $realCfg
if ($cfgExisted) { Copy-Item $realCfg $cfgBackup -Force }

$p = $null
try {
  $p = Start-Process -FilePath $Exe -PassThru
  $hwnd = Wait-VisibleWindow $p 30 'Premier lancement'
  [Microsoft.VisualBasic.Interaction]::AppActivate($p.Id) | Out-Null
  Start-Sleep -Milliseconds 500

  # Étape 1/6 : dossier des données -> dossier jetable, puis Suivant
  Send '^a'; Start-Sleep -Milliseconds 200
  Send ((Esc $data) + '{ENTER}'); Start-Sleep -Milliseconds 800

  # Étape 2/6 : laboratoire
  Send ((Esc 'Labo Fumoke SARL') + '{ENTER}'); Start-Sleep -Milliseconds 800

  # Étape 3/6 : compte gérant (ordre de tabulation 0..4)
  $pwd = 'EtFume-2025'
  Send ((Esc 'gerant') + '{TAB}' + (Esc 'Gerant Test') + '{TAB}' + (Esc 'GT') + '{TAB}' + (Esc $pwd) + '{TAB}' + (Esc $pwd) + '{ENTER}')
  Start-Sleep -Milliseconds 1000

  # Étape 4/6 : lire la phrase affichée (UI Automation), cocher la case
  $el = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr][long]$hwnd)
  $editCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)
  $phrase = ''
  foreach ($e in $el.FindAll([System.Windows.Automation.TreeScope]::Descendants, $editCond)) {
    $v = $e.GetCurrentPropertyValue([System.Windows.Automation.ValuePattern]::ValueProperty)
    if ($v -and $v.Length -gt $phrase.Length) { $phrase = $v }
  }
  $words = @($phrase.Trim() -split '\s+')
  if ($words.Count -ne 12) { throw "phrase de récupération non lue via UIA (obtenu : '$phrase')" }
  Send ' '; Start-Sleep -Milliseconds 300
  Send '{ENTER}'; Start-Sleep -Milliseconds 1000

  # Étape 5/6 : recopier les deux mots demandés
  $el = [System.Windows.Automation.AutomationElement]::FromHandle([IntPtr][long]$hwnd)
  $textCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
  $nums = @()
  foreach ($t in $el.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCond)) {
    if ($t.Current.Name -match 'Mot n°\s*(\d+)') { $nums += [int]$matches[1] }
  }
  if ($nums.Count -lt 2) { throw 'libellés « Mot n° » introuvables' }
  $i1 = $nums[0] - 1; $i2 = $nums[1] - 1
  if ($i1 -lt 0 -or $i1 -gt 11 -or $i2 -lt 0 -or $i2 -gt 11 -or $i1 -eq $i2) { throw "indices de mots invalides : $($nums -join ',')" }
  Send ((Esc $words[$i1]) + '{TAB}' + (Esc $words[$i2]) + '{ENTER}')
  Start-Sleep -Milliseconds 1000

  # Étape 6/6 : options par défaut -> Terminer
  Send '{ENTER}'
  Start-Sleep -Milliseconds 1500

  # connexion (focus sur le mot de passe)
  $null = Wait-VisibleWindow $p 20 'Connexion'
  [Microsoft.VisualBasic.Interaction]::AppActivate($p.Id) | Out-Null
  Start-Sleep -Milliseconds 400
  Send ((Esc $pwd) + '{ENTER}')

  # fenêtre principale (titre du gérant / laboratoire)
  $null = Wait-VisibleWindow $p 30 'tabli' 'Connexion'
  Start-Sleep -Milliseconds 1500
  if ($p.HasExited) { throw 'fermeture inattendue après connexion' }
  Write-Host 'Fenêtre principale ouverte.'

  # fermeture propre (sauvegarde de sortie, verrou libéré)
  $null = $p.CloseMainWindow()
  if (-not $p.WaitForExit(30)) { $p.Kill(); throw "l'application ne s'est pas fermée en 30 s" }
  Write-Host ("Code de sortie : " + $p.ExitCode)

  # vérifications sur disque
  if (-not (Test-Path (Join-Path $data 'key.etk'))) { throw 'key.etk absent du dossier de données' }
  $files = @(Get-ChildItem $data -Recurse -File)
  Write-Host ("Dossier de données : $data (" + $files.Count + " fichiers)")
  if ($files.Count -lt 3) { throw 'données insuffisantes après premier lancement' }

  Set-Content -Path (Join-Path $PSScriptRoot 'smoke-last.txt') -Value $root
  Write-Host 'FUMÉE ASSISTANT : OK'
  exit 0
}
finally {
  if ($p -and -not $p.HasExited) { try { $p.Kill() } catch { } }
  # restaure la configuration de démarrage réelle
  if ($cfgExisted) { Copy-Item $cfgBackup $realCfg -Force }
  elseif (Test-Path $realCfg) { Remove-Item $realCfg -Force }
}
