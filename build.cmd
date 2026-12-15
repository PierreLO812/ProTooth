@echo off
rem Établi - AGPL-3.0 - build : 0 erreur, 0 avertissement obligatoires.
rem Etape 1 : application (dist\Etabli.exe)
rem Etape 2 : tests (dist\Etabli.Tests.exe)
rem Etape 3 : signature facultative si ET_SIGN_CERT et ET_SIGN_PASSWORD definis
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo ERREUR : compilateur csc.exe du .NET Framework 4.x introuvable.
    exit /b 1
)
if not exist dist mkdir dist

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
