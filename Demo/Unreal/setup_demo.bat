@echo off
rem setup_demo.bat - turns Demo/Unreal into a project that opens in Unreal Engine 5.5.
rem It copies the Blueprint library from ..\..\Unreal into the demo module and the prebuilt banks into Content\FMOD.
rem The FMOD for Unreal plugin is not in the archive: download it from fmod.com and unpack it into Plugins\FMODStudio first.
setlocal
cd /d "%~dp0"

if not exist "Plugins\FMODStudio\FMODStudio.uplugin" (
    echo [!] The FMOD plugin is missing.
    echo     Download "FMOD for Unreal" 2.03 or 2.04 for UE 5.5 from https://www.fmod.com/download
    echo     and unpack it so that this file exists:
    echo     %~dp0Plugins\FMODStudio\FMODStudio.uplugin
    echo     Then run setup_demo.bat again.
    goto :fail
)

if not exist "..\..\Unreal\FMODUserPropsLibrary.h" (
    echo [!] ..\..\Unreal\FMODUserPropsLibrary.h not found: keep the folder layout of the archive.
    goto :fail
)

echo [1/2] Copying the Blueprint library into Source\UEDemo ...
copy /y "..\..\Unreal\FMODUserPropsLibrary.cpp" "Source\UEDemo\FMODUserPropsLibrary.cpp" >nul || goto :fail
powershell -NoProfile -Command "$t=[IO.File]::ReadAllText((Resolve-Path '..\..\Unreal\FMODUserPropsLibrary.h')).Replace('YOURGAME_API','UEDEMO_API'); [IO.File]::WriteAllText((Join-Path (Get-Location) 'Source\UEDemo\FMODUserPropsLibrary.h'), $t)" || goto :fail

echo [2/2] Copying the prebuilt banks into Content\FMOD ...
if not exist "Content\FMOD" mkdir "Content\FMOD"
copy /y "..\Banks\Desktop\*.bank" "Content\FMOD\" >nul || goto :fail

echo.
echo Done. Next:
echo   1. Open UEDemo.uproject. Answer Yes to "Missing modules ... rebuild now?" (the first build takes a few minutes).
echo   2. The editor shows an empty black level - that is expected, the demo draws everything on Play.
echo   3. Press Play, click inside the viewport, then use the keys shown on screen: 1 / 2, G / H, 0, Tab.
echo.
pause
exit /b 0

:fail
echo.
echo Setup did not finish.
pause
exit /b 1
