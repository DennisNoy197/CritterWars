# CritterWars

Zwei Skorpione teilen sich eine endliche Karte. Jeder kann fressen, Material sammeln, Bauteile herstellen, ein Lager schützen und in die Bauten des anderen eingreifen. Die Standardarena misst 128 × 128 Spielmeter. Die feste schräge Draufsicht zeigt die Umgebung des ausgewählten Tiers und lässt sich bis zur Gesamtkarte herauszoomen. Ein erschöpftes Tier kann verhungern. Ein Neustart beginnt eine neue Episode.

## Start und erster Ziegel

Im Projektordner mit dem .NET-SDK und der .NET-8-Desktopumgebung starten.

```powershell
dotnet run -c Release
```

1. Bei Seed 1 liegen die linke Klaue von Skorpion 1 und die erste Lehmquelle übereinander. Wähle **Linke Klaue**, **Lager 0** und drücke in der Lehmzeile **Sammeln**. Die Schaltfläche wird aktiv, sobald die Klaue das Interaktionsvolumen der Quelle erreicht.
2. Hebe die Schulter mit **R** etwas an. Wähle **brick** und **Lehm** und drücke **Fertigen**. Der Ziegel braucht vor der Hand Platz und eine ausreichende Backenöffnung. Bei Erfolg hält die Klaue das Werkstück. Bei blockierter Ausgabe bleiben die Zutaten im Lager.
3. Bewege mit **Q/E**, **R/F** und **T/G** Schulter und Ellenbogen. Unter **Aktoren testen** kannst du mit **J/K** jedes Handgelenk rollen, nicken und schwenken. **Umschalt** dosiert die Bewegung fein. Zum Stapeln hebe den Ziegel über die Auflage, richte seine Flächen aus und senke ihn ab. Im Fangbereich übernimmt **Fein ausrichten** die letzte Korrektur. **Lose ablegen** öffnet die Klaue. Schwerkraft und Kontakt tragen den Stapel.
4. Für ein freies Gemisch gib vier Mengen in der Reihenfolge der Lager ein. Ihre Volumensumme muss der Form entsprechen. Ein leeres Mengenfeld verwendet das gewählte Rezept. Zum Essen wähle Lager und Menge. Gestein hinterlässt Restmasse, Beeren und Kerne geben Energie über die Verdauung frei.

Auf den beiden aktuellen Karten liefert eine ganze Beere oder ein ganzer Kern nach der Verdauung 6.120 J. Die Startreserve beträgt 6.800 J. Der dreiminütige Arbeitszyklus ist im Abnahmebericht beschrieben. [Energieprüfung](Checks/KOERPER-ABNAHME.md)

### Bewegung und Sensoren

W/S läuft vorwärts und rückwärts, A/D dreht den Körper. Die Komfortsteuerung koordiniert beide Dreibeine. **L** fordert beim manuellen Test die andere Standgruppe an. Zum Arbeiten mit einer schweren Last kann es helfen, die Gruppe mit zwei Füßen auf der Werkzeugseite aufzustellen. Die beiden Geruchszeilen zeigen Zucker, Fasern, Öl, Wasser, Stein, Keramik, Gummi und Metall in dieser Reihenfolge.

Mit **Tab** wechselst du das Tier. Leertaste pausiert, **Einzelschritt** führt einen Tick aus. Mausrad zoomt, Ziehen mit der Mitteltaste verschiebt die Ansicht. **Gesamte Arena anzeigen** und **Skorpion zentrieren** stellen die Kamera ein. Ein Klick wählt das sichtbare Objekt zur Inspektion. Tür und Rückbau erfordern Kontakt an der gewählten Klaue.

Unter **Aktoren testen** wählst du eine Achse und eine Tastzone. Die Anzeige zeigt Stellung, Geschwindigkeit, Last und Länge beider Gegenspieler. In der Tastzone siehst du die lokale Kraftrichtung, Normallast in Newton und die normierten KI-Werte. **Kontakte und Baulasten** markiert die berührten Körperstellen goldfarben.

Mit **Augenansichten** über der Arena öffnest du beide Perspektiven des ausgewählten Tiers. Unter den Bildern stehen Tier, Episode und Tick. Einzelschritt, Pause und Tierwechsel gelten auch für dieses Paar. Auflösung, Sichtfeld und Montage lassen sich unter **Augenkameras einstellen** ändern. [Beispielbilder und Prüfbericht](Checks/TASTSINN-ABNAHME.md)

