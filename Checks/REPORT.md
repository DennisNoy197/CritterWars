# Abnahmebericht

Die aktuellen Ergebnisse für Konfiguration 3 mit Körpermechanik, TCP, Fenster und Lastmessung stehen im [Körperbericht](KOERPER-ABNAHME.md).

Die Ergebnisse des früheren 3D-Umbaus vom 3. Dezember stehen im [Bericht zur großen Arena](ARENA-3D.md).

## Historischer Referenzlauf

Stand 2. Dezember 2026. Getestet im vorhandenen Avalonia-Desktopprojekt unter Windows 11, Build 26200, mit .NET SDK 10.0.201, Zielframework net8.0 und .NET-Laufzeit 8.0.19.

## Funktionsprüfung

| Szenario | Geprüftes Verhalten |
|---|---|
| Economy | Mischmasse, Härte, Festigkeit, Arbeit, Profilcache, fehlende Zutaten, Reservierung, Doppelbefehl während der Arbeit, Abbruch, Materialverlust und Energiegrenze. Mehrere Seeds und identische Karte bei gleichem Seed |
| Terrain | Beide Standgruppen fahren und drehen mit beiden Vorzeichen. Ein, zwei und drei Lagen sind für das Referenzprofil erreichbar. Vier Lagen sperren, zwei echte Zwischenstufen erlauben den Aufstieg |
| NutritionAndVisibility | Gleicher Energieinhalt, unterschiedliche Freisetzungsrate, Bilanz aus verfügbarer/verbleibender/verbrauchten Energie. Volldach, halbe Abdeckung, Nah-/Fernsicht und Sichtungstick |
| SmellRecognition | Zwei Lehmquellen mit unterschiedlichem Vorrat liefern bei gleicher relativer Lage gleiche Messwerte. Geprüft sind Wiedererkennung nach einer Geruchspause, Links-/Rechtsunterschied, mehrere gleichzeitige Düfte, eigenes Probengedächtnis und das Verstummen einer erschöpften Quelle. |
| Strength | Punktuell aufliegender Überhang, Druckbruch unter Auflast, Fall bis zum Boden, Reibung unter Last, unterschiedliche Waffenflächen, tragender Versatz über einer entfernten Stütze |
| DoorsAndTipping | Fremdes Schloss weist die Bedienung ab. Ein Tier passiert eine offene Tür unter dem Dach am Boden. Geschlossene Tür sperrt. Die Grundorientierung eines Quaders verändert die Kippgrenze |
| TimingAndReplay | Exklusive Zuweisung, Barriere für zwei Controller, Duplikat, veralteter Tick, Reset, Abbruch und reproduzierte Beobachtungen |
| Network | Echte Loopback-Sockets mit ungültigem JSON, Kanalgrenzen, Wiederanmeldung nach Abbruch und Timeout, Reset und Replay einer ausgeführten TCP-Aktion. Der aktuelle verborgene Lagertestwert fehlt in der übertragenen JSON-Zeile |
| EndToEnd | Regulärer Arbeitsablauf ohne Startmaterial, Teleport oder externe KI. Der vollständige Test benutzt zwei Tiere, Nahrung, Werkstatt, Wand, Tür, Dach, Greifer, Stachel, Diebstahl und fremden Rückbau |

Der externe PowerShell-Prozess hat im Synchronmodus mit Seed 1 gesammelt (Tick 27), gefertigt (Tick 50) und gebaut (Tick 60). Der vollständige Handshake liegt bei den Beispielen. Das Replay der Desktopaufzeichnung erreichte Episode 2, Tick 1796 einschließlich der abschließenden manuellen Achsentests.

## Desktop-Durchlauf

Der In-Process-Test `--ui-check` öffnet das echte Avalonia-Fenster und bedient seine Auswahlfelder, Aktionsschaltflächen, Tastaturereignisse, Zielauswahl und Einzelschrittfunktion. Er verwendet den normalen menschlichen Controller. Es gibt keine Startgutschrift. Die Zielauswahl läuft über dieselbe Kartenkoordinate wie ein Klick.

