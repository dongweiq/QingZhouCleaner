param()
$ErrorActionPreference='Stop'
$binary = & (Join-Path $PSScriptRoot 'build.ps1')
$version = [Reflection.AssemblyName]::GetAssemblyName($binary).Version.ToString(3)
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$archive = Join-Path $dist "QingZhouCleaner-$version-win-x64.zip"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stream = [IO.File]::Create($archive)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true, [Text.Encoding]::UTF8)
    try {
        foreach ($path in @([IO.Path]::GetFileName($binary),'README.md','CHANGELOG.md','LICENSE','docs/REFERENCES.md','docs/demo-large.png','docs/demo-copies.png')) {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $PSScriptRoot $path),$path) | Out-Null
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($archive))" | Set-Content -LiteralPath "$archive.sha256" -Encoding Ascii
Write-Output $archive
