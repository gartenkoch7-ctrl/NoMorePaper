# ADR-0031: Messart nur Zählerstände

- **Status:** Vorgeschlagen (Entscheidung des Nutzers steht aus)
- **Datum:** 2026-12-03

## Kontext
ADR-0029 regelt Quellen und Rangfolge der Messwerte (Von Hand › Rechnung › Foto › Home Assistant). Der M6-Review (E7)
fragt, was die Messwerte-Tabelle überhaupt aufnimmt: nur **Zählerstände** (kumuliert) oder auch Verbrauchswerte je Zeitraum
und Leistungswerte. Die Umsetzung speichert heute nur Zählerstände; ein Verbrauch ist abgeleitet (Differenz zweier Stände).

## Entscheidung
Vorschlag: Die Messwerte (`readings`) speichern ausschließlich Zählerstände eines Zählers an einem Tag. Verbrauch je
Zeitraum steht auf der Rechnung nur als Prüfwert gegen die Differenz, Leistungs- oder Momentanwerte werden nie gespeichert.
Das ergänzt ADR-0029; die Rangfolge dort bleibt unverändert.

## Begründung
Zählerstände lassen sich eindeutig prüfen (nie fallend, Sprung gegen Verbrauch) und über Quellen vergleichen.
Verbrauchswerte aus Rechnungen wären je Zeitraum anders geschnitten und würden die Konfliktregeln verwässern.
Alternative: eigene Verbrauchs-Zeilen je Rechnungszeitraum, verworfen wegen doppelter Wahrheit.

## Folgen
Verbrauchsdiagramme rechnen aus Differenzen; ein Zähler ohne Stände zeigt keinen Verbrauch. Eine abweichende Entscheidung
des Nutzers ersetzt dieses ADR, bevor er angenommen wird.

## Ergänzung: Rangfolge bei Konflikt (M6-Review)
ADR-0029 ordnet die Quellen Von Hand › Rechnung › Foto › Home Assistant. Die Umsetzung weicht in einem Punkt bewusst ab:
Ein Rechnungswert **ersetzt** einen schwächeren Wert desselben Tages bei einem Konflikt nicht. Er würde als „zu prüfen“
gespeichert und vom nächsten Lauf seiner Rechnung gelöscht, der ältere Wert ginge verloren. Stimmt er überein, bestätigt er
den gespeicherten Wert (Quelle bleibt), weicht er ab, bleibt der gespeicherte Wert stehen und wird „zu prüfen“ markiert.
Der Nutzer entscheidet in der Prüfung. Gilt zusammen mit der Entscheidung über die Messart.
