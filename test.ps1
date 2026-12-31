param([string]$Sdk,[string]$Target = (Join-Path $env:TEMP ("VN тест "+[guid]::NewGuid())))
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function Invoke-TestProgram([string]$File,[string]$Arguments) {
    $process=Start-Process -FilePath $File -ArgumentList $Arguments -WindowStyle Hidden -PassThru
    if(!$process.WaitForExit(210000)){throw "Timeout $File"}
    if($process.ExitCode -ne 0){throw "Exit $($process.ExitCode). See $Target.error"}
}
Invoke-TestProgram '.\bin\RinTale-Setup.exe' ('/extract "'+$Target+'-install"')
if((Get-FileHash .\bin\RinTale.exe).Hash -ne (Get-FileHash "$Target-install\RinTale.exe").Hash){throw 'Payload mismatch'}
Invoke-TestProgram '.\bin\RinTale-Setup.exe' ('/verify-update "'+$Target+'-install"')
Write-Output 'Update and rollback checks passed.'
Invoke-TestProgram '.\bin\RinTale.exe' ('--test "'+$Target+'"')
Invoke-TestProgram '.\bin\RinTale.exe' ('--stage-test "'+$Target+'"')
Invoke-TestProgram '.\bin\RinTale.exe' ('--visual-test "'+$Target+'"')
$game=Get-Content -Encoding utf8 -LiteralPath "$Target\PASS.txt"
Write-Output "Editor checks passed. $game"
if($Sdk){
    Copy-Item src/demo-tests.rpy "$game\game\demo-tests.rpy"
    Push-Location $Sdk
    try {
        $python='.\lib\py3-windows-x86_64\python.exe'
        & $python renpy.py $game lint "$game\lint.txt" --error-code
        if($LASTEXITCODE -ne 0 -or !(Test-Path "$game\lint.txt")){throw 'RenPy lint failed'}
        Get-Content "$game\lint.txt" -Encoding UTF8
        & $python renpy.py $game test --nopersist --report-detailed
        if($LASTEXITCODE -ne 0){throw 'RenPy test failed'}
    } finally {Pop-Location}
}

