@echo off
REM ============================================================================
REM  Suite de pruebas REGRESION de PES 2017 CMD.
REM  Compila el motor + el harness en un EXE aparte y lo ejecuta.
REM  NO toca PES2017.exe (se genera TestHarness.exe).
REM ============================================================================
chcp 65001 >nul
title PES 2017 CMD - Suite de Pruebas
REM El .bat vive en _tests\, pero el codigo esta un nivel arriba.
cd /d "%~dp0.."

echo ========================================================
echo   PES 2017 CMD - SUITE DE PRUEBAS REGRESION
echo ========================================================
echo.

set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo [ERROR] No se encuentra csc.exe del .NET Framework 4.x
    echo         Busquelo en C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
    pause
    exit /b 1
)

echo [1/2] Compilando el motor + harness...
%CSC% /nologo /out:_tests\TestHarness.exe ^
    AIController.cs Ball.cs Difficulty.cs Field.cs GameEngine.cs ^
    PenaltyShootout.cs Player.cs TeamData.cs Terminal.cs ^
    _tests\TestHarness.cs

if errorlevel 1 (
    echo.
    echo [ERROR] Fallo de compilacion del harness.
    pause
    exit /b 1
)

echo [2/2] Ejecutando la suite de pruebas...
echo.
_tests\TestHarness.exe
set RC=%ERRORLEVEL%

echo.
if "%RC%"=="0" (
    echo ========================================================
    echo   RESULTADO: TODAS LAS PRUEBAS PASARON
    echo ========================================================
) else (
    echo ========================================================
    echo   RESULTADO: HAY PRUEBAS FALLIDAS ^(codigo %RC%^)
    echo ========================================================
)
pause
exit /b %RC%
