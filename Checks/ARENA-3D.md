# Abnahme der räumlichen Arena

3. Dezember 2026. Windows 11 Build 26200, Intel Core i7-1185G7, acht logische Prozessoren, .NET SDK 10.0.201 und .NET 8.0.19, Release. Ausgangspunkt war `02cf36a` mit neun erfolgreichen Prüfgruppen. Die Fenster- und Leistungstests beziehen sich auf Windows x64.

| Durchlauf | Beobachtetes Ergebnis |
|---|---|
| `--check` | Elf Prüfgruppen bestanden. Der klassische Spielablauf endet bei Tick 1795. Wirtschaft, Klettern, Ernährung, Geruch, Struktur, Türen, Replay und echte TCP-Sockets bleiben abgedeckt. Die historische Seed-1-Beobachtung der 34-×-22-Karte stimmt mit dem vollständigen gespeicherten Handshake überein. |
| `LargeWorlds` | Für Seed 1, 17 und 42 auf 128² und 256² identische Quellenfolgen und korrekte Spiegelpartner. Beide Tiere laufen in jedem Versuch zwei Meter aus dem Startgebiet und zurück, sammeln, fressen und fertigen einen Ziegel bei positiver Energie und voller Gesundheit. Geprüft sind auch ungültige Kantenlängen und der Vorrang der expliziten Quellenzahl auf einer rechteckigen Karte. |
| `SpatialView` | Vordere Dachfläche und dahinterliegender Ziegel in Strahlreihenfolge, korrekte Trefferhöhe und Normale, Farbwechsel im Tiefenpuffer beim Dachschnitt. Bodenränder, Nichttreffer, Zoomanker, Verschieben, Größenwechsel und leerer Viewport geprüft. Die Beobachtungen zweier Welten mit gleicher Aktionsfolge stimmen trotz unterschiedlicher Kamerabehandlung überein. Ein entfernter Block bleibt ausschließlich im alten Snapshot sichtbar. |
| `Checks/ArenaSmoke` | Separater Prozess mit einer einzigen Projektreferenz auf `CritterWars.Arena`. Die 128er-Welt erntete zwei Einheiten Lehm bis Tick 15. Das Laufzeitmanifest enthält den Konsumenten und die Arena-Bibliothek. |
| `--ui-check --port 0` | Echtes Avalonia-Fenster. Der Parameterdialog lädt und speichert eine 96-×-128-Konfiguration und setzt die Welt zurück. Getestet wurden Gesamtansicht, Zentrierung, Mausradzoom mit festem Zeigeranker, Mitteltasten-Ziehen mit Freigabe der Maus und Umschalt+Klick für den Bodenbau mit abschließendem Quadervergleich, ungültiger Bodenpunkt, Dachauswahl, Schnitt und Reset. Der bestehende Bedienablauf erreicht Tick 1794, danach folgen zwei manuelle Aktorschritte. |
| Externer PowerShell-Client mit `-Verify` | Auf der 128er-Standardkarte, Seed 1 und synchronem Server liefen Sammeln bis Tick 27, Fertigen bis 50 und Setzen bis 60. Das Replay der entstandenen Aufzeichnung meldet ebenfalls Tick 60 und einen sichtbaren Baustein. |
| Klassischer `--benchmark` | Alle sechs Bauaufträge wurden abgeschlossen. Beim Einsturz fielen fünf Körper. Die längste gemessene Bauaktion auf der zusammenhängenden Referenzstruktur dauerte 22,606 ms. |

Die Sichtkontrolle umfasste gerenderte Fensteraufnahmen der Startansicht, Gesamtkarte und einer gezielt aufgebauten Szene mit erhöhtem Tier, gehaltenem Ziegel, offener Tür und Dach. Beim Ausblenden des Dachs wird der Türsturz sichtbar. Der Zielwechsel entfernt die alte Dachmarkierung. Die Fensterprüfung bedient Avalonia-Steuerelemente im Prozess. Kameramathematik und Platzierung wurden mit definierten Bildpunkten geprüft. Eine manuelle Eingabegeräteprüfung sowie Messungen auf macOS und Linux stehen aus.

