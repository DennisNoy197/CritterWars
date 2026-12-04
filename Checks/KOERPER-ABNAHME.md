# Abnahme des räumlichen Körpers

Windows x64, Windows-Build 26200, acht logische Prozessoren, .NET 8.0.19, Release. Die tatsächliche Fenstersitzung lief mit Avalonia und dem Software-Renderer.

| Prüfung | Beobachtung |
|---|---|
| `--check` | 16 Prüfgruppen bestanden. 15 Gruppen prüfen klassische Verträge einschließlich des früheren End-to-End-Spiels. `BodyNetwork` prüft den neuen Handshake, die tatsächlichen 178 Signale am Socket, abgewiesene alte Protokollversion und reproduzierbare Körperbeobachtung nach Aufzeichnung und Replay |
| `Checks/ArenaSmoke` | Eigenständige Konsole mit einer Projektreferenz auf die Arena. Zwei Backenkontakte, kraftbegrenzte Feinkorrektur, rotationsbedingter Kontakt an einem 7 cm breiten Pfosten und anhaltender Antrieb über 900 Schritte bei 240 Hz. Am blockierten Drehgelenk wurden mehr als 85 % Nennlast gemessen. Freigabe erhält Ort und Geschwindigkeit. Die unterfangene Last ruht anschließend auf der Auflage. Die Feinkorrektur erreicht den Zustand `aligned` bei höchstens 2 mm translatorischem und 0,006 rad rotatorischem Fehler |
| Material | Vier anfangs leere Lager, Teiltransfer aus endlicher Quelle, gesperrter Typwechsel, Wiederverwendung des geleerten Lagers, Mischungsvolumen und -masse, Rückstand nach dem Schlucken von Lehm, Massebilanz der Beerenverdauung, vollständige Reservierung und Abbruch ohne Abbuchung |
| Geruch | Höhere Konzentration an der näheren Klaue, Summe zweier Quellen, Abschwächung hinter einer Platte, blockierte Aufnahme bei unterbrochenem Greifweg, vier stärkste Duftkanäle eines Gemischs, abgeschirmte Körpervorräte |
| Stachel und Tür | Die bewegte Spitze meldete eine Kontaktkraft an einer Platte. Das entfernte Gegentier behielt volle Gesundheit. Der Türtest prüfte denselben Durchgang bei geschlossenem und offenem Flügel sowie den festen Sturz im oberen Bereich. |
| Beide Greifer | Jeder Greifer fertigte einen eigenen Lehmziegel, hob ihn aus der tatsächlichen Klemmung und senkte ihn auf einen losen zweiten Ziegel ab. Nach mindestens acht aufeinanderfolgenden Kontakt-Ticks wurde geöffnet. Die Mitte des oberen Ziegels lag nach drei weiteren Sekunden bei 0,90 m. Der untere Ziegel wurde als Prüfszene unter dem angehobenen Arm angeordnet |
| Ziegelreihe | Überqueren einer 0,60 m hohen Reihe aus fünf beweglichen Basaltziegeln. Das Tier legte 4,40 m entlang der Laufrichtung zurück, erreichte 0,91 m Bezugshöhe und wechselte neunmal die Standgruppe |
| `--endurance` der Prüfkonsole | Beide Tiere starteten mit 20 J und fraßen je eine Portion, Beere bzw. Kern. Nach 180 simulierten Sekunden aus Gehen, Armbewegung und Halten hatten beide volle Gesundheit. Im Messlauf verblieben 2.128 J beim flinken Tier und 431 J beim robusten. Der Zyklus enthält vier Sekunden Laufbefehle je acht Sekunden |
| `--ui-check --port 0` | Echtes Fenster mit Parametereditor, Kamera, Pause, Einzelschritt und Tierwechsel. Auf der neuen Standardkarte wurden Lehm über die Quellenzeile aufgenommen, die linke Schulter mit der Tastatur gehoben, ein Ziegel mit der Werkstatt hergestellt und mit der Schaltfläche abgelegt. Der Reset leerte die Lager. Fensterbilder wurden zusätzlich zur Modellprüfung erzeugt und die Nahansicht mit getragenem Ziegel angesehen |
| PowerShell-Client | `examples/controller.ps1 -Verify` erreichte über eine eigene TCP-Verbindung an einem synchronen Headless-Server Tick 8 mit 42 Aktivierungen und 178 Basissignalen |

