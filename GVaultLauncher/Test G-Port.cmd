@echo off
rem Tests G-Port and opens the report. "Test G-Port.cmd" -Installed looks only at the installed copy.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0test.ps1" %*
pause
