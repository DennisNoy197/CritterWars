# Körpersteuerung im TCP-Protokoll 3

Konfiguration 3 ist auf der 128er- und der 256er-Karte aktiv. Eine Verbindung steuert ein Tier. UTF-8, ein JSON-Objekt pro Zeile, Abschluss LF. Auf jede Anfrage folgt genau eine Antwort. Mit `--sync` wartet die Arena auf alle externen Controller. Ein neuer Versuch mit gleichem Build, Seed, Konfiguration und Eingabefolge ist reproduzierbar.

```json
{"type":"hello","version":3,"animal":0}
{"type":"observe"}
```

Der Server antwortet mit `welcome` und dann mit `observation`. Übernimm deren `episode` und `tick`. Dieser Befehl fordert am aktuellen Greifkontakt bis zu zwei Einheiten für Lager 0 an.

```json
{"type":"action","episode":1,"tick":0,"action":{"kind":"collect","hand":0,"store":0,"amount":2,"stand":0}}
```

`accepted` bestätigt die Annahme für den Tick. Das Ergebnis des Vorgangs steht anschließend in `status`. Pro Tier und Tick zählt ein Paket. Falsche Episode, falscher Tick, Duplikat und ungültige Kanalwerte werden abgewiesen. Fehlende Muskelwerte ergeben 42 Nullen. Bei vollständig fehlendem Paket bleibt die aktuelle Standgruppe angefordert. Für kontinuierliches Greifen muss der Controller weiter Schließkraft anfordern.

## Kanäle

`muscles` enthält genau 42 endliche Werte zwischen 0 und 1. Für Achse *i* liegt die Aktivierung in positiver Richtung bei *2i*, ihr Gegenspieler bei *2i+1*. Beide können gleichzeitig ziehen. Null ist inaktiv, eins gibt die volle verfügbare Kraft und Stellgeschwindigkeit frei. `stand` wählt A (0) oder B (1). Der Wechsel wartet auf die drei aufgesetzten Sohlen der neuen Gruppe. Die vertikale Aufsetzbewegung und die tragende Federung haben endliche Kraft und Geschwindigkeit.

| Achsen | Reihenfolge | Nominelle mechanische Grenzen |
|---|---|---|
| 0–3 | A links, A rechts, B links, B rechts; positiv ist Vorgriff | ±0,25 m × Profilgröße, 1,4 m/s × Profilgröße |
| 4–10 | Linke Schulter schwenken, Schulter neigen, Ellenbogen beugen, Hand rollen, nicken, schwenken, Backen schließen | ±1,40 / 1,30 / 1,70 / 2,95 / 1,40 / 2,40 rad. Backenweg je Seite ±0,32 m × Profilgröße |
| 11–17 | Rechte Klaue, gleiche Reihenfolge | Wie links |
| 18–20 | Schwanzbasis schwenken, Basis neigen, distales Segment beugen | ±1,55 / 1,50 / 1,85 rad |

Das körperfeste Bezugssystem hat +X nach vorn, +Y nach rechts und +Z nach oben. Die Schulter schwenkt um Z und neigt um Y. Handrollung, Nicken und Schwenken liegen auf drei aufeinanderfolgenden lokalen X-, Y- und Z-Achsen. Positive Drehung folgt der Rechte-Hand-Regel. Winkelgeschwindigkeit der Antriebe ist `physics.omega0 × profile.speed` in rad/s, die Backen arbeiten mit 0,65 m/s × Profilgröße. Äußere Impulse können eine Achse zurückdrücken. Der Messwert gibt die gelöste Geschwindigkeit einschließlich dieses Anteils an.

