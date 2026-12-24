@echo off
rem ------------------------------------------------------------------
rem  Makes a stand-alone copy of the KEY MAKER (no .NET needed on the PC that runs it):  publish\KeyMaker\Mizan.KeyMaker.exe
rem  Use it to keep the key maker on another PC or a USB drive. Seller only - never give it to a customer.
rem  On such a copy the window asks once for the program folder (the one that contains src); it remembers the answer.
rem ------------------------------------------------------------------
setlocal
cd /d "%~dp0\.."

echo Publishing the key maker ...
dotnet publish tools\Mizan.KeyGen.Ui\Mizan.KeyGen.Ui.csproj -c Release -r win-x64 --self-contained true ^
    -p:PublishReadyToRun=true -p:DebugType=none -p:DebugSymbols=false -o "publish\KeyMaker"
if errorlevel 1 (
    echo.
    echo ERROR: publish failed. See the messages above.
    pause
    exit /b 1
)

echo.
echo Done: publish\KeyMaker\Mizan.KeyMaker.exe
pause
