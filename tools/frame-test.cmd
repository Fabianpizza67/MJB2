@echo off
rem Measures the frame rate at fixed places: the busy centre by day, in the rain and at night, on every level.
rem Make the build first in Unity: City, Build, Frame rate test (Windows). Close other games. It takes about 8 minutes and fills the screen.
rem One level only: frame-test.cmd -level Ultra
setlocal
set "GAME=%~dp0..\Builds\Frame-Test\FrameTest.exe"
if not exist "%GAME%" (
  echo Builds\Frame-Test\FrameTest.exe is not there. In Unity: City, Build, Frame rate test ^(Windows^).
  pause
  exit /b 1
)
"%GAME%" -screen-fullscreen 1 %*
echo.
for /f "delims=" %%F in ('dir /b /o-d "%~dp0..\Builds\Frame-Test\frame-test-*.csv" 2^>nul') do (
  type "%~dp0..\Builds\Frame-Test\%%F"
  goto :done
)
echo No table was written. See the Player.log of the test.
:done
pause
