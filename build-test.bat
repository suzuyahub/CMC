@echo off
setlocal
cd /d "%~dp0"

echo ==================================================
echo  CMC  TEST build  (admin features: ON)
echo  Ctrl+Shift+C + click on the tray icon  =^>  change probability
echo  DO NOT distribute this build.  Output: dist\test
echo ==================================================

if exist dist\test rmdir /s /q dist\test
if exist obj rmdir /s /q obj
if exist bin rmdir /s /q bin
dotnet publish CMC.csproj -c Release -p:CMC_ADMIN=true -o dist\test
if errorlevel 1 goto :error

echo.
echo Done: dist\test\CMC.exe   (tray tooltip shows [ADMIN BUILD])
goto :end

:error
echo.
echo BUILD FAILED.
exit /b 1

:end
endlocal
