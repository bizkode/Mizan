@echo off
rem ------------------------------------------------------------------
rem  Publishes the program as a self-contained folder (no .NET install needed on the target PC).
rem    publish.bat            64-bit Windows (default)
rem    publish.bat x86        32-bit Windows
rem  Result: publish\win-x64\Mizan.exe   (or publish\win-x86\)
rem ------------------------------------------------------------------
setlocal
cd /d "%~dp0"

set ARCH=%1
if "%ARCH%"=="" set ARCH=x64
set RID=win-%ARCH%
set OUT=publish\%RID%

echo Publishing for %RID% ...
dotnet publish src\Mizan.App\Mizan.App.csproj -c Release -r %RID% --self-contained true ^
    -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o "%OUT%"
if errorlevel 1 (
    echo.
    echo ERROR: publish failed. See the messages above.
    exit /b 1
)

echo.
echo Done: %OUT%\Mizan.exe
