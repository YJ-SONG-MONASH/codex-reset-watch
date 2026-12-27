param([switch]$Test)
$ErrorActionPreference='Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
Push-Location -LiteralPath $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'bin'))
    & $compiler /nologo /codepage:65001 /target:exe /out:bin\MakeIcon.exe /reference:System.Drawing.dll MakeIcon.cs Probability.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon builder failed' }
    & '.\bin\MakeIcon.exe' 'bin\Radar.ico'
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed' }
    $common = @('/nologo','/optimize+','/codepage:65001','/nowarn:0649','/platform:x64','/win32manifest:App.manifest',
        '/win32icon:bin\Radar.ico','/resource:Panel.xaml,Panel.xaml',
        "/lib:$framework\WPF",
        '/reference:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll',
        '/resource:bin\High.ico,High.ico','/resource:bin\Medium.ico,Medium.ico',
        '/resource:bin\Low.ico,Low.ico','/resource:bin\Unknown.ico,Unknown.ico',
        'Feed.cs','Panel.cs','Storage.cs','Probability.cs')
    & $compiler /target:winexe /out:bin\CodexResetWatch.exe @common App.cs
    if ($LASTEXITCODE -ne 0) { throw 'Widget build failed' }
    if ($Test) {
        & $compiler /target:exe /out:bin\Checks.exe @common Checks.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
        & '.\bin\Checks.exe'
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
    }
} finally { Pop-Location }
