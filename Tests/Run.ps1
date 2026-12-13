$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$exe = Join-Path $env:TEMP ("Wrenchkin-" + [guid]::NewGuid() + ".exe")
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:$exe Assets\Contract.cs Tests\ContractTests.cs
if ($LASTEXITCODE) { throw 'Compilation failed' }
& $exe
if ($LASTEXITCODE) { throw 'Test failed' }
Remove-Item -LiteralPath $exe
