@echo off
chcp 65001 >nul
cd /d "%~dp0"
:menu
cls
echo.
echo   SURVOLT
echo.
echo   1. Lancer Survolt
echo   2. Lancer sans droits administrateur
echo   3. Lancer les tests
echo   4. Recompiler Survolt.exe
echo   5. Quitter
echo.
choice /c 12345 /n /m "Ton choix : "
if errorlevel 5 exit /b
if errorlevel 4 (call "%~dp0Build.bat" & goto menu)
if errorlevel 3 (dotnet run --project src\Survolt.Tests -c Release & pause & goto menu)
if errorlevel 2 (start "" "%~dp0Survolt.exe" --sans-admin & exit /b)
if errorlevel 1 (start "" "%~dp0Survolt.exe" & exit /b)
