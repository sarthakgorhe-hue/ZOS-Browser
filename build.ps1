param([switch]$Test,[switch]$Screenshots)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $framework 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires Windows x64 with .NET Framework 4.8 and the Framework C# compiler.' }
    $options = @('/nologo','/optimize+','/platform:anycpu','/codepage:65001','/warn:4')
    foreach ($assembly in 'WindowsBase','PresentationFramework','PresentationCore') {
        $options += "/reference:$framework\WPF\$assembly.dll"
    }
    $options += @('/reference:System.Xaml.dll','/reference:System.Web.Extensions.dll','/reference:System.Net.Http.dll')
    foreach ($file in Get-ChildItem -Path .\src\*.xaml) { $options += "/resource:$($file.FullName),$($file.Name)" }
    foreach ($file in Get-ChildItem -Path .\src\*.cs) { $options += $file.FullName }
    & $compiler /target:winexe /out:ZOS-Browser.exe @options
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Test -or $Screenshots) {
        & $compiler /target:exe /main:ZosBrowser.Tests /out:tests\Check.exe @options tests\Tests.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        if ($Screenshots) { & .\tests\Check.exe --images } else { & .\tests\Check.exe }
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
} finally { Pop-Location }
