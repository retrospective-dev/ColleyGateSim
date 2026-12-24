@echo off
echo Measuring seven views at 1920x1080. This takes about a minute.
start "" /wait "%~dp0ColleyGate.exe" --bench 600 --size 1920x1080
type "%~dp0benchmark.txt"
pause
