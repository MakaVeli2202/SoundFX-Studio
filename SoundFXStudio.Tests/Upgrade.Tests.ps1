# Run the production post-exit helper with a fake setup process and registry.
$ErrorActionPreference = 'Stop'
function Start-Process {
    param($FilePath, [switch]$PassThru, $ArgumentList)
    $proc = [pscustomobject]@{ ExitCode = $code }
    $proc | Add-Member ScriptMethod WaitForExit { param($ms) $finished }
    return $proc
}
function Get-ItemProperty { param($LiteralPath) @{ DisplayVersion = $registered } }
function Get-Process { param($Id,$ErrorAction) return $null }
function Test-Path { param($Path) return $true }
$original = $env:GITHUB_ACTIONS
try {
    $env:GITHUB_ACTIONS = 'true'
    $parentId = 123
    $target = '1.0.11'
    foreach ($case in 'old','timeout','failed','digest','size','success') {
        $setup = [IO.Path]::GetTempFileName()
        [IO.File]::WriteAllText($setup,'fixture')
        $hash = (Get-FileHash $setup).Hash
        $size = (Get-Item $setup).Length
        if ($case -eq 'digest') { $hash = 'bad' }
        if ($case -eq 'size') { $size++ }
        $registered = if ($case -eq 'old') { '1.0.10' } else { $target }
        $finished = $case -ne 'timeout'
        $code = if ($case -eq 'failed') { 5 } else { 0 }
        $passed = $true
        try { & "$PSScriptRoot/../SoundFXStudio/Upgrade.ps1" }
        catch { $passed = $false; Write-Host "$case $($_.Exception.Message)" }
        if ($passed -ne ($case -eq 'success') -or [IO.File]::Exists($setup)) { throw "Unexpected result for $case" }
    }
} finally { $env:GITHUB_ACTIONS = $original }
