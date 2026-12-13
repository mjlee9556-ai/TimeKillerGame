@echo off
setlocal
cd /d "%~dp0" || exit /b 1
chcp 65001 >nul
echo Afterglow - GitHub master sync
echo While open, checked game changes are committed and pushed after 30 idle seconds.
echo Stop with Ctrl+C. Keep this window open to continue.
node scripts\2026-12-13-github-sync.cjs %*
if errorlevel 1 pause