![Erhöhtes Tier mit gehaltenem Ziegel neben dem ausgewählten Dach](Arena3D.png)

Die vier Fensteraufnahmen lassen sich mit `--ui-check --port 0 --check-images bin/arena-inspection` erneut ausgeben.

## Simulation, Rasterisierung und Speicher

`dotnet run -c Release -- --benchmark-3d` verwendet pro Kartenmaß, Bauteilzahl und Kameraposition eine eigene Welt mit Seed 1 und zwei Tieren. Die 128er-Karte enthält 160 Quellen, die 256er-Karte 640. Die Stückzahl in der Tabelle bezeichnet den Anfangsbestand. Zehn Basaltziegel bilden eine niedrige Struktur in der Nahansicht. Die übrigen Ziegel sind mit festem Seed auf der Karte verteilt. Der Aufbau wird für jede Kamera wiederholt.

Nach 32 Aufwärmschritten folgen je 120 Ticks Ruhe, Bauarbeit mit laufendem zweitem Tier und ein lokaler Einsturz. Der Bauauftrag verbraucht sein Werkstück und ergänzt einen Stein. Für den Einsturz kommen ein Pfeiler und vier aufgesetzte Teile hinzu. Der Test bricht den Pfeiler in der Nahansicht und prüft das Fallen der Auflast. Beide Ansichten rasterisieren nach jedem Tick die gleiche Szene auf 800 × 500 Pixel.

Alle Zeiten in Millisekunden. Die Dreiergruppen geben Mittelwert / p95 / Maximum an. Die Kopie ist der Mittelwert für den Darstellungsstand einschließlich Bauanker. Zur Renderzeit gehören Cache-Aktualisierung, Sichtprüfung, Modelltransformation sowie Farb- und Tiefenpuffer. Die Simulation umfasst Versuchseingabe und festen Schritt. Heap und Prozess-Arbeitssatz sind MiB nach einer erzwungenen Speicherbereinigung am Abschnittsende. Der Prozess läuft über alle Varianten weiter, sodass der Arbeitssatz auch zuvor reservierten Speicher enthalten kann.

