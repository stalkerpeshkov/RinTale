@echo off
setlocal
set "sdk=%~1"
if not defined sdk set "sdk=C:\renpy-8.6.2-sdk"
if not exist "%sdk%\renpy.py" set /p "sdk=Ren'Py SDK folder: "
set "result=%~dp0QA-%RANDOM%-%RANDOM%"
start "" /wait "%~dp0RinTale.exe" --preflight "%sdk%" "%result%"
set "rc=%errorlevel%"
if exist "%result%\results.txt" start "" notepad.exe "%result%\results.txt"
exit /b %rc%
