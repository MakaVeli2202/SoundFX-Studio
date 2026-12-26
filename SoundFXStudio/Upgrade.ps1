$ErrorActionPreference = 'Stop'
try {
    $parent = Get-Process -Id $parentId -ErrorAction SilentlyContinue
    if ($parent -and !$parent.WaitForExit(60000)) { throw 'SoundFX did not exit.' }
    $lock = [IO.File]::OpenRead($setup)
    try {
        if ($lock.Length -ne $size -or (Get-FileHash -LiteralPath $setup).Hash -ne $hash) { throw 'Installer verification failed.' }
        $key = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{A2B3C4D5-E6F7-4812-9ABC-DEF012345678}_is1'
        $scope = '/ALLUSERS'
        $reg = "HKLM:\$key"
        if (!(Test-Path $reg) -and (Test-Path "HKCU:\$key")) {
            $scope = '/CURRENTUSER'
            $reg = "HKCU:\$key"
        }
        $p = Start-Process -FilePath $setup -PassThru -ArgumentList $scope,'/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/NOCLOSEAPPLICATIONS','/TASKS='
        if (!$p.WaitForExit(300000)) { throw 'Setup timed out. Check installed version before retrying.' }
        if ($p.ExitCode -ne 0) { throw "Setup exited with code $($p.ExitCode)." }
        if ((Get-ItemProperty -LiteralPath $reg).DisplayVersion -cne $target) { throw "Could not confirm version $target." }
    } finally { $lock.Dispose() }
} catch {
    if ($env:GITHUB_ACTIONS -eq 'true') { throw }
    Add-Type -AssemblyName PresentationFramework
    [System.Windows.MessageBox]::Show("Update failed. $($_.Exception.Message) Reopen SoundFX and retry.", 'SoundFX Studio')
    exit 1
} finally {
    Remove-Item -LiteralPath $setup -Force -ErrorAction SilentlyContinue
}
