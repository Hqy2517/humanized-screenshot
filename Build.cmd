@echo off
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The Windows .NET Framework C# compiler was not found.
  exit /b 2
)
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:F1PinOffset.exe Source\App.cs Source\NativeClipboard.cs Source\Frames.cs Source\ChatDrop.cs Source\DirectDrop.cs Source\PaleHand.cs Source\Annotation.cs Source\AnnotationTests.cs Source\SelectionSurface.cs Source\SelectionBench.cs
exit /b %errorlevel%