# Arena, Raumdarstellung und Desktop

## Projekte und Lebensdauer

| Projekt | Schnittstelle und Zuständigkeit |
|---|---|
| `CritterWars.Arena` (.NET 8) | `CritterWars.World.Definitions.Parse(json)` prüft die Definitionen. Eine `Simulation(config, seed, episode)` besitzt Boden, Körper, Ressourcen, Aufträge, Gedächtnis und Strukturindex. `Submit(Packet)` übernimmt eine Aktion, `Step()` führt genau einen festen Schritt aus. Die Bibliothek verwendet für den Körper der Konfiguration 3 BepuPhysics 2.4.0 mit BepuUtilities. |
| `CritterWars.Rendering3D` (.NET 8) | `SceneReader.Capture` liest einen Zustand unter der Sperre des Aufrufers. `ArenaRenderer.Render` erzeugt daraus BGRA-Pixel. `Pick` liefert Objektart, ID, Abstand, Weltpunkt und Flächennormale. Beide Operationen benutzen dieselbe Kamera und dieselben Flächen. |
| `CritterWars` | Avalonia-Eingabe, Uhr, Bitmap-Übertragung, Parameterdateien, Controller-Sockets und NDJSON-Aufzeichnungen. `Session.Reset` erzeugt die nächste Episode. Die Auswahl ist an Episode, Objektart und ID gebunden. Ein Neustart verwirft auch Bodenanker und Kameraauswahl. |
| `Checks/ArenaSmoke` | Separater Konsument der Arena. Das ausführbare Beispiel lädt JSON und erntet über den normalen Aktionspfad. |

Definitionen bleiben während der Episode stabil. Der Host veröffentlicht unveränderliche Arrays und Werttypen. Gelenkstellungen und Werkzeugenden sind Kopien. Die Strukturrevision, Quellenverfügbarkeit und im Diagnosemodus die Lastberechnung steuern die Wiederverwendung statischer Zustandslisten. Eine Strukturänderung kostet einen Durchlauf über die Bauteilliste. Der Renderer verwendet die Geometrie unveränderter Körper dabei weiter. Modelltransformation, Sichtprüfung, Strahltest und Rasterisierung laufen außerhalb der Simulationssperre. Die TCP-Bridge liest je nach Konfigurationsversion die Körperbeobachtung oder die historische Beobachtung mit Sichtweite und Gedächtnis.

## Koordinaten und Kamera

X wächst nach Osten, Y nach Süden, Z nach oben. Eine Einheit entspricht einem Spielmeter. Winkel werden in Radiant gemessen. `Heading = 0` zeigt nach +X, positive Winkel drehen in der Bodenebene nach +Y. Das Tier steht mit seinem Bezugspunkt im Mittelpunkt der Standfläche auf der aktuellen Stützhöhe. Ein Bauquader beginnt an der kleinsten X/Y/Z-Ecke auf dem 0,1-m-Bauraster, seine Oberkante liegt bei `At.Z + H`.

Die orthografische Kamera steht im Südosten, mit 45° Azimut und 45° Höhe über dem Horizont. Zoom und Verschiebung halten diese Orientierung. Die Übersicht passt die projizierte Hülle aus Kartengröße und Körperhöhen ins Fenster ein. Jeder Bildpunkt definiert einen eigenen Strahl parallel zur Blickrichtung. Auswahl prüft die sichtbaren Dreiecksseiten und ordnet Treffer nach Strahlabstand. Wiederholte Klicks am selben Punkt gehen durch die getroffenen Objekte. Der Dachschnitt entfernt Dachflächen auch aus der Auswahl.

Der Bauquader folgt der aktiven Klaue auf dem 0,1-m-Raster. Der Renderer verwendet für das gehaltene Teil dieselben Maße und denselben Mittelpunkt wie Ablage, Einbau und Kollisionsprüfung.

## Geometrie des physischen Körpers

Der Starrkörperzustand enthält Mittelpunkt, Quaternion und lokale Kantenlängen. Gerundete Gliedmeshes und Klauen folgen den Gelenkkörpern. Die Kollisionsquader umschließen die abgerundeten Formen. Dreibeine sind Verbundkörper mit drei Fußsohlen. Die offene Tür besitzt zwei Pfosten und einen Sturz. Der Rasterindex enthält Hüllkästen zur Nachbarsuche. Die Kontaktrechnung verwendet die orientierten Formen. Die Arena hält genau eine Mechanik pro Episode und gibt die gepoolten Puffer beim Zurücksetzen frei.

