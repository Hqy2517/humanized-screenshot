@echo off
cd /d "%~dp0"
start "" /wait "%~dp0F1PinOffset.exe" --selection-bench
set result=%ERRORLEVEL%
if exist SelectionBench.txt type SelectionBench.txt
exit /b %result%