| Indizes in `signals` | Messung |
|---|---|
| 0–35 | Vier Lager in Indexreihenfolge. Je acht Duftwerte und ein Volumenfüllstand |
| 36–51 | Je acht Umweltkonzentrationen, linke vor rechter Klaue |
| 52–67 | Acht Laufmuskeln, je Belastung und Auslenkung |
| 68–123 | 28 Armmuskeln, gleiche Paarfolge |
| 124–135 | Sechs Stachelmuskeln, gleiche Paarfolge |
| 136–177 | Je Achse Stellung und Geschwindigkeit, linear in m und m/s, rotatorisch in rad und rad/s |

Belastung ist der Betrag des vom Motor gelösten Impulses geteilt durch Teilschrittdauer und Nennkraft bzw. Nenndrehmoment. Auslenkung misst die normierte kontraktile Länge mit begrenzter, lastabhängiger Sehnendehnung. In geometrischer Mittelstellung bei unbelasteter Sehne ist sie 0,5. Bei positiver Achsbewegung verkürzt sich der positive Muskel. Beide Werte liegen in [0,1]. Die Positionsmessung stammt aus den beiden tatsächlichen Gelenkrahmen. `saturated` kennzeichnet Belastungen an der Messgrenze. Kontaktsensoren geben Kräfte in N und Momente in Nm im Werkzeugrahmen aus. Beim gekoppelten Backenpaar misst Version 3 den mittleren Weg und die mittlere Geschwindigkeit beider Schienen. Normierte Muskellast und Länge sind ihre Mittelwerte, die Nennkraft ist die Summe beider Halbantriebe. Version 2 liefert weiterhin die erste Schiene. `opening` und `openingVelocity` messen beide Backen gemeinsam.

Die Zusatzfelder enthalten Energie, Gesundheit, sechs Fußkontakte, tatsächliche Standgruppe, wartenden Wechsel, Taster und Kraft an der Spitze sowie je Klaue Backenkontakte, Öffnung, Klemmung, Schlupf, Überlast, Kontaktkraft und Kontaktmoment. Die Einrasthilfe meldet `outside`, `candidate`, `adjusting`, `blocked` oder `aligned` sowie den lokalen Translations- und Winkelfehler. Die Beobachtung gilt nach dem letzten abgeschlossenen Tick. `observe` verändert die Welt nicht.

## Material und Aktionen

Die acht Duftkanäle sind Zucker, Fasern, Öl, Wasser, Stein, Keramik, Gummi und Metall. Jedes reine Material besitzt zwei bis vier positive Konzentrationen in `body.scents`. Leere Lager melden neun Nullen. Befüllte Lager melden das Profil unabhängig vom Füllstand. Die Beispielprofile haben vier Lager mit je vier Volumeneinheiten, skaliert mit der dritten Potenz der Körpergröße. Die Gesamtgrenze `physics.capacity` wirkt zusätzlich. Das Lager bindet seinen Typ bis zur letzten Entnahme.

Quellenduft nimmt bis `physics.smellRange` linear mit dem räumlichen Abstand ab. Der verbliebene Vorratsanteil bestimmt die Emission einer Quelle. Ein Bauteil emittiert sein volumengewichtetes Gemisch mit Faktor 0,15. Bei mehr als vier positiven Kanälen bleiben die vier stärksten, bei Gleichstand der niedrigere Index. Ein blockierter Weg schwächt den Beitrag auf 18 Prozent ab. Der Sensor summiert alle Beiträge kanalweise und sättigt anschließend bei eins. Körperlager und Depotbestände sind abgeschirmt.