Die Standardkarte verwendet Konfiguration 3 und TCP-Protokoll 3. Clients mit Protokoll 2 können die bisherigen 178 Kanäle lesen. Die alten Konfigurationen 1 und 2 sowie ihre Aufzeichnungen verwenden den bisherigen Körper und Protokoll 1. In der neuen Mechanik bleiben auch passend ausgerichtete Nachbarziegel einzeln beweglich. Die helle Markierung kennzeichnet eine ausgerichtete Ablage. [Körpervertrag und Migrationshinweise](Bridge/KOERPER.md)

Arena und Renderer laufen unter .NET 8. BepuPhysics 2.4.0 löst die Starrkörperkontakte. Die gemeinsame Buildprüfung sperrt direkte und transitive SixLabors-Pakete. [Projektweite Paketprüfung](Directory.Build.targets)

## Parameter und Reproduzierbarkeit

Die versionierte Standarddatei enthält Karte, Quellenmengen, Materialien, Nahrung, Tierprofile, Vorlagen, Mischungen und Physik. **Parameter** öffnet den JSON-Editor. Über den Pfad lässt sich eine andere Datei laden oder eine Variante speichern. `players` wählt je Tier einen Schlüssel aus `profiles`. Beim Bearbeiten zeigt der Dialog abgeleitete Werte an. Speichern validiert die Konfiguration, prüft die Kartenerzeugung und beginnt eine neue Episode mit demselben Seed. [Standardkonfiguration](Config/default.json)

```powershell
dotnet run -c Release -- --config Config/default.json --seed 42
dotnet run -c Release -- --seed 1 --record versuch.ndjson
dotnet run -c Release -- --replay versuch.ndjson
```

Ein Aufnahmeziel muss neu sein. Die Aufzeichnung enthält Konfiguration, Seed, Episoden, ausgeführte Aktionen und Schritte einschließlich Leerlauf. Der Replay-Modus gibt die Schlussbeobachtung von Tier 0 aus. Stabile IDs, Tierreihenfolge 0 vor 1 und feste Schritte ermöglichen Wiederholungen im selben Build. Im Vergleichstest stimmen die serialisierten Beobachtungen exakt überein. Für berechnete Skalare verwenden die Szenarien gewöhnlich eine absolute Toleranz von `1e-6`. Plattformübergreifende Bitgleichheit wurde nicht geprüft.

## Externer Controller und Prüfungen

Die Schnittstellenbeschreibung zeigt, wie du eine steuernde KI anschließt, ihr ein Spielziel vorgibst und ihre Entscheidung an die Simulation sendest. [Steuernde KI konfigurieren](Bridge/KI-CONTROLLER.md)

Im ersten Terminal die synchrone Welt starten, im zweiten den mitgelieferten PowerShell-Client. Der Client braucht keine Zusatzpakete.

```powershell
dotnet run -c Release -- --headless --sync --controllers 1 --port 45671
```

```powershell
./examples/controller.ps1 -Port 45671 -Verify
```

Der Client sendet antagonistische Laufmuskelbefehle und liest die 178 Basissignale und 140 Tastwerte. Mit `-Classic` verwendet er den alten Ablauf für eine Welt der Version 1 oder 2. Ohne `--sync` läuft die Headless-Welt in Echtzeit. Im Desktopfenster gibt **Extern** das gewählte Tier für eine Verbindung frei. [Bridge-Protokoll](Bridge/PROTOCOL.md) · [Beispielclient](examples/controller.ps1)

```powershell
dotnet run -c Release -- --check
dotnet run -c Release -- --ui-check --port 0
dotnet run -c Release -- --benchmark
dotnet run -c Release -- --benchmark-3d
dotnet run -c Release --project Checks/ArenaSmoke/ArenaSmoke.csproj
```

Die Spielregression verwendet die ursprüngliche Referenzkarte. Die zusätzlichen Prüfungen fahren die 128er- und die 256er-Karte ab. Für einen Desktopstart auf der großen Prüfkarte dient `dotnet run -c Release -- --config Config/large.json`. Eigene Versuchsparameter am besten unter einem eigenen Dateinamen speichern. Der Desktoptest öffnet ein Testfenster und schließt es nach der Szene. `--benchmark` misst den klassischen Strukturtest. `--benchmark-3d` misst Simulation, Zustandskopie, Rasterisierung und Speicher nach Szenario und Zoomstufe. [Architektur, Koordinaten und Geometrie](CritterWars.Rendering3D/README.md) · [Körperprüfung und aktuelle Messwerte](Checks/KOERPER-ABNAHME.md). [Spielregeln und Zuständigkeiten](Models/RULES.md) · [Abnahme und Messwerte](Checks/REPORT.md)
