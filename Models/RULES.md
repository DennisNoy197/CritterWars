# Regeln des Simulationskerns

## Materialien und Körper

Eine Rasterkante entspricht einem Spielmeter, der Standardschritt 1/60 s. Masse wird in Spiel-kg, Kraft in N, Arbeit und gespeicherte Energie in J und Härte/Festigkeit in N/m² geführt. Die reduzierte Schwerkraft beträgt 3 m/s². Der Ziegel misst 2 × 1 × 1, die Tür 1 × 1 × 2 und der Dachziegel 3 × 1 × 1. Die Vorlage bestimmt das feste Volumen.

Rezepte speichern Volumenanteile mit Summe 1. Für ein Teil mit Volumen V reserviert die Werkstatt Vi = V fi jedes Materials. Masse ist Σ Vi ρi, Fertigungsarbeit ist Σ Vi wi. Härte, Festigkeit und Reibung sind jeweils die mit fi gewichteten Mittel. Ein Verbundziegel aus je 1 m³ Lehm und Basalt wiegt 2,7 kg, hat Härte 8,5, Festigkeit 64,5 und benötigt 11 J mechanische Fertigungsarbeit. Fertige Teile teilen sich ihr berechnetes Profil. [Definitionen und Validierung](Definitions.cs)

Die fünf Profilwerte skalieren Größe s, Muskelkraft u, Körperfestigkeit k, Muskelgeschwindigkeit w und Stoffwechselkosten e. Es gelten

```text
Körpermasse = m0 s³ (f_basis + f_muskel u + f_panzer k)
Kraft       = F0 s² u
Reichweite  = r0 s
Drehmoment  = Kraft × wirksamer Hebel
Winkeltempo = omega0 w
Festigkeit  = S0 k
```

Die Massenanteile summieren sich zu 1. Transportmasse umfasst Rohstoffe, Nahrung einschließlich unverdautem Inhalt, fertige Teile, gegriffene Körper und reserviertes Auftragsmaterial. Gesamtmasse begrenzt Beschleunigung und fließt in die Auflast des Standkörpers ein. Werkzeuge haben begrenzte Gelenkwege. Links und rechts besitzen je zwei Achsen und eine Klaue, der Stachel zwei Achsen und einen Hub. [Skorpionkörper](Scorpion.cs)

## Bewegung, Energie und Aufträge

Gruppe A besteht aus linkem Vorder-/Hinterbein und rechtem Mittelbein. Gruppe B trägt die übrigen drei Beine. Die Standgruppe liefert Vortrieb und Drehmoment. Freie Füße haben begrenzten Vorgriff und eine Drehstellung. Die Umsetzzeit hängt vom Geschwindigkeitsprofil ab. Der Lastwechsel verlangt abgeschlossene Umsetzzeit, Bodenkontakt und mindestens zwei aufsetzbare Füße. Der Standhub ist begrenzt. Der Komfortcontroller wechselt bei Bewegung ungefähr viermal pro Sekunde.

Der Kreisfußabdruck wird gegen belegte Rasterspalten geprüft. Relative Höhe, Körperradius und freie Kopfhöhe bestimmen den Weg. Niedrige Stufen werden im Schritt genommen, beim Klettern hält das Tier an der Kante. Der Hub kostet Gesamtmasse × g × Höhenunterschied. Die Arbeitsrate sinkt mit der Höhe. Beim Referenzprofil endet der Schrittbereich bei 2,35 m und die Kletterreichweite bei 3,55 m. Offene Türen lassen den Raum unter einem ausreichend hohen Dach frei.

Der Grundumsatz ist p0 × Körpermasse/m0 × e. Aktive Translation zahlt für Kraft × Geschwindigkeit und Halten, Rotation für Drehmoment × Winkeltempo und Halten. Ein blockierter Schritt zahlt die isometrische Belastung. Gelenkbewegung, Haltekraft und Arbeitsaufträge gehen über denselben begrenzten Speicher. Arbeitsaufträge bezahlen mechanische Arbeit × e/Wirkungsgrad. Fehlende Energie begrenzt die tatsächlich geleistete Arbeit. Verdauung überträgt höchstens Freisetzungsrate × dt, Restinhalt und freien Speicher. Bei leerem Speicher kann das Schlucken einer getragenen Ration aus der Ration selbst bezahlt werden. Ohne Nachschub sinkt der Körperzustand um 0,3 Punkte/s. [Fester Schritt und Aktoren](Simulation.cs)

Ein Tier bearbeitet einen Auftrag. Fertigen reserviert die vollständige Mischung, Setzen das fertige Teil. Abbruch gibt Reservierungen zurück. Bereits geleistete Arbeit bleibt verbraucht. Entnahme aus einer Quelle oder einem Lager wird bei Abschluss nochmals überprüft. Bei konkurrierenden Abschlüssen wird der verbleibende Vorrat genau einmal übertragen. Ein Arbeitstier bremst und belegt die Greifer. [Aktionen](Actions.cs)

