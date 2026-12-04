@echo off
rem BotBench : compile le mod compagnon (Fabric) puis l'application (un seul BotBench.exe portable).
chcp 65001 >nul
cd /d "%~dp0"

echo [1/2] Mod compagnon Fabric (Minecraft 26.1.2+)...
if exist companion\gradlew.bat (
  pushd companion
  call gradlew.bat build -q
  if errorlevel 1 (
    echo   ATTENTION : compagnon non compile, l'exe sera fait sans lui.
  ) else (
    copy /y build\libs\botbench-companion-1.0.0.jar botbench-companion.jar >nul
    echo   OK : companion\botbench-companion.jar
  )
  popd
) else echo   companion\gradlew.bat absent : etape sautee.

echo [2/2] Application BotBench (.NET 10, WinForms)...
set SC=false
if exist "%USERPROFILE%\.nuget\packages\microsoft.windowsdesktop.app.runtime.win-x64" if exist "%USERPROFILE%\.nuget\packages\microsoft.netcore.app.runtime.win-x64" set SC=true
if "%SC%"=="true" (
  echo   Paquets runtime presents hors ligne : exe autonome ^(self-contained^).
  dotnet publish src\BotBench.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish
) else (
  echo   Paquets runtime absents hors ligne : exe "framework-dependent" ^(utilise le .NET 10 Desktop deja installe^).
  dotnet publish src\BotBench.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
)
if errorlevel 1 (echo ECHEC de la compilation & pause & exit /b 1)
copy /y publish\BotBench.exe BotBench.exe >nul 2>&1
if errorlevel 1 (
  echo.
  echo BotBench.exe est ouvert : fermez-le puis relancez Build.bat. Nouvel exe deja pret dans publish\BotBench.exe
  if not "%1"=="nopause" pause
  exit /b 2
)
echo.
echo Pret : %~dp0BotBench.exe
if not "%1"=="nopause" pause
