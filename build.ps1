param([switch]$TestBuild)
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$src=Join-Path $PSScriptRoot 'src'
$refs=@('System.dll','System.Core.dll','System.Xml.dll','System.Xaml.dll','System.Drawing.dll','System.Windows.Forms.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll')
$references=foreach ($file in $refs) { '/reference:'+(Join-Path $fx $file) }
$dest=Join-Path $PSScriptRoot (([char]0x9752).ToString()+[char]0x821f+[char]0x6e05+[char]0x7406+' 2.exe')
$kind=@('/target:winexe')
if($TestBuild){
    $kind=@('/target:exe','/define:TESTING')
    $dest=Join-Path $PSScriptRoot 'tests\Check.exe'
}
$files=@(Get-ChildItem -LiteralPath $src -Filter '*.cs' | ForEach-Object {$_.FullName})
if($TestBuild){$files+=Join-Path $PSScriptRoot 'tests\Check.cs'}
& "$fx\csc.exe" /nologo /optimize+ /utf8output /codepage:65001 /platform:x64 @kind @references "/win32icon:$src\app.ico" "/win32manifest:$src\app.manifest" "/resource:$src\sea.png,sea.png" "/resource:$src\logo.png,logo.png" "/out:$dest" @files
if($LASTEXITCODE -ne 0){throw "Compilation failed."}
Write-Output $dest
