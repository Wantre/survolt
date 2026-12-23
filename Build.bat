@echo off
chcp 65001 >nul
setlocal
cd /d "%~dp0"
where dotnet >nul 2>nul || (echo Le SDK .NET 10 est necessaire pour compiler : https://dotnet.microsoft.com/download & pause & exit /b 1)
echo Compilation de Survolt...
dotnet publish src\Survolt.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -p:RuntimeFrameworkVersion=10.0.8 -p:DebugType=none -nologo -v q -o "%TEMP%\survolt-publish"
if errorlevel 1 (echo La compilation a echoue. & if not "%1"=="/auto" pause & exit /b 1)
copy /y "%TEMP%\survolt-publish\Survolt.exe" "%~dp0Survolt.exe" >nul 2>nul && goto fini
rem Survolt tourne : on renomme la version ouverte, elle s'effacera au prochain demarrage
del /q "%~dp0Survolt.ancien.exe" >nul 2>nul
ren "%~dp0Survolt.exe" Survolt.ancien.exe >nul 2>nul && copy /y "%TEMP%\survolt-publish\Survolt.exe" "%~dp0Survolt.exe" >nul 2>nul && echo Ferme puis rouvre Survolt pour passer a la nouvelle version. && goto fini
echo Impossible de remplacer Survolt.exe. Ferme Survolt puis recommence. & if not "%1"=="/auto" pause & exit /b 1
:fini
echo Termine : %~dp0Survolt.exe
if not "%1"=="/auto" pause
