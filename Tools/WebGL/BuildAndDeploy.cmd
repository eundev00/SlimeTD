@echo off
chcp 65001 > nul
rem 더블클릭 실행용. 터널 주소를 비우면 지난번 주소(WebGLBuild.local.json)를 쓴다
set "TUNNEL="
set /p "TUNNEL=터널 주소 (엔터 = 지난번 주소): "
if defined TUNNEL (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0BuildAndDeploy.ps1" -Tunnel "%TUNNEL%" %*
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0BuildAndDeploy.ps1" %*
)
echo.
pause
