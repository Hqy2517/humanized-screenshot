@echo off
cd /d "%~dp0"
if not exist "F1PinOffset.exe" (
  echo Run Build.cmd first.
  exit /b 2
)
start "" /wait "%~dp0F1PinOffset.exe" --self-test
set "TEST_CODE=%ERRORLEVEL%"
if exist "SelfTest.txt" type "SelfTest.txt"
exit /b %TEST_CODE%