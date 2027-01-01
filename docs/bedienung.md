# Home Assistant und MQTT

[Zur Übersicht](../README.md) · [Installation](installation.md) · [Tests und Grenzen](tests.md)

## Home Assistant

Die YAML-Dateien unter [HomeAssistant](../HomeAssistant) sind Beispiele. Für die eigene Installation die Kopien aus `.local/build/HomeAssistant/` verwenden. Dort ist im Dashboard die TV-IP des Gerätebuilds eingetragen.

1. Unter **Einstellungen → Geräte & Dienste** die Entitäten der Samsung-Integration prüfen. Im Beispiel heißen sie `media_player.fernseher` und `remote.fernseher`. Abweichende Namen in `Fernbedienung.yaml` und `Dashboard.yaml` ersetzen, auch innerhalb der Vorlagen.
2. Unter **Automationen & Szenen** eine neue leere Automation anlegen, den YAML-Editor öffnen und [Fernbedienung.yaml](../HomeAssistant/Fernbedienung.yaml) einsetzen. Einmal speichern und aktivieren. Bei einer Aktualisierung dieselbe Automation bearbeiten, damit Tastendrücke nicht doppelt gesendet werden.
3. Unter **Einstellungen → Dashboards** ein neues, leeres Dashboard anlegen. Den Rohkonfigurationseditor des neuen Dashboards öffnen und [Dashboard.yaml](../HomeAssistant/Dashboard.yaml) einsetzen. Dadurch entstehen **Fernseher** und **Frame Licht**. Etwaige abweichende Entitätsnamen mit den unter MQTT registrierten Namen abgleichen.
4. Bei eingeschaltetem TV **Aktualisieren** und anschließend **Info** drücken. Die TV-Einblendung ist ein guter Test für die Übertragung. Beim Referenzaufbau hat Home Assistant 56 Entitäten für Frame Control und 17 für Frame Licht registriert.

### Welcher Dienst macht was?

```mermaid
flowchart LR
  HA[Home Assistant] <-->|Steuerung und Status| M[MQTT-Broker]
  subgraph TV[Samsung The Frame]
    C[Frame Control]
    L[Frame Licht]
    V[Bildränder] --> L
  end
  M <--> C
  M <--> L
  HA -->|Samsung Smart TV · Fernbedienung| TV
  L -->|DRGB · UDP 21324| W[WLED]
  B[Browser im Heimnetz] -->|HTTP 8799 · 10 Minuten| L
```

Nur der Steuerverkehr und Rückmeldungen laufen über MQTT. Der Fernseher sendet die LED-Farbwerte direkt an WLED. Der Browser greift auf die temporäre Webseite von Frame Licht zu. Die Fernbedienung verwendet die bestehende Kopplung der Samsung-Integration in Home Assistant.

## Web-Einrichtung

Auf der Ansicht **Frame Licht** zuerst **Starten** antippen. Sobald die Freigabe aktiv ist, **Öffnen** wählen. Der Dialog übernimmt die aktuellen Einstellungen. **Neu laden** setzt ungespeicherte Eingaben zurück. **Speichern und Dienst neu laden** übernimmt die Änderungen. **Beenden** schließt den Zugriff vorzeitig. Eine neue Freigabe schaltet das Licht nicht ein.

[![Web-Einrichtung mit LED-Seiten, Bildparametern und MQTT](bilder/web-einrichtung.png)](bilder/web-einrichtung.png)

## MQTT-Beispiele

Alle Steuerbefehle **ohne Retain** senden. Die Tabellen nennen die vollständigen Standardtopics. Eine geänderte Basis auch in der Automation und den Skripten anpassen. Eine Rückmeldung unter `state/` ist vom Befehl unter `set/` getrennt.

### Fernsehbild mit weichen Farbwechseln

In Home Assistant kann die folgende Sequenz als manuell gestartetes Skript verwendet werden. Die letzte Aktion aktiviert das Licht ausdrücklich.

```yaml
alias: Filmabend
sequence:
  - action: mqtt.publish
    data:
      topic: frame_licht_65/set/mode
      payload: "TV-Bild"
      retain: false
  - action: mqtt.publish
    data:
      topic: frame_licht_65/set/smoothing
      payload: "70"
      retain: false
  - action: mqtt.publish
    data:
      topic: frame_licht_65/set/enabled
      payload: "ON"
      retain: false
```

### Licht, Farbe und Web-Einrichtung

