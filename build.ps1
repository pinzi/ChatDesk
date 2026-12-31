$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    /main:ClaudeBackup.Desktop /out:ChatDesk.exe /resource:ChatDesk.xaml,ChatDesk.xaml `
    /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /r:System.Xaml.dll `
    "/r:$framework\WPF\WindowsBase.dll" "/r:$framework\WPF\PresentationCore.dll" `
    "/r:$framework\WPF\PresentationFramework.dll" ClaudeBackup.cs Conversations.cs ChatDesk.cs
if ($LASTEXITCODE) { throw "Build failed ($LASTEXITCODE)" }
