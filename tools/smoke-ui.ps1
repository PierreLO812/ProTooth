# Etabli v1.0.1 — Fumee graphique UI Automation sans vol de focus (§6.2)
# Pilote dist\Etabli.exe via System.Windows.Automation
# (ValuePattern, InvokePattern, TogglePattern, WindowPattern), avec pont MSAA
# (oleacc.dll IAccessible) en repli sur bureau isole ou le proxy WinForms UIA
# n'est pas attache. Aucune entree clavier/souris synthetique ni activation.
param(
    [string]$ExePath = "",
    [string]$ShotsDir = ""
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName WindowsBase

# P/Invoke en lecture seule (suivi du premier plan, DPI) + pont MSAA oleacc
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[ComImport, Guid("618736e0-3c3d-11cf-810c-00aa00389b71"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
public interface ISmokeAccessible
{
    [DispId(-5000)] object accParent { get; }
    [DispId(-5001)] int accChildCount { get; }
    [DispId(-5002)] object get_accChild(object varChild);
    [DispId(-5003)] string get_accName(object varChild);
    [DispId(-5004)] string get_accValue(object varChild);
    [DispId(-5005)] string get_accDescription(object varChild);
    [DispId(-5006)] object get_accRole(object varChild);
    [DispId(-5007)] object get_accState(object varChild);
    [DispId(-5008)] string get_accHelp(object varChild);
    [DispId(-5009)] int get_accHelpTopic(out string pszHelpFile, object varChild);
    [DispId(-5010)] string get_accKeyboardShortcut(object varChild);
    [DispId(-5011)] object accFocus { get; }
    [DispId(-5012)] object accSelection { get; }
    [DispId(-5013)] string get_accDefaultAction(object varChild);
    [DispId(-5014)] void accSelect(int flagsSelect, object varChild);
    [DispId(-5015)] void accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, object varChild);
    [DispId(-5016)] object accNavigate(int navDir, object varStart);
    [DispId(-5017)] object accHitTest(int xLeft, int yTop);
    [DispId(-5018)] void accDoDefaultAction(object varChild);
    [DispId(-5003)] void set_accName(object varChild, string szName);
    [DispId(-5004)] void set_accValue(object varChild, string szValue);
}

public static class SmokeNative
{
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr hWnd);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleChildren(ISmokeAccessible paccContainer, int iChildStart, int cChildren, [Out] object[] rgvarChildren, out int pcObtained);

    private static ISmokeAccessible FromHwnd(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        Guid iid = new Guid("618736e0-3c3d-11cf-810c-00aa00389b71");
        object o;
        int hr = AccessibleObjectFromWindow(hwnd, 0xFFFFFFFCu, ref iid, out o);
        if (hr != 0 || o == null) return null;
        return o as ISmokeAccessible;
    }

    public static string GetAccDescription(IntPtr hwnd)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return "";
        try { return a.get_accDescription(0) ?? ""; } catch { return ""; }
    }

    public static string GetAccValue(IntPtr hwnd)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return "";
        try { return a.get_accValue(0) ?? ""; } catch { return ""; }
    }

    public static bool SetAccValue(IntPtr hwnd, string value)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return false;
        a.set_accValue(0, value);
        return true;
    }

    public static bool InvokeAcc(IntPtr hwnd)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return false;
        a.accDoDefaultAction(0);
        return true;
    }

    public static bool IsCheckedAcc(IntPtr hwnd)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return false;
        try
        {
            object st = a.get_accState(0);
            int flags = Convert.ToInt32(st);
            return (flags & 0x10) != 0; // STATE_SYSTEM_CHECKED
        }
        catch { return false; }
    }

    public static bool ContainsTextInSubtree(IntPtr hwnd, string needle)
    {
        ISmokeAccessible a = FromHwnd(hwnd);
        if (a == null) return false;
        return SearchAcc(a, needle, 0);
    }

    private static bool SearchAcc(ISmokeAccessible node, string needle, int depth)
    {
        if (node == null || depth > 5) return false;
        try
        {
            string nm = node.get_accName(0) ?? "";
            if (nm.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        } catch {}
        try
        {
            string v = node.get_accValue(0) ?? "";
            if (v.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        } catch {}
        int count = 0;
        try { count = node.accChildCount; } catch { return false; }
        if (count <= 0 || count > 500) return false;
        object[] children = new object[count];
        int got = 0;
        try
        {
            if (AccessibleChildren(node, 0, count, children, out got) != 0) return false;
        }
        catch { return false; }
        for (int i = 0; i < got; i++)
        {
            ISmokeAccessible child = children[i] as ISmokeAccessible;
            if (child != null)
            {
                if (SearchAcc(child, needle, depth + 1)) return true;
            }
            else if (children[i] is int)
            {
                int cid = (int)children[i];
                try
                {
                    string nm = node.get_accName(cid) ?? "";
                    if (nm.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                } catch {}
                try
                {
                    string v = node.get_accValue(cid) ?? "";
                    if (v.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                } catch {}
            }
        }
        return false;
    }
}
"@

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ExePath)) {
    $ExePath = Join-Path $repoRoot "dist\Etabli.exe"
}
if (-not (Test-Path $ExePath)) {
    throw "Executable introuvable : $ExePath"
}

$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
$Cond = [System.Windows.Automation.PropertyCondition]
$VP = [System.Windows.Automation.ValuePattern]::Pattern
$IP = [System.Windows.Automation.InvokePattern]::Pattern
$TP = [System.Windows.Automation.TogglePattern]::Pattern
$WP = [System.Windows.Automation.WindowPattern]::Pattern
$ToggleOn = [System.Windows.Automation.ToggleState]::On

function Find-ChildByIdOnce {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [string]$Id
    )
    $idCond = New-Object $Cond($AE::AutomationIdProperty, $Id)
    $el = $Root.FindFirst($TS::Descendants, $idCond)
    if ($null -ne $el) { return $el }

    # Repli bureau isole : correspondance sur AccessibleDescription (miroir de Control.Name)
    $all = $Root.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($cand in $all) {
        $hwnd = [IntPtr]$cand.Current.NativeWindowHandle
        if ($hwnd -eq [IntPtr]::Zero) { continue }
        $desc = [SmokeNative]::GetAccDescription($hwnd)
        if ($desc -eq $Id) { return $cand }
    }
    return $null
}

