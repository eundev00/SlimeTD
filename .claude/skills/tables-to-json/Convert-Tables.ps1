# 데이터 저장소 CSV(Sheets)를 클라이언트 테이블 JSON(Assets/TableDatas)으로 옮긴다. Windows PowerShell 5.1에서 실행한다.
# 사용: powershell -NoProfile -File Convert-Tables.ps1 [-DataRoot C:\Projects\SlimeTD-Data] [-OutDir C:\Projects\SlimeTD\Assets\TableDatas]
param(
    [string]$DataRoot = 'C:\Projects\SlimeTD-Data',
    [string]$OutDir = (Join-Path $PSScriptRoot '..\..\..\Assets\TableDatas')
)

$ErrorActionPreference = 'Stop'
$sheets = Join-Path $DataRoot 'Sheets'
$OutDir = [IO.Path]::GetFullPath($OutDir)

# Common.json에 들어가는 테이블 (순서대로). 스테이지·웨이브는 파일이 따로다
$commonTables = 'Towers', 'Grades', 'LevelUpCosts', 'TowerProjectiles', 'Skills', 'SkillEffects', 'Slimes', 'StageRewards',
    'Items', 'NewAccount', 'HunterCardGachaPacks', 'HunterCardGachaSettings', 'GameConstants'

# 0/1을 true/false로 쓰는 열
$boolColumns = @{
    'Towers'       = 'enabled', 'startUnlocked', 'inGacha'
    'Slimes'       = 'instantGameOver'
    'Skills'       = 'projectile'
    'SingleStages' = 'enabled'
    'CoopStages'   = 'enabled'
}

# 숫자처럼 보여도 글자 그대로 두는 열 (SkillEffects value의 %, key-value 테이블)
$textColumns = @{
    'SkillEffects'            = 'value'
    'GameConstants'           = 'value'
    'HunterCardGachaSettings' = 'value'
}

$invariant = [Globalization.CultureInfo]::InvariantCulture
$utf8 = New-Object Text.UTF8Encoding $false
$report = New-Object System.Collections.ArrayList

function Read-Rows([string]$table, [string]$path) {
    $bools = $boolColumns[$table]
    $texts = $textColumns[$table]
    $rows = New-Object System.Collections.ArrayList

    foreach ($record in (Import-Csv -Path $path -Encoding UTF8)) {
        $row = [ordered]@{}
        foreach ($property in $record.PSObject.Properties) {
            $name = $property.Name
            $text = if ($property.Value -eq $null) { '' } else { $property.Value.Trim() }
            if ($text -eq '') { continue }

            if ($bools -contains $name) {
                if ($text -ne '0' -and $text -ne '1') { throw "$table [$name] 0/1이 아닙니다: '$text'" }
                $row[$name] = $text -eq '1'
                continue
            }

            if ($texts -contains $name) {
                $row[$name] = $text
                continue
            }

            $int = 0L
            $double = 0.0
            if ([long]::TryParse($text, [Globalization.NumberStyles]::AllowLeadingSign, $invariant, [ref]$int)) {
                $row[$name] = $int
            }
            elseif ([double]::TryParse($text, [Globalization.NumberStyles]::Float, $invariant, [ref]$double)) {
                $row[$name] = $double
            }
            else {
                $row[$name] = $text
            }
        }
        [void]$rows.Add($row)
    }

    [void]$report.Add(('{0,-28} {1,4}행' -f $table, $rows.Count))
    return , $rows.ToArray()
}

function Write-Json([string]$file, $tables) {
    $json = ConvertTo-Json -InputObject $tables -Depth 6
    $path = Join-Path $OutDir "$file.json"
    [IO.File]::WriteAllText($path, $json, $utf8)
}

function Read-Table([string]$table) {
    $path = Join-Path $sheets "$table.csv"
    if (-not (Test-Path $path)) { throw "시트가 없습니다: $path" }
    return , (Read-Rows $table $path)
}

if (-not (Test-Path $OutDir)) { throw "출력 폴더가 없습니다: $OutDir" }

$common = [ordered]@{}
foreach ($table in $commonTables) { $common[$table] = Read-Table $table }
Write-Json 'Common' $common

# 스테이지 파일과 그 스테이지들의 웨이브 파일. 웨이브 시트는 Waves/<codeName>.csv
$written = @{}
foreach ($mode in 'Single', 'Coop') {
    $table = "${mode}Stages"
    $stages = Read-Table $table
    Write-Json $table ([ordered]@{ $table = $stages })
    $written["$table.json"] = $true

    foreach ($stage in $stages) {
        $code = $stage['codeName']
        $wavePath = Join-Path $sheets "Waves\$code.csv"
        if (-not (Test-Path $wavePath)) { throw "$table $code 웨이브 시트가 없습니다: $wavePath" }

        $file = "${mode}Waves_$code"
        Write-Json $file ([ordered]@{ 'Waves' = (Read-Rows "Waves/$code" $wavePath) })
        $written["$file.json"] = $true
    }
}
$written['Common.json'] = $true

# 시트에서 사라진 스테이지의 웨이브 파일은 지운다 (meta도 같이)
foreach ($old in Get-ChildItem $OutDir -Filter '*Waves_*.json') {
    if (-not $written.ContainsKey($old.Name)) {
        Remove-Item $old.FullName
        if (Test-Path "$($old.FullName).meta") { Remove-Item "$($old.FullName).meta" }
        [void]$report.Add("삭제: $($old.Name)")
    }
}

$report
