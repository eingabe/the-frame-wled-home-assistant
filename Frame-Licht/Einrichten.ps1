# Windows PowerShell 5.1 / PowerShell 7
[CmdletBinding()]
param(
    [string]$Profil = '',
    [string]$Studio = 'C:\tizen-studio',
    [string]$Fernseher = '192.0.2.10',
    [switch]$Installieren,
    [switch]$AufnahmeGestoppt
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$pakete = Join-Path $PSScriptRoot 'Pakete'
$dienst = Join-Path $pakete 'org.frame.ambilight-0.3.2.tpk'
$menue = Join-Path $pakete 'FrameLicht-0.3.1-unsigned.wgt'

function Read-PaketText([string]$Datei,[string]$Name) {
    $z = [IO.Compression.ZipFile]::OpenRead($Datei)
    try {
        $eintrag=$z.GetEntry($Name)
        if (!$eintrag) { throw "$Name fehlt in $Datei" }
        $leser = New-Object IO.StreamReader($eintrag.Open())
        try { $leser.ReadToEnd() } finally { $leser.Dispose() }
    } finally { $z.Dispose() }
}
function Get-AutorZertifikat([string]$Datei) {
    [xml]$sig=Read-PaketText $Datei 'author-signature.xml'
    $zertifikat=$sig.SelectSingleNode("//*[local-name()='X509Certificate']")
    if (!$zertifikat) { throw "Kein Autorenzertifikat in $Datei" }
    return ($zertifikat.InnerText -replace '\s','')
}
function Invoke-Studio([string]$Befehl,[string[]]$Parameter) {
    $log = & $Befehl @Parameter 2>&1
    $log | Out-Host
    if ($LASTEXITCODE -ne 0 -or ($log -match '^\s*(Error:|Failed to |[Ee]rror occurred)')) {
        throw ("Fehler bei " + $Parameter[0] + ". Bitte Ausgabe prüfen.")
    }
}

[xml]$manifest=Read-PaketText $dienst 'tizen-manifest.xml'
[xml]$widget=Read-PaketText $menue 'config.xml'
$settings=Read-PaketText $dienst 'res/config.json' | ConvertFrom-Json
if ($manifest.manifest.package -ne 'org.frame.ambilight' -or $manifest.manifest.'api-version' -ne '6.0' -or
    $widget.widget.application.id -ne 'framelt001.settings' -or $widget.widget.application.required_version -ne '6.0') { throw 'Falsche Pakete oder Version.' }
if ($settings.outputEnabled -or $settings.mqttEnabled -or $settings.mqttPassword) { throw 'Unerwartete private oder aktive Grundkonfiguration.' }
Write-Host "Pakete geprüft. Tizen 6.0, WLED $($settings.wledIp), $($settings.ledCount) LEDs, MQTT $($settings.mqttHost)."
if (!$Profil) {
    if ($Installieren) { throw 'Bitte -Profil angeben.' }
    Write-Host 'Nur lokale Prüfung. Ohne -Profil wird nichts signiert oder installiert.'
    return
}
if ($Profil -notmatch '^[\p{L}\d _.-]+$') { throw 'Einfachen Profilnamen verwenden.' }
if ($Fernseher -notmatch '^(\d{1,3}\.){3}\d{1,3}$' -or !([ipaddress]::TryParse($Fernseher,[ref]$null))) { throw 'TV-IP prüfen.' }
if ($Installieren -and !$AufnahmeGestoppt) { throw 'Vor einem Update Ambilight deaktivieren und Quelle „Aus“ abwarten. Bei Erstinstallation oder nach dem Stoppen -AufnahmeGestoppt angeben.' }
$cli=Join-Path $Studio 'tools\ide\bin\tizen.bat'
$sdb=Join-Path $Studio 'tools\sdb.exe'
if (!(Test-Path -LiteralPath $cli)) {throw "Tizen CLI fehlt. Pfad mit -Studio anpassen. Gesucht wurde $cli"}
$ziel=Join-Path $PSScriptRoot ('Signiert-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $ziel | Out-Null
$serviceDatei=Join-Path $ziel (Split-Path -Leaf $dienst)
Copy-Item -LiteralPath $dienst -Destination $serviceDatei
$wgtQuelle=Join-Path $ziel 'FrameLicht'
[IO.Compression.ZipFile]::ExtractToDirectory($menue,$wgtQuelle)
Push-Location -LiteralPath $ziel
try {
    Invoke-Studio $cli @('package','-t','tpk','-s',$Profil,'--',$serviceDatei)
    Invoke-Studio $cli @('package','-t','wgt','-s',$Profil,'-o',$ziel,'--',$wgtQuelle)
    $kandidaten=@(Get-ChildItem -LiteralPath $ziel -Filter '*.wgt' -File)
    if ($kandidaten.Count -ne 1) { throw 'Signierte Web-App nicht eindeutig gefunden.' }
    $wgt=$kandidaten[0].FullName
    $autor=Get-AutorZertifikat $serviceDatei
    if ($autor -eq (Get-AutorZertifikat $dienst) -or $autor -ne (Get-AutorZertifikat $wgt)) {
        throw 'Signaturen stimmen nicht überein oder der Dienst hat noch die SDK-Signatur.'
    }
    foreach ($f in @($serviceDatei,$wgt)) { $null = Read-PaketText $f 'signature1.xml' }
    Write-Host "Beide Pakete mit demselben Autor signiert. Ordner $ziel"
    if (!$Installieren) { return }
    Invoke-Studio $sdb @('connect',$Fernseher)
    $kennung = $Fernseher + ':26101'
    $liste = & $sdb devices
    if (!($liste -match ('^\s*'+[regex]::Escape($kennung)+'\s+device\s+'))) { throw "Kein autorisiertes Gerät $kennung im Device Manager." }
    foreach ($f in @($serviceDatei,$wgt)) {
        Invoke-Studio $cli @('install','-s',$kennung,'-n',(Split-Path -Leaf $f),'--',$ziel)
    }
    Write-Host 'Jetzt „Frame Licht“ auf dem Fernseher öffnen und zunächst WLED prüfen.'
} finally { Pop-Location }