function Wait-TopWindow {
    param(
        [int]$ProcessId,
        [string]$MustContainId,
        [int]$TimeoutSec = 30
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $pidCond = New-Object $Cond($AE::ProcessIdProperty, $ProcessId)
    while ((Get-Date) -lt $deadline) {
        try {
            $wins = $AE::RootElement.FindAll($TS::Children, $pidCond)
            foreach ($w in $wins) {
                $rect = $w.Current.BoundingRectangle
                if ($rect.IsEmpty -or $rect.Width -le 0) {
                    $wpObj = $null
                    if ($w.TryGetCurrentPattern($WP, [ref]$wpObj)) {
                        try { $wpObj.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Normal) } catch {}
                        Start-Sleep -Milliseconds 250
                    }
                }
                $child = Find-ChildByIdOnce -Root $w -Id $MustContainId
                if ($null -ne $child) { return $w }
            }
        } catch {}
        Start-Sleep -Milliseconds 150
    }
    $diag = @()
    try {
        $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
        if ($null -eq $p) { $diag += "Processus termine" }
        else {
            $wins = $AE::RootElement.FindAll($TS::Children, $pidCond)
            foreach ($w in $wins) {
                $diag += ("Win='" + $w.Current.Name + "' rect=" + $w.Current.BoundingRectangle)
                $ds = $w.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
                $cnt = 0
                foreach ($d in $ds) {
                    $nm = ([string]$d.Current.Name).Replace("`r"," ").Replace("`n"," ")
                    if ($nm.Length -gt 0 -and $cnt -lt 8) { $diag += ("  child='" + $nm + "'"); $cnt++ }
                }
            }
        }
    } catch {}
    throw "Timeout (${TimeoutSec}s) en attente de la fenetre contenant '$MustContainId' (PID=$ProcessId). Etat: $($diag -join ' | ')"
}

