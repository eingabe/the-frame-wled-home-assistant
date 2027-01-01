# Tests und Grenzen

[Übersicht](../README.md) · [Installation](installation.md) · [MQTT und Bedienung](bedienung.md)

## Am Fernseher geprüft

| Funktion | Ergebnis am GQ65LS03AAUXZG |
|---|---|
| Installation | Tizen 6.0 meldete beide Dienste und beide TV-Menüs mit den in der README aufgeführten Versionen. |
| LED-Ausgabe | WLED meldete den TV als UDP-Absender. Mit dem 270-LED-Profil lieferte Frame Licht 10 Bilder/s. Die Ausgabe für TV-Bild und feste Farbe wurde geprüft. |
| Neustart | Beim Dienststart blieb die Ausgabe trotz einer früheren Freigabe aus. Ein neuer MQTT-Befehl aktiviert sie. Nicht jede mögliche Standby- und Aufweckfolge wurde getestet. |
| Web-Einrichtung | Start über MQTT, geladene Einstellungen, Restzeit und vorzeitiges Beenden geprüft. Das Licht blieb beim Test ausgeschaltet. |
| Home Assistant | 73 MQTT-Entitäten registriert, Dashboard nach dem Speichern wieder abgerufen. |
| Fernbedienung | Info am Fernseher bestätigt. Frame Control per MQTT geöffnet, Kontakt des Menüs zum Dienst erkannt und mit Zurück über Home Assistant wieder geschlossen. Danach war HbbTV aktiv. |
| Kunstmodus | Ein echter Wechsel in den Kunstmodus wurde anhand der Vordergrund-App erkannt. |
| Ton | Lautstärke und Stummschaltung ausgelesen. |

Die übrigen App-Starts, die direkten HDMI-Tasten, Lautstärkeänderungen, die Direktwahl und das Aufwecken aus dem Tiefschlaf wurden nicht einzeln am Gerät durchgespielt. Das Tastensignal kann je nach Quelle eine andere Wirkung haben.

## Sender und Sendung

Der Tizen-Hintergrunddienst sieht die aktive Anwendung. Beim getesteten Empfang war dies `org.tizen.hbbtv`. Dieser Name wird von unterschiedlichen Programmen verwendet.

- Der aktive Tizen-Mediendienst meldete keinen Player mit Titel. Die lokale Samsung-Integration und die DLNA-Metadaten lieferten ebenfalls keine verwertbare Sendung.
- Die HbbTV-App meldete über DIAL ihren Status und zwei Adressen für Begleitgeräte. Beim Test antwortete der Synchronisierungsdienst mit HTTP 403. [HbbTV Abschnitt 13.6](https://www.hbbtv.org/wp-content/uploads/2020/10/HbbTV-SPEC-00525-HbbTV-SPEC-00515-008-hbbtv203_2020_10_14.pdf#page=166) beschreibt die Aktivierung durch die HbbTV-App. Für [App-to-App-Kommunikation](https://www.hbbtv.org/wp-content/uploads/2020/10/HbbTV-SPEC-00525-HbbTV-SPEC-00515-008-hbbtv203_2020_10_14.pdf#page=198) müssen beide Seiten denselben anwendungsspezifischen Endpunkt verwenden.
- Frame Control nutzt die Rückmeldungen der aktiven Quelle. Ohne geeignete Metadaten bleibt die Anzeige unbekannt. Die HA-Rückmeldung verfällt spätestens nach 90 Sekunden ohne Aktualisierung. Eine eingegebene Nummer steht getrennt unter **Letzte Wahl**.
- Bei HDMI kann eine eigene Integration des Receivers die nötigen Informationen liefern. Deren Rückmeldung nur bei bestätigtem Eingang übernehmen.

## Bildzugriff und Fehlersuche

Der Bildzugriff verwendet eine geräteabhängige Schnittstelle. Beim Test mit einem anderen Fernseher oder einer anderen Quelle zunächst einen frei verfügbaren SDR-Clip mit wechselnden Randfarben abspielen. Geschützte Inhalte können schwarz bleiben oder keine Bilddaten liefern. Bei gemeldetem Ausfall steht die eingestellte Ersatzfarbe zur Verfügung. Ein erfolgreich geliefertes schwarzes Bild lässt sich nicht zuverlässig von einer dunklen Szene unterscheiden.

| Symptom | Prüfung |
|---|---|
| Kein Licht nach dem TV-Start | **Ambilight** explizit per MQTT einschalten. **Feste Farbe** trennt die Prüfung der LED-Ausgabe vom Bildzugriff. |
| UDP bereit, aber keine Farben | WLED-Paketempfang, Port, Live-Override, Helligkeit und Vorlauf prüfen. Die lokale Sendebereitschaft allein bestätigt keinen Empfang. |
| Falsche Ecke oder Laufrichtung | LED 0 markieren, mit Blick von vorne zählen und Versatz in Laufrichtung prüfen. |
| Dienst nicht erreichbar | Beide Pakete installiert, Dienst gestartet und Menü mit demselben Autor signiert? |
| Steuerung ohne Reaktion | MQTT-Verbindung, Tastenautomation, Entitätsnamen, Uhrzeit und Freigabe der Samsung-Integration prüfen. |

## Lokal reproduzieren

Die .NET-Tests simulieren lokale Schnittstellen. Die UI-Tests benötigen Node.js, Playwright und Microsoft Edge. Der LED-Selbsttest verwendet Windows PowerShell und WPF. Kein Befehl in dieser Liste installiert etwas auf dem TV.

```shell
python build.py --example
dotnet run --project Frame-Control/tests/FrameControl.Tests.csproj -c Release
dotnet run --project Frame-Licht/ambilight/tests/QuietAmbilight.Tests.csproj -c Release
npm install --no-save --package-lock=false playwright
node Frame-Control/tests/ui-test.cjs
node Frame-Licht/ambilight/tests/ui-test.cjs
node docs/vorschau.cjs
```

```powershell
powershell.exe -NoProfile -STA -File Frame-Licht/LED-Test.ps1 -Selbsttest
```

Im geprüften Stand bestanden 13 Tests für Frame Control und 35 für Frame Licht sowie die beiden UI-Tests und der LED-Selbsttest. `docs/vorschau.cjs` erzeugt nach dem UI-Test von Frame Control die Vorschaubilder im Ordner `docs/bilder/` aus lokalen Testdaten.