## Platzierung, Lastwege und Bruch

Erreichbare gebaute Anker werden nach Abstand der Mittelpunkte und dann ID geprüft. Der erste Anker mit einer geometrisch möglichen Variante für die Vorlage wird angeboten. Beim ersten Ziegel dient die Bodenposition vor dem Tier als Ausgangspunkt. Ist sie belegt, sucht das Spiel lokal nach einem erreichbaren Bodenplatz. Für jeden Slot werden zwei rechtwinklige Ausrichtungen und zentrierte beziehungsweise bündige Lagen geprüft. Körperraum, Auflage, Reichweite und Türwangen begrenzen die Kandidaten. Überbrückte Fugen, Auflagefläche und weitere Kontaktflächen bestimmen ihre Reihenfolge. Vorschau, Auftragsbeginn und Abschluss benutzen dieselbe Prüfung. [Bauanker und Platzierung](Building.cs)

Ein räumlicher Zellindex liefert belegte Volumina und Flächennachbarn. Eine verbaute Berührung erhält einen Paar-Eintrag mit Kontaktmittelpunkt, Achse, Fläche und Ausdehnung. Die Zellgeometrie beschreibt die Referenzlage. Jede Bewegung löst die bisherigen Verbindungen. Lose Körper übertragen Druck und begrenzte Reibung.

Der Löser initialisiert für jeden verbundenen Bereich die Wege zum Boden mit Kantenkosten 1/A. Eine begrenzte Relaxation bildet parallele Lastwege ab. Der Anteil einer abwärts gerichteten Lastübertragung ist proportional zur Kontaktfläche mal Differenz der Stützpotenziale. Seitliche feste Kontakte können Gewicht um Öffnungen herumleiten. Ein Restmoment aus Schwerpunktversatz und übernommenen Momenten wird mitgeführt. Die gemeinsame Belastungskennzahl lautet

```text
σ = (|F| + |M| / wirksamer Hebel) / Kontaktfläche
Grenze = min(S_A (1 − Schaden_A), S_B (1 − Schaden_B))
```

Der Hebel berücksichtigt Ausdehnung der Kontaktfläche und Abstand zur Mitte der Auflagen. Überlastete Verbindungen reißen. Überschreitet die Druckkomponente die Grenze, bricht der schwächere Stein. Am Boden werden Einzelreaktionen, Reibung μN und Kippmoment um den Rand des Fußabdrucks geprüft. Verbundene Füße teilen horizontale Kräfte über Flächenfedern. Unter zu hohem Moment kippt ein freier Quader um eine Rasterkante, seitlicher Schlupf akkumuliert bis zur nächsten Rasterlage. Fallende Teile sammeln Fallweg unter g und belegen nur freie Rasterzellen. Der Stoß am Werkzeug verwendet Kraft/Fläche, endliche Kontaktzeit, Härte, Festigkeit und eine Angriffspause.

Rückbau erfordert eine freie Oberseite. Er liefert Vi × Rückgewinnungsfaktor × (1 − Vorschaden) je Material. Eigene und fremde Teile folgen derselben Bilanz. Bruch und der unbrauchbare Anteil des Rückbaus gehen in die Verlustbilanz. Eine Tickgrenze für Bruchkaskaden lässt weitere Prüfungen markiert für den nächsten Schritt liegen. [Strukturlöser](Structure.cs)

Die Physik arbeitet mit achsenparallelen Quadern, diskreten Kipp- und Falllagen und approximativen Lastwegen. Ein frei fallender, abgetrennter Verband zerfällt in einzelne Quader. Das Modell enthält keine kontinuierliche Mehrkörperrotation oder elastische Verformung.

## Lager und Wissen

Jeder Startplatz besitzt eine markierte Lagerfläche. Abdeckung C zählt die Vereinigung ihrer tatsächlich überdachten Rasterzellen. Mehrere Dachlagen zählen pro Zelle einmal. Für ein sichtbares Lager wird `min(1, (1−C) × (d0/(d+ε))²)` mit der Wahrnehmungsschwelle verglichen. Direkter Zugriff im Lager erlaubt eine Inventur. Bei Sichtverlust bleibt die letzte Kopie mit ihrem Tick erhalten. Neue geheime Mengen gelangen weder in die Objektliste noch in die angebotenen Entnahmeaktionen. Die erste Version verwendet feste Lagergrundrisse. Beliebige selbst gezeichnete Raumumrisse werden nicht als zusätzliche Lager erkannt. [Wahrnehmung](Perception.cs)
