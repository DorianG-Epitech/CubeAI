@echo off
setlocal
cd /d "%~dp0"
if not exist node_modules (
  echo Installation des dependances Node.js...
  call npm install
)
set /p USER="Entre ton @pseudo TikTok (sans espace, ou --test pour simuler) : "
node bridge.js %USER%
pause