1. Skorpion 1 sammelt eine Beere und frisst. Danach sammelt er 14 Einheiten Lehm. Er setzt einen Bodenstein und baut zweimal nach Norden. Für den dritten Stein geht er an der Wand entlang, bis der nächste Anker wechselt.
2. Er baut den mittleren Stein zurück. Die verbleibenden Wangen fassen den Türplatz ein. Er fertigt die Tür, setzt sie, öffnet und schließt sie. Über `top` folgt ein Dach. Der Rückbau einer belegten Auflage wird abgelehnt.
3. Er fertigt einen weiteren Ziegel, legt ihn lose ab, greift ihn und lässt ihn wieder los. Im markierten Lager lagert er Lehm ein.
4. Skorpion 2 erhält den menschlichen Controller, sammelt Nahrung und läuft quer über die Karte. Er entnimmt eine Einheit fremden Lehm, greift den Bau mit dem Stachel an und baut ein erreichbares fremdes Teil mit Materialverlust zurück.
5. Der Test betätigt zusätzlich die manuellen Achsen des linken Greifers und des Stachels und prüft ihre Stellung.

Die Abnahmeszene erreichte im Fenster Tick 1794, die beiden nachfolgenden Achsentests Tick 1796. Der Kerntest benötigt einen zusätzlichen Tick für den absichtlich veralteten Ankerbefehl. Die Betriebssystem-Automatisierung konnte Fenster, Bedienelemente und HUD auslesen. Die externe Mausbedienung war wegen wechselndem Fensterfokus nicht zuverlässig. Die vollständige Szene wurde deshalb über Ereignisse im laufenden Fenster geprüft. Der erste Fensterversuch erlitt einen nativen Direct3D-Absturz. Die Windows-Version verwendet für diese 2D-Darstellung den Software-Renderer.

## Lastmessung

Intel Core i7-1185G7, 8 logische Prozessoren, Release x64, zwei Skorpione, Standardkonfiguration, fester Schritt 16,667 ms. Der Aufbau beginnt mit 494 Basaltziegeln in zwei Lagen. Nach 180 Aufwärmticks folgen der ruhende Bau, sechs reguläre Setzaufträge und der Bruch eines zusätzlichen Pfeilers mit fünf fallenden Teilen. Der Messaufbau stellt die 494 Steine und die sechs fertigen Werkstücke direkt bereit. Die funktionale Abnahme oben erarbeitet ihre Ressourcen selbst.

| Abschnitt | Ticks | Mittel ms | p95 ms | Maximum ms | Kontakte gesamt / geprüft¹ | Fallkörper¹ | Iterationen¹ | Neuberechnungen |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Ruhe | 600 | 0,0042 | 0,0065 | 0,0381 | 1418 / 0 | 0 | 0 | 0 |
| Sechs Bauaufträge | 300 | 0,2015 | 0,1429 | 21,4935 | 1432 / 1432 | 0 | 1 | 6 |
| Begrenzter Einsturz | 180 | 0,0448 | 0,0080 | 6,2563 | 1437 / 8 | 5 | 2 | 3 |

¹ Maximum pro Tick. Geprüfte Kontakte zählen auch erneute Prüfungen während einer Kaskade. Geometrie, Lastzustand und Dachabdeckung sind gecacht. Im ersten Messaufbau vor der lokalen Neuberechnung lag die längste Bauprüfung bei rund 67 ms. Die Durchläufe unterlagen unterschiedlicher Hintergrundlast. Die umgesetzte Änderung lässt sich unmittelbar an den acht geprüften Kontakten des abgetrennten Einsturzbereichs erkennen.

Die Zeitmessung schließt die Szenarioaktion und den Simulationsschritt ein. Renderer, Netztransport und Replay-Dateizugriffe liegen außerhalb dieser Messung. Der längste Bautick überschritt das 60-Hz-Zeitbudget. Desktop und Echtzeit-Headless behalten die Schrittweite bei und arbeiten einen Rückstand in begrenzten Stapeln ab.

## Grenzen

Die feste Rastergeometrie begrenzt Ausrichtung, Kontaktauflösung und Kippen. Die Lastverteilung ist eine Näherung. Die Bauprüfung lässt geometrisch gültige, aber mechanisch schwache Versuche zu. Abgedeckte Lager sind fest ausgewiesene Flächen. Sicht außerhalb der Lager ist abstandsbasiert. Die Reproduzierbarkeitsprüfung bezieht sich auf denselben Build. Der damalige Build meldete NuGet-Sicherheitswarnungen zur seinerzeit eingebundenen ImageSharp-Version 2.1.13.
