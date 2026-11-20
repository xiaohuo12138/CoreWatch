$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'tools/project.ps1')

# 构建产物只写入当前工程，迁移目录后无需修改绝对路径。
$outputDirectory = Join-Path $PSScriptRoot 'outputs'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$executablePath = Join-Path $outputDirectory 'CoreWatch.exe'
Invoke-CoreWatchCompile -OutputPath $executablePath
Write-Output "已生成：$executablePath"
