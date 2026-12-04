# Tastsinn und Augen

## Bestandsaufnahme vor dem Umbau

| Achsen | Muskelausgänge (+ / − je Achse) | Bereits vorhanden | Erforderliche Ergänzung |
|---|---|---|---|
| 0–3, A/B je zwei Schubschienen | 0–7 | Lineare Rahmenposition, Relativgeschwindigkeit, je Motor Impuls und elastische Länge | Mitdrehende Messachse in der linearen Geschwindigkeit berücksichtigen |
| 4–9 und 11–16, Schulter, Ellenbogen und Handgelenk | 8–19 und 22–33 | Tatsächliche Winkel, Winkelgeschwindigkeit und zwei getrennte Motorimpulse/Sehnenlängen | Körperstellen für äußere Last unterscheiden |
| 10 und 17, Backen | 20–21 und 34–35 | Zwei reale Schienen, Beobachtung einer Schiene, gemeinsame Öffnung | Gemeinsames Muskelpaar auch bei einseitiger Blockierung vollständig abbilden |
| 18–20, Schwanzbasis und Spitze | 36–41 | Drei gelöste Winkelachsen und sechs Motoren | Spitze von Schaft und Berührung von Kraftbetrag trennen |

Der Stand vor dem Umbau ermittelte die Fußauflage über Compound-Kinder, Backenkontakte über Kollisionspaare und den Spitzentaster aus einer Kraftgrenze. Der Renderer zeichnete Beinschäfte ohne eigene mechanische Oberfläche und verwarf rückwärtige Dreiecke bereits beim Meshaufbau. Die Augen hatten sichtbare Montagepunkte.

## Ergebnis im aktuellen Build

42 Aktivierungen treiben weiterhin 21 Achsen an. Im neuen TCP-Protokoll 3 ergeben die 178 Basiswerte und 28 Zonen zu je fünf Messungen **318 skalare Sensorkanäle**. Hinzu kommen die benannten Zustandsfelder, etwa Energie und Klemmzustand. Mit `schema` lässt sich die vollständige Reihenfolge zur Laufzeit abfragen. Die lokale Körperdiagnose zeigt beide Muskelrichtungen, Rohkräfte bzw. Drehmomente, normierte Auslenkungen und zonenweise Tastkräfte. Die goldenen Markierungen zeigen je Zone den mittleren Ort ihrer Kontaktpunkte. [Messgrößen, Kennungen, Einheiten und Kompatibilität](../Bridge/KOERPER.md)

Die vorhandenen Winkelmessungen und Motorimpulse wurden übernommen. Korrigiert wurden die Änderungsrate linearer Achsen in einem rotierenden Rahmen und die gemeinsame Rückmeldung beider Backenantriebe. Neu sind das ortsfeste Zonenschema am jeweiligen Körperglied, dreidimensionale Kraft, skalare Normallast, ein lastunabhängiger Taster und die beiden Benutzerkameras. Der Spitzentaster, die Backentaster und die Diagnose der tragenden Sohlen verwenden die aufgelösten Hautkontakte. Die KI erhält auch bei einer blockierten Bewegung nur die messbare Körperantwort.

Für die sichtbaren Beinschäfte wurden schlanke Kollisionsquader in die vorhandenen Dreibeine aufgenommen. Dadurch brauchen sie beim Umsetzen Platz unter dem Arm. Die vorhandene Federung hebt die unbelastete Gruppe auf 0,19 m × Profilgröße über das nominale Stützniveau. Beim angeforderten Gruppenwechsel kann sie mit 0,55 Körpergrößen/s zusätzlich bis 0,45 Körpergrößen ausfahren. Der Wechsel erfordert weiterhin drei aufgesetzte Sohlen. Die Tastwerte selbst geben keine Stellbefehle.

## Verhaltensprüfungen