| `kind` | Parameter und Wirkung |
|---|---|
| `idle` | Wendet Muskelaktivierungen und Standanforderung an |
| `collect` | `hand` 0/1, `store` 0–3, `amount`. Die räumlich nächste berührte Quelle mit freiem Weg gewinnt, bei Gleichstand ihre interne Reihenfolge. Teiltransfer ist durch Vorrat, Volumen und Arbeitsenergie begrenzt |
| `eat` | `store`, `amount`. Nährwert, Freisetzung und verdaulicher Anteil bestimmen den Ertrag. Optionale Materialwerte stehen in `body.nutrition`. Unverdauliche Masse verbleibt zunächst im Körper und wird mit `excretionRate` ausgeschieden |
| `craft` | `hand`, `template` und `portions` mit vier Mengen in Lagereinheiten. Beispiel für einen Lehmziegel aus Lager 0 ist `[0.432,0,0,0]`. Sämtliche Zutaten bleiben bis zum Commit körperlich im Lager. Die freie Klaue muss ausreichend geöffnet über einer freien Ausgabe stehen. Beim Statusgrund `close_jaws` die Backen schließen. Bei beidseitigem Griff werden alle Zutaten zusammen abgebucht. Nach einer Sekunde ohne Griff verschwindet das unfertige Werkstück und die Reservierung endet |
| `cancel` | Bricht den Auftrag und die lokale Feinkorrektur ab. Geleistete Arbeit bleibt verbraucht |
| `assist` | `hand`. Sucht eine passende Auflage unmittelbar beim gehaltenen Teil. Am Boden kann sie zur nächstgelegenen Zehntelmetermarke ausrichten. Die Standardgrenzen sind 15 % der kürzesten Kante, 10° und 0,18 m/s relative Bewegung einschließlich Rotation. Bei mehreren möglichen Ausrichtungen entscheidet der kleinste gewichtete lokale Fehler. Schließkraft weiter anfordern. Eigene Arm- oder Fahrbefehle beenden die Hilfe |
| `drop` | `hand`. Öffnet die Backen und löst den Griff. Die vorhandenen Geschwindigkeiten laufen weiter. Eine ausgerichtete Ablage erhält eine sichtbare Markierung |
| `door`, `dismantle` | `hand`. Benötigt tatsächlichen Backenkontakt. Rückbau berücksichtigt Lagerplatz, Mischungsanteile, Rückgewinnungsfaktor und Arbeit |
| `deposit`, `take` | `store`, `amount`, Zugang zum Bodendepot. Ein gebundenes Lager entnimmt seinen Typ. Bei leerem Lager gilt die stabile alphabetische Reihenfolge passender Bestände |

## Kontakt und Kompatibilität

Ein fester 60-Hz-Tick der Standardkarte enthält mindestens vier vollständige Kontakt- und Bewegungsschritte. Vor jedem 1/240-s-Intervall bestimmt der Löser aus linearer Geschwindigkeit, Winkelgeschwindigkeit und Körperradius die zusätzliche Unterteilung. Der vorhergesagte Weg einer Quaderkante je Teilschritt bleibt dabei unter 35 mm, die vorhergesagte Drehung unter 0,15 rad. Neue Kontaktimpulse entstehen innerhalb des Schritts. Der Starrkörperlöser verarbeitet Gelenke, endliche Motoren, Klemmung, OBB-Kontakte, Reibung und die Rückwirkung auf den Träger gemeinsam. Auch getragene Steine haben aktive Kollisionsformen und ihre eigene Trägheit. Der Greifzwang übernimmt die beim beidseitigen Kontakt vorhandene Relativpose. Ein elastischer Versatz von mehr als 15 mm × Körpergröße meldet Schlupf. Ab 75 mm × Körpergröße oder nach Kontaktverlust löst sich der Griff. Der Löser verwendet kontinuierliche Kollisionserkennung. Die Energiebilanz enthält mechanische Arbeit, isometrische Haltearbeit und den Aufbau der begrenzten elastischen Energie. Zurückfedern schreibt dem Stoffwechsel keine Energie gut. Der Kontaktsensor toleriert 2 mm Abstand.

Die alte automatische Verbindung benachbarter Rasterzellen entfällt in Weltversion 3. Lose Auflage und Reibung tragen die Teile. Konfigurationen 1 und 2 wählen weiterhin die klassische Strukturmechanik mit diskreten Drehungen und Protokoll 1. Eine Aufnahme trägt ihre Konfiguration mit sich. Ein alter Handshake an einer aktuellen Welt erhält `protocol_version`. Der PowerShell-Client verwendet standardmäßig Version 3 und mit `-Classic` Version 1. Die historische Datei `examples/handshake.ndjson` beschreibt die klassische Referenzkarte.

