@echo off
setlocal
cd /d "%~dp0" || exit /b 1
set "result=0"
echo [1/2] GitHub - fetch only
git fetch origin
if errorlevel 1 (
  echo [FAIL] GitHub fetch failed.
  set "result=1"
) else (
  echo [OK] GitHub fetch
  git status -sb
  echo Local-only and remote-only commit counts:
  git rev-list --left-right --count HEAD...origin/master
)
echo [2/2] npm registry
call npm.cmd ping --fetch-retries=0 --fetch-timeout=12000
if errorlevel 1 (
  echo [FAIL] npm registry unavailable.
  set "result=1"
  goto finish
)
echo [OK] npm registry
if exist "node_modules" (
  echo Existing node_modules preserved. Checking dependencies.
  call npm.cmd ls --depth=0
  if errorlevel 1 set "result=1"
  goto finish
)
if not exist "package-lock.json" (
  echo Missing package-lock.json. Installation skipped.
  set "result=1"
  goto finish
)
node -v
call npm.cmd ci --no-audit --no-fund
if errorlevel 1 (
  echo [FAIL] Dependency installation failed.
  set "result=1"
) else (
  echo [OK] Dependencies installed.
)
:finish
if "%result%"=="0" echo [OK] GitHub and npm ready.
if not "%result%"=="0" echo Check the errors above.
pause
exit /b %result%
