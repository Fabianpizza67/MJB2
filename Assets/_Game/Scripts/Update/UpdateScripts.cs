namespace CityGame.Updates
{
    /// <summary>
    /// The small helpers that swap the files after the game has closed. All paths come in through environment variables (UPD_...), so spaces,
    /// accents and signs in a folder name can do no harm. Both do the same: wait for the game to close, move what will be replaced to the
    /// backup folder, move the new files in, start the game, clean up. Moving inside one disk is only a rename: quick, and it works or it does
    /// not. When something fails everything goes back, failed.txt is written and the old game starts again.
    /// </summary>
    public static class UpdateScripts
    {
        public const string WindowsName = "update.cmd";
        public const string UnixName = "update.sh";

        public const string Windows = @"@echo off
setlocal DisableDelayedExpansion
set ""SYS=%SystemRoot%\System32""
set /a WAITED=0
:wait
""%SYS%\tasklist.exe"" /NH /FI ""PID eq %UPD_PID%"" 2>nul | ""%SYS%\find.exe"" ""%UPD_PID%"" >nul
if errorlevel 1 goto closed
set /a WAITED+=1
if %WAITED% GEQ 90 goto notclosed
""%SYS%\ping.exe"" -n 2 127.0.0.1 >nul
goto wait

:notclosed
echo The game did not close.>""%UPD_WORK%\failed.txt""
exit /b 1

:closed
cd /d ""%UPD_DIR%""
if errorlevel 1 goto restore
if exist ""%UPD_BACKUP%"" rd /s /q ""%UPD_BACKUP%""
md ""%UPD_BACKUP%""
if errorlevel 1 goto restore
for /f ""delims="" %%F in ('dir /b /a ""%UPD_NEW%""') do call :swap ""%%F"" || goto restore
if not exist ""%UPD_DIR%\%UPD_EXE%"" goto restore
start """" /D ""%UPD_DIR%"" ""%UPD_DIR%\%UPD_EXE%"" -updated %UPD_ARGS% || goto restore
(goto) 2>nul & rd /s /q ""%UPD_WORK%""

:restore
for /f ""delims="" %%F in ('dir /b /a ""%UPD_BACKUP%"" 2^>nul') do call :back ""%%F""
echo The files could not be replaced.>""%UPD_WORK%\failed.txt""
start """" /D ""%UPD_DIR%"" ""%UPD_DIR%\%UPD_EXE%"" -updatefailed %UPD_ARGS%
exit /b 1

:swap
set ""ITEM=%~1""
set /a N=0
:old
if not exist ""%UPD_DIR%\%ITEM%"" goto new
move ""%UPD_DIR%\%ITEM%"" ""%UPD_BACKUP%\%ITEM%"" >nul 2>nul
if not exist ""%UPD_DIR%\%ITEM%"" goto new
set /a N+=1
if %N% GEQ %UPD_TRIES% exit /b 1
""%SYS%\ping.exe"" -n 2 127.0.0.1 >nul
goto old
:new
move ""%UPD_NEW%\%ITEM%"" ""%UPD_DIR%\%ITEM%"" >nul 2>nul
if exist ""%UPD_DIR%\%ITEM%"" exit /b 0
set /a N+=1
if %N% GEQ %UPD_TRIES% exit /b 1
""%SYS%\ping.exe"" -n 2 127.0.0.1 >nul
goto new

:back
set ""ITEM=%~1""
set /a N=0
:away
if not exist ""%UPD_DIR%\%ITEM%"" goto home
if exist ""%UPD_DIR%\%ITEM%\"" rd /s /q ""%UPD_DIR%\%ITEM%"" 2>nul
if exist ""%UPD_DIR%\%ITEM%"" del /f /q ""%UPD_DIR%\%ITEM%"" >nul 2>nul
:home
move ""%UPD_BACKUP%\%ITEM%"" ""%UPD_DIR%\%ITEM%"" >nul 2>nul
if not exist ""%UPD_BACKUP%\%ITEM%"" exit /b 0
set /a N+=1
if %N% GEQ %UPD_TRIES% exit /b 1
""%SYS%\ping.exe"" -n 2 127.0.0.1 >nul
goto away
";

        public const string Unix = @"#!/bin/sh
trap '' HUP

start_game() {
    cd ""$UPD_DIR"" || return 1
    if [ ""$UPD_MAC"" = 1 ]; then
        open -n ""$UPD_DIR/$UPD_EXE"" --args $1 $UPD_ARGS
    else
        nohup ""$UPD_DIR/$UPD_EXE"" $1 $UPD_ARGS >/dev/null 2>&1 &
    fi
}

restore() {
    for old in ""$UPD_BACKUP""/*; do
        [ -e ""$old"" ] || continue
        item=$(basename ""$old"")
        rm -rf ""${UPD_DIR:?}/$item""
        mv ""$old"" ""$UPD_DIR/$item""
    done
    echo 'The files could not be replaced.' > ""$UPD_WORK/failed.txt""
    start_game -updatefailed
    exit 1
}

waited=0
while kill -0 ""$UPD_PID"" 2>/dev/null; do
    case $(ps -o stat= -p ""$UPD_PID"" 2>/dev/null) in Z*) break ;; esac
    waited=$((waited + 1))
    if [ ""$waited"" -ge 90 ]; then
        echo 'The game did not close.' > ""$UPD_WORK/failed.txt""
        exit 1
    fi
    sleep 1
done

rm -rf ""$UPD_BACKUP""
mkdir ""$UPD_BACKUP"" || restore
for new in ""$UPD_NEW""/*; do
    item=$(basename ""$new"")
    if [ -e ""$UPD_DIR/$item"" ]; then
        mv ""$UPD_DIR/$item"" ""$UPD_BACKUP/$item"" || restore
    fi
    mv ""$new"" ""$UPD_DIR/$item"" || restore
done

if [ ""$UPD_MAC"" = 1 ]; then
    chmod +x ""$UPD_DIR/$UPD_EXE/Contents/MacOS/""* || restore
    xattr -dr com.apple.quarantine ""$UPD_DIR/$UPD_EXE"" 2>/dev/null
else
    chmod +x ""$UPD_DIR/$UPD_EXE"" || restore
fi
start_game -updated || restore
rm -rf ""$UPD_WORK""
";
    }
}
