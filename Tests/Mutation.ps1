# Compile isolated damaged copies. Only a failed assertion counts as a killed mutant.
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$code=[IO.File]::ReadAllText((Join-Path $root 'Assets/Contract.cs'))
$checks=[IO.File]::ReadAllText((Join-Path $root 'Tests/ContractTests.cs'))
$checks=$checks.Replace('static void Main()', 'static int Main(){try{Run();return 0;}catch(Exception e){Console.WriteLine(e.Message);return e.Message.StartsWith("Check ")?23:24;}} static void Run()')
$cases=@(
    @('free purchase','credits-=Price(slot)','credits-=0'),
    @('early unlock','MissionCompleted(mission-1)','true'),
    @('no load','State = Phase.Loaded;','State = Phase.Outbound;'),
    @('double credits','build.credits += Reward','build.credits += 2*Reward'),
    @('no reserve limit','UsedReserve=true','UsedReserve=false'),
    @('unlocked reactor','Fuses==3','Fuses>=0'),
    @('wrong cargo','mission==2?86:54','mission==2?54:54'),
    @('bonus removed','Reward+=60','Reward+=0'),
    @('erase best medal','Stars>build.Best(mission)','Stars>=0'),
    @('no energy failure','Energy <= 0','Energy < 0')
)
$temp=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('WrenchMutants-'+[guid]::NewGuid()))
$test=Join-Path $temp.FullName 'Check.cs'
$copy=Join-Path $temp.FullName 'Contract.cs'
$out=Join-Path $temp.FullName 'Test.exe'
[IO.File]::WriteAllText($test,$checks)
$killed=0
try {
    foreach($case in $cases){
        if(!$code.Contains($case[1])){throw "Replacement missing $($case[0])"}
        [IO.File]::WriteAllText($copy,$code.Replace($case[1],$case[2]))
        & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:$out $copy $test
        if($LASTEXITCODE){throw 'Compilation failed'}
        $result=& $out
        if($LASTEXITCODE -eq 23){$killed++; "Caught $($case[0]) $result"}
        elseif($LASTEXITCODE -eq 0){"SURVIVED $($case[0])"}
        else {throw "Unexpected exit $result"}
    }
    "$killed / $($cases.Count) caught"
    if($killed -ne $cases.Count){throw 'Surviving mutations'}
} finally {
    foreach($file in @($test,$copy,$out)){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}}
    Remove-Item -LiteralPath $temp.FullName
}
