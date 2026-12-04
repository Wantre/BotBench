@echo off
rem BotBench : lance l'application (la compile si besoin).
cd /d "%~dp0"
if not exist BotBench.exe call Build.bat nopause
start "" "%~dp0BotBench.exe" %*