| Topic | Payload | Verhalten |
|---|---|---|
| `frame_licht_65/set/enabled` | `ON` oder `OFF` | Lichtausgabe ein oder aus |
| `frame_licht_65/set/mode` | `TV-Bild` oder `Feste Farbe` | Modus wählen |
| `frame_licht_65/set/rgb` | `0,255,94` | RGB-Werte setzen und feste Farbe wählen |
| `frame_licht_65/set/fixed` | `ON` oder `OFF` | Feste Farbe einschalten oder Ausgabe beenden |
| `frame_licht_65/set/brightness` | `1` bis `100` | Helligkeit in der App |
| `frame_licht_65/set/smoothing` | `0` bis `99` | 0 für direkte, höhere Werte für weichere Wechsel |
| `frame_licht_65/set/target_fps` | `10` bis `120` | Zielrate, tatsächlich erreichbar je nach Gerät und Quelle |
| `frame_licht_65/set/test` | `start`, `sides` oder `white` | Testmuster bei aktivierter Ausgabe |
| `frame_licht_65/set/web` | `START` oder `STOP` | Temporäre Freigabe starten oder beenden |

Die drei Rückmeldungen `frame_licht_65/state/web_active`, `frame_licht_65/state/web_url` und `frame_licht_65/state/web_seconds` liefern Freigabe, Link und Restzeit. `state/backend`, `state/fps` und `state/error` helfen bei der Prüfung der Bildquelle.

### Fernbedienung

| Topic | Payload-Beispiel | Wirkung |
|---|---|---|
| `frame_control_65/set/key` | `INFO` | Informationen auf dem Fernseher einblenden |
| `frame_control_65/set/key` | `GUIDE`, `SOURCE`, `HOME`, `UP`, `ENTER`, `RETURN` | Eine Taste pro Nachricht |
| `frame_control_65/set/app` | `Frame Control` | Eine App aus dem [Katalog](../Frame-Control/src/Catalog.cs) öffnen |
| `frame_control_65/set/input` | `TV` oder `HDMI 1` bis `HDMI 4` | Eingang anfordern |
| `frame_control_65/set/channel` | `12` | Programmplatz anfordern, ohne Sendernamen zuzuordnen |
| `frame_control_65/set/volume` | `8` | Lautstärke auf einer Skala von 0 bis 100 |
| `frame_control_65/set/mute` | `ON` oder `OFF` | Stumm oder Ton |
| `frame_control_65/set/art` | `ON` oder `OFF` | Bei abweichendem Kunstmodus einen kurzen Power-Befehl senden |
| `frame_control_65/set/off` | `OFF` | Über die Samsung-Integration ausschalten |
| `frame_control_65/set/refresh` | `READ` | Status neu anfordern |

Die App-Auswahl ist statisch. App-IDs können je nach Land und Modell abweichen. Wenn eine direkte HDMI-Taste ignoriert wird, **Quellenmenü** öffnen und mit Pfeilen und OK wählen. Bei ausgeschaltetem TV nutzt **Einschalten** den Samsung-Mediaplayer in Home Assistant. Es setzt voraus, dass der TV noch auf Netzwerkbefehle reagiert.

Die Automation verarbeitet `frame_control_65/dispatch`. Sie akzeptiert vorgesehene Tasten und verwirft veraltete Steueraufträge. Die Uhrzeiten von TV und Home Assistant sollten übereinstimmen. Eine Bestätigung auf `frame_control_65/set/receipt` meldet die Ausführung in Home Assistant. Der tatsächliche Zustand kommt getrennt über `frame_control_65/state/`, etwa `app`, `input`, `station`, `channel` oder `show`.

## Optionale Skripte und Vorlagen

- [Vier Lichtskripte](../HomeAssistant/frame_licht.yaml) für Film, direkte Farbwechsel, Wunschfarbe und Aus. Als [Home-Assistant-Paket](https://www.home-assistant.io/docs/configuration/packages/) einbinden und manuell aufrufen.
- [Auf eine TV-Rückmeldung reagieren](../HomeAssistant/Optional/Frame-Ereignis.yaml) kann beim Kunstmodus das Ambilight ausschalten, beim Öffnen einer App eine Szene starten oder einen von der Quelle gelieferten Titel melden.
- [Nachtlautstärke](../HomeAssistant/Optional/Nachtlautstaerke.yaml) senkt in einem wählbaren Zeitfenster die Lautstärke bei Überschreiten einer Obergrenze.

Die beiden optionalen Vorlagen unter `config/blueprints/automation/frame_control/` ablegen und nach dem Neuladen eine eigene Automation daraus erstellen. Im Referenzaufbau wurden sie nicht aktiviert. Wer das Licht ausschließlich manuell starten möchte, sollte keine Einschaltautomation anlegen. Ein frischer automatischer MQTT-Befehl hat dieselbe Wirkung wie ein Tastendruck.
