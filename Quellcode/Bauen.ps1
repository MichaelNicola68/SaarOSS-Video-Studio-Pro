param([switch]$Test,[switch]$MSI,[string]$Medien="")
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$target=Join-Path $root ('Build-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $target|Out-Null
function Test-Compilergebnis([string]$Schritt){if($LASTEXITCODE){throw "$Schritt fehlgeschlagen ($LASTEXITCODE)"}}
if($Medien){$Medien=(Resolve-Path -LiteralPath $Medien).Path}
Push-Location $PSScriptRoot
try{
    rustc --edition 2021 --test Rust\studio.rs -o "$target\RustTest.exe"
    Test-Compilergebnis "Rust-Tests bauen"
    & "$target\RustTest.exe"
    Test-Compilergebnis "Rust prüfen"
    Remove-Item -LiteralPath "$target\RustTest.exe"
    rustc --edition 2021 --crate-type cdylib -C opt-level=3 -C strip=symbols Rust\studio.rs -o Rust\SaarOSS.Analysis.dll
    Test-Compilergebnis "Rust-Modul"
    dotnet publish .\src\Studio.csproj -c Release --no-self-contained -o $target
    Test-Compilergebnis "Studio"
    $vorlage=$null
    if(!$Medien){
        $paket=Join-Path $root 'SaarOSS-Video-Studio-Pro-1.0.0-RC4-Community-x64.msi'
        if((Get-FileHash -LiteralPath $paket).Hash -ne (Get-Content -LiteralPath "$paket.sha256").Substring(0,64)){throw "MSI-Prüfsumme ungültig"}
        $vorlage=Join-Path $root ('Medien-'+[guid]::NewGuid().ToString('N').Substring(0,8))
        wix msi decompile -x $vorlage -o "$vorlage.wxs" $paket
        Test-Compilergebnis "Medien aus MSI lesen"
    }
    foreach($line in Get-Content -LiteralPath .\Medien.sha256){
        $sum,$rel=$line -split '  ',2
        if($rel -notmatch '^(Beispiele/|Werkzeuge/)?[^\\/:]+$' -or $rel -match '\.\.'){throw "Ungültiger Medienpfad"}
        $id='F'+[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($rel))).ToLowerInvariant().Substring(0,20)
        $file=if($Medien){Join-Path $Medien $rel}else{Join-Path $vorlage "File\$id"}
        if((Get-FileHash -LiteralPath $file).Hash -ne $sum){throw "Medienprüfung fehlgeschlagen $rel"}
        $to=Join-Path $target $rel
        [IO.Directory]::CreateDirectory((Split-Path -Parent $to))|Out-Null
        Copy-Item -LiteralPath $file -Destination $to
    }
    Get-ChildItem .\Hilfe -File|Copy-Item -Destination $target
    Copy-Item .\Rust\COPYING.txt,.\Rust\COPYRIGHT-library.html -Destination $target
    $csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $sp=Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Filter System.Speech.dll -File -Recurse | Select-Object -First 1
    if(!$sp){throw 'Windows System.Speech fehlt.'}
    & $csc /nologo /target:exe /platform:x64 /optimize+ "/reference:$($sp.FullName)" "/out:$target\SaarOSS-Sprache.exe" .\speech\LocalCaptions.cs
    Test-Compilergebnis "Sprachmodul"
    $rootBuildTool=New-Item -ItemType Directory -Path ($target+"-Einrichtung")
    & "$PSScriptRoot\Werkzeuge-bauen.ps1" -Ziel $rootBuildTool.FullName
    if($MSI){
        python .\Setup.py $target
        Test-Compilergebnis "MSI"
    }
    if($Test){
        dotnet run --project .\tests\Tests.csproj -c Release -- --routing251
        Test-Compilergebnis "Encoderauswahl"
        foreach($switch in '--guided','--battle4','--smart','--studio30','--studio27','--rc1'){
            $proc=Start-Process -FilePath "$target\SaarOSS-Video-Studio.exe" -WindowStyle Hidden -WorkingDirectory $target -ArgumentList '--test',$switch -Wait -PassThru
            if($proc.ExitCode){throw "Test $switch fehlgeschlagen. Fehler.txt im Build-Ordner prüfen."}
        }
    }
    Write-Output "Geprüft $target"
}finally{Pop-Location}
