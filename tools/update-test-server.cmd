@echo off
rem For trying an update by hand without publishing it. Start the game with: -updatemanifest http://127.0.0.1:8765/latest.json
setlocal
set "PYTHON=python"
where py >nul 2>nul && set "PYTHON=py -3"
%PYTHON% "%~dp0update_test_server.py"
if errorlevel 1 pause
