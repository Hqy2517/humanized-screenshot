@echo off
if not exist "%~dp0F1PinOffset.exe" (
  echo Run Build.cmd first.
  exit /b 2
)
start "" "%~dp0F1PinOffset.exe"