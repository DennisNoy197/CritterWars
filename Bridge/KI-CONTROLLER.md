# Eine KI als CritterWars-Controller konfigurieren

Eine externe KI steuert genau einen Skorpion pro TCP-Verbindung. Der Client hält die Verbindung, liest den Zustand des Tiers und sendet den gewählten Befehl. Für eine KI mit Texteingabe genügt ein Adapter, der ihr die Beobachtung als JSON übergibt und ihre Antwort als `action` verpackt. Das Spielziel gibst du der KI im Client vor. Karte, Körperprofile und Physik legt die Simulation fest. [Standardkonfiguration der Simulation](../Config/default.json)

## Verbindung einrichten

Starte im Projektordner eine Welt, die für jeden Schritt auf die KI wartet.

```powershell
dotnet run -c Release -- --headless --sync --controllers 1 --seed 1 --port 45671
```

| Einstellung im Client | Wert für diesen Start |
|---|---|
| Transport und Ziel | TCP zu `127.0.0.1`, Port `45671` |
| Nachrichtenformat | UTF-8, ein JSON-Objekt pro Zeile, Abschluss LF. Pro Anfrage genau eine Antwortzeile lesen. |
| Protokollversion | Ganzzahl `3` auf der Standardkarte |
| Tier-ID | `0` für Skorpion 1. Mit `--controllers 2` kann eine zweite Verbindung Skorpion 2 als `1` anmelden. |
| Takt | `welcome.synchronous` meldet den aktiven Modus. Mit `--sync` bestimmen die Eingaben, wann der nächste Tick beginnt. |

Im Desktopbetrieb wählst du beim gewünschten Skorpion **Extern**. Der Client verwendet denselben Handshake. Ohne eingehende Daten schließt der Server die Verbindung nach 30 Sekunden. Bei längeren Modellaufrufen kann der Adapter die Verbindung mit `observe` offen halten. Im Echtzeitbetrieb kann währenddessen der Tick wechseln.

## Gesteuerter Körper der Standardarena

Melde dich mit `{"type":"hello","version":3,"animal":0}` an. Lies mit `{"type":"observe"}` die sensorische Beobachtung. Sende einen Befehl für genau deren Episode und Tick. 42 Aktivierungen treiben 21 Achsen an. Die 178 Basissignale und 140 örtlichen Tastwerte enthalten die Rückmeldung. Für einen Versuch mit dem PowerShell-Client genügt `./examples/controller.ps1 -Verify`. [Kanalbelegung und Aktionen](KOERPER.md)

## Historische Kopiervorlage für Protokoll 1

Die folgenden Beispiele gelten für Konfiguration 1 oder 2, etwa `--config Config/classic.json`.

Ersetze den Platzhalter durch das Ziel für den Versuch. Ein Beispiel für Seed 1 lautet „Sammle zwei Einheiten Lehm, fertige einen Lehmziegel und setze ihn auf einen gültigen Bauplatz.“

```text
Du steuerst den Skorpion aus dem Feld animal. Dein Ziel ist: <Spielziel>.
Du erhältst pro Entscheidung ein JSON-Objekt vom Typ observation.
Antworte mit genau einem JSON-Objekt für den Inhalt von action, ohne Markdown.

Wähle für eine Arbeit einen passenden Eintrag aus actions. Übernimm dessen
Feldnamen, IDs und Schreibweise. Die vorgeschlagene Menge ist 1. Wenn du sie
änderst, berücksichtige Vorrat, Tragfähigkeit und freien Platz.
Für Bewegung nutze forward und turn im Bereich von -1 bis 1.
Wenn job gesetzt ist, lasse die Arbeit mit {"kind":"idle"} weiterlaufen
oder brich sie gezielt mit {"kind":"cancel"} ab. Prüfe danach status.state
und status.reason. Plane bei einer neuen episode anhand des neuen Zustands.
```

