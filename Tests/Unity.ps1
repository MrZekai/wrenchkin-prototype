param([Parameter(Mandatory=$true)][string]$Editor,[switch]$Build)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$logs=Join-Path $root 'Builds'
New-Item -ItemType Directory -Force -Path $logs | Out-Null
function Invoke-WrenchEditor([string]$stage,[string]$options) {
    $log=Join-Path $logs "$stage.log"
    $arguments="-batchmode -projectPath `"$root`" -logFile `"$log`" $options"
    $job=Start-Process -FilePath $Editor -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if($job.ExitCode -ne 0) { throw "$stage failed. See $log" }
}
Invoke-WrenchEditor 'prepare' '-quit -executeMethod WrenchBuild.Prepare'
$xml=Join-Path $logs ("tests-"+[guid]::NewGuid()+".xml")
Invoke-WrenchEditor 'play' "-runTests -testPlatform PlayMode -testResults `"$xml`""
[xml]$result=Get-Content $xml -Raw
if($result.'test-run'.result -ne 'Passed' -or [int]$result.'test-run'.passed -lt 3) { throw "Check $xml" }
if($Build) {
    Invoke-WrenchEditor 'android' '-quit -buildTarget Android -executeMethod WrenchBuild.Android'
    if(!(Test-Path (Join-Path $logs 'Wrenchkin.apk'))) { throw 'APK absent' }
}
