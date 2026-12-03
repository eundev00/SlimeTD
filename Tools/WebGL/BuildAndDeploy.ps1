# SlimeTD 확인용 WebGL 빌드: git pull → WebGL 빌드 → SlimeTD-Web 푸시 → 테스트 링크 출력
# 사용: powershell -ExecutionPolicy Bypass -File Tools\WebGL\BuildAndDeploy.ps1 [-Tunnel <터널주소>] [-Branch main] [-SkipDeploy] [-Dev]
# 값은 인자 > WebGLBuild.local.json(머신별, 커밋 안 함) > WebGLBuild.json(공용, 터널 주소) > 기본값 순서로 정한다. 받은 -Tunnel은 WebGLBuild.json에 저장한다.
# 머신별 설정 예: { "BuildRepo": "D:\\SlimeTD_Build", "UnityExe": "D:\\Unity\\6000.3.6f1\\Editor\\Unity.exe", "Git": "...\\git.exe" }
param(
    [string]$Tunnel,
    [string]$Branch,
    [string]$BuildRepo,
    [string]$DeployRepo,
    [string]$UnityExe,
    [string]$Git,
    [string]$CredentialTarget,
    [string]$SharedConfigPath = (Join-Path $PSScriptRoot "WebGLBuild.json"),
    [string]$LocalConfigPath = (Join-Path $PSScriptRoot "WebGLBuild.local.json"),
    [switch]$SkipDeploy,
    [switch]$Dev
)

# 네이티브 명령의 stderr를 에러로 취급하지 않도록 Continue로 두고 종료 코드로 판정한다.
$ErrorActionPreference = "Continue"

function Step($message) { Write-Host "[WebGL] $message" }

function Read-Config([string]$path) {
    $values = [ordered]@{}
    if (Test-Path $path) {
        $json = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
        $json.PSObject.Properties | ForEach-Object { $values[$_.Name] = $_.Value }
    }
    return $values
}

$sharedConfig = Read-Config $SharedConfigPath
$config = @{}
$sharedConfig.Keys | ForEach-Object { $config[$_] = $sharedConfig[$_] }
$localConfig = Read-Config $LocalConfigPath
$localConfig.Keys | ForEach-Object { $config[$_] = $localConfig[$_] }

function Resolve-Setting([string]$value, [string]$key, [string]$default) {
    if ($value) { return $value }
    if ($config[$key]) { return [string]$config[$key] }
    return $default
}

$Branch = Resolve-Setting $Branch "Branch" "main"
$BuildRepo = Resolve-Setting $BuildRepo "BuildRepo" (Join-Path (Split-Path $PSScriptRoot -Parent | Split-Path -Parent | Split-Path -Parent) "SlimeTD_Build")
$DeployRepo = Resolve-Setting $DeployRepo "DeployRepo" (Join-Path (Split-Path $BuildRepo -Parent) "SlimeTD_Web")
$UnityExe = Resolve-Setting $UnityExe "UnityExe" "C:\Program Files\Unity\Hub\Editor\6000.3.6f1\Editor\Unity.exe"
$CredentialTarget = Resolve-Setting $CredentialTarget "CredentialTarget" ""
$SourceRemote = Resolve-Setting "" "SourceRemote" "https://github.com/eundev00/SlimeTD.git"
$DeployRemote = Resolve-Setting "" "DeployRemote" "https://github.com/eundev00/SlimeTD-Web.git"
$PagesUrl = Resolve-Setting "" "PagesUrl" "https://eundev00.github.io/SlimeTD-Web/"
$Git = Resolve-Setting $Git "Git" ""
if (-not $Git) {
    $found = Get-Command git -ErrorAction SilentlyContinue
    if (-not $found) { throw "git을 찾지 못했습니다. -Git 인자나 설정 파일의 Git에 git.exe 경로를 넣으세요." }
    $Git = $found.Source
}
if (-not (Test-Path $UnityExe)) { throw "Unity를 찾지 못했습니다: $UnityExe (-UnityExe 인자나 설정 파일의 UnityExe)" }

# 터널은 호스트, https://호스트, wss://호스트/ws 어느 형태로 받아도 wss://호스트/ws로 맞춘다
$Tunnel = Resolve-Setting $Tunnel "Tunnel" ""
$serverUrl = $null
if ($Tunnel) {
    $tunnelHost = ($Tunnel.Trim() -replace '^[a-zA-Z]+://', '' -replace '/.*$', '')
    $serverUrl = "wss://$tunnelHost/ws"
    if ($sharedConfig["Tunnel"] -ne $tunnelHost) {
        $sharedConfig["Tunnel"] = $tunnelHost
        [IO.File]::WriteAllText($SharedConfigPath, ($sharedConfig | ConvertTo-Json), (New-Object Text.UTF8Encoding $false))
    }
}

