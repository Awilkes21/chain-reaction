@echo off
cd /d "%~dp0"
LabDesk.exe --open
if errorlevel 1 pause
