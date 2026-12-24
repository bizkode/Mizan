@echo off
rem ------------------------------------------------------------------
rem  Opens the KEY MAKER window (seller only - never give this to a customer).
rem  The first time it builds the window (about a minute, needs the .NET SDK like the main program); after that it opens at once.
rem  First thing in the window: press "Set up now".
rem ------------------------------------------------------------------
setlocal
cd /d "%~dp0\.."

set EXE=tools\Mizan.KeyGen.Ui\bin\Release\net10.0\Mizan.KeyMaker.exe

echo Preparing the key maker ...
dotnet build tools\Mizan.KeyGen.Ui\Mizan.KeyGen.Ui.csproj -c Release -v q --nologo
if errorlevel 1 (
    echo.
    echo ERROR: the key maker could not be built. See the messages above.
    pause
    exit /b 1
)

start "" "%EXE%"