function Wait-ChildById {
    param(
        [System.Windows.Automation.AutomationElement]$Root,
        [string]$AutomationId,
        [int]$TimeoutSec = 15
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    while ((Get-Date) -lt $deadline) {
        try {
            $el = Find-ChildByIdOnce -Root $Root -Id $AutomationId
            if ($null -ne $el) { return $el }
        } catch {}
        Start-Sleep -Milliseconds 120
    }
    throw "Timeout (${TimeoutSec}s) en attente du controle '$AutomationId'."
}

function Wait-DialogInProcess {
    param(
        [int]$ProcessId,
        [System.Windows.Automation.AutomationElement]$ParentWindow,
        [string]$MustContainId,
        [int]$TimeoutSec = 15
    )
    $deadline = (Get-Date).AddSeconds($TimeoutSec)
    $pidCond = New-Object $Cond($AE::ProcessIdProperty, $ProcessId)
    while ((Get-Date) -lt $deadline) {
        try {
            $inParent = Find-ChildByIdOnce -Root $ParentWindow -Id $MustContainId
            if ($null -ne $inParent) { return $ParentWindow }
            $wins = $AE::RootElement.FindAll($TS::Children, $pidCond)
            foreach ($w in $wins) {
                $c = Find-ChildByIdOnce -Root $w -Id $MustContainId
                if ($null -ne $c) { return $w }
            }
        } catch {}
        Start-Sleep -Milliseconds 120
    }
    throw "Timeout (${TimeoutSec}s) en attente du dialogue contenant '$MustContainId'."
}

function Set-UiaValue {
    param([System.Windows.Automation.AutomationElement]$Root, [string]$Id, [string]$Value)
    $el = Wait-ChildById -Root $Root -AutomationId $Id
    $patObj = $null
    if ($el.TryGetCurrentPattern($VP, [ref]$patObj)) {
        $patObj.SetValue($Value)
        return
    }
    $hwnd = [IntPtr]$el.Current.NativeWindowHandle
    if (-not [SmokeNative]::SetAccValue($hwnd, $Value)) {
        throw "Impossible de saisir '$Id' via ValuePattern ou MSAA."
    }
}

function Get-UiaValue {
    param([System.Windows.Automation.AutomationElement]$Root, [string]$Id)
    $el = Wait-ChildById -Root $Root -AutomationId $Id
    $patObj = $null
    if ($el.TryGetCurrentPattern($VP, [ref]$patObj)) {
        return [string]$patObj.Current.Value
    }
    $hwnd = [IntPtr]$el.Current.NativeWindowHandle
    $val = [SmokeNative]::GetAccValue($hwnd)
    if ([string]::IsNullOrEmpty($val)) {
        $val = [string]$el.Current.Name
    }
    return $val
}

function Invoke-UiaButton {
    param([System.Windows.Automation.AutomationElement]$Root, [string]$Id)
    $el = Wait-ChildById -Root $Root -AutomationId $Id
    $patObj = $null
    if ($el.TryGetCurrentPattern($IP, [ref]$patObj)) {
        $patObj.Invoke()
        return
    }
    $hwnd = [IntPtr]$el.Current.NativeWindowHandle
    if (-not [SmokeNative]::InvokeAcc($hwnd)) {
        throw "Impossible d'invoquer '$Id' via InvokePattern ou MSAA."
    }
}

function Set-UiaChecked {
    param([System.Windows.Automation.AutomationElement]$Root, [string]$Id, [bool]$Desired = $true)
    $el = Wait-ChildById -Root $Root -AutomationId $Id
    $patObj = $null
    if ($el.TryGetCurrentPattern($TP, [ref]$patObj)) {
        $isOn = ($patObj.Current.ToggleState -eq $ToggleOn)
        if ($isOn -ne $Desired) { $patObj.Toggle() }
        return
    }
    $hwnd = [IntPtr]$el.Current.NativeWindowHandle
    $isOn = [SmokeNative]::IsCheckedAcc($hwnd)
    if ($isOn -ne $Desired) {
        if (-not [SmokeNative]::InvokeAcc($hwnd)) {
            throw "Impossible de cocher '$Id' via TogglePattern ou MSAA."
        }
    }
}

function Close-UiaWindow {
    param([System.Windows.Automation.AutomationElement]$Window)
    $target = $Window
    try {
        $hwnd = [IntPtr]$Window.Current.NativeWindowHandle
        if ($hwnd -ne [IntPtr]::Zero) {
            $target = $AE::FromHandle($hwnd)
        }
    } catch {}
    $lastErr = $null
    for ($attempt = 0; $attempt -lt 5; $attempt++) {
        try {
            $pat = $target.GetCurrentPattern($WP)
            $pat.Close()
            return
        } catch {
            $lastErr = $_
            Start-Sleep -Milliseconds 300
            try {
                $hwnd = [IntPtr]$Window.Current.NativeWindowHandle
                if ($hwnd -ne [IntPtr]::Zero) { $target = $AE::FromHandle($hwnd) }
            } catch {}
        }
    }
    $openWins = @()
    try {
        $pidVal = $Window.Current.ProcessId
        $pidCond = New-Object $Cond($AE::ProcessIdProperty, $pidVal)
        $wins = $AE::RootElement.FindAll($TS::Children, $pidCond)
        foreach ($w in $wins) { $openWins += ("'" + $w.Current.Name + "'") }
    } catch {}
    throw ("Close-UiaWindow echec (fenetres ouvertes: " + ($openWins -join ", ") + ") : " + $lastErr.Exception.Message)
}

function Test-GridContainsText {
    param([System.Windows.Automation.AutomationElement]$GridEl, [string]$Needle)
    $all = $GridEl.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($it in $all) {
        $n = ""
        $v = ""
        try { $n = [string]$it.Current.Name } catch {}
        try {
            $vpObj = $null
            if ($it.TryGetCurrentPattern($VP, [ref]$vpObj)) { $v = [string]$vpObj.Current.Value }
        } catch {}
        if ($n -like "*$Needle*" -or $v -like "*$Needle*") { return $true }
    }
    $hwnd = [IntPtr]$GridEl.Current.NativeWindowHandle
    if ($hwnd -ne [IntPtr]::Zero -and [SmokeNative]::ContainsTextInSubtree($hwnd, $Needle)) {
        return $true
    }
    return $false
}

function Start-EtabliMinimized {
    param([string]$RootDir)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $ExePath
    $psi.Arguments = "--root `"$RootDir`""
    $psi.UseShellExecute = $true
    $psi.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Minimized
    return [System.Diagnostics.Process]::Start($psi)
}

$fgBeforeLaunch = [SmokeNative]::GetForegroundWindow()
$fgChangesDuringInput = 0
$fgBaseline = [IntPtr]::Zero

function Check-FocusStable {
    param([string]$Phase)
    $cur = [SmokeNative]::GetForegroundWindow()
    if ($script:fgBaseline -eq [IntPtr]::Zero) {
        $script:fgBaseline = $cur
        return
    }
    if ($cur -ne $script:fgBaseline) {
        $script:fgChangesDuringInput++
        Write-Host "[FOCUS] Changement detecte pendant '$Phase' : baseline=$($script:fgBaseline) actuel=$cur"
    }
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("etabli-smoke-ui-" + [System.Guid]::NewGuid().ToString("N").Substring(0, 8))
$dataDir = Join-Path $tempRoot "donnees"
New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null

$proc1 = $null
$proc2 = $null
$sw = [System.Diagnostics.Stopwatch]::StartNew()

try {
    Write-Host "=== Fumee UI Automation Etabli (sans vol de focus) ==="
    Write-Host "Exe : $ExePath"
    Write-Host "Dossier jetable : $tempRoot"
    Write-Host "Foreground avant lancement : $fgBeforeLaunch"

    # ---------------- Phase 1 : Premier lancement (assistant 6 etapes) ----------------
    $proc1 = Start-EtabliMinimized -RootDir $tempRoot
    $wiz = Wait-TopWindow -ProcessId $proc1.Id -MustContainId "wiz.folder" -TimeoutSec 35
    $wizHwnd = [IntPtr]$wiz.Current.NativeWindowHandle
    $dpi = 0
    try { $dpi = [SmokeNative]::GetDpiForWindow($wizHwnd) } catch { $dpi = 0 }
    Write-Host ("DPI effectif (GetDpiForWindow) : {0} ({1} %)" -f $dpi, [Math]::Round($dpi * 100.0 / 96.0))

    # Geler la reference de premier plan apres l'ouverture initiale
    $fgBaseline = [SmokeNative]::GetForegroundWindow()
    Write-Host "Foreground gele apres ouverture : $fgBaseline"

    # Etape 1 : dossier
    Set-UiaValue -Root $wiz -Id "wiz.folder" -Value $dataDir
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-1"

    # Etape 2 : laboratoire (avec adresse et code postal complets, N4)
    Set-UiaValue -Root $wiz -Id "wiz.rs" -Value "Laboratoire Fumee UIA"
    Set-UiaValue -Root $wiz -Id "wiz.forme" -Value "SARL"
    Set-UiaValue -Root $wiz -Id "wiz.siret" -Value "12345678900011"
    Set-UiaValue -Root $wiz -Id "wiz.adresse" -Value "12 rue Bellecour"
    Set-UiaValue -Root $wiz -Id "wiz.cp" -Value "69002"
    Set-UiaValue -Root $wiz -Id "wiz.ville" -Value "Lyon"
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-2"

    # Etape 3 : compte gerant (mot de passe fort)
    Set-UiaValue -Root $wiz -Id "wiz.login" -Value "gerant"
    Set-UiaValue -Root $wiz -Id "wiz.display" -Value "Gerant Fumee"
    Set-UiaValue -Root $wiz -Id "wiz.initials" -Value "GF"
    Set-UiaValue -Root $wiz -Id "wiz.pass1" -Value "Etabli-Smoke-2026!"
    Set-UiaValue -Root $wiz -Id "wiz.pass2" -Value "Etabli-Smoke-2026!"
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-3"

    # Etape 4 : phrase de recuperation (case cochee)
    $phraseRaw = Get-UiaValue -Root $wiz -Id "wiz.phrase"
    $words = ($phraseRaw -replace '\s+', ' ').Trim().Split(' ')
    if ($words.Length -ne 12) {
        throw "Phrase de recuperation invalide : attendu 12 mots, recu $($words.Length)."
    }
    Set-UiaChecked -Root $wiz -Id "wiz.noted" -Desired $true
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-4"

    # Etape 5 : verification 2 mots
    $null = Wait-ChildById -Root $wiz -AutomationId "wiz.word1"
    $allDesc = $wiz.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $motPairs = @()
    foreach ($t in $allDesc) {
        $nm = [string]$t.Current.Name
        if ($nm -match 'Mot n[^\d]*(\d+)') {
            $idx = [int]$Matches[1] - 1
            $top = $t.Current.BoundingRectangle.Top
            if (-not ($motPairs | Where-Object { $_.Index -eq $idx })) {
                $motPairs += [PSCustomObject]@{ Top = $top; Index = $idx }
            }
        }
    }
    $motPairs = $motPairs | Sort-Object Top
    if ($motPairs.Count -lt 2) {
        throw "Impossible de lire les 2 libelles 'Mot n°' a l'etape 5 (trouve $($motPairs.Count))."
    }
    Set-UiaValue -Root $wiz -Id "wiz.word1" -Value $words[$motPairs[0].Index]
    Set-UiaValue -Root $wiz -Id "wiz.word2" -Value $words[$motPairs[1].Index]
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-5"

    # Etape 6 : catalogue d'exemple + Terminer
    Set-UiaChecked -Root $wiz -Id "wiz.sample" -Desired $true
    Invoke-UiaButton -Root $wiz -Id "wiz.next"
    Check-FocusStable "assistant-etape-6"
    Write-Host "[OK] Assistant 6 etapes termine"

    # ---------------- Phase 2 : Connexion ----------------
    $loginWin = Wait-TopWindow -ProcessId $proc1.Id -MustContainId "login.pass" -TimeoutSec 40
    Set-UiaValue -Root $loginWin -Id "login.pass" -Value "Etabli-Smoke-2026!"
    Invoke-UiaButton -Root $loginWin -Id "login.ok"
    Check-FocusStable "connexion-1"
    Write-Host "[OK] Connexion gerant reussie"

    # ---------------- Phase 3 : Parcours des 12 pages (barre laterale) ----------------
    $mainWin = Wait-TopWindow -ProcessId $proc1.Id -MustContainId "nav.today" -TimeoutSec 30
    $mainHwnd = [IntPtr]$mainWin.Current.NativeWindowHandle
    $mainDpi = 0
    try { $mainDpi = [SmokeNative]::GetDpiForWindow($mainHwnd) } catch { $mainDpi = 0 }
    Write-Host ("DPI MainForm (GetDpiForWindow) : {0} ({1} %)" -f $mainDpi, [Math]::Round($mainDpi * 100.0 / 96.0))

    $pages = @(
        @{ Key = "today";     Grid = "today.grid";    Alt = "" },
        @{ Key = "works";     Grid = "work.grid";     Alt = "work.empty" },
        @{ Key = "prod";      Grid = "";              Alt = "" },
        @{ Key = "recep";     Grid = "";              Alt = "" },
        @{ Key = "clients";   Grid = "clients.grid";  Alt = "clients.empty" },
        @{ Key = "catalog";   Grid = "catalog.grid";  Alt = "catalog.empty" },
        @{ Key = "materials"; Grid = "materials.grid"; Alt = "materials.empty" },
        @{ Key = "delivery";  Grid = "delivery.grid"; Alt = "delivery.empty" },
        @{ Key = "billing";   Grid = "bill.grid";     Alt = "bill.empty" },
        @{ Key = "stats";     Grid = "";              Alt = "" },
        @{ Key = "exchange";  Grid = "";              Alt = "" },
        @{ Key = "settings";  Grid = "";              Alt = "" }
    )

    foreach ($p in $pages) {
        $k = $p.Key
        Invoke-UiaButton -Root $mainWin -Id ("nav." + $k)
        $rootEl = Wait-ChildById -Root $mainWin -AutomationId ("page." + $k) -TimeoutSec 10
        $r = $rootEl.Current.BoundingRectangle
        if ($r.Width -le 100 -or $r.Height -le 100) {
            throw "Page '$k' BoundingRectangle trop petit : ${r}"
        }
        if ($p.Grid -ne "") {
            $gEl = $null
            if ($p.Alt -ne "") {
                $deadlineG = (Get-Date).AddSeconds(10)
                while ((Get-Date) -lt $deadlineG) {
                    $gEl = Find-ChildByIdOnce -Root $mainWin -Id $p.Grid
                    if ($null -ne $gEl) { break }
                    $gEl = Find-ChildByIdOnce -Root $mainWin -Id $p.Alt
                    if ($null -ne $gEl) { break }
                    Start-Sleep -Milliseconds 120
                }
                if ($null -eq $gEl) { throw "Timeout (10s) en attente de '$($p.Grid)' ou '$($p.Alt)'." }
            } else {
                $gEl = Wait-ChildById -Root $mainWin -AutomationId $p.Grid -TimeoutSec 10
            }
            $gr = $gEl.Current.BoundingRectangle
            if ($gr.Width -le 60 -or $gr.Height -le 60) {
                throw "Controle '$($gEl.Current.Name)' sur page '$k' trop petit : ${gr}"
            }
        }
        Check-FocusStable ("page-" + $k)
    }
    Write-Host "[OK] 12 pages parcourues et verifiees (barre laterale + root > 100 px)"

    # ---------------- Phase 4 : Palette Ctrl+K & bascule de theme ----------------
    Invoke-UiaButton -Root $mainWin -Id "header.search"
    $palDlg1 = Wait-DialogInProcess -ProcessId $proc1.Id -ParentWindow $mainWin -MustContainId "palette.input" -TimeoutSec 10
    Set-UiaValue -Root $palDlg1 -Id "palette.input" -Value "Basculer"
    Start-Sleep -Milliseconds 150
    Invoke-UiaButton -Root $palDlg1 -Id "palette.ok"
    Start-Sleep -Milliseconds 250
    Check-FocusStable "palette-theme-sombre"

    Invoke-UiaButton -Root $mainWin -Id "header.search"
    $palDlg2 = Wait-DialogInProcess -ProcessId $proc1.Id -ParentWindow $mainWin -MustContainId "palette.input" -TimeoutSec 10
    Set-UiaValue -Root $palDlg2 -Id "palette.input" -Value "Basculer"
    Start-Sleep -Milliseconds 150
    Invoke-UiaButton -Root $palDlg2 -Id "palette.ok"
    Start-Sleep -Milliseconds 250
    Check-FocusStable "palette-theme-clair"

    Invoke-UiaButton -Root $mainWin -Id "header.search"
    $palDlg3 = Wait-DialogInProcess -ProcessId $proc1.Id -ParentWindow $mainWin -MustContainId "palette.input" -TimeoutSec 10
    Set-UiaValue -Root $palDlg3 -Id "palette.input" -Value "Travaux"
    $null = Wait-ChildById -Root $palDlg3 -AutomationId "palette.list" -TimeoutSec 5
    Invoke-UiaButton -Root $palDlg3 -Id "palette.cancel"
    Start-Sleep -Milliseconds 150
    Check-FocusStable "palette-fermeture"
    Write-Host "[OK] Palette Ctrl+K (recherche + bascule theme sombre/clair + fermeture) verifiee"

    # ---------------- Phase 5 : Creation d'un client et d'un travail ----------------
    Invoke-UiaButton -Root $mainWin -Id "nav.clients"
    $null = Wait-ChildById -Root $mainWin -AutomationId "clients.new"
    Invoke-UiaButton -Root $mainWin -Id "clients.new"
    $cliDlg = Wait-DialogInProcess -ProcessId $proc1.Id -ParentWindow $mainWin -MustContainId "client.nom" -TimeoutSec 15
    Set-UiaValue -Root $cliDlg -Id "client.nom" -Value "Cabinet Fumee UIA"
    Set-UiaValue -Root $cliDlg -Id "client.ville" -Value "Lyon"
    Invoke-UiaButton -Root $cliDlg -Id "client.ok"
    Check-FocusStable "creation-client"
    Write-Host "[OK] Client 'Cabinet Fumee UIA' cree"

    Start-Sleep -Milliseconds 300
    Invoke-UiaButton -Root $mainWin -Id "nav.works"
    $null = Wait-ChildById -Root $mainWin -AutomationId "work.new"
    Invoke-UiaButton -Root $mainWin -Id "work.new"
    $qeDlg = Wait-DialogInProcess -ProcessId $proc1.Id -ParentWindow $mainWin -MustContainId "qe.input" -TimeoutSec 15
    Set-UiaValue -Root $qeDlg -Id "qe.input" -Value "durand @fumee 36 zir A2 liv=+5j"
    Start-Sleep -Milliseconds 250
    Invoke-UiaButton -Root $qeDlg -Id "qe.ok"
    $null = Wait-ChildById -Root $mainWin -AutomationId "work.grid" -TimeoutSec 10
    Check-FocusStable "creation-travail-qe"
    Write-Host "[OK] Travail cree via saisie rapide (QuickEntryDialog)"

    # Fermer proprement par WindowPattern.Close()
    Start-Sleep -Milliseconds 300
    Close-UiaWindow -Window $mainWin
    if (-not $proc1.WaitForExit(15000)) {
        throw "Le processus 1 ne s'est pas termine dans les 15s apres WindowPattern.Close()."
    }
    if ($proc1.ExitCode -ne 0) {
        throw "Code de sortie inattendu du processus 1 : $($proc1.ExitCode)"
    }
    Write-Host "[OK] Fermeture propre session 1 (exit 0)"

    # ---------------- Phase 6 : Relance et verification de la persistance ----------------
    $proc2 = Start-EtabliMinimized -RootDir $tempRoot
    $login2 = Wait-TopWindow -ProcessId $proc2.Id -MustContainId "login.pass" -TimeoutSec 30
    Set-UiaValue -Root $login2 -Id "login.pass" -Value "Etabli-Smoke-2026!"
    Invoke-UiaButton -Root $login2 -Id "login.ok"
    Check-FocusStable "connexion-2"

    $main2 = Wait-TopWindow -ProcessId $proc2.Id -MustContainId "nav.clients" -TimeoutSec 30
    Invoke-UiaButton -Root $main2 -Id "nav.clients"
    $cGrid = Wait-ChildById -Root $main2 -AutomationId "clients.grid" -TimeoutSec 10
    Start-Sleep -Milliseconds 300
    if (-not (Test-GridContainsText -GridEl $cGrid -Needle "Cabinet Fumee UIA")) {
        throw "Persistance non confirmee : 'Cabinet Fumee UIA' introuvable dans clients.grid apres relance."
    }

    Invoke-UiaButton -Root $main2 -Id "nav.works"
    $wGrid = Wait-ChildById -Root $main2 -AutomationId "work.grid" -TimeoutSec 10
    Start-Sleep -Milliseconds 300
    if (-not (Test-GridContainsText -GridEl $wGrid -Needle "TR-")) {
        throw "Persistance non confirmee : travail TR-* introuvable dans work.grid apres relance."
    }
    Write-Host "[OK] Persistance confirmee apres relance (client + travail presents)"

    Close-UiaWindow -Window $main2
    if (-not $proc2.WaitForExit(15000)) {
        throw "Le processus 2 ne s'est pas termine dans les 15s apres WindowPattern.Close()."
    }
    if ($proc2.ExitCode -ne 0) {
        throw "Code de sortie inattendu du processus 2 : $($proc2.ExitCode)"
    }
    Write-Host "[OK] Fermeture propre session 2 (exit 0)"

    # ---------------- Phase 6 : Verification des fichiers sur disque ----------------
    $bootCfg = Join-Path $tempRoot "boot.cfg"
    $dataFile = Join-Path $dataDir "data.etdb"
    $keyFile = Join-Path $dataDir "key.etk"
    if (-not (Test-Path $bootCfg)) { throw "boot.cfg manquant : $bootCfg" }
    if (-not (Test-Path $dataFile)) { throw "data.etdb manquant : $dataFile" }
    if (-not (Test-Path $keyFile)) { throw "key.etk manquant : $keyFile" }

    $allowedFiles = @("data.etdb", "data.etdb.bak", "key.etk", "license.etlic", "trial.stamp", "writer.lock", "boot.cfg", "atelier.pair")
    $allowedDirs = @("files", "backups", "events", "tmp", "logs")
    $unexpected = @()
    Get-ChildItem -Path $dataDir | ForEach-Object {
        if ($_.PSIsContainer) {
            if ($allowedDirs -notcontains $_.Name) { $unexpected += ($_.Name + "/") }
        } else {
            if ($allowedFiles -notcontains $_.Name) { $unexpected += $_.Name }
        }
    }
    if ($unexpected.Count -gt 0) {
        throw "Fichiers inattendus dans le dossier de donnees : $($unexpected -join ', ')"
    }

    $crashes = @()
    $logsDir1 = Join-Path $dataDir "logs"
    $logsDir2 = Join-Path $tempRoot "logs"
    foreach ($ld in @($logsDir1, $logsDir2)) {
        if (Test-Path $ld) {
            $crashes += Get-ChildItem -Path $ld -Filter "crash-*.txt" -ErrorAction SilentlyContinue
        }
    }
    if ($crashes.Count -gt 0) {
        throw "Fichier(s) crash-*.txt detecte(s) : $(($crashes | ForEach-Object { $_.FullName }) -join ', ')"
    }
    Write-Host "[OK] Fichiers verifies : boot.cfg, data.etdb, key.etk presents ; 0 fichier imprevu ; 0 crash-*.txt"

    # ---------------- Phase 7 : Captures optionnelles via --shots ----------------
    if (-not [string]::IsNullOrWhiteSpace($ShotsDir)) {
        $testsExe = Join-Path $repoRoot "dist\Etabli.Tests.exe"
        if (Test-Path $testsExe) {
            & $testsExe --shots $ShotsDir
            if ($LASTEXITCODE -ne 0) { throw "Echec --shots (code $LASTEXITCODE)" }
            Write-Host "[OK] Captures generees dans $ShotsDir"
        }
    }

    $sw.Stop()
    Write-Host ("Mesure focus : changements pendant les phases de saisie = {0}" -f $fgChangesDuringInput)
    Write-Host ("=== FUMEE UIA REUSSIE en {0:N1} s ===" -f $sw.Elapsed.TotalSeconds)
    exit 0
}
catch {
    Write-Error ("ECHEC FUMEE UIA : " + $_.Exception.Message)
    exit 1
}
finally {
    foreach ($p in @($proc1, $proc2)) {
        if ($null -ne $p -and -not $p.HasExited) {
            try { $p.Kill() } catch {}
        }
    }
    Start-Sleep -Milliseconds 300
    if (Test-Path $tempRoot) {
        try { Remove-Item -Recurse -Force $tempRoot -ErrorAction SilentlyContinue } catch {}
    }
}
