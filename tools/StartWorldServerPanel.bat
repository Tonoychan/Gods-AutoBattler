@echo off
setlocal
cd /d "%~dp0WorldServerDevPanel"
echo Building World Server Dev Panel...
dotnet build -v q
if errorlevel 1 pause & exit /b 1
start "" dotnet run --no-build
endlocal