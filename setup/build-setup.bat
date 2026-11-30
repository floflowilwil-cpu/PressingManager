@echo off
setlocal
rem ============================================================
rem  Pressing Manager - generation du setup (installateur Windows)
rem  Usage : setup\build-setup.bat [version] [chemin\vers\App.csproj]
rem  Exemple : setup\build-setup.bat 1.0.0
rem ============================================================

cd /d "%~dp0.."

set "APPVER=%~1"
if "%APPVER%"=="" set "APPVER=1.0.0"

set "OUT=%CD%\setup\publish"

where dotnet >nul 2>&1
if errorlevel 1 echo [ERREUR] SDK .NET introuvable dans le PATH. & exit /b 1

set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" set "ISCC=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"
if not exist "%ISCC%" echo [ERREUR] Inno Setup 6 introuvable. Installez-le : https://jrsoftware.org/isdl.php & exit /b 1

rem --- Recherche automatique du projet WPF (*.App.csproj) ---
set "CSPROJ="
for /r "%CD%" %%F in (*.App.csproj) do set "CSPROJ=%%F" & set "EXENAME=%%~nF.exe"
if not "%~2"=="" set "CSPROJ=%~2"
if not "%~2"=="" for %%F in ("%~2") do set "EXENAME=%%~nF.exe"
if "%CSPROJ%"=="" echo [ERREUR] Projet *.App.csproj introuvable. Passez-le en 2e argument. & exit /b 1

echo.
echo === Projet  : %CSPROJ%
echo === Version : %APPVER%
echo === Exe     : %EXENAME%
echo.

if exist "%OUT%" rmdir /s /q "%OUT%"

echo === [1/2] dotnet publish (self-contained, win-x64)...
dotnet publish "%CSPROJ%" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -p:Version=%APPVER% -o "%OUT%"
if errorlevel 1 echo [ERREUR] dotnet publish a echoue. & exit /b 1

rem Ne jamais embarquer une base de donnees de developpement dans le setup
del /q "%OUT%\*.db" "%OUT%\*.db-wal" "%OUT%\*.db-shm" >nul 2>&1

echo.
echo === [2/2] Compilation du setup (Inno Setup)...
"%ISCC%" /Q "/DAppVersion=%APPVER%" "/DAppExeName=%EXENAME%" "/DSourceDir=%OUT%" "%~dp0PressingManager.iss"
if errorlevel 1 echo [ERREUR] Inno Setup a echoue. & exit /b 1

echo.
echo === Termine. Setup disponible dans : setup\Output\PressingManager-Setup-%APPVER%.exe
endlocal
