# CritterWars TCP-Protokoll

Die Standardarena bietet im Handshake Version 3 für Körper und Tastsinn sowie Version 2 für bestehende Clients. Nach der Anmeldung mit Version 3 liefert `{"type":"schema"}` die Kanalnamen, Reihenfolge und Referenzkraft dieser Episode. [Körpervertrag und Migration](KOERPER.md)

## Historisches Protokoll 1 für Konfigurationen 1 und 2

Der Server lauscht auf IPv4-Loopback, standardmäßig Port 45671. Eine UTF-8-JSON-Nachricht pro Zeile, Abschluss LF. Auf jede Anfrage folgt genau eine Antwort. Die eingehende Zeile darf höchstens 16 384 Zeichen enthalten. Überlange Zeilen schließen den Socket. IDs, Feldnamen und Aktionsnamen aus den Antworten übernehmen. Pro Socket ist ein Tier beanspruchbar. Lokale Controller teilen sich die Vertrauensgrenze des Desktopbenutzers.

## Anmeldung und Beobachtung

```json
{"type":"hello","version":1,"animal":0}
{"type":"welcome","version":1,"animal":0,"episode":1,"tick":0,"synchronous":true}
{"type":"observe","template":"brick","recipe":"Lehm"}
```

Der vollständige Mitschnitt enthält genau diese Anfrage/Antwort-Paare einschließlich der ungekürzten Beobachtung für Seed 1 auf der Referenzkarte `Config/classic.json`. [Vollständiger Handshake mit Beobachtung](../examples/handshake.ndjson)

Die Beobachtung enthält `episode`, `tick`, `animal`, Körperdaten, Energie, getragene Last, Verdauung, neun Werkzeugstellungen, 13 Aktorkanäle, Fußstellungen und Bodenkontakte. Hinzu kommen Rohinventar, ein gegebenenfalls getragenes Teil, sichtbare Quellen/Bauteile, ein eventuell sichtbarer Gegner, Lager, letzte Sichtungen, laufender Auftrag, Status und die Einbauprüfung an der Klaue. Inventare anderer Tiere sind privat. Einträge in `memory` und `depots[].lastSeen` tragen den tatsächlichen Sichtungstick. Bei unbekanntem Inhalt ist `lastSeen` null. `visible` bezeichnet aktuelle Erkennbarkeit einschließlich physischem Lagerzugriff.

`actions` enthält die aktuell ausführbaren Befehle. `body.grip` ist 0 für links und 1 für rechts. `body.carry` enthält Objekt-ID, Rezept, Quader und Orientierung des Werkstücks bereits ab Fertigungsbeginn. Die Orientierung gibt für lokale X/Y/Z jeweils die vorzeichenbehaftete Weltachse ±1/±2/±3 an. `placement.valid` und `placement.reason` beschreiben den festen Einbau an dieser Position. Bei leerer Klaue sind `carry` und `placement` null.

### Fußkontakte für das Gangtraining

Mit `{"type":"observe","gait":true}` enthält dieselbe Beobachtung unter `body.gait` die sechs Füße des eigenen Tiers. `body.stand` bezeichnet die angetriebene Dreiergruppe (0 oder 1). `gait.swing` läuft beim Umsetzen der anderen Gruppe von 0 bis 1. Bei 1 ist ihr Schritt abgeschlossen.

Jeder Eintrag in `gait.feet` enthält `group`, `leg` (−1 hinten, 0 Mitte, 1 vorn), `side` (−1 oder +1 entlang der lokalen Querachse), `x`, `y`, `z` (Sohlenmitte in Weltmetern) und `contact`. Ein Kontakt erfordert eine Oberfläche unter genau dieser Sohle. Am Rand eines Ziegels können sich die drei Kontaktwerte einer Gruppe unterscheiden. Im Stand auf ebenem Grund können alle sechs Füße aufliegen.

Die Quader in `blocks`, `body.carry` und `placement` verwenden Weltmeter. Bauteile können Koordinaten und Abmessungen mit Nachkommastellen haben.

### Geruchssensoren

