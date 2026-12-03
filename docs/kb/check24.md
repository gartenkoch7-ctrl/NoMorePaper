# CHECK24-Weitergabe (M6, Spur F)

Grundlage: [ADR-0029](../adr/0029-versorger-verbrauch-preise-check24.md) (Ausnahme von ADR-0002), Spike F0
[check24-spike.md](check24-spike.md), Stitch-Entwurf 22g ([notizen.md](../ui/stitch/22-vertraege-m6/notizen.md)).

## Ablauf
1. Die Vertragsseite (Spur A) zeigt den Knopf „Tarife vergleichen“ und öffnet damit `Check24Dialog`.
2. Der Dialog fragt bei **jeder** Änderung von Sparte, Jahresverbrauch oder PLZ den eigenen Server:
   `POST /api/check24/link` mit `PriceComparisonRequestDto` im **Body** (nie in der URL, damit die PLZ in keinem
   Request-Log steht). Antwort `PriceComparisonLinkDto` (immer 200, auch bei ungültigen Werten; 400 nur für einen
   unvollständigen Body oder unbekannte Sparte/Einheit; 401 ohne Anmeldung).
3. Der Dialog zeigt die Adresse **wörtlich** (Monospace, nur lesbar). Erst der Link „Vergleich öffnen“
   (`target="_blank"`, `rel="noopener noreferrer"`) öffnet CHECK24 im Browser des Nutzers. NoMorePaper ruft CHECK24
   **nie** selbst ab, auch der Server nicht.
4. Solange die Antwort zu den gerade gezeigten Werten noch fehlt, ist der Link `aria-disabled` (keine `href`); so kann
   nie eine Adresse zu alten Werten geöffnet werden.

## Regeln der Adresse (`Application/Check24/Check24LinkBuilder`, rein, ohne Netz)
| Fall | Ergebnis (`HandoffOutcome`) |
|---|---|
| Strom/Gas, Verbrauch und PLZ gültig | `Prefilled`: `https://energie.check24.de/ergebnis/{strom\|gas}/?totalconsumption=<kWh>&zipcode=<PLZ>` |
| Strom/Gas, Verbrauch oder PLZ fehlt | `Fallback`: `https://www.check24.de/strom-gas/energievergleich/` ohne Werte; Dialog sagt „von Hand eintragen“ |
| Wasser, Fernwärme | `NoComparison`: keine Adresse, Hinweis „Dafür gibt es keinen Vergleich“ |
| Wert angegeben, aber ungültig | `Invalid` mit `HandoffProblem`: keine Adresse, Fehlertext am Feld |

- **Verbrauch:** ganze kWh, kaufmännisch gerundet (`MidpointRounding.AwayFromZero`); gültig 1 bis 1.000.000 kWh
  (`MaxYearlyKilowattHours`, darüber Tippfehler). ≤ 0 ist ungültig.
- **Gas in m³:** kWh = m³ × Faktor. Faktor = Brennwert × Zustandszahl von der Rechnung, sonst Näherung **10 kWh/m³**
  (`IsApproximation`, Dialog: „Umgerechnet aus m³ mit 10 kWh je m³, bitte prüfen.“). Faktor nur in (0, 100]
  (`MaxKilowattHoursPerCubicMetre`), sonst `ConversionFactor`.
- **Einheit** muss zur Sparte passen (`CommodityUnits.IsAllowed`): Strom nur kWh, Gas kWh oder m³.
- **PLZ:** genau 5 ASCII-Ziffern nach `Trim`; leer = fehlt (Rückfall), sonst ungültig.
- **Datenschutz:** `HandoffRequest` hat nur Sparte, Verbrauch, Einheit, PLZ, Faktor – Anbieter, Tarif, Preis,
  Vertragsnummer oder Namen können gar nicht in die Adresse (Test `Check24AddressPrivacyTests`).
- Die Adressform ist von CHECK24 **nicht zugesichert**. Ändert sie sich, wird nur `Check24LinkBuilder` angepasst
  (Tests prüfen den Aufbau mit festen Beispielwerten, CI fragt CHECK24 nie ab).

## Einbinden (für Spur A)
`Check24Dialog` liegt in `Web.Client/Check24/` (Namespace in `_Imports.razor`). Einmal auf der Seite rendern, per
`@ref` öffnen; die Werte werden beim Öffnen gelesen, der Nutzer kann sie im Dialog ändern.

```razor
<button type="button" class="nmp-button" @onclick="() => _check24!.OpenAsync()">Tarife vergleichen</button>
<Check24Dialog @ref="_check24" Id="contract-check24"
               Commodity="@_contract.Commodity"
               YearlyConsumption="@_yearlyConsumption" ConsumptionUnit="@_consumptionUnit"
               KilowattHoursPerCubicMetre="@_factorFromBill"
               PostalCode="@_supplyPostalCode" />

@code { private Check24Dialog? _check24; }
```

