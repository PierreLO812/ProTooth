@echo off
rem Établi - AGPL-3.0 - Regeneration des conteneurs fictifs de tests\fixtures.
rem Procedure complete : tests\fixtures\README.md
setlocal
cd /d "%~dp0..\.."
if not exist "src\Generated\PublisherKey.g.cs" (
    echo Fichier src\Generated\PublisherKey.g.cs absent : lancez build.cmd une premiere fois.
    exit /b 1
)
set "CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "OUT=%TEMP%\Etabli-GenFixture.exe"
set "RSP=%TEMP%\etabli-genfixture.rsp"
> "%RSP%" echo /t:exe
>> "%RSP%" echo /out:%OUT%
>> "%RSP%" echo /codepage:65001
>> "%RSP%" echo /warn:4
>> "%RSP%" echo /warnaserror+
>> "%RSP%" echo /optimize+
for %%R in (System.dll System.Core.dll System.Drawing.dll System.Security.dll System.Windows.Forms.dll System.Web.Extensions.dll System.Xml.dll) do >> "%RSP%" echo /r:%%R
for %%F in (src\*.cs) do >> "%RSP%" echo src\%%~nxF
>> "%RSP%" echo src\Generated\PublisherKey.g.cs
>> "%RSP%" echo tests\fixtures\GenFixture.cs
>> "%RSP%" echo /main:Etabli.Fixtures.GenFixture
"%CSC%" /nologo @"%RSP%"
if errorlevel 1 exit /b 1
"%OUT%"
