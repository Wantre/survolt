@echo off
rem Compile les programmes graphiques de Mirage dans src\Survolt.Core\Mirage. Demande le SDK Windows.
setlocal enabledelayedexpansion
cd /d "%~dp0"
for /d %%k in ("%ProgramFiles(x86)%\Windows Kits\10\bin\10.*") do if exist "%%k\x64\fxc.exe" set FXC=%%k\x64\fxc.exe
if not defined FXC (echo fxc.exe introuvable & exit /b 1)
for %%e in (Lumiere Moitie Reduire Relief Chercher Accorder Extraire Redresser Etaler Croiser Calmer Poser Voter Vider Semer Choisir Trier) do "%FXC%" /nologo /O3 /T cs_5_0 /E %%e /Fo ..\src\Survolt.Core\Mirage\%%e.cso mirage.hlsl >nul || exit /b 1
"%FXC%" /nologo /O3 /T vs_5_0 /E Plein /Fo ..\src\Survolt.Core\Mirage\Plein.cso mirage.hlsl >nul || exit /b 1
for %%e in (Peindre Copier) do "%FXC%" /nologo /O3 /T ps_5_0 /E %%e /Fo ..\src\Survolt.Core\Mirage\%%e.cso mirage.hlsl >nul || exit /b 1
"%FXC%" /nologo /O1 /T ps_5_0 /E Jeu /Fo ..\src\Survolt.Core\Mirage\Jeu.cso petitjeu.hlsl >nul || exit /b 1
echo Termine.
