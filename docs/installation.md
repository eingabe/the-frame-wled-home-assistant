# Installation auf dem LS03A

[Zur Übersicht](../README.md) · [Home Assistant einrichten](bedienung.md) · [Tests](tests.md)

Die folgenden Schritte beschreiben den getesteten Aufbau mit einem Samsung GQ65LS03AAUXZG und Tizen 6.0. Andere Modelle können abweichende Berechtigungen und Bildschnittstellen haben. Stelle bei einem Update die LED-Ausgabe zuerst aus und bewahre das bisherige Autorenprofil sicher auf.

## 1. Geräte vorbereiten

- WLED mit der tatsächlichen LED-Anzahl einrichten. Für den Beispielstreifen sind es 270 LEDs und **Skip first LEDs = 0**. Den [UDP-Echtzeitempfang](https://kno.wled.ge/interfaces/udp-realtime/) auf Port 21324 zulassen.
- Einen MQTT-Broker bereitstellen und in Home Assistant die [MQTT-Integration](https://www.home-assistant.io/integrations/mqtt/) mit Discovery aktivieren. Für die Fernbedienung den TV über [Samsung Smart TV](https://www.home-assistant.io/integrations/samsungtv/) koppeln.
- Feste DHCP-Zuordnungen für TV, WLED und Broker erleichtern die Einrichtung. Die Adressen `192.0.2.10`, `192.0.2.20` und `192.0.2.30` in diesem Projekt sind Dokumentationsbeispiele.
- Am TV **Apps** öffnen und die Ziffern **12345** eingeben. Im Developer Mode die LAN-Adresse des **Entwicklungs-PCs** als Host eintragen und den Fernseher neu starten. [Samsung-Anleitung zur Geräteverbindung](https://developer.samsung.com/smarttv/develop/getting-started/using-sdk/tv-device.html)

## 2. Bauen

Python 3.10 oder neuer, .NET SDK 10 und beim ersten Build Zugang zu NuGet werden benötigt. Alle Befehle beginnen im Stammordner des Repositorys. Der Testlauf schreibt nach `.local/example/`.

```shell
python build.py --example
```

Für den Gerätebuild die eigenen IPv4-Adressen angeben. Das folgende PowerShell-Beispiel fragt sie nacheinander ab.

```powershell
$tv = Read-Host "IP des Fernsehers"
$wled = Read-Host "IP von WLED"
$mqtt = Read-Host "IP des MQTT-Brokers"
python build.py --tv $tv --wled $wled --mqtt $mqtt
```

Das Skript verwendet eine temporäre Kopie. Es setzt dort die drei Adressen ein, prüft die mitgelieferte ARM-Bibliothek, erzeugt lokale Schlüssel und kontrolliert die vier Archive. Die bearbeitbaren Quelldateien bleiben unverändert. Persönliche MQTT-Zugangsdaten werden erst am TV eingegeben.

| Ergebnis unter `.local/build/` | TV-App-ID |
|---|---|
| `Frame-Licht/Pakete/org.frame.ambilight-0.3.2.tpk` | `org.frame.ambilight` |
| `Frame-Licht/Pakete/FrameLicht-0.3.1-unsigned.wgt` | `framelt001.settings` |
| `Frame-Control/Pakete/org.frame.control-1.0.2.tpk` | `org.frame.control` |
| `Frame-Control/Pakete/FrameControl-1.0.0.wgt` | `framectl01.settings` |

`.local/build/HomeAssistant/` enthält das Dashboard mit der passenden TV-Adresse. Das Windows-Werkzeug für WLED liegt unter `.local/build/Frame-Licht/`. Bei einem neuen Build werden die lokalen Vorlagen dieses Ausgabeordners erneut geschrieben. Eigene Anpassungen an der HA-Konfiguration separat aufbewahren.

## 3. Signieren und installieren

Eine TPK enthält den .NET-Dienst, eine WGT das sichtbare TV-Menü. Die TPK trägt zunächst eine SDK-Signatur, die WGT ist unsigniert. Für die Installation auf dem echten Frame wurde [Apps2Samsung](https://github.com/Apps2Samsung/Apps2Samsung) mit Samsung-Partnerprofil verwendet. Die beiden Pakete einer App benötigen denselben Autor für den vertrauenswürdigen Nachrichtenaustausch. Das Verteilerzertifikat muss den TV abdecken. [Samsung-Zertifikate](https://developer.samsung.com/smarttv/develop/getting-started/setting-up-sdk/creating-certificates.html)

Das Beispiel setzt ein eingerichtetes Apps2Samsung-Profil mit den erforderlichen Rechten und die CLI im Suchpfad voraus. `$tv` stammt aus dem vorherigen Schritt. Als PC-Adresse dieselbe IP wie im Developer Mode eintragen. Das Zertifikatsprofil außerhalb des Repositorys verwalten. Die Anmeldung und Einrichtung des Profils werden über Apps2Samsung durchgeführt.

```powershell
$pc = Read-Host "IP des Entwicklungs-PCs"
$device = @("--tv", $tv, "--local-ip", $pc)
$packages = @(
  ".local/build/Frame-Licht/Pakete/org.frame.ambilight-0.3.2.tpk",
  ".local/build/Frame-Licht/Pakete/FrameLicht-0.3.1-unsigned.wgt",
  ".local/build/Frame-Control/Pakete/org.frame.control-1.0.2.tpk",
  ".local/build/Frame-Control/Pakete/FrameControl-1.0.0.wgt"
)
foreach ($package in $packages) {
  apps2samsung-cli install $package @device --samsung-cert --partner
  if ($LASTEXITCODE -ne 0) { throw "Installation fehlgeschlagen bei $package" }
}
apps2samsung-cli installed @device
```

Wer nur Ambilight benötigt, installiert das erste Paketpaar. Der alternative Helfer `Frame-Licht/Einrichten.ps1` im Build-Ordner prüft ohne Parameter lokal die beiden Lichtpakete. Sein optionaler Tizen-Studio-Installationsweg ist am Referenzfernseher nicht erprobt.

## 4. Erststart

1. **Frame Licht** am TV öffnen. WLED prüfen, die Seiten von vorne eintragen und speichern. Die Anzahl muss mit WLED übereinstimmen.
2. Unter **Home Assistant / MQTT** Broker, Port und Zugangsdaten eintragen und MQTT aktivieren. Client-ID und Basistopic für das Licht lauten `frame_licht_65`. Discovery-Präfix ist `homeassistant`.
3. **Frame Control** öffnen, **MQTT einrichten** wählen und die Brokerdaten auch hier eintragen. **MQTT** und **Fernbedienung** aktivieren. Für diese App lautet die eigene Client-ID samt Basistopic `frame_control_65`.
4. [Die Automation und das Dashboard einrichten](bedienung.md#home-assistant). Danach **Verbindung prüfen** und mit **Zurück** das TV-Menü schließen.
5. Ambilight bewusst über Home Assistant einschalten. **LED 0 und Richtung** zeigt die erste LED weiß, die fünf folgenden grün und die letzte rot. Danach **LED-Seiten prüfen**. Bei abweichendem Verlauf zuerst Bezugsecke, Laufrichtung und Versatz kontrollieren.

## Wiederherstellung und Sicherheit

- Beide Dienste sind für den automatischen Start registriert. Antwortet ein Dienst nach einem Neustart nicht, das zugehörige TV-Menü einmal öffnen. Bei versehentlichem Löschen nur die fehlenden Pakete mit demselben Autorenprofil nachinstallieren. Das Löschen eines Dienstes kann seine lokalen Einstellungen entfernen.
- Die Web-Einrichtung auf Port 8799 ist für zehn Minuten passwortlos erreichbar. Der Zugriff auf das lokale Netzwerk muss entsprechend eingeschränkt sein. Keine Portweiterleitung einrichten. Bei Verwendung von Port 1883 ohne TLS läuft MQTT unverschlüsselt. Den Brokerzugang und die Schreibrechte für die verwendeten Topics begrenzen.
- Die Konfigurations-API zeigt das gespeicherte MQTT-Passwort nicht an. Beim Speichern am gleichen Broker bleibt ein leeres Passwortfeld unverändert. Nach einem Brokerwechsel das Passwort erneut eingeben.
- Zertifikate, Diagnoseschlüssel, lokale Builds und persönliche Konfiguration gehören nicht in Git. Die Dateien in `.local/` privat aufbewahren.