`observation.smell` ist eine Liste der aktuell wahrgenommenen Duftmuster des angemeldeten Tiers. Eine leere Liste bedeutet, dass keiner der beiden Sensoren eine aktive Quelle riecht. Jeder Eintrag enthält:

| Feld | Bedeutung |
|---|---|
| `pattern` | Vier Kanalwerte `a`, `b`, `c`, `d` von 0 bis 255. Eine Ressourcenart hat an allen Quellen dasselbe Muster, auch nach einem Seedwechsel. Für `lehm` sind die Werte 185, 234, 22 und 15. |
| `left`, `right` | Stärke am jeweiligen Sensor vorne links und vorne rechts, normiert auf [0, 1]. Die Stärke fällt linear mit der räumlichen Entfernung. Je Duft und Seite zählt der höchste Wert aller nicht erschöpften Quellen dieser Art. |
| `encounters` | Zahl der Wahrnehmungsphasen dieses Musters für dieses Tier in der aktuellen Episode. Ein Tick ohne dieses Muster trennt zwei Phasen. Überlappende Quellen mit durchgehendem Duft ergeben eine Phase. |
| `knownResource` | Anfangs null. Nach dem eigenen erfolgreichen Sammeln einer Probe enthält das Feld die zugeordnete Ressourcen-ID. |

Die Sensoren werden beim Start und nach jedem Simulationsschritt aktualisiert. Zusätzliche `observe`-Anfragen verändern die Begegnungszahl nicht. Inventare und Lagerbestände geben kein Geruchssignal ab.

## Tick und Steuerung

```json
{"type":"action","episode":1,"tick":0,"action":{"forward":0.35,"turn":0}}
{"type":"accepted","episode":1,"tick":1}
{"type":"action","episode":1,"tick":1,"action":{"axes":[0.4,0,0.4,0,0,0,0,0,0,0,0,0,0],"stand":0}}
{"type":"accepted","episode":1,"tick":2}
```

Die Antworten oben gelten im Synchronmodus mit einem Controller. `action.tick=t` verwendet die Beobachtung t und wirkt im Übergang t → t+1. Jeder externe Teilnehmer sendet höchstens eine Aktion für t. Die letzte benötigte Eingabe schließt den Schritt ab. Bei zwei Teilnehmern erhält der erste als Antwort noch t. Er fragt mit `observe` erneut ab, bis t+1 vorliegt. Eine vorgemerkte Eingabe darf beim Warten nicht erneut gesendet werden. Zur Synchronisation genügt `{"kind":"idle"}` als Aktionsinhalt.

Im Echtzeitmodus meldet `accepted` die Annahme für den aktuellen Tick. Erst die Beobachtung nach der Verarbeitung enthält das Ergebnis. Wenn zwischen Beobachtung und Senden ein Tick vergangen ist, meldet der Server `wrong_tick`. Dann die Beobachtung erneuern. Der Controller sendet nur Befehle für sein angemeldetes Tier. Seed, Profile, Reset, Controllerzuweisung und Zeitsteuerung liegen beim lokalen Versuchsleiter.

| Index in axes | Bedeutung |
|---|---|
| 0, 1 | Vortrieb, Drehung Gruppe A |
| 2, 3 | Vortrieb, Drehung Gruppe B |
| 4, 5, 6 | Linke Klaue schwenken, ausfahren, schließen |
| 7, 8, 9 | Rechte Klaue schwenken, ausfahren, schließen |
| 10, 11, 12 | Stachel schwenken, ausfahren, stechen |

Alle Kanäle sind signierte Sollwerte in [−1, 1]. Bei freier Klaue öffnet eine negative Klauenbewegung den Griff. Während des Tragens steuert derselbe Kanal die Höhe des Werkstücks. Beim Überqueren einer freien Auflagehöhe hält die Klaue dort an. Ein neutraler Tick und ein neuer Hubimpuls setzen die Bewegung fort. Eine Freigabe erfolgt mit `drop` oder `build`. Positive Drehung ist im Weltbild im Uhrzeigersinn. `stand` ist 0 für A, 1 für B. Ohne `axes` steuern `forward` und `turn` den Komfortgang. Mit `axes` müssen sie null oder ausgelassen sein. Ein diskreter Auftrag darf im selben Paket stehen. Während des Auftrags haben die belegten Aktoren Vorrang.