| Felder der Beobachtung | Verwendung bei der Entscheidung |
|---|---|
| `body`, `inventory` | `body.carry` beschreibt das Teil in der Klaue samt Lage und Orientierung. `inventory` enthält die Rohstoffe. |
| `sources`, `blocks`, `opponent` | Sichtbare Ziele finden. `opponent: null` bedeutet, dass der Gegner außer Sicht ist. Ein sichtbares Ziel kann außerhalb der Greifreichweite liegen. |
| `smell` | Für jedes Duftmuster die Stärke `left` und `right` vergleichen. `knownResource` enthält nach eigener Probennahme die Ressourcen-ID. |
| `depots`, `memory` | `access` zeigt den aktuellen Lagerzugriff. Bei gespeicherten Beständen den Sichtungstick in `lastSeen` bzw. `memory` berücksichtigen. |
| `actions`, `placement` | `craft` belegt die Klaue. `rotateX`, `rotateY` und `rotateZ` drehen den Stein je einmal um +90°. `placement` prüft die aktuelle Lage für den festen Einbau mit `build`. `drop` legt den Stein lose ab. |
| `job`, `status` | `job.progress` zeigt den Fortschritt von 0 bis 1. Bei `job: null` steht das Ergebnis der letzten Arbeit in `status`. |

## Vom Modellbefehl zum Simulationsschritt

1. Der Client sendet einmal pro Verbindung `{"type":"hello","version":1,"animal":0}` und wartet auf `welcome`.
2. Er sendet `{"type":"observe","template":"brick","recipe":"Lehm"}` und übergibt die Antwort vom Typ `observation` an die KI. Für den Beispielstart sind eine Lehmquelle und ein passender `collect`-Befehl bereits erreichbar. [Beispielbeobachtung der klassischen 34-×-22-Karte](../examples/handshake.ndjson)
3. Die KI wählt die Lehmquelle und erhöht die Menge auf zwei. Ihre Antwort kann so aussehen.

   ```json
   {"kind":"collect","resource":"lehm","target":1,"amount":2}
   ```

4. Der Client ergänzt `episode` und `tick` aus **derselben Beobachtung**, auf deren Grundlage die KI entschieden hat. Für Episode 1 und Tick 0 sendet er diese Zeile.

   ```json
   {"type":"action","episode":1,"tick":0,"action":{"kind":"collect","resource":"lehm","target":1,"amount":2}}
   ```

5. Bei genau einem synchronen Controller antwortet der Server hier mit `{"type":"accepted","episode":1,"tick":1}`. Der Client ruft erneut `observe` auf. `accepted` bestätigt den Eingang. Ob die Arbeit läuft oder gelungen ist, zeigt erst die Beobachtung. Während des Sammelns sendet der Client für jeden neuen Tick `{"kind":"idle"}` im selben Nachrichtenformat. Nach dem Erfolg kann die KI einen `craft`- und danach einen `build`-Kandidaten wählen.

| Antwort oder Zustand | Reaktion des Clients |
|---|---|
| `accepted` mit unverändertem Tick im Synchronbetrieb, oder `error.reason = duplicate` | Die eigene Eingabe ist vorgemerkt. Mit `observe` auf den nächsten Tick warten. Bei zwei externen Tieren benötigt jedes pro Tick eine Eingabe. |
| `wrong_tick` oder `wrong_episode` | Erneut beobachten und die KI neu entscheiden lassen. Beim Episodenwechsel auch gemerkte Ziele und Bauanker verwerfen. |
| `invalid_message`, `invalid_action` oder `unknown_action` | JSON-Format, Feldnamen, Wertebereiche und `kind` prüfen. Für den nächsten Versuch den aktuellen Tick abfragen. |
| `not_external`, `already_claimed` oder `not_controller` | Tierzuweisung und belegte Verbindung prüfen. Nach Freigabe mit einem neuen Socket anmelden und frisch beobachten. |
| `status.state` ist `rejected` oder `interrupted` | `status.reason` in die nächste Entscheidung einbeziehen. Beispielsweise bei `missing_material` erst die fehlenden Zutaten sammeln. |

Zum Verbindungstest den Server wie oben starten und in einem zweiten Terminal im Projektordner `./examples/controller.ps1 -Port 45671 -Verify` ausführen. Der Beispielclient belegt Tier 0 während des Tests. Die Referenz beschreibt alle Arbeitsbefehle sowie die direkte Steuerung über 13 Aktorkanäle. [Beispielclient](../examples/controller.ps1) · [TCP-Protokoll 1](PROTOCOL.md)
