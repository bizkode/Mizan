@echo off
rem ------------------------------------------------------------------
rem  Builds the installer:  publish the program, then compile installer\Mizan.iss with Inno Setup.
rem    build_installer.bat           64-bit installer (default)
rem    build_installer.bat x86       32-bit installer
rem  Result: installer\output\Mizan_Setup_v2.0.0_x64.exe
rem  The installer contains no database: a new installation always starts clean.
rem ------------------------------------------------------------------
setlocal
cd /d "%~dp0"

set ARCH=%1
if "%ARCH%"=="" set ARCH=x64

call publish.bat %ARCH%
if errorlevel 1 exit /b 1

set ISCC=
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LocalAppData%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LocalAppData%\Programs\Inno Setup 6\ISCC.exe"

if not defined ISCC (
    echo.
    echo Inno Setup 6 was not found. Install it free from https://jrsoftware.org/isinfo.php and run this file again.
    echo The published program is already in publish\win-%ARCH%.
    exit /b 1
)

echo Compiling the installer with: %ISCC%
"%ISCC%" /DPublishDir="..\publish\win-%ARCH%" /DArch=%ARCH% "installer\Mizan.iss"
if errorlevel 1 (
    echo.
    echo ERROR: Inno Setup could not build the installer. See the messages above.
    exit /b 1
)

echo.
echo =====================================================
echo  Installer written to installer\output\
echo =====================================================