![Körper im Windows-Fenster mit gefertigtem Ziegel](Koerper3D.png)

Die drei aufgelösten Paketgraphen von Host, Renderer und Arena enthielten null SixLabors-Pakete. Der Build wies ein künstliches Manifest mit einem solchen Eintrag wie vorgesehen ab. Das Produkt verwendet BepuPhysics und BepuUtilities 2.4.0 für die Mechanik. Die Fensteraufnahme stammt aus dem eigenen Renderer.

## Lastmessung

`dotnet run -c Release -- --benchmark-3d` verwendet zwei Tiere und 160 bzw. 640 verteilte Quellen. Anfangs liegen 500 bzw. 2.000 Basaltbauteile vor. Eine Nahkamera und die Gesamtansicht rasterisieren jeweils 800 × 500 Pixel. Nach 32 Aufwärmschritten folgen pro Abschnitt 120 gemessene Ticks. Vor der Bauphase richtet sich der Arm außerhalb des Messintervalls aus. Die Messung selbst enthält Fertigung, Klemmen und Freigabe während das zweite Tier Laufbefehle erhält. Für den lokalen Einsturz wird unter vier aufgesetzten Steinen der Stützstein entfernt. Ruhende, entfernte Bodenquader können bereits beim Aufbau schlafen. Kontakte aktivieren sie.

Zeiten sind Mittelwert / p95 / Maximum in Millisekunden. Kopie bezeichnet den mittleren Aufwand für den Darstellungszustand. Simulation und Rasterisierung wurden mit der Stoppuhr separat gemessen. Heap und Prozessarbeitssatz sind MiB nach einer Speicherbereinigung am Abschnittsende. Die 24 Kombinationen laufen nacheinander im selben Prozess. JIT-Aufwärmung, Betriebssystemplanung und thermischer Zustand beeinflussen insbesondere die Maxima.