| Parameter | Pflicht | Bedeutung |
|---|---|---|
| `Commodity` (`CommodityDto`) | ja | Sparte des Vertrags; Wasser/Fernwärme zeigen „kein Vergleich“ (der Knopf darf trotzdem da sein) |
| `YearlyConsumption` (`decimal?`) | nein | Jahresverbrauch; `null` = unbekannt (Rückfall, bis der Nutzer ihn einträgt) |
| `ConsumptionUnit` (`UnitDto`) | nein | Einheit von `YearlyConsumption`, Standard kWh; Gas in m³ rechnet der Server einmal in kWh um |
| `KilowattHoursPerCubicMetre` (`decimal?`) | nein | Brennwert × Zustandszahl der Gasrechnung (`ContractDto.Meter?.KilowattHoursPerCubicMetre`); `null` = Näherung 10 |
| `PostalCode` (`string?`) | nein | PLZ der Lieferstelle: `AccountAddressesDto.SupplyPoint?.PostalCode`, sonst `Sender?.PostalCode`; `null` = Nutzer tippt sie ein |
| `Id` (`string`) | nein | Präfix der Element-Ids, Standard `check24` (eindeutig auf der Seite) |
| `OnClosed` (`EventCallback`) | nein | nach dem Schließen (Escape, „Abbrechen“, Link); der Fokus ist dann schon zurück am Auslöser |

- **PLZ nie loggen**, nie in eine URL der eigenen App schreiben. Die Anschrift liegt verschlüsselt in
  `account_postal_addresses` (ADR-0015). Die Vertragsseite liest sie erst beim Klick auf „Tarife vergleichen“ über
  `GET /api/addresses` (`CancellationApi.GetAddressesAsync`): erst `SupplyPoint`, sonst `Sender`; fehlt sie oder schlägt
  der Aufruf fehl, bleibt das Feld leer und der Dialog fragt danach (kein Fehlertext).
- **Eingebunden** in `Contracts/ContractDetail` (Abschnitt „Aktionen“; bei angekündigter Preiserhöhung zusätzlich ein
  Knopf im Hinweis im Abschnitt „Preis aktuell“): Jahresverbrauch = jüngstes **volles Kalenderjahr** mit bekanntem
  Verbrauch (vor dem laufenden Jahr, Vertrag das ganze Jahr über laufend); gibt es keins, bleibt das Feld leer und der Dialog
  bittet, den Verbrauch von Hand einzutragen. Einheit und Gasfaktor kommen vom Zähler des Vertrags. Die PLZ geht beim Klick
  direkt an `Check24Dialog.OpenAsync(postalCode)`; ein zweiter Klick währenddessen wird ignoriert.
- Der Dialog ist ein natives `<dialog>` mit `showModal()` (`wwwroot/js/check24/check24-dialog.js`): Seite dahinter
  inert, Tab bleibt im Dialog, Escape schließt; Fokus beim Öffnen auf die Überschrift, beim Schließen zurück zum
  Element, das ihn geöffnet hat (also den Knopf).

## Oberfläche (Stitch 22g)
- Je nach Sparte nur der passende Hinweis: Gas mit Näherung → „Bitte prüfen“ + „Umgerechnet aus m³ mit 10 kWh je m³“;
  Gas mit Faktor der Rechnung → nur „Umgerechnet … von der Gasrechnung“; Rückfall → „Ohne Vorbelegung“;
  Wasser/Fernwärme → „Wasser und Fernwärme – Dafür gibt es keinen Vergleich“ (dann kein Adressfeld und kein Link).
- Fehler stehen am Feld („Fehler: …“, `aria-invalid`, `aria-describedby`), nicht nur farbig. Eine PLZ, die beim Tippen
  nur noch zu kurz ist, gilt erst nach Verlassen des Felds als Fehler (kein „Fehler“ je Tastendruck); der Link bleibt
  bis dahin nicht verfügbar.
- Eine ungültige PLZ behält den (umgerechneten) Verbrauch; er bleibt im Feld stehen.
- Wechsel des Ergebnisses (z. B. PLZ vollständig → Adresse mit Werten, Sparte Wasser → kein Vergleich) sagt eine
  `LiveRegion` im Dialog an; ungültige Zwischenstände beim Tippen nicht (kein Dauerlärm).
- ⚠️ Rückfall-Hinweis „Ohne Vorbelegung“, Hinweis „von der Gasrechnung“ und Feldfehler sind im Stitch-Bild 22g nicht
  gezeichnet (Zustände des freigegebenen Hinweis-Panels bzw. der Felder); Nachtrag in Stitch offen.

## Tests und Offen (Abnahme)
- **UI-Test (Playwright)** `tests/NoMorePaper.UI.Tests/Contracts/ContractCheck24Tests.cs` (fertig): Fokus beim Öffnen auf
  der Überschrift, beim Schließen (Escape, „Abbrechen“) zurück am Knopf, Link ohne `href` und `aria-disabled` solange
  ungültig, `target="_blank"` + `rel="noopener noreferrer"`, nur Vergleichswerte im Body, axe DE/EN 0 Verstöße.
- Offen: Bild des geöffneten Dialogs neben `screen-22g.png` (UI-Prozess Schritt 8, Sichtabnahme durch den Nutzer).
- `Check24Endpoints` nutzt `Server/Deadlines/DeadlineRequestBody` (strenges JSON); beim nächsten Anfassen in einen
  gemeinsamen Server-Ordner verschieben.

## Telemetrie
Server 1790–1791 (`Check24Log`, Debug: Sparte und Ergebnis), Web.Client 4890–4895 (`Check24Log`: geöffnet, abgelehnt,
abgebrochen, Fehler) – nur Sparte und Ergebnis, nie Verbrauch, PLZ oder Adresse. Katalog: [telemetrie.md](telemetrie.md).