## Örtlicher Tastsinn in Version 3

Nach `hello` mit Version 3 liefert `{"type":"schema"}` die geordneten Arrays `axes`, `muscles`, `signals`, `zones`, `touchFields` und die positive `referenceForce` in Newton. Kennungen sind körperbezogen und für beide Profile identisch. Eine Beobachtung enthält 178 Werte in `signals` und 140 in `touch`, zusammen **318 skalare Kanäle** zuzüglich der benannten Zustandsfelder. Die 42 Aktorausgänge stehen im Schema in derselben positiven/negativen Paarfolge wie zuvor.

| Tastzonenindex | Kennungen in aufsteigender Reihenfolge | Referenzrahmen und Fläche |
|---|---|---|
| 0 | `trunk` | Rumpfquader |
| 1–6, 7–12 | `left`, dann `right`, je mit `.upper`, `.elbow`, `.forearm`, `.palm`, `.jaw.0`, `.jaw.1` | Oberarm einschließlich Schulterlager, Ellenbogenregion, Unterarm, Handgehäuse einschließlich Handgelenklager, beide Backen. Die äußeren 0,14 m × Körpergröße an den beiden zum Ellenbogen weisenden Stabenden bilden die gemeinsame Ellenbogenzone im Oberarmrahmen. Die Hand misst im Handrahmen, jede Backe in ihrem eigenen Rahmen. Backe 0 sitzt auf der positiven lokalen Y-Seite der Hand |
| 13–24 | `tripod.a`, dann `tripod.b`, je `.rear`, `.middle`, `.front`, jeweils `.foot` und `.shaft` | Sechs einzelne Schuhe und sechs Schäfte, Kraftachsen im jeweiligen Starrkörperrahmen des Dreibeins. An der Naht entscheidet die nächste Compound-Oberfläche, bei Gleichstand die Reihenfolge der Teilformen |
| 25–27 | `tail.base`, `tail.distal`, `tail.tip` | Basis mit Lager, distaler Abschnitt, letzte 0,10 m × Körpergröße um den Spitzenendpunkt. Der distale Abschnitt und seine Spitze verwenden denselben Segmentrahmen |

Für Zone *i* stehen ab Index *5i* die Werte `contact, fx, fy, fz, normal`. Kontakt ist 0 oder 1. Die drei Komponenten sind die vorzeichenbehaftete äußere Kraft auf das Körperteil. Die Normallast summiert alle nichtnegativen Normalanteile. Kräfte und Normallast entstehen in N. Die Bridge sendet für jede Kraftkomponente und die Last `F / (abs(F) + F_ref)`. Der Standard ist 10 N, einstellbar über `body.contacts.touchReferenceForce`. Damit entspricht ±10 N dem Signal ±0,5. Der Wertebereich ist für Komponenten (−1,1), für Normallast [0,1), bis auf numerische Rundung. Große Lasten nähern sich der Grenze monoton. Die Oberfläche zeigt daneben die Rohwerte. Bei getrennter Haut sind alle fünf Werte null.

Die Messung verwendet die Kontaktzwänge des letzten abgeschlossenen Physikteilschritts im Tick. Ein gelöster Oberflächenpunkt mit Eindringtiefe ≥ −0,002 m zählt unabhängig von seiner Last. Pro Körperseite fällt jeder Punkt genau einer Zone zu. Der Normalimpuls und der tangentiale Reibimpuls ergeben geteilt durch die Dauer des lösenden Teilschritts die Kraft. Bei konvexen Mehrpunktkontakten verteilt sich die gemeinsame Gleitreibung proportional zum Normalimpuls, bei verschwindender Summe gleichmäßig. Nichtkonvexe Kontakte haben einzelne Reibimpulse. Gegenkräfte an zwei unterschiedlichen Körperteilen erscheinen auf beiden berührten Oberflächen. Schlafende Körper behalten ihre tragenden Zwangsimpulse und deren Schrittzeit. Das Entfernen eines Gegenstands aktualisiert die betroffenen Messungen. Tick 0 einer neuen Episode hat noch keine gelösten Kontakte. Kurze Ereignisse zwischen den Stichproben können zwischen zwei Beobachtungen liegen.

