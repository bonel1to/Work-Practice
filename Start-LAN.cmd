@echo off
cd /d "%~dp0"
where node >nul 2>&1 || (echo Install Node.js first & pause & exit /b 1)
docker compose -f docker-compose.yml -f compose.windows.yml up -d --build
if errorlevel 1 (pause & exit /b 1)
node tools\lan-relay.cjs
if errorlevel 1 pause