## Arbeit und Fehler

Beispiel für einen Controller. Die Ticknummer jeder Aktion stammt aus der jeweils aktuellen Beobachtung.

```json
{"type":"action","episode":1,"tick":12,"action":{"kind":"collect","resource":"lehm","amount":2}}
{"type":"action","episode":1,"tick":27,"action":{"kind":"craft","template":"brick","recipe":"Lehm"}}
{"type":"action","episode":1,"tick":50,"action":{"kind":"rotateZ"}}
{"type":"action","episode":1,"tick":51,"action":{"kind":"build"}}
```

| kind | Auswahl |
|---|---|
| collect | Ressource und Menge, optional sichtbare Quell-ID als target |
| eat | Nahrungs-ID und Menge |
| craft | Vorlage und Rezept. Reserviert Zutaten und belegt sofort eine freie Klaue |
| build | Gehaltenes Teil an seiner sichtbaren Position fest verbauen |
| rotateX, rotateY, rotateZ | Je Befehl eine positive Vierteldrehung um die gewählte Weltachse. Vier Impulse um dieselbe Achse ergeben die Ausgangsorientierung |
| dismantle, door | Bauteil-ID als target. Ohne ID gilt das nächste erreichbare Bauteil |
| deposit, take | Ressource und Menge. Optionale Lager-ID 1 oder 2 |
| grip, drop | Loses Bauteil am Greifer aufnehmen oder getragenes Teil ablegen |
| claw, sting | Kontakt am Werkzeugende. Optional eine bestimmte Bauteil-ID |
| cancel, idle | Eigenen Auftrag abbrechen oder neutralen Tick senden |

Mengen liegen zwischen 0,000001 und 64. Der Server quittiert die formale Annahme. Der Simulationskern meldet anschließend `started`, `running`, `succeeded`, `rejected` oder `interrupted` über `status`, zusammen mit `kind`, `reason` und Ursprungstick. `job.progress` liegt zwischen 0 und 1. Einzelne kurze Aktionen können innerhalb eines Ticks bereits erfolgreich abschließen.

```json
{"type":"error","reason":"duplicate"}
{"type":"error","reason":"wrong_tick"}
{"type":"error","reason":"wrong_episode"}
{"state":"rejected","reason":"covered","kind":"dismantle","tick":91}
```

Die ersten drei Zeilen sind mögliche Protokollantworten. Die letzte Zeile ist ein vollständiges `status`-Objekt innerhalb einer Beobachtung. Weitere Arbeitsgründe sind etwa `missing_material`, `inventory_full`, `no_energy`, `busy`, `grip_occupied`, `empty_grip`, `occupied`, `placement_changed`, `no_contact` und `no_depot_access`. Ein Reset verwirft vorgemerkte Aktionen und ändert die Episode. Nach einem Verbindungsabbruch kann ein neuer Socket dasselbe freigegebene Tier anmelden. Nach 30 Sekunden ohne weitere Daten endet die Sitzung. Im Echtzeitlauf gelten ohne Folgepaket schon ab dem nächsten Tick neutrale Stellgrößen und physikalisches Abbremsen. Begonnene Arbeitsaufträge laufen nach ihren gewöhnlichen Regeln weiter. Im Synchronlauf wartet die Welt auf alle zugewiesenen externen Tiere, auch nach einem Verbindungsabbruch.

Der Server unterstützt `--port 0` für einen freien Port und gibt die tatsächliche Nummer aus. `--controllers 2` weist im Headless-Modus beide Tiere extern zu. `--ticks N` beendet den Prozess beim Erreichen der Grenze. Die lokale Aufzeichnung ist ein separates Replay-Format mit `reset`, `action` und `step`. [Ausführbarer Verbindungstest](../examples/controller.ps1)
