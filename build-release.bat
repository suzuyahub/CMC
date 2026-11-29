@echo off
setlocal
cd /d "%~dp0"

echo ==================================================
echo  CMC  RELEASE build  (admin/test features: OFF)
echo ==================================================

if exist dist\release rmdir /s /q dist\release
if exist obj rmdir /s /q obj
if exist bin rmdir /s /q bin
dotnet publish CMC.csproj -c Release -o dist\release
if errorlevel 1 goto :error

set "ISCC="
if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC=%ProgramFiles%\Inno Setup 6\ISCC.exe"
if exist "%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe" set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"

if not defined ISCC goto :noiscc
"%ISCC%" installer\CMC.iss
if errorlevel 1 goto :error
echo.
echo Done. Installer: dist\installer\
goto :end

:noiscc
echo.
echo Build finished: dist\release\CMC.exe
echo Inno Setup 6 was not found, so the installer was not created.
echo Install Inno Setup 6, then run:  ISCC installer\CMC.iss
goto :end

:error
echo.
echo BUILD FAILED.
exit /b 1

:end
endlocal
