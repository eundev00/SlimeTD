@echo off
chcp 65001 > nul
rem 더블클릭 실행용. 터널 주소는 WebGLBuild.json의 Tunnel을 쓴다
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0BuildAndDeploy.ps1" %*
echo.
pause