| Karte | Steine | Abschnitt | Ansicht | Simulation ms | Kopie ms | Renderer ms | Heap / Prozess MiB |
|---|---:|---|---|---:|---:|---:|---:|
| 128² | 500 | Ruhe | nah | 6.810 / 9.135 / 12.886 | 0.029 | 2.271 / 3.184 / 5.829 | 6.2 / 72.7 |
| 128² | 500 | Bau+Gang | nah | 3.472 / 4.827 / 10.040 | 0.210 | 2.022 / 2.943 / 4.547 | 6.3 / 74.7 |
| 128² | 500 | Fall | nah | 6.237 / 10.194 / 12.116 | 0.476 | 4.338 / 7.271 / 9.504 | 6.3 / 74.8 |
| 128² | 500 | Ruhe | gesamt | 4.748 / 8.421 / 10.582 | 0.038 | 4.855 / 8.813 / 9.586 | 6.3 / 81.2 |
| 128² | 500 | Bau+Gang | gesamt | 3.967 / 7.078 / 9.457 | 0.241 | 4.124 / 6.521 / 8.259 | 6.3 / 81.3 |
| 128² | 500 | Fall | gesamt | 3.802 / 6.874 / 9.311 | 0.146 | 3.891 / 6.741 / 7.884 | 6.3 / 81.8 |
| 128² | 2000 | Ruhe | nah | 3.937 / 7.541 / 10.551 | 0.016 | 2.465 / 4.812 / 5.281 | 10.3 / 86.7 |
| 128² | 2000 | Bau+Gang | nah | 3.671 / 5.920 / 6.587 | 0.360 | 2.990 / 5.016 / 7.806 | 10.5 / 84.9 |
| 128² | 2000 | Fall | nah | 3.904 / 6.525 / 9.836 | 0.453 | 3.442 / 6.216 / 8.605 | 10.5 / 84.1 |
| 128² | 2000 | Ruhe | gesamt | 2.803 / 4.793 / 6.104 | 0.014 | 5.174 / 8.701 / 11.217 | 10.5 / 86.3 |
| 128² | 2000 | Bau+Gang | gesamt | 4.668 / 7.697 / 11.181 | 0.481 | 8.534 / 13.356 / 21.058 | 10.6 / 84.5 |
| 128² | 2000 | Fall | gesamt | 8.142 / 14.392 / 23.372 | 0.912 | 15.218 / 24.263 / 34.081 | 10.7 / 84.6 |
| 256² | 500 | Ruhe | nah | 6.428 / 10.326 / 17.814 | 0.027 | 4.802 / 7.801 / 25.750 | 7.6 / 82.7 |
| 256² | 500 | Bau+Gang | nah | 5.953 / 10.397 / 12.516 | 0.172 | 4.416 / 7.261 / 8.733 | 7.6 / 81.6 |
| 256² | 500 | Fall | nah | 3.497 / 5.149 / 5.719 | 0.140 | 3.038 / 5.101 / 6.737 | 7.6 / 77.9 |
| 256² | 500 | Ruhe | gesamt | 2.865 / 4.425 / 5.022 | 0.014 | 3.732 / 5.746 / 7.417 | 7.6 / 79.4 |
| 256² | 500 | Bau+Gang | gesamt | 3.203 / 5.290 / 6.253 | 0.122 | 4.032 / 6.724 / 7.514 | 7.7 / 81.9 |
| 256² | 500 | Fall | gesamt | 3.846 / 6.664 / 8.747 | 0.166 | 4.808 / 7.444 / 9.911 | 7.7 / 77.6 |
| 256² | 2000 | Ruhe | nah | 3.744 / 6.897 / 10.090 | 0.023 | 2.727 / 5.325 / 6.155 | 11.7 / 90.5 |
| 256² | 2000 | Bau+Gang | nah | 3.524 / 5.585 / 7.119 | 0.323 | 2.878 / 5.079 / 6.525 | 11.7 / 86.5 |
| 256² | 2000 | Fall | nah | 4.221 / 7.606 / 10.512 | 0.471 | 3.401 / 5.314 / 6.528 | 11.7 / 87.1 |
| 256² | 2000 | Ruhe | gesamt | 2.886 / 5.056 / 6.315 | 0.015 | 6.140 / 10.470 / 12.319 | 11.7 / 83.0 |
| 256² | 2000 | Bau+Gang | gesamt | 3.178 / 5.510 / 7.921 | 0.285 | 6.468 / 12.204 / 18.216 | 11.7 / 83.7 |
| 256² | 2000 | Fall | gesamt | 3.395 / 5.664 / 6.937 | 0.389 | 6.986 / 11.485 / 13.616 | 11.7 / 86.9 |

Die klassische Vergleichsmessung verwendet denselben Bildausschnitt und Rasterisierer, aber den früheren Strukturlöser und diskrete Bauaktionen. Der neue Löser benötigt zusätzliche Zeit für die gemeinsamen Kontakte von Armen, Last und Stand. Einzelne Frames und Simulationsschritte überschritten 16,67 ms. [Frühere Messung](ARENA-3D.md)

## Geltungsbereich

Starrkörperkontakt, Material und Sensoren wurden im kopflosen Betrieb geprüft. Die exakten Wand- und Stapelverläufe wurden dort über die Körperbefehle reproduziert. Der Fenstertest deckt den kurzen Weg von der Quelle bis zum abgelegten Ziegel ab. Die Tragfähigkeit folgt vereinfachten Querschnitten und Materialparametern. Die gewählte Einrasthilfe richtet zur Mitte einer einzelnen nahegelegenen Auflage aus. Auf dem Boden ist das nächstgelegene lokale Zehntelmeterraster eine zusätzliche Möglichkeit. Die numerische Prüfung deckt die dokumentierten Szenen und Standardprofile ab. Eine plattformübergreifende Determinismusprüfung und eigene Fenstertests auf macOS und Linux stehen aus.

```powershell
dotnet run -c Release --project Checks/ArenaSmoke
dotnet run -c Release --project Checks/ArenaSmoke -- --endurance
dotnet run -c Release -- --check
dotnet run -c Release -- --ui-check --port 0 --check-images bin/arena-inspection
dotnet run -c Release -- --benchmark-3d
```
