@echo off
rem Établi - AGPL-3.0 - build : 0 erreur, 0 avertissement obligatoires.
rem Étape 0 : génération de src\Generated\PublisherKey.g.cs (injectée, ignorée par git)
rem Étape 1 : application (dist\Etabli.exe)
rem Étape 2 : tests (dist\Etabli.Tests.exe)
rem Étape 3 : signature facultative si ET_SIGN_CERT et ET_SIGN_PASSWORD définis
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo ERREUR : compilateur csc.exe du .NET Framework 4.x introuvable.
    exit /b 1
)
if not exist dist mkdir dist

rem ---------------------------------------------------------------
rem Étape 0 : src\Generated\PublisherKey.g.cs
rem Variables facultatives (jamais de secret dans le dépôt) :
rem   ET_LICENSE_PUBKEY_FILE : chemin d'un fichier XML de clé publique
rem     RSA hors du dépôt (injection -> LicensePublicKeyXml) ;
rem   ET_PUBLISHER_NAME, ET_SUPPORT_EMAIL, ET_BUY_URL : coordonnées éditeur.
rem Sans variable (ou fichier absent), la valeur reste vide : le build
rem ne doit JAMAIS échouer à cette étape.
rem ---------------------------------------------------------------
set "GENCS=src\Generated\PublisherKey.g.cs"
where powershell >nul 2>nul
if errorlevel 1 goto :gendefault
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
 "$ErrorActionPreference='Stop';" ^
 "if (-not (Test-Path -LiteralPath 'src\Generated')) { New-Item -ItemType Directory -Path 'src\Generated' | Out-Null };" ^
 "$k=''; if ($env:ET_LICENSE_PUBKEY_FILE -and (Test-Path -LiteralPath $env:ET_LICENSE_PUBKEY_FILE)) { $k=[string](Get-Content -LiteralPath $env:ET_LICENSE_PUBKEY_FILE -Raw) };" ^
 "$n=[string]$env:ET_PUBLISHER_NAME; $m=[string]$env:ET_SUPPORT_EMAIL; $u=[string]$env:ET_BUY_URL;" ^
 "$esc={ param($s) $t=''; if ($null -ne $s) { $t=[string]$s }; $t=$t.Trim() -replace '\\','\\'; $t=$t -replace ([string][char]34), ('\' + [string][char]34); $t };" ^
 "$q=[string][char]34;" ^
 "$p='src\Generated\PublisherKey.g.cs';" ^
 "$L=New-Object System.Collections.Generic.List[string];" ^
 "$L.Add('// Etabli - AGPL-3.0');" ^
 "$L.Add('// Fichier GENERE par build.cmd : ne pas modifier, ignore par git.');" ^
 "$L.Add('// Injection au build : ET_LICENSE_PUBKEY_FILE, ET_PUBLISHER_NAME,');" ^
 "$L.Add('// ET_SUPPORT_EMAIL, ET_BUY_URL. Valeurs vides si absentes.');" ^
 "$L.Add('namespace Etabli');" ^
 "$L.Add('{');" ^
 "$L.Add('    public static class PublisherKey');" ^
 "$L.Add('    {');" ^
 "$L.Add('        public const string LicensePublicKeyXml = '+$q+(& $esc $k)+$q+';');" ^
 "$L.Add('        public const string PublisherName = '+$q+(& $esc $n)+$q+';');" ^
 "$L.Add('        public const string SupportEmail = '+$q+(& $esc $m)+$q+';');" ^
 "$L.Add('        public const string BuyUrl = '+$q+(& $esc $u)+$q+';');" ^
 "$L.Add('    }');" ^
 "$L.Add('}');" ^
 "[System.IO.File]::WriteAllText($p, ($L -join [Environment]::NewLine)+[Environment]::NewLine, (New-Object System.Text.UTF8Encoding($true)))"
if errorlevel 1 goto :gendefault
if not exist "%GENCS%" goto :gendefault
echo     Genere : %GENCS%
goto :genok
:gendefault
rem Repli (PowerShell absent) : fichier par defaut, valeurs vides.
if not exist src\Generated mkdir src\Generated
> "%GENCS%" (
    echo // Etabli - AGPL-3.0
    echo // Fichier GENERE par build.cmd : ne pas modifier, ignore par git.
    echo namespace Etabli
    echo {
    echo     public static class PublisherKey
    echo     {
    echo         public const string LicensePublicKeyXml = "";
    echo         public const string PublisherName = "";
    echo         public const string SupportEmail = "";
    echo         public const string BuyUrl = "";
    echo     }
    echo }
)
echo     Genere (repli, valeurs vides) : %GENCS%
:genok

echo [1/3] Compilation de Etabli.exe...
"%CSC%" @app.rsp
if errorlevel 1 goto :fail

echo [2/3] Compilation de Etabli.Tests.exe...
"%CSC%" @tests.rsp
if errorlevel 1 goto :fail

echo [3/3] Signature facultative...
if "%ET_SIGN_CERT%"=="" goto nosign
where signtool >nul 2>nul
if errorlevel 1 goto nosign
signtool sign /f "%ET_SIGN_CERT%" /p "%ET_SIGN_PASSWORD%" /fd SHA256 /td SHA256 /tr http://timestamp.digicert.com dist\Etabli.exe dist\Etabli.Tests.exe
if errorlevel 1 goto :fail
echo     Signees : dist\Etabli.exe, dist\Etabli.Tests.exe
goto done
:nosign
echo     Signature ignoree : ET_SIGN_CERT non defini ou signtool absent.

:done
echo.
echo Compilation reussie : dist\Etabli.exe et dist\Etabli.Tests.exe
echo Sans avertissement (option /warn:4 /warnaserror+).
endlocal
exit /b 0

:fail
echo.
echo ECHEC DE LA COMPILATION : voir les messages ci-dessus.
endlocal
exit /b 1
