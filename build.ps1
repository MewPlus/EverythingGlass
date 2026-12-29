param(
    [switch]$Test,
    [switch]$Live,
    [switch]$Cold
)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
if (-not [Environment]::Is64BitProcess -or -not (Test-Path -LiteralPath $compiler)) {
    throw '请使用 Windows 11 x64 的 64 位 PowerShell，并确认 .NET Framework 4.8 已安装。'
}
$references = foreach ($name in @(
    'PresentationCore','PresentationFramework','WindowsBase','System.Xaml',
    'System.Windows.Forms','System.Numerics','System.Numerics.Vectors',
    'System.Runtime.WindowsRuntime','System.Runtime.InteropServices.WindowsRuntime','System.Runtime'
)) {
    $file = Join-Path $framework "WPF\$name.dll"
    if (-not (Test-Path -LiteralPath $file)) { $file = Join-Path $framework "$name.dll" }
    "/r:$file"
}
$references += foreach ($name in 'Windows.UI','Windows.Foundation','Windows.Graphics','Windows.System') {
    "/r:$metadata\$name.winmd"
}
Push-Location -LiteralPath $PSScriptRoot
try {
    New-Item -ItemType Directory -Path bin -Force | Out-Null
    $sources = Get-ChildItem -LiteralPath src -Filter '*.cs' -File | Sort-Object Name | ForEach-Object FullName
    $common = @('/nologo','/optimize','/platform:x64','/win32manifest:src\Glass.manifest','/resource:src\Glass.xaml,Glass.xaml')
    & $compiler @common @references /target:winexe /out:bin\EverythingGlass.exe @sources
    if ($LASTEXITCODE -ne 0) { throw '程序编译失败' }
    if ($Test -or $Live -or $Cold) {
        & $compiler @common @references /target:exe /main:GlassTests /out:bin\GlassTests.exe @sources tests\GlassTests.cs
        if ($LASTEXITCODE -ne 0) { throw '测试编译失败' }
        if ($Cold) { & .\bin\GlassTests.exe --cold }
        elseif ($Live) { & .\bin\GlassTests.exe --live }
        else { & .\bin\GlassTests.exe }
        if ($LASTEXITCODE -ne 0) { throw '测试未通过' }
    }
    Get-FileHash -LiteralPath .\bin\EverythingGlass.exe -Algorithm SHA256
} finally {
    Pop-Location
}
