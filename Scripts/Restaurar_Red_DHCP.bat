@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0AutoConfig_PS2_Red.ps1" -RestoreDhcp
