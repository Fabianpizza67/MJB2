@echo off
rem Publishes a game update: archives, latest.json, GitHub release, Discord message. See docs\UPDATES.md.
rem   tools\publish-update.cmd              uses the clients that are already in Builds
rem   tools\publish-update.cmd -build       builds the Windows, Linux and Mac clients first
rem   tools\publish-update.cmd -prepare     makes everything ready in Builds\release-ready, publishes nothing
setlocal
cd /d "%~dp0.."
set "PYTHON="
where py >nul 2>nul && set "PYTHON=py -3"
if not defined PYTHON where python >nul 2>nul && set "PYTHON=python"
if not defined PYTHON (
    echo Python 3 is needed and was not found. Install it from python.org and try again.
    exit /b 1
)
%PYTHON% "%~dp0publish_update.py" %*
exit /b %errorlevel%
