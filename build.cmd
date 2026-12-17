@echo off
setlocal
cd /d "%~dp0"
chcp 65001 >nul
set "sdk="
for /f "tokens=1" %%v in ('dotnet --version') do set "sdk=%%v"
set "compiler=%ProgramFiles%\dotnet\sdk\%sdk%\Roslyn\bincore\csc.dll"
if not exist "%compiler%" (echo Please install a .NET SDK 8 or newer & exit /b 1)
if not exist build mkdir build
set "fx=%windir%\Microsoft.NET\Framework64\v4.0.30319"
set "csc=dotnet "%compiler%" -nologo -noconfig -nostdlib -utf8output -codepage:65001 -lib:"%fx%","%fx%\WPF" -r:mscorlib.dll,System.dll,System.Core.dll,System.Drawing.dll"
%csc% -out:build\MakeIcon.exe tools\MakeIcon.cs || exit /b 1
build\MakeIcon.exe || exit /b 1
if /i "%1"=="test" (
    %csc% @app.rsp -target:exe -main:Rest.Tests -out:build\Tests.exe tests\Tests.cs || exit /b 1
    build\Tests.exe %2
    exit /b
)
%csc% @app.rsp -target:winexe -main:Rest.Program -out:歇一会儿.exe || exit /b 1
echo Build OK
