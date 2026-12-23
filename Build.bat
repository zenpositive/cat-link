@echo off
cd /d "%~dp0"
set NET=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%NET%\csc.exe" set NET=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
set FONT=%TEMP%\cat-link-font.resources
powershell -NoProfile -ExecutionPolicy Bypass -Command "$w = New-Object System.Resources.ResourceWriter $env:FONT; $w.AddResource('barlow-bold.ttf', [IO.MemoryStream][IO.File]::ReadAllBytes((Join-Path $PWD src\Barlow-Bold.ttf))); $w.Close()"
"%NET%\csc.exe" /nologo /target:winexe /platform:anycpu /optimize+ /unsafe /out:CatLink.exe ^
 /win32manifest:src\CatLink.manifest /win32icon:src\CatLink.ico ^
 /resource:src\page.html,page.html /resource:src\page.js,page.js /resource:src\intro.js,intro.js /resource:src\theme.xaml,theme.xaml /resource:src\CatLink.ico,CatLink.ico "/resource:%FONT%,CatLink.g.resources" ^
 /reference:System.Xaml.dll "/reference:%NET%\WPF\WindowsBase.dll" "/reference:%NET%\WPF\PresentationCore.dll" "/reference:%NET%\WPF\PresentationFramework.dll" "/reference:%NET%\WPF\UIAutomationTypes.dll" src\*.cs
set FAILED=%ERRORLEVEL%
del "%FONT%"
if %FAILED%==0 move /y CatLink.exe "Cat Link.exe" >nul
if %FAILED%==0 (echo Built Cat Link.exe) else (echo Something went wrong. The lines above say what.)
pause
