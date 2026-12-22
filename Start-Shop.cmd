@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
node "%~dp0tools\start-shop.cjs" %*
if errorlevel 1 (
  echo Ошибка запуска. Проверьте наличие Node.js 22+ и .NET SDK 10.
  if not "%~1"=="--check" pause
  exit /b 1
)

