# Samsung The Frame · WLED und Home Assistant

Ambilight und Fernbedienung für den **Samsung The Frame GQ65LS03AAUXZG**. Zwei Tizen-Dienste laufen direkt auf dem 65-Zoll-Fernseher. Frame Licht liest die Farben an den Bildrändern und sendet sie an WLED. Frame Control stellt die Fernbedienung und den TV-Status in Home Assistant bereit. Nach der Einrichtung kann der PC ausgeschaltet bleiben.

[Installation](docs/installation.md) · [Home Assistant und MQTT](docs/bedienung.md) · [Tests und Grenzen](docs/tests.md) · [Web-Einrichtung](docs/bilder/web-einrichtung.png)

![Verdrahtungsplan mit 270 LEDs, ab LED 0 oben links, im Uhrzeigersinn](docs/bilder/led-plan.svg)

## So sieht die Bedienung aus

| Frame Licht | Frame Control |
|---|---|
| [![TV-Menü mit Lichtmodus, RGB-Werten, Helligkeit und Glättung](docs/bilder/frame-licht.png)](docs/bilder/frame-licht.png) | [![TV-Menü mit Verbindung, Lautstärke, Kunstmodus und Programmdaten](docs/bilder/frame-control.png)](docs/bilder/frame-control.png) |
| TV-Bild oder feste RGB-Farbe wählen, Übergänge einstellen und die LED-Anordnung prüfen. | Die Verbindung zu Home Assistant prüfen und die MQTT-Einstellungen direkt am TV ändern. |

Die Bilder zeigen die echten Oberflächen mit simulierten Zuständen und Beispieladressen. Der LED-Plan ist eine Illustration. Über die Bilder gelangst du zur großen Ansicht.

### Licht im Alltag

1. In Home Assistant **Ambilight** einschalten. Nach einem Neustart bleibt die Ausgabe aus, bis ein neuer MQTT-Befehl eingeht.
2. **TV-Bild** für dynamische Farben oder **Feste Farbe** für eine Wunschfarbe wählen. Glättung **0** reagiert sofort, **20** ist das getestete Profil und **70** ergibt weichere Übergänge.
3. Für die Konfiguration unter **Web-Einrichtung** auf **Starten → Öffnen** drücken. Die Seite lädt die gespeicherten Werte. Nach **Beenden** oder zehn Minuten ist sie wieder geschlossen.

> [!IMPORTANT]
> Die Web-Einrichtung nutzt HTTP ohne Passwort. Während der Freigabe können Geräte im zugelassenen lokalen Netz die Einstellungen ändern. Nur in einem vertrauenswürdigen Heimnetz einsetzen und Port 8799 nicht nach außen freigeben.

### Fernbedienung im Alltag

Das [Dashboard](HomeAssistant/Dashboard.yaml) enthält die Ansichten **Fernseher** und **Frame Licht**. Auf dem Fernseher reicht ein Druck auf **Zurück**, um das Einstellmenü zu verlassen. Die Dienste laufen weiter. Über Home Assistant stehen Navigation, Ziffern, Mediensteuerung, Lautstärke, Stumm, Kunstmodus, Eingänge, App-Start und Senderwahl zur Verfügung.

**Sender und Sendung** erscheinen nur bei vorhandener Rückmeldung. Beim getesteten HbbTV-Empfang meldete der Frame ausschließlich die aktive App. **Letzte Wahl** zeigt den gesendeten Befehl. **Info** blendet die Programminformationen direkt auf dem TV ein. [Messungen und Einschränkungen](docs/tests.md#sender-und-sendung)

## Getestete Kombination

| Baustein | Stand |
|---|---|
| Fernseher | Samsung The Frame, 65″, LS03A, Modelljahr 2021, `GQ65LS03AAUXZG` |
| TV-Plattform | Tizen 6.0, Profil `tv`, Ziel `tizen60` |
| Frame Licht | Dienst **0.3.2** · TV-Menü **0.3.1** |
| Frame Control | Dienst **1.0.2** · TV-Menü **1.0.0** |
| LED-Controller | WLED **16.1.0** auf ESP8266, DRGB über UDP 21324 |
| Home Assistant | **2026.12.4** mit MQTT Discovery und Samsung Smart TV |
| Build und Installation | .NET SDK 10.0.405 · Tizen.NET.Sdk 1.1.9 · Apps2Samsung CLI 3.3.3-beta |

### LED-Anordnung

Die Zählung beginnt aus Sicht der Zuschauer oben links. Jede LED gehört zu genau einer Seite. WLED überspringt am Ausgang keine LEDs. Der Versatz in Frame Licht beträgt 0.

| Seite | Anzahl | Indizes | Richtung | Farbe im Seitentest |
|---|---:|---|---|---|
| Oben | 86 | 0–85 | nach rechts | Rot |
| Rechts | 49 | 86–134 | nach unten | Grün |
| Unten | 86 | 135–220 | nach links | Blau |
| Links | 49 | 221–269 | nach oben | Gelb |

Die [Beispielkonfiguration](Frame-Licht/ambilight/config.example.json) enthält diese 270 LEDs, 10 Bilder/s, 100 % App-Helligkeit, 20 % Glättung und RGB `0, 255, 94` als Wunschfarbe. Die vier Seiten, Ecke, Richtung und der Versatz lassen sich am TV oder im Browser ändern.

## Einstieg

Mit Python ab 3.10 und dem .NET SDK 10 kannst du die vier Pakete ohne Verbindung zum TV probeweise bauen.

```shell
python build.py --example
```

Für den eigenen Fernseher die [Geräteadressen einsetzen und mit Samsung-Zertifikaten signieren](docs/installation.md). Die lokalen Builds enthalten individuelle Diagnoseschlüssel und bleiben außerhalb der Versionsverwaltung.

| Ordner | Inhalt |
|---|---|
| [Frame-Licht](Frame-Licht) | Bildauswertung, WLED-Ausgabe, TV-Menü, Web-Einrichtung und LED-Test für Windows |
| [Frame-Control](Frame-Control) | TV-Status, Fernbedienung, App-Katalog, MQTT und TV-Menü |
| [HomeAssistant](HomeAssistant) | Dashboard, Tastenvermittlung, Lichtszenen und optionale Automationsvorlagen |
| [docs](docs) | Einrichtung, MQTT-Beispiele, Tests, Abbildungen und bekannte Grenzen |

## Herkunft und Lizenz

Frame Licht basiert auf [Quiet Ambilight](https://github.com/charlyschulte/quiet-ambilight) und nutzt Teile von [TizenAmbilight](https://github.com/RitwickVerma/TizenAmbilight). Frame Control verwendet Teile der MQTT- und Einstellungslogik von Quiet Ambilight. Die [Quellstände und Anpassungen](Frame-Licht/ambilight/README.md) und die Lizenzhinweise für [Quiet Ambilight](LICENSE) und [TizenAmbilight](Frame-Licht/licenses/TizenAmbilight-MIT.txt) liegen bei. Dieses Projekt ist unabhängig von Samsung, WLED und Home Assistant.