| Karte | Steine | Abschnitt | Ansicht | Simulation | Kopie | Renderer | Heap / Arbeitssatz |
|---|---:|---|---|---:|---:|---:|---:|
| 128² | 500 | Ruhe | nah | 0,026 / 0,048 / 0,080 | 0,058 | 1,817 / 2,636 / 5,084 | 5,1 / 50,5 |
| 128² | 500 | Bau+Gang | nah | 0,078 / 0,076 / 4,270 | 0,082 | 1,745 / 2,220 / 3,507 | 5,1 / 55,3 |
| 128² | 500 | Fall | nah | 0,067 / 0,070 / 3,668 | 0,047 | 1,319 / 1,694 / 4,760 | 5,2 / 55,4 |
| 128² | 500 | Ruhe | gesamt | 0,026 / 0,048 / 0,112 | 0,049 | 1,501 / 2,149 / 2,821 | 5,1 / 58,9 |
| 128² | 500 | Bau+Gang | gesamt | 0,031 / 0,053 / 0,212 | 0,042 | 1,448 / 1,846 / 4,331 | 5,1 / 59,2 |
| 128² | 500 | Fall | gesamt | 0,022 / 0,048 / 0,240 | 0,046 | 1,470 / 2,381 / 3,219 | 5,2 / 61,6 |
| 128² | 2000 | Ruhe | nah | 0,006 / 0,012 / 0,024 | 0,022 | 0,931 / 1,263 / 1,506 | 7,3 / 65,0 |
| 128² | 2000 | Bau+Gang | nah | 0,015 / 0,037 / 0,201 | 0,022 | 1,015 / 1,401 / 2,253 | 7,4 / 65,5 |
| 128² | 2000 | Fall | nah | 0,021 / 0,020 / 1,498 | 0,019 | 0,952 / 1,177 / 1,838 | 7,5 / 65,7 |
| 128² | 2000 | Ruhe | gesamt | 0,020 / 0,021 / 1,143 | 0,019 | 2,288 / 2,821 / 4,773 | 7,3 / 68,0 |
| 128² | 2000 | Bau+Gang | gesamt | 0,012 / 0,022 / 0,198 | 0,019 | 2,177 / 2,652 / 3,534 | 7,4 / 68,0 |
| 128² | 2000 | Fall | gesamt | 0,011 / 0,018 / 0,224 | 0,020 | 2,134 / 2,363 / 3,019 | 7,5 / 68,0 |
| 256² | 500 | Ruhe | nah | 0,019 / 0,041 / 0,140 | 0,031 | 1,930 / 3,500 / 4,067 | 6,4 / 70,3 |
| 256² | 500 | Bau+Gang | nah | 0,017 / 0,053 / 0,160 | 0,027 | 1,412 / 2,707 / 3,221 | 6,4 / 70,3 |
| 256² | 500 | Fall | nah | 0,019 / 0,038 / 0,353 | 0,028 | 1,714 / 3,079 / 4,137 | 6,5 / 70,3 |
| 256² | 500 | Ruhe | gesamt | 0,033 / 0,058 / 0,092 | 0,048 | 3,172 / 5,676 / 6,894 | 6,4 / 65,6 |
| 256² | 500 | Bau+Gang | gesamt | 0,024 / 0,040 / 0,259 | 0,042 | 2,998 / 3,982 / 5,482 | 6,4 / 65,9 |
| 256² | 500 | Fall | gesamt | 0,025 / 0,046 / 0,281 | 0,039 | 3,229 / 4,325 / 5,697 | 6,5 / 65,9 |
| 256² | 2000 | Ruhe | nah | 0,014 / 0,029 / 0,042 | 0,029 | 2,061 / 3,058 / 3,840 | 8,5 / 70,4 |
| 256² | 2000 | Bau+Gang | nah | 0,024 / 0,082 / 0,354 | 0,033 | 2,080 / 3,786 / 5,434 | 8,5 / 70,5 |
| 256² | 2000 | Fall | nah | 0,024 / 0,037 / 1,001 | 0,038 | 1,968 / 2,863 / 4,975 | 8,5 / 66,8 |
| 256² | 2000 | Ruhe | gesamt | 0,027 / 0,045 / 0,053 | 0,050 | 5,364 / 7,770 / 11,441 | 8,5 / 67,0 |
| 256² | 2000 | Bau+Gang | gesamt | 0,039 / 0,072 / 0,303 | 0,053 | 4,372 / 6,453 / 10,621 | 8,5 / 67,1 |
| 256² | 2000 | Fall | gesamt | 0,043 / 0,070 / 0,353 | 0,071 | 4,686 / 7,223 / 10,116 | 8,5 / 65,0 |

Die 256er-Gesamtansicht mit 2.000 Anfangssteinen erreichte in diesem Lauf 6,453 bis 7,770 ms Renderzeit bei p95. Die gemessenen Ausgabezeiten enden am BGRA-Puffer. Avalonia-Layout, Textbeschriftungen, Bitmaptransfer, Compositor, VSync und Eingabelatenz liegen außerhalb der Zeitmessung. Die Werte hängen zudem von Dreiecksanzahl, Kontaktverbänden und Fenstergröße ab. Ein vollständiger 60-Hz-Fensterdurchsatz ist damit nicht gemessen. Die Simulationsschrittweite bleibt bei 1/60 s. Der damalige Release-Build meldete fünf NuGet-Warnungen zu ImageSharp 2.1.13. Die Abhängigkeit wurde anschließend aus dem Host entfernt.
