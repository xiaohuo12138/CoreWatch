$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# 源码包只收录明确允许的目录；历史原图、个人配置和构建缓存始终不打包。
$versionSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'src/AssemblyInfo.cs') -Raw
$versionMatch = [regex]::Match($versionSource, 'AssemblyVersion\("(\d+\.\d+\.\d+)\.\d+"\)')
if (-not $versionMatch.Success) {
    throw '无法从 AssemblyInfo.cs 读取版本号。'
}
$rootFiles = @('AGENTS.md', 'README.md', 'HANDOFF.md', '使用说明.md', '.gitignore',
    'app.manifest', 'build.ps1', 'test.ps1', 'package.ps1')
$packageFiles = @($rootFiles | ForEach-Object { Get-Item -LiteralPath (Join-Path $PSScriptRoot $_) })
foreach ($directory in @('src', 'tests', 'assets', 'tools', 'docs')) {
    $packageFiles += @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $directory) -Recurse -File)
}
$outputDirectory = Join-Path $PSScriptRoot 'outputs'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$archivePath = Join-Path $outputDirectory ('CoreWatch-source-' + $versionMatch.Groups[1].Value + '.zip')
$archiveStream = [System.IO.File]::Open($archivePath, [System.IO.FileMode]::Create)
$archive = $null
try {
    $archive = New-Object System.IO.Compression.ZipArchive($archiveStream, [System.IO.Compression.ZipArchiveMode]::Create)
    foreach ($file in ($packageFiles | Sort-Object FullName)) {
        $relativePath = $file.FullName.Substring($PSScriptRoot.Length + 1).Replace('\', '/')
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $file.FullName, ('CoreWatch/' + $relativePath),
            [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    if ($null -ne $archive) {
        $archive.Dispose()
    }
    $archiveStream.Dispose()
}
Write-Output "已生成源码包：$archivePath"
