[CmdletBinding(DefaultParameterSetName = 'Selected')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Selected')]
    [ValidateSet('QuietScenesTests', 'UnifiedSettingsTests', 'QuickToolConfigurationTests',
        'SettingsPersistenceTests', 'BeachAnimationTests', 'EdgeAutoHideTests', 'DynamicIslandTests')]
    [string[]]$Name,
    [Parameter(Mandatory = $true, ParameterSetName = 'All')]
    [switch]$All
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/project.ps1')
if ($All) {
    $Name = @('QuietScenesTests', 'UnifiedSettingsTests', 'QuickToolConfigurationTests',
        'SettingsPersistenceTests', 'BeachAnimationTests', 'EdgeAutoHideTests', 'DynamicIslandTests')
}

# 测试按 EXE 所在目录创建隔离配置，不能使用真实用户 AppData。
$testDirectory = Join-Path $PSScriptRoot 'work/tests'
New-Item -ItemType Directory -Path $testDirectory -Force | Out-Null
foreach ($testName in $Name) {
    $testPath = Join-Path $testDirectory ($testName + '.exe')
    Invoke-CoreWatchCompile -OutputPath $testPath -TestName $testName
    & $testPath
    if ($LASTEXITCODE -ne 0) {
        throw "测试失败：$testName"
    }
}
