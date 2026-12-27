# Compiles HiddenDesktop.cs when it changed, then runs it. Usage: hd.ps1 [-Desk name] [-Out folder] <commands...>
[CmdletBinding(PositionalBinding = $false)] # or the first command would be taken as -Desk
param(
    [string]$Desk = 'ClaudeQA',
    [string]$Out = (Join-Path $env:TEMP "hidden-desktop\$Desk"),
    [Parameter(ValueFromRemainingArguments)][string[]]$Commands
)
$ErrorActionPreference = 'Stop'
if ($Desk -notmatch '^[A-Za-z0-9_-]+$' -or $Desk -in 'Default', 'Winlogon') { throw "Bad desktop name '$Desk'" }

$src = Join-Path $PSScriptRoot 'HiddenDesktop.cs'
$bin = Join-Path $env:TEMP 'hidden-desktop\bin'
$exe = Join-Path $bin "hd-$((Get-FileHash $src).Hash.Substring(0, 12)).exe"
if (-not (Test-Path $exe)) {
    New-Item -ItemType Directory -Force $bin | Out-Null
    $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $log = & "$fw\csc.exe" /nologo "/out:$exe" "/r:$fw\WPF\UIAutomationClient.dll" "/r:$fw\WPF\UIAutomationTypes.dll" "/r:$fw\WPF\WindowsBase.dll" /r:System.Drawing.dll /r:System.Core.dll $src
    if ($LASTEXITCODE) { throw "Compile failed:`n$($log -join "`n")" }
}
& $exe $Desk $Out @Commands
exit $LASTEXITCODE
