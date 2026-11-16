@echo off
chcp 65001 >nul
title PES 2017 CMD Launcher
cd /d "%~dp0"

echo ========================================================
echo        PES 2017 CMD - KONAMI Soccer Experience
echo ========================================================
echo Compilando codigo fuente con csc.exe...
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /out:PES2017.exe *.cs

if %ERRORLEVEL% EQU 0 (
    echo Compilacion exitosa. Iniciando el partido...
    cls
    PES2017.exe
) else (
    echo.
    echo [ERROR] Hubo un error al compilar.
    pause
)
