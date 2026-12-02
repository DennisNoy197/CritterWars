# CritterWars

Zwei Skorpione teilen sich eine endliche Karte. Jeder kann fressen, Material sammeln, Bauteile herstellen, ein Lager schützen und in die Bauten des anderen eingreifen. Die bisherige Arena hatte keine Rundenwertung. Der neue Freilauf zeigt Zeit, Zustand, Energie und Vorräte. Ein erschöpftes Tier kann verhungern. Ein Neustart beginnt eine neue Episode.

## Start und erster Ziegel

Im Projektordner mit dem .NET-SDK und der .NET-8-Desktopumgebung starten.

```powershell
dotnet run -c Release
```

1. **Skorpion 1** startet mit **Mensch**. Kleine Kästchen sind Materialquellen, runde Punkte sind Nahrung. Die Legende unter der Karte zeigt Farben und Namen. Der blasse Kreis um das ausgewählte Tier zeigt seine Sammelreichweite am Boden. Erreichbare Quellen tragen auf der Karte dieselbe Nummer wie in der Liste **Quellen in Greifreichweite**.
   Beim Start mit Seed 1 ist Lehm erreichbar. Menge 2 einstellen und in der Lehmzeile **Sammeln** drücken. Die Zeile zeigt die Entfernung und den Restvorrat. Beim Weiterlaufen und beim Tierwechsel aktualisiert sich die Liste.
2. Unter **Werkstatt und Bau** `brick`, `Lehm` und `base` wählen. **Fertigen** verbraucht zwei Volumeneinheiten Lehm. Die fertige Stückzahl erscheint im Inventar.
3. Der gelbe Rahmen markiert den Anker, die grüne Fläche den vorgeschlagenen Stein. **Setzen** startet den zweiten Arbeitsgang. Für den nächsten Ziegel beispielsweise `north` oder `top` wählen und erneut sammeln und fertigen.
4. Für den Mischziegel **Verbund** je eine Einheit Lehm und Basalt sammeln. Die Werkstatt zeigt Mengen, Gewicht, Härte, Festigkeit, Reibung und Arbeit.
5. Saftbeeren oder Ölkerne sammeln. Unter **Inventar und Lager** die mitgeführte Nahrung auswählen und **Essen** drücken. Ein Klick frisst bis zu einer Einheit. Die Zahl am Button zeigt die Portion, begrenzt durch Inventar und freien Verdauungsplatz. Zuerst steigt der Verdauungsvorrat, danach die verfügbare Energie bis zur Speichergrenze. Beide Nahrungsarten liefern 60 J pro Einheit, die Saftbeere bis zu 24 J/s und der Ölkern bis zu 4 J/s. In Pause läuft die Verdauung mit jedem Einzelschritt weiter.

### Geruchssinn

Im Feld **Geruchssinn** siehst du, was das ausgewählte Tier links und rechts riecht. Lehm hat an jeder Quelle das Muster **B9·EA·16·0F**. Steht die Quelle links vom Tier, ist bei einer einzelnen Quelle der linke Wert höher. Beim Annähern steigt die Stärke. Das Muster bleibt gleich.

Beim ersten Kontakt kennt der Skorpion das Muster. Sobald er selbst Lehm gesammelt hat, zeigt er dazu den Namen **Lehm** an. Verschwindet der Duft und taucht später wieder auf, erscheint **wiedererkannt**. Jedes Tier sammelt diese Erfahrung für sich. In dieser Version riechen die Material- und Nahrungsquellen der Karte. Die Standardreichweite beträgt sieben Meter je Sensor, einstellbar über `physics.smellRange`.

### Bedienung

| Eingabe | Wirkung |
|---|---|
| W/S oder ↑/↓ | Vorwärts und rückwärts |
| A/D oder ←/→ | Links und rechts drehen |
| Tab oder Tierauswahl | Tier wechseln. Für das zweite Tier bei Bedarf **Mensch** auswählen |
| Klick auf ein Bauteil | Ziel für Tür, Rückbau, Greifer oder Angriff. Weitere Klicks schalten überlappende Bauteile durch |
| Leertaste, Einzelschritt | Pausieren, fortsetzen oder einen festen Tick ausführen |
| Esc, Abbrechen | Auftrag abbrechen und Vorschau ausblenden. **Setzen** oder ein Slotwechsel aktiviert sie erneut |
| Aktoren testen, J/K | Gewählten Kanal negativ/positiv ansteuern. L wählt die gewünschte Standgruppe für den nächsten direkten Test |
| Neustart, Neue Karte | Gleicher Seed oder neuer Seed. Die Controllerzuweisung bleibt erhalten |

Die Weltachsen bleiben beim Drehen des Tiers fest. Norden liegt oben, Osten rechts. Die Zahl auf dem Stein ist die Oberkante in Rasterhöhen. **T** kennzeichnet eine geschlossene Tür, **↔** die offene Tür und **D** das Dach. Im Diagnosemodus markieren Punkte die verbundenen Flächen. Stark beanspruchte Steine erhalten eine rote Kontur.

**Greifen** nimmt einen losen, erreichbaren Stein an einer Klaue auf. **Ablegen** lässt ihn los. Ohne gegriffenen Stein wird das erste fertige Bauteil aus dem Inventar lose abgelegt. **Klaue** und **Stich** treffen im Bereich des sichtbaren Werkzeugendes. Ist ein Ziel markiert, muss das Werkzeug dieses Ziel berühren. Ein Klick in die freie Arena hebt die Zielauswahl auf.

Die markierten Lager **L1** und **L2** belegen jeweils 3 × 2 Rasterfelder. Zum Einlagern und Entnehmen muss das Tier am Boden innerhalb der Markierung stehen. Beide Tiere dürfen auf ein zugängliches Lager zugreifen. Ein eigener Türrahmen lässt sich öffnen. Zum geordneten Rückbau muss die Oberseite frei sein. Angriffe können auch einen belasteten Träger brechen.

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

Der Client fährt kurz an, sammelt, fertigt und setzt einen Ziegel. Ohne `--sync` läuft die Headless-Welt in Echtzeit. Im Desktopfenster gibt **Extern** das gewählte Tier für eine Verbindung frei. [Bridge-Protokoll](Bridge/PROTOCOL.md) · [Beispielclient](examples/controller.ps1)

```powershell
dotnet run -c Release -- --check
dotnet run -c Release -- --ui-check --port 0
dotnet run -c Release -- --benchmark
```

Die Abnahme verwendet das mitgelieferte Standardprofil. Eigene Versuchsparameter am besten unter einem eigenen Dateinamen speichern. Der Desktoptest öffnet ein Testfenster und schließt es nach der Szene. Der Benchmark misst ausschließlich den Simulationskern. [Spielregeln und Zuständigkeiten](Models/RULES.md) · [Abnahme und Messwerte](Checks/REPORT.md)
