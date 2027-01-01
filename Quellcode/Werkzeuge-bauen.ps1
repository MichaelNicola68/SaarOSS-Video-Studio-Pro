param([string]$Ziel,[string]$Archiv)
$ErrorActionPreference='Stop'
if(!$Ziel){throw "Zielordner fehlt"}
$exe=Join-Path $Ziel 'Videowerkzeuge.exe'
if(Test-Path -LiteralPath $exe){throw 'Der Zielname ist bereits belegt.'}
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/out:$exe" "$PSScriptRoot\Videowerkzeuge.cs"
if($LASTEXITCODE){throw "Werkzeug-Einrichtung konnte nicht erstellt werden"}
if($Archiv){
    $path=(Resolve-Path -LiteralPath $Archiv).Path
    $proc=Start-Process -FilePath $exe -WorkingDirectory $Ziel -WindowStyle Hidden -ArgumentList '--selbsttest',('"' + $path + '"') -Wait -PassThru 
    if($proc.ExitCode -ne 0){throw "Einrichtungstest fehlgeschlagen ($($proc.ExitCode))"}
    Write-Output 'Werkzeug-Einrichtung, Ablehnung eines Fremdarchivs und Wiederholung OK'
}
