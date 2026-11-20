# 构建和测试共用显式资源清单，避免将归档、预览或个人配置嵌入程序。
$script:CoreWatchRoot = Split-Path $PSScriptRoot -Parent
$script:CoreWatchResources = [ordered]@{
    'mascot.ico' = 'CoreWatch.Icon'
    'beach-catgirl.png' = 'CoreWatch.BeachCatgirl'
    'beach-background.png' = 'CoreWatch.BeachBackground'
    'snow-catgirl.png' = 'CoreWatch.SnowCatgirl'
    'snow-background.png' = 'CoreWatch.SnowBackground'
    'garden-catgirl.png' = 'CoreWatch.GardenCatgirl'
    'garden-background.png' = 'CoreWatch.GardenBackground'
    'pond-catgirl.png' = 'CoreWatch.PondCatgirl'
    'pond-background.png' = 'CoreWatch.PondBackground'
    'terrace-catgirl.png' = 'CoreWatch.TerraceCatgirl'
    'terrace-background.png' = 'CoreWatch.TerraceBackground'
    'tool-icons/powershell.png' = 'CoreWatch.Tool.PowerShell'
    'tool-icons/wsl.png' = 'CoreWatch.Tool.Wsl'
    'tool-icons/calculator.png' = 'CoreWatch.Tool.Calculator'
    'tool-icons/settings.png' = 'CoreWatch.Tool.SystemSettings'
    'tool-icons/folder.png' = 'CoreWatch.Tool.Workspace'
    'tool-icons/browser.png' = 'CoreWatch.Tool.Browser'
    'tool-icons/shortcut.png' = 'CoreWatch.Tool.Shortcut'
    'tool-icons/notepad.png' = 'CoreWatch.Tool.Notepad'
    'tool-icons/task-manager.png' = 'CoreWatch.Tool.TaskManager'
    'tool-icons/explorer.png' = 'CoreWatch.Tool.Explorer'
}

function Invoke-CoreWatchCompile {
    <# 使用系统 C# 编译器；指定测试入口时生成控制台测试程序，不经过正式启动入口。 #>
    param(
        [Parameter(Mandatory = $true)]
        [string]$OutputPath,
        [string]$TestName
    )

    $compilerPath = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) {
        throw "找不到系统 C# 编译器：$compilerPath"
    }
    $sourceFiles = @(Get-ChildItem -LiteralPath (Join-Path $script:CoreWatchRoot 'src') -Filter '*.cs' |
        Sort-Object Name | ForEach-Object FullName)
    $manifestPath = Join-Path $script:CoreWatchRoot 'app.manifest'
    $iconPath = Join-Path $script:CoreWatchRoot 'assets/mascot.ico'
    $compilerArguments = @(
        '/nologo', '/platform:x64', '/optimize+', '/utf8output',
        "/out:$OutputPath", "/win32icon:$iconPath", "/win32manifest:$manifestPath",
        '/reference:System.dll', '/reference:System.Core.dll',
        '/reference:System.Drawing.dll', '/reference:System.Windows.Forms.dll',
        '/reference:System.Web.Extensions.dll'
    )
    if ($TestName) {
        $testPath = Join-Path $script:CoreWatchRoot ("tests/$TestName.cs")
        if (-not (Test-Path -LiteralPath $testPath -PathType Leaf)) {
            throw "找不到测试：$TestName"
        }
        $compilerArguments += '/target:exe', "/main:$TestName"
        $sourceFiles += $testPath
    }
    else {
        $compilerArguments += '/target:winexe'
    }
    foreach ($resource in $script:CoreWatchResources.GetEnumerator()) {
        $resourcePath = Join-Path $script:CoreWatchRoot ('assets/' + $resource.Key)
        $compilerArguments += "/resource:$resourcePath,$($resource.Value)"
    }
    & $compilerPath @compilerArguments @sourceFiles
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败：$OutputPath"
    }
}
