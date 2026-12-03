# CHECK24-Weitergabe: Spike F0 (M6)

Geprüft am **2026-12-03** im Browser mit **erfundenen** Angaben (PLZ 80339, 2.500 kWh Strom, 15.000 kWh Gas); es wurden
keine Daten des Haushalts übertragen. Grundlage: [ADR-0029](../adr/0029-versorger-verbrauch-preise-check24.md),
Plan [M6](../plan/m6-vertraege-kosten.md), Paket F.

## Ergebnis: Vorbelegung per Link funktioniert
Der Rechner auf `https://www.check24.de/strom-gas/energievergleich/` leitet nach „Vergleichen“ auf eine Ergebnisseite
mit reinen Abfrageparametern. Diese Adresse lässt sich **ohne Sitzung und ohne Cookie** direkt aufrufen:

| Sparte | Adresse |
|---|---|
| Strom | `https://energie.check24.de/ergebnis/strom/?totalconsumption=<kWh>&zipcode=<PLZ>` |
| Gas | `https://energie.check24.de/ergebnis/gas/?totalconsumption=<kWh>&zipcode=<PLZ>` |

- `totalconsumption`: Jahresverbrauch **in kWh** (ganze Zahl). `zipcode`: fünfstellige Postleitzahl.
- CHECK24 ergänzt `city` selbst (aus der PLZ) und ersetzt danach alle Parameter durch eine eigene
  `calculationParameterId`; im Browser des Nutzers sieht das Ergebnis dann wie ein normal ausgefüllter Rechner aus
  (PLZ + Ort, Verbrauch, Vergleichstarif „Grundversorger“).
- Der Parameter `pid=24` aus dem Rechner-Weg ist **nicht nötig** (Partnerkennung von CHECK24 selbst; wird nicht gesetzt).
- Der Rechner zeigt dieselben Felder (PLZ & Ort, Verbrauch); weitere Angaben (Anbieter, Tarif, Preis, Name) kennt die
  Adresse nicht und NoMorePaper überträgt sie nie (ADR-0029).

## Folgen für die Umsetzung (Spur F)
- **Gas in kWh:** Rechnungen nennen oft m³. Für den Link wird der Jahresverbrauch in **kWh** gebraucht; die Umrechnung
  (Brennwert × Zustandszahl) steht auf der Gasrechnung. Ohne diese Werte gilt als Näherung 10 kWh je m³ und der Dialog
  sagt das ausdrücklich („umgerechnet, bitte prüfen“). Fernwärme (MWh) und Wasser (m³) haben **keinen** Vergleich.
- Der Dialog zeigt die Adresse **wörtlich**; der Link öffnet im Browser des Nutzers (`rel="noopener noreferrer"`,
  `target="_blank"`); NoMorePaper ruft CHECK24 nie selbst ab.
- Adressform ist **nicht zugesichert** und kann sich ändern: Test mit festen Beispielwerten gegen den **Aufbau** der
  Adresse (keine Netzabfrage in CI). Bricht die Vorbelegung, öffnet der Dialog als Rückfall nur
  `https://www.check24.de/strom-gas/energievergleich/` (ohne Werte) und sagt, dass die Werte von Hand einzutragen sind.
- Datenschutz (ADR-0002/0029): im Link stehen nur Sparte (Pfad), Jahresverbrauch und PLZ.