## Geometrie und Näherungen des klassischen Körpers

| Objekt | Physische Grundlage | Sichtbare Form und Vereinfachung |
|---|---|---|
| Boden und Grenze | Endliche XY-Fläche mit Raster und Bewegungsschranke am Rand | Bodenplatte mit Seitenflächen. Die sichtbare Plattendicke unter Z = 0 dient der Orientierung. Das Raster verdoppelt beim Herauszoomen seinen Linienabstand. |
| Gebaute und lose Ziegel | Aktuell belegter achsenparalleler Quader, einschließlich gedrehter oder gekippter Maße | Quader in derselben Lage mit schmaler Fase. Ein Band markiert lose Teile. Die Fase lässt Kontaktkanten zwischen Nachbarn erkennen. |
| Dach | Quader, Auflage und Dachabdeckung aus der Struktur | Flaches Bauteil mit markierter Oberseite. Der Dachschnitt beeinflusst ausschließlich die Editoransicht. |
| Tür | Geschlossen sperrt der Quader. Geöffnet bleiben Strukturkontakte erhalten und der Bewegungsprüfer gibt den Durchgang frei. | Geschlossenes Blatt bzw. schmaler Sturz an der Oberkante. Die seitlichen Wangen sind tatsächlich gebaute Nachbarteile. Der Sturz hat keine zusätzliche Werkzeug- oder Bewegungskollision. |
| Quelle und Nahrung | Fester XY-Probenpunkt am Boden mit endlichem Vorrat | Kantiges Mineral oder gerundeter Nahrungskörper. Die Silhouette dient der Auswahl. Die Sammeldistanz wird zum Probenpunkt gemessen. Erschöpfte Quellen verschwinden. |
| Lager | Bodenrechteck für Zugriff und Abdeckung | Flache, mit L1 bzw. L2 bezeichnete Fläche. Ihre geringe Zeichendicke vermeidet deckungsgleiche Flächen. |
| Skorpion | Körperradius, Profilgröße, Höhe, Ausrichtung, zwei Dreibeingruppen, je drei Achsen an den Werkzeugen | Facettierte Körpersegmente, sechs angewinkelte Beine, zwei Klauen und ein gegliederter Schwanz. Fußpolster und paarige Krallen folgen den sechs simulierten Sohlen. Im Diagnosemodus markiert Grün den Oberflächenkontakt und Orange einen freien Fuß. Die segmentierten Gelenkbögen sind visuelle Näherungen. |
| Werkzeug und gehaltenes Teil | `ToolPoint` bestimmt die XY-Position. Greifen prüft bei Standhöhe + 0,4 m, ein Schlag bei Standhöhe + 0,7 × Profilgröße, jeweils mit eigenem Kontaktradius. | Klauenöffnung und Stachel folgen den Gelenken. Das Stachelende liegt auf der Schlaghöhe, die Klauenfinger umschließen den Greifpunkt. Der Bogen des Schwanzes und die Finger erzeugen keine zusätzliche Reichweite. Ein getragenes Teil verwendet die letzten Quadermaße und sitzt am aktiven Greifer. Seine Unterkante bleibt auf oder über Standhöhe. |
| Bauvorschau | `CarryBox` und `Preview` | Grün umreißt einen gültigen Einbau an der Klaue, Rot einen gesperrten. Lose Teile haben einen dunklen Streifen, fest verbaute eine helle Fuge. |

## Rendererwahl und Grenzen

Die lokale Bibliothek `Aetherwing/src/DeNo.Rendering3D` besitzt einen CPU-Renderer und eine orthografische Kamera. Ihr Projekt richtet sich an `net10.0` und referenziert `DeNo.Imaging`. CritterWars verwendet für seine beiden neuen Bibliotheken `net8.0` und eigene kleine Dreiecks-, Kamera- und Rasterroutinen auf Basis von `System.Numerics`. Ein paralleles Licht schattiert Oberseiten und Flanken. Ein Gleitkomma-Tiefenpuffer entscheidet pro Pixel über die sichtbare Oberfläche. Die Ausgabe verwendet gegenwärtig eine Rasterprobe pro logischem Fensterpixel.

Grundmeshes werden geteilt. Statische Körper liegen in 8-m-Sektoren mit räumlichen Hüllquadern. Aufnahme und Trefferauswahl verwerfen Sektoren und Körper, deren Projektionen das Fenster bzw. den Zeiger verfehlen. Ein Wechsel der Strukturrevision aktualisiert den Sektorindex. Die Simulation indiziert Baukörper in Meterzellen und berechnet Überlappung und Kontaktfläche an den tatsächlichen Quaderkanten. Quellensuche, Sammeln, Sicht und Geruch benutzen einen separaten zweidimensionalen 8-m-Index.

