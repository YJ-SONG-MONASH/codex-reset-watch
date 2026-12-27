$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    & .\build.ps1 -Test
    $output = Join-Path $PSScriptRoot 'dist'
    [void][IO.Directory]::CreateDirectory($output)
    $archive = Join-Path $output 'CodexResetWatch-win-x64.zip'
    $files = @('bin\CodexResetWatch.exe', 'LICENSE', 'docs\Quickstart.txt')
    Compress-Archive -LiteralPath $files -DestinationPath $archive -Force

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $bundle = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $names = $files | ForEach-Object { [IO.Path]::GetFileName($_) }
        if (Compare-Object $names $bundle.Entries.FullName) { throw 'Unexpected archive contents' }
        foreach ($file in $files) {
            $entry = $bundle.GetEntry([IO.Path]::GetFileName($file))
            $stream = $entry.Open()
            try {
                if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
                    throw "File mismatch in archive, check $file"
                }
            } finally { $stream.Dispose() }
        }
    } finally { $bundle.Dispose() }
    $digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    $line = "$digest  $([IO.Path]::GetFileName($archive))"
    Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Value $line -Encoding Ascii
    Write-Output $line
} finally { Pop-Location }
