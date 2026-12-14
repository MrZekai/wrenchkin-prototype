param([string]$Blender)
$ErrorActionPreference='Stop'
if (!$Blender) {
    $app=Get-Command blender -ErrorAction SilentlyContinue
    if ($app) { $Blender=$app.Source }
    else {
        $app=Get-ChildItem "$env:ProgramFiles\Blender Foundation\Blender *\blender.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1
        if ($app) { $Blender=$app.FullName }
    }
}
if (!$Blender -or !(Test-Path -LiteralPath $Blender)) { throw 'Blender 4.3+ required. Supply -Blender with its absolute path.' }
& $Blender --background --factory-startup --python-exit-code 1 --python (Join-Path $PSScriptRoot 'studio.py') -- --render
if ($LASTEXITCODE -ne 0) { throw 'Studio export did not finish.' }
