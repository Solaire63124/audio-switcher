# Builds dist\AudioSwitcher.exe with the Roslyn C# compiler that ships with
# Visual Studio / Build Tools. No NuGet packages or .NET SDK are required.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root
try {
    $candidates = @(
        'C:\Program Files\Microsoft Visual Studio\2026\*\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2026\*\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files\Microsoft Visual Studio\2022\*\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2022\*\MSBuild\Current\Bin\Roslyn\csc.exe',
        'C:\Program Files (x86)\Microsoft Visual Studio\2019\*\MSBuild\Current\Bin\Roslyn\csc.exe'
    )

    $csc = $null
    foreach ($pattern in $candidates) {
        $found = Get-ChildItem $pattern -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($found) { $csc = $found.FullName; break }
    }
    if (-not $csc) {
        $vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
        if (Test-Path $vswhere) {
            $found = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild `
                -find 'MSBuild\**\Bin\Roslyn\csc.exe' 2>$null | Select-Object -First 1
            if ($found -and (Test-Path $found)) { $csc = $found }
        }
    }
    if (-not $csc) {
        throw '未找到 Roslyn 编译器 (csc.exe)。请安装 Visual Studio 2019/2022/2026 生成工具，或修改此脚本中的路径。'
    }

    $refCandidates = @(
        'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.0',
        'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8',
        'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8.1'
    )
    $ref = $null
    foreach ($candidate in $refCandidates) {
        if (Test-Path (Join-Path $candidate 'System.Windows.Forms.dll')) { $ref = $candidate; break }
    }
    if (-not $ref) {
        throw '未找到 .NET Framework 参考程序集（v4.0/v4.8）。'
    }

    # WinRT metadata / facades for BluetoothDevice (Bluetooth reconnect).
    $winmd = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\UnionMetadata' -Recurse -Filter 'Windows.winmd' -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\10\.' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1
    if (-not $winmd) {
        throw '未找到 Windows SDK 的 Windows.winmd（需要 Windows 10/11 SDK）。'
    }

    $msbuildRoot = Split-Path (Split-Path (Split-Path (Split-Path $csc)))
    $facadeCandidates = @(
        (Join-Path $msbuildRoot 'Microsoft\Microsoft.NET.Build.Extensions\net461\lib'),
        (Join-Path $ref 'Facades'),
        'C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades'
    )
    $facadeDir = $facadeCandidates |
        Where-Object {
            (Test-Path (Join-Path $_ 'System.Runtime.dll')) -and
            (Test-Path (Join-Path $_ 'netstandard.dll'))
        } |
        Select-Object -First 1
    if (-not $facadeDir) {
        throw '缺少 WinRT 编译所需的 System.Runtime.dll / netstandard.dll facade。'
    }

    $systemRuntime = Join-Path $facadeDir 'System.Runtime.dll'
    $netstandard = Join-Path $facadeDir 'netstandard.dll'
    $winRuntimeCandidates = @(
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll'),
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\System.Runtime.WindowsRuntime.dll')
    )
    $winRuntime = $winRuntimeCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    foreach ($required in @($systemRuntime, $netstandard, $winRuntime)) {
        if (-not (Test-Path $required)) {
            throw "缺少 WinRT 编译引用: $required"
        }
    }

    New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
    $sources = Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object { $_.FullName }

    $arguments = @(
        '/nologo'
        '/target:winexe'
        '/platform:anycpu'
        '/optimize+'
        '/langversion:7.3'
        '/codepage:65001'
        ('/out:' + (Join-Path $root 'dist\AudioSwitcher.exe'))
        ('/win32icon:' + (Join-Path $root 'assets\app.ico'))
        ('/win32manifest:' + (Join-Path $root 'app.manifest'))
        ('/resource:' + (Join-Path $root 'assets\app.ico') + ',AudioSwitcher.app.ico')
        ('/r:' + (Join-Path $ref 'System.dll'))
        ('/r:' + (Join-Path $ref 'System.Core.dll'))
        ('/r:' + (Join-Path $ref 'System.Drawing.dll'))
        ('/r:' + (Join-Path $ref 'System.Windows.Forms.dll'))
        ('/r:' + (Join-Path $ref 'System.Web.Extensions.dll'))
        ('/r:' + $systemRuntime)
        ('/r:' + $netstandard)
        ('/r:' + $winmd.FullName)
        ('/r:' + $winRuntime)
    ) + $sources

    Write-Host 'Compiling with' $csc
    & $csc $arguments
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败，退出码 $LASTEXITCODE"
    }

    $exe = Get-Item (Join-Path $root 'dist\AudioSwitcher.exe')
    Write-Host ("OK: {0} ({1:N0} bytes)" -f $exe.FullName, $exe.Length)
}
finally {
    Pop-Location
}