## Karten und Replays

Die Kartenbreite liegt bei 18 bis 256, die Tiefe bei 12 bis 256 Metern. Die höchsten belegbaren Bauzellen enden bei Z = 128. Das Bodenraster braucht etwa 64 KiB bei 128² bzw. 256 KiB bei 256² für die Zellwerte. Baukörper belegen nur ihre tatsächlichen Raumzellen. Farb- und Tiefenpuffer zusammen benötigen acht Byte je Bildpunkt.

Version 1 mit explizitem `pairsPerKind` erhält die ursprünglichen Startplätze, Reihenfolge der Zufallsziehungen und Quellen-IDs. [Klassische Karte](../Config/classic.json)

Version 2 verwendet auf jeder Seite einen Startplatz nahe einem Viertel der Kartenbreite auf der mittleren Zeile. Der erste Satz Quellen liegt bei der Standardkonfiguration 2,35 m um den Start. Für die übrigen Paare erzeugt der Seed verteilte Positionen mit Mindestabstand. `mirrored` spiegelt an der mittleren X-Koordinate. `pairsPerKind` (1–64) hat Vorrang. Fehlt es, ergibt sich die Zahl der Paare je Ressourcenart als aufgerundetes `width × height / areaPerPair`. Zulässige Flächen je Paar sind 256 bis 65.536 m². Bei den fünf Standardarten und 1.024 m² pro Paar ergeben sich 160 bzw. 640 Quellen. Zu dichte Belegungen können bei der Erzeugung abgewiesen werden. [Standardkarte](../Config/default.json) · [256er-Prüfkarte](../Config/large.json)

Replays laden die eingebettete Konfiguration. Zum Wiederholen eines alten Versuchs ohne Aufzeichnung werden dessen Konfiguration und Seed benötigt. Die neue Standarddatei erzeugt mit demselben Seed eine andere Welt. Konfigurationen 1 und 2 verwenden Netzwerkprotokoll 1. Konfiguration 3 bietet Protokoll 3 und den kompatiblen Zugang mit Protokoll 2.

## Augenpaar

Für das ausgewählte Tier berechnet `ArenaRenderer.RenderEyes` zwei Zentralprojektionen aus einem unveränderlichen `SceneSnapshot`. Der bestehende Meshaufbau behält alle Flächen. Editor und Augen verwerfen die abgewandten Dreiecke anhand ihrer jeweiligen Kamera. Die Perspektivkamera schneidet Dreiecke vor der Projektion an Nah- und Fernebene und verwendet die reziproke Tiefe im gemeinsamen Software-Rasterisierer. Eigenkörper, Ziegel, Quellen und Dächer werden mit derselben Szenengeometrie gezeichnet. Raster, farbige Belastungsanzeige und Auswahlhilfen gehören zur Außenkamera.

Standard sind 320 × 240 Pixel pro Auge, 4:3 mit quadratischen Pixeln, 90° **horizontal** und damit etwa 73,74° vertikal. Beide parallelen Blickrichtungen sind um 8° gesenkt. In lokalen Rumpfkoordinaten liegt die linke Linse bei (0,397; −0,061; 0,185) m und die rechte bei (0,397; +0,061; 0,185) m. Alle Abstände einschließlich der Nahgrenze von 0,01 m skalieren mit der Profilgröße. Die Ferngrenze umfasst Kartendiagonale, höchste sichtbare Geometrie und 2 m Reserve. Auge und sichtbares Augengehäuse benutzen denselben Montageparameter.

Das Fenster fordert bei aktivierter Vorschau höchstens zehn Paare pro Sekunde an (einstellbar). Ein einzelner Hintergrundauftrag verarbeitet beide Bilder. Das Fenster übernimmt anschließend beide Puffer mit einem gemeinsamen Tier-, Episoden- und Tickstempel. Ein überholtes Paar eines anderen Tiers, einer alten Episode oder einer früheren Kameraeinstellung wird verworfen. Ein neuer Versuch mit deaktivierter Vorschau erzeugt null Augenbilder. Pausierte Zustände können mit geänderten Einstellungen erneut angesehen werden. Auflösung (160 × 120 bis 640 × 480), Rate (1–30 Paare/s), Öffnungswinkel und Montage sind Fenstereinstellungen.
