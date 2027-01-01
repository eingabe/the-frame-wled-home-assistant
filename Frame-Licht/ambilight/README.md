# Frame Licht für The Frame LS03A

Tizen-6.0-Dienst 0.3.2 mit TV-Menü 0.3.1. Gerätestatus, Signierung, Einrichtung und Fehlerbilder stehen in [der Installationsanleitung](../../docs/installation.md).

## Quellstände

- [Quiet Ambilight, c5c3606](https://github.com/charlyschulte/quiet-ambilight/tree/c5c360680cca627d1bba9602d6cfb134139ed186) unter MIT. Basis für Dienst, Randabtastung, Farbverarbeitung, Konfiguration, MQTT, TV-Menü, Browser und ursprüngliche Tests.
- [TizenAmbilight, 13bbc14](https://github.com/RitwickVerma/TizenAmbilight/tree/13bbc144ed299d8088cfa6482e728824de0eab85) unter MIT. Angepasste Bibliotheksinitialisierung in VideoPlanePreload.cs und mitgelieferter ARM32-Kompatibilitätsbaustein samt Quelltext in native/. Der SHA-256-Wert des übernommenen Bausteins wurde mit dem Projekt verglichen. Er liefert bei allen drei Aufrufen einen Fehler. Bei verweigertem Bildzugriff wird keine geschützte Aufnahme verarbeitet. Screenshots werden nicht übertragen. Nach einer Pause prüft der Dienst erneut, ob die normale Bildquelle verfügbar ist.

## Änderungen

- Tizen.NET.Sdk 1.1.9, tizen60, Manifest 6.0 und Service-API 6. Dienst org.frame.ambilight. TV-Menü framelt001.settings. Eigene Paket-IDs. Derselbe Autor ist für beide Signaturen erforderlich.
- Der Aufnahmepfad liest NV12-Randzonen. Die ursprüngliche PPI-Ausweichmessung wird in diesem Build nicht aufgerufen. Klassen für die ursprünglichen Vergleichstests sind noch enthalten. Die Ersatzfarbe kann deaktiviert werden. Ein erkannter Standby beendet die Freigabe in beiden Modi. Einschalten ist nur per neuem MQTT-Befehl möglich. Die Freigabe liegt ausschließlich im Arbeitsspeicher. Die Abfrage auf dem TV nutzt nur dessen eigene Loopback-Adresse. Display-Ereignisse und Ausführungspausen über fünf Sekunden ergänzen die Statuserkennung.
- Freie RGB-Farbe, Glättung, Kontrollmuster ab logischer LED 0, zyklischer Versatz ab jeder Ecke und korrigierter Eckpixel bei umgekehrter Laufrichtung. Farbausgabe als ein WLED-DRGB-Datagramm je Aktualisierung. Bei bewusstem Ausschalten optional einmaliger HTTP-Aufruf an WLED. Der Standby-Fall nutzt dieselbe Einstellung.
- MQTT-Discovery um Moduswahl, RGB-Licht und Seitentest erweitert. Der MQTT-Client bleibt bei Moduswechseln verbunden. Retained-Steuerbefehle beim Abonnieren werden ignoriert. Verbindungsdaten liegen nach der Eingabe im privaten Config-JSON des Dienstes. Kein Passwort in der Vorlage.
- Die Web-Einrichtung auf Port 8799 wird per TV-Menü oder MQTT (Home Assistant) aktiviert, lädt die Werte ohne Anmeldung und endet nach zehn Minuten. Private IP-Adressen und Loopback sind zugelassen. Host und Origin werden geprüft. Schreibzugriffe erfordern JSON. Die Diagnoseschnittstelle 8798 ist an Loopback gebunden und verwendet den Paketschlüssel.

## Tests

Der .NET-Test nutzt einen lokalen MQTT-Testserver, einen UDP-Empfänger und simuliert den Dienst ohne die TV-spezifische Klasse. Er prüft die 17 Discovery-Dokumente inklusive Start, Stopp, URL, Freigabe und Restzeit, eingehende Befehle, Farben, die Länge der DRGB-Nachricht, den Ausfall der Bildquelle und das Ende des Datenstroms. HOST_TEST bindet beide HTTP-Listener an Loopback. Die Messzeit des PC-Samplers ist keine TV-Bildrate.

Der optionale UI-Test tests/ui-test.cjs benötigt Node.js, das Modul Playwright und Microsoft Edge. Aufruf aus dem Hauptordner mit node ambilight/tests/ui-test.cjs. Die Tizen-Nachrichtenverbindung und die temporäre Web-API werden im Test simuliert. Die beiden Screenshots werden im lokalen Test-Ausgabeordner gespeichert.

Vor Weitergabe LAN-Adressen anonymisieren, Pakete mit neuem lokalen Schlüssel erzeugen und die Lizenzdateien beibehalten.