function Get-GitHubToken {
    Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class SlimeTDCredPull {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
  struct CREDENTIAL { public uint Flags; public uint Type; public string TargetName; public string Comment; public long LastWritten; public uint CredentialBlobSize; public IntPtr CredentialBlob; public uint Persist; public uint AttributeCount; public IntPtr Attributes; public string TargetAlias; public string UserName; }
  [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CredRead(string t, uint type, uint flags, out IntPtr p);
  [DllImport("advapi32.dll")] static extern void CredFree(IntPtr p);
  public static string Read(string target) {
    IntPtr p; if (!CredRead(target, 1, 0, out p)) return null;
    var c = (CREDENTIAL)Marshal.PtrToStructure(p, typeof(CREDENTIAL));
    var b = new byte[c.CredentialBlobSize]; Marshal.Copy(c.CredentialBlob, b, 0, b.Length); CredFree(p);
    return Encoding.UTF8.GetString(b);
  }
}
'@ -ErrorAction SilentlyContinue
    return [SlimeTDCredPull]::Read($CredentialTarget)
}

# CredentialTarget이 없으면 그 머신의 git 자격 증명(Git Credential Manager 등)을 그대로 쓴다
function Invoke-GitRemote([string[]]$GitArgs) {
    if ($CredentialTarget) {
        $token = Get-GitHubToken
        if (-not $token) { throw "GitHub 토큰을 찾지 못했습니다 ($CredentialTarget)." }
        $b64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes("x-access-token:$token"))
        $output = & $Git -c "http.https://github.com/.extraheader=AUTHORIZATION: basic $b64" @GitArgs 2>&1
        $code = $LASTEXITCODE
        $output | ForEach-Object { "$_" -replace [regex]::Escape($b64), '***' } | Write-Host
    } else {
        & $Git @GitArgs
        $code = $LASTEXITCODE
    }
    if ($code -ne 0) { throw "git $($GitArgs -join ' ') 실패 (exit $code)" }
}

# 1. 빌드 폴더를 원격 브랜치 최신으로 맞춘다
if (-not (Test-Path (Join-Path $BuildRepo ".git"))) {
    Step "빌드 폴더 클론: $BuildRepo"
    Invoke-GitRemote @("clone", $SourceRemote, $BuildRepo)
}
Push-Location $BuildRepo
try {
    Invoke-GitRemote @("fetch", "origin", $Branch)
    # 이전 빌드가 바꾼 ProjectSettings 등은 버린다. Library/Logs/Builds는 무시 대상이라 유지된다.
    & $Git reset -q --hard FETCH_HEAD
    & $Git clean -fd -q
    $sha = (& $Git rev-parse --short HEAD).Trim()
    Step "빌드 대상 커밋: $Branch $sha"
} finally { Pop-Location }

# 2. Unity 배치 빌드
$outDir = Join-Path $BuildRepo "Builds\WebGL"
$log = Join-Path $BuildRepo "Logs\webgl_build.log"
New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
$unityArgs = @("-batchmode", "-quit", "-projectPath", "`"$BuildRepo`"", "-executeMethod", "WebGLBuilder.Build", "-webglOut", "`"$outDir`"", "-logFile", "`"$log`"")
if ($Dev) { $unityArgs += "-webglDev" }

# git URL 패키지(UniTask, UniRx, VContainer)를 받으려면 Unity가 PATH에서 git을 찾아야 한다
$env:PATH = "$(Split-Path $Git);$env:PATH"

Step "Unity 빌드 시작 (로그: $log)"
$started = Get-Date
$proc = Start-Process -FilePath $UnityExe -ArgumentList $unityArgs -PassThru
$proc.WaitForExit()
$minutes = [math]::Round(((Get-Date) - $started).TotalMinutes, 1)
if ($proc.ExitCode -ne 0) {
    Select-String -Path $log -Pattern "error CS|\[WebGLBuilder\]|Exception|Error building" | Select-Object -Last 20 | ForEach-Object { $_.Line } | Write-Host
    throw "Unity 빌드 실패 (exit $($proc.ExitCode), $minutes 분). 로그: $log"
}
Step "빌드 완료 ($minutes 분)"

# GitHub는 100MB가 넘는 파일을 받지 않는다
$big = Get-ChildItem $outDir -Recurse -File | Where-Object { $_.Length -gt 95MB }
if ($big) { throw "95MB가 넘는 파일이 있어 배포할 수 없습니다: $($big.Name -join ', ')" }

if ($SkipDeploy) { Step "배포 생략. 결과: $outDir"; return }

# 3. 배포 레포에 복사 후 푸시
if (-not (Test-Path (Join-Path $DeployRepo ".git"))) {
    Step "배포 레포 클론: $DeployRepo"
    Invoke-GitRemote @("clone", $DeployRemote, $DeployRepo)
}
Push-Location $DeployRepo
try {
    Invoke-GitRemote @("fetch", "-q", "origin", "main")
    & $Git reset -q --hard origin/main
} finally { Pop-Location }

robocopy $outDir $DeployRepo /MIR /XD .git /XF .nojekyll /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "결과물 복사 실패 (robocopy $LASTEXITCODE)" }
New-Item -ItemType File -Force (Join-Path $DeployRepo ".nojekyll") | Out-Null

Push-Location $DeployRepo
try {
    & $Git add -A
    & $Git commit -q -m "WebGL build $sha ($(Get-Date -Format 'yyyy-MM-dd HH:mm'))"
    if ($LASTEXITCODE -ne 0) { Step "바뀐 파일이 없어 커밋을 건너뜁니다." }
    Invoke-GitRemote @("push", "-q", "origin", "main")
} finally { Pop-Location }

Step "배포 완료 ($sha). Pages 반영까지 1~2분 걸릴 수 있습니다."
if ($serverUrl) {
    Step "고정 링크: $($PagesUrl)?server=$serverUrl"
    Step "바로 확인: $($PagesUrl)?v=$sha&server=$serverUrl"
} else {
    Step "고정 링크: $PagesUrl (터널 주소가 없어 ?server=를 붙이지 않았습니다. -Tunnel로 넘기세요)"
    Step "바로 확인: $($PagesUrl)?v=$sha"
}