| Prüfung | Beobachtung |
|---|---|
| Freier Arm und blockierter Ellenbogen | Stellung, Sehnenlänge und tatsächliche Last ändern sich bei Betätigung. Ein lokaler Prüfkörper berührt die Ellenbogenzone, die Handfläche bleibt frei. An beiden Körperprofilen mit angetriebener Schulter und festem Rumpf wurden Ellenbogenlast > 0,1 N und Motorlast > 0,05 der Nennlast bei weniger als 2 rad/s gemessen |
| Hand, Backe, Schaft und Schwanz | Separate kleine Kontaktkörper aktivieren jeweils die vorgesehene Zone. Beim Kontakt am Handgehäuse oder an einer Backe bleibt der freie Ellenbogen kontaktlos. Der Stacheltest prüft zusätzlich die Last und Höhenbegrenzung unter einer Platte |
| Gelenkanschlag | Ein freier Hebel erreicht den 0,25-rad-Anschlag auf 0,012 rad genau. Geschwindigkeit unter 0,03 rad/s, Motorlast über 95 %, Haut frei |
| Gehaltener Stein am Hindernis | Im Prüfstand stoppt der schwenkende Stein am dünnen Pfosten. Beide Backen melden Klemmkontakt, das Handgehäuse bleibt frei, die Motorlast am Handgelenk überschreitet 85 % |
| Gegenkräfte und lastfreie Berührung | Beim zwischen zwei Platten eingespannten Prüfkörper betrug die normale Summenlast 1.136,90 N, die X-Resultierende gerundet 0,00 N. Ein bündig anliegender Prüfkörper meldete Berührung unter 0,01 N |
| Ruhe, Entfernung, Selbstkontakt | Ein 1-kg-Körper trug in dieser Arena 3,00 N, auch nach Einschlafen und Halbieren der Schrittzeit. Erlaubte Abweichung 0,5 N. Zwei gegeneinanderstoßende registrierte Oberflächen meldeten entgegengesetzte Kräfte mit einer Summenabweichung unter 0,02 N. Entfernen eines Körpers löschte dessen Kontakt noch vor dem nächsten Tick. Neue Episode und beide Profile haben dieselbe Zonenfolge |
| Bauen, Gehen, Essen | Beide Klauen konnten einen Ziegel anheben und auf einer vorbereiteten losen Auflage absetzen. Im bisherigen Reihentest überstieg das Tier eine 0,60 m hohe Ziegelreihe mit sieben Stützwechseln. Die Endposition lag 4,40 m in Laufrichtung und 2,92 m seitlich vom Start. Im 180-s-Arbeitszyklus mit einer Mahlzeit blieben 2.252 J beim flinken und 1.518 J beim robusten Profil, beide bei voller Gesundheit |
| Optik | Am nahen Prüfstein betrug die Parallaxe 15,9 Pixel, mit dem erwarteten Vorzeichen. Vor dem Ziel verdeckten eine Wand sowie ein gehaltenes Werkstück dessen Farbe vollständig. Beim Vergleich vor einer farbigen Fläche verdeckten die eigenen Greifbacken mehr als 30 Pixel. Nach Versatz und Drehung des Rumpfs wanderte der Prüfstein in beiden Bildern in die erwartete Richtung. Die Editor-Kamera kann sich unabhängig bewegen |
| Reproduzierbarkeit | In zwei Welten mit identischem Seed und gemeinsamen Muskelbefehlen waren die serialisierten Beobachtungen über 24 Ticks exakt gleich. Nur eine Welt wurde dabei mit wechselnden Augenansichten ausgelesen. Separater TCP- und Replaytest, klassischer Protokolltest und der externe PowerShell-Client bis Tick 8 bestanden |
| Windows-Fenster | Automatisierte Bedienung im echten Avalonia-Fenster mit Lehmaufnahme, Fertigung, klemmender Backe, Ablegen, Pause, Einzelschritt, Tierwechsel, Wechsel von 320 × 240 auf 160 × 120 bei geändertem Sichtfeld in Pause und ausgeblendeter Vorschau. Die beiden exportierten Augenbilder und die Fensteraufnahme wurden anschließend visuell betrachtet |

Die Bilder zeigen Skorpion 1 mit einem Lehmziegel in der linken Klaue. Beide Kameras gehören zu Episode 13, Tick 36. Eigene Glieder und der nahe Bodengegenstand verschieben sich zwischen den Bildern. Die Bilddateien haben die native Vorschauauflösung.

| Linkes Auge | Rechtes Auge |
|---|---|
| ![Linkes Auge mit Ziegel](Linkes-Auge.png) | ![Rechtes Auge desselben Ticks](Rechtes-Auge.png) |

[Beide Vorschauen im getesteten Fenster](Augendiagnose.png)

## Aufwand

Release, .NET 8.0.19, Windows 10.0.26200, acht logische Prozessoren. Die Standardkarte mit 128 × 128 m, 160 Quellen, zwei Körpern mit je 22 Starrkörpern und 500 Basaltziegeln lief bei 60 Simulationsticks/s und mindestens vier Physikteilschritten pro Tick. Die Augen liefen mit 320 × 240 Pixeln, 90° horizontal und zehn Paaren pro simulierter Sekunde.

| Vorschau | Simulation ms/Tick | Editor mit Zustandskopie ms/Tick | Augenpaare in 180 Ticks | Rasterzeit ms/Paar |
|---|---:|---:|---:|---:|
| Aus | 3,962 | 2,441 | 0 | – |
| An | 4,184 | 2,328 | 30 | 2,920 |

Beide Messläufe begannen als eigene identische Welt und durchliefen 120 Aufwärmticks. Der Editor rasterte 800 × 500 Pixel. Am Ende bestanden in beiden Welten 15 aktive Kollisionspaare. Die Paarzeit umfasst beide Zentralprojektionen, ohne Avalonia-Bitmaptransfer. Bei ausgeschalteter Vorschau fiel keine Augenrasterzeit an. Unterschiede zwischen den Simulationsmittelwerten unterliegen der Laufzeitstreuung.

Für die Tastmessung wurde die Erfassung beider Körper auf einem gelösten Zustand 1.000-mal wiederholt, einschließlich vier Aktualisierungen der Impulsschrittzeiten pro Durchlauf. Mittelwert **0,0381 ms** bei 44 aktiven Starrkörpern und zehn aktiven Kontaktpaaren. Das misst die zusätzliche Sensorauswertung. Der eigenständige Anteil der neuen mechanischen Schaftkollisionen an der Löserzeit wurde nicht isoliert.

Die Messungen und Sichtprüfung beziehen sich auf Windows und die beschriebenen Szenen. Die Augenfolge und die Kurzprüfungen sind automatisiert. Ein langes freies Spiel von Hand sowie Messungen auf weiteren Betriebssystemen wurden nicht durchgeführt.

```powershell
dotnet run -c Release -- --check
dotnet run -c Release --project Checks/ArenaSmoke
dotnet run -c Release --project Checks/ArenaSmoke -- --endurance
dotnet run -c Release --project Checks/ArenaSmoke -- --touch-benchmark
dotnet run -c Release -- --benchmark-eyes
dotnet run -c Release -- --ui-check --port 0 --check-images bin/senses-inspection
```