Normale Gelenkzwänge, Antriebskräfte und Greifservos sind im Tastblock ausgeschlossen. Das gilt auch für konstruktiv gekoppelte Nachbarteile der Lager und direkt geführte Backen. Die inneren Führungsstücke der beiden Dreibeine teilen sich im Rumpf den Bauraum mit dem anderen Schlitten und den drei Basislagern. Außenliegende Schäfte, Schuhe, nicht direkt gekoppelte Glieder, andere Tiere, Boden, Arenaumrandung und physische Bauteile können tatsächlichen Kontakt erzeugen. Quellen und Depotflächen behalten ihre bisherige Sammel- und Duftmechanik.

### Benannte Zusatzfelder

| Feld | Messgröße, Einheit und Bereich |
|---|---|
| `feet[6]` | Tragkontakt am jeweiligen Schuh, Normale nach oben mit Welt-Z > 0,5. Gruppenfolge A, B, jeweils hinten, Mitte, vorn. Ein seitlich berührter Fuß kann Hautkontakt melden und gleichzeitig ungestützt sein |
| `claws[0/1].contacts[0/1]`, `tipContact` | Boolesche Ansichten der zugehörigen Tastzonen |
| `claws[].force`, `moment`, `tipForce` | Lokale Vektoren in N bzw. Nm, vorzeichenbehaftet ohne Normierung. Das Handmoment umfasst Hebelarm und gelöste Torsionsreibung. Das Kraftpaar kann sich aufheben |
| `opening`, `openingVelocity` | Backenabstand abzüglich Backenbreite in m und Öffnungsgeschwindigkeit in m/s, unnormiert |
| `clamp`, `slip`, `overload` | Boolescher Greif-, Schlupf- und Überlastzustand |
| `assist`, `correction`, `angularCorrection` | Einrastzustand und lokale Restfehler, vorzeichenbehaftet in m bzw. rad |
| `saturated[42]`, `stand`, `waiting` | Nennlast ≥ 0,999, tragende Gruppe 0/1 und wartender Gruppenwechsel |
| `energy`, `health`, `working`, `status` | Energiereserve in J von 0 bis zur konfigurierten Kapazität, Gesundheit 0–100, laufender Auftrag und letzte Aktionsquittung mit eigenem Tick |

Lagerfüllungen, Duftkonzentrationen und Sehnenlängen sind Anteile in [0,1]. Die Gelenkwege und Geschwindigkeiten stehen in SI-Einheiten ohne Normierung. Die mechanischen Grenzen in der Achsentabelle sind nachgiebige Anschläge, keine numerische Begrenzung der Messung. Die Änderungsrate linearer Achsen berücksichtigt auch die mitdrehende Messrichtung. Alle Reihen beziehen sich auf `episode`, `tick` und `animal` derselben Beobachtung.

Protokoll 2 behält die frühere Backenschienenbelegung und Antwortstruktur mit 178 Basiswerten. Protokoll 1 gehört zu den klassischen Karten. Neue Aufzeichnungen enthalten die Körperrevision. Bei Aufzeichnungen einer anderen mechanischen Revision von Welt 3 verweist die Wiedergabe auf den Aufnahme-Build. Augenbilder, Kontaktpunktkoordinaten, Namen berührter Gegenstände und Kameraparameter gehören ausschließlich zur lokalen Darstellung.
