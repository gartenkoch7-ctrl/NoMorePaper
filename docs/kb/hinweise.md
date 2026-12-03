# Hinweise und HA-Sensoren (M6 Spur G)

Hinweise zu einem Vertrag (Ablesetermin, Abschlag, hoher Verbrauch, Preiserhöhung), Einstellungen je Konto und die
Vertragssensoren der Home-Assistant-Integration. Code: `Supply/Alerts/` in allen Schichten, HA in
`custom_components/nomorepaper/contract_sensor.py`.

## Hinweise sind berechnet, nicht gespeichert

`ContractAlertRules.Evaluate(ContractBundle, PriceAlertView?, AlertSettings, today)` ist reine Logik; `GetContractAlerts`
lädt Vertrag, Einstellungen und liest den Preishinweis. Es gibt keine Hinweis-Tabelle, daher keine Doppelten, nichts
zu bestätigen oder zu löschen: Ändert sich die Lage (Zählerstand erfasst, Einstellung aus), verschwindet der Hinweis
beim nächsten Abruf. Nur **aktive** Verträge bekommen Hinweise.

| Art (`AlertKind`) | Regel | Schalter |
|---|---|---|
| `PriceIncrease` | liest nur `contract_price_alerts` (Spur B füllt sie); Wert = neuer, Referenz = alter Arbeitspreis, Verhältnis auf 4 Stellen | Preiserhöhung |
| `HighUsage` | jüngster Tag aus `HighUsageDetector.Detect` (Tageswerte, 3 × Median der letzten 30 Tage), nur wenn er höchstens 7 Tage zurückliegt | Verbrauch |
| `PrepaymentTooHigh` / `TooLow` | `PrepaymentCheck` gegen das letzte **nicht geschätzte** Kostenjahr vor dem laufenden Jahr; Abweichung über der Schwelle | Abschlag |
| `ReadingDue` | nächster Jahrestag des Vertragsbeginns (ohne Laufzeit: 31.12.) liegt in 14 Tagen, und es gibt seit 14 Tagen davor noch keinen Zählerstand | immer an |

- Ablesetermin ist ein **berechneter Hinweis**, keine `Deadline`-Zeile (Abweichung vom Plantext „Frist“): Eine
  gespeicherte Frist müsste mit Zählerständen abgeglichen und wieder gelöscht werden; berechnet ist sie immer richtig.
- Zustellung: Abschnitt „Hinweise“ auf der Vertragsseite (`ContractAlertsSection`, Liste mit Symbol + Wort + Satz, nie nur
  Farbe; Ladefehler als `role=alert` mit „Erneut versuchen“). Startseite und Fristenliste zeigen sie **nicht**
  (Plan: nur ohne großen Eingriff). Kein Worker-Auslöser: Berechnung beim Öffnen der Seite genügt.

## Einstellungen (`alert_settings`)

Eine Zeile je Konto (Fremdschlüssel auf `AccountUser`, Löschen kaskadiert); ohne Zeile gilt `AlertSettings.Default`.

| Feld | Standard | Gültig |
|---|---|---|
| Preiserhöhung / hoher Verbrauch / Abschlag (Schalter) | an | – |
| Schwelle hoher Verbrauch (Vielfaches des Medians) | 3 | über 1 bis 100, höchstens zwei Nachkommastellen |
| Abweichung Abschlag | 25 % (0,25) | über 0 bis 5 (also bis 500 %), höchstens zwei Nachkommastellen |

API: `GET`/`PUT /api/alert-settings` (Konto der Sitzung), `GET /api/contracts/{id}/alerts`. DTO `AlertSettingsDto` nennt
die Abweichung in **Prozent** (`PrepaymentPercent`, ganze Zahl 1 bis 500), der Server rechnet durch 100. Ungültige Werte:
400 ohne Feldnamen; die Seite prüft vorher selbst, meldet sie im Alarmbereich, markiert das Feld (`aria-invalid`) und setzt den Fokus darauf.

## `GET /api/v1/contracts` (Token-Bereich Read)

Für die HA-Integration; nur aktive Verträge, private nur bei einem Schlüssel mit `IncludePrivate`. `ContractV1Dto`:

- `currentPrice`: **Brutto-Arbeitspreis je Preiseinheit in der Hauptwährung** (0,312 = 31,2 ct), `priceUnit` `kWh`, `MWh`
  oder `m3`. Unbekannt: `null`.
- `yearCost` / `yearCostCurrency` / `yearCostEstimated`: Kosten des laufenden Kalenderjahres (`YearCostCalculator`; im laufenden Jahr faktisch die Hochrechnung aus dem Abschlag),
  der Schätzflag sagt, ob hochgerechnet wurde.
- `cancellationDate`: letzter Kündigungstag der nächsten Frist, sonst `null`.
- `commodity` ist der Enum-Name (`Electricity`, `Gas`, `Water`, `DistrictHeating`); neue Sparten kommen nur dazu.
- Nur additiv erweitern (ADR-0007); Kopfzeile `Cache-Control: private, no-store`.

## HA-Sensoren je Vertrag

Je aktivem Vertrag drei Sensoren am Gerät „NoMorePaper“, Namen `Strompreis <Anbieter>` usw. (Übersetzungsschlüssel
`contract_<art>_<sparte>`, unbekannte Sparte `_other`; `{provider}` als Platzhalter, damit mehrere Verträge
unterscheidbar bleiben).

| Sensor | Wert | Einheit |
|---|---|---|
| `price` | Arbeitspreis ct/kWh (MWh-Preis ÷ 10, kWh × 100; Wasser ct/m³); unbekannte Einheit: unbekannt | `ct/kWh`, `ct/m³` |
| `year_cost` | Jahreskosten, auf 2 Stellen; Attribut `estimated` | Währung (`MONETARY`) |
| `cancellation_days` | Tage bis zum letzten Kündigungstag; vergangen oder keiner: unbekannt; Attribut `cancellation_date` | Tage (`DURATION`) |

- Unique-ID `<entry>_contract_<vertrags-id>_<art>`. Neue Verträge bekommen ihre Sensoren beim nächsten Abruf
  (`async_track_contract_sensors`), beendete werden `unavailable`.
- Ein Server ohne `/api/v1/contracts` (vor M6) antwortet 404 oder (Rückfall auf die Webseite) 200 mit HTML; der Client (`NoMorePaperNotFoundError`, `NoMorePaperNotJsonError`) macht daraus eine
  leere Liste, die Integration läuft weiter wie in M5. 401/403 bleiben Auth-Fehler (Reauth).
- Der Abruf kommt nach Summary und Fristen in denselben Takt (5 Minuten): 3 statt 2 Anfragen je Runde.
- Python-Tests laufen mit Python 3.13; lokal fehlte es, daher in Docker (`python:3.13`, `pip install -r
  ha-integration/requirements_test.txt`, im Ordner `ha-integration` `python -m pytest`, im Repo-Wurzelordner `ruff
  check .` und `ruff format --check .`).

## Telemetrie

Server 1760–1763, Web.Client 4880–4884, Application 6310–6313: Anzahlen, Ids, Schalter, nie Beträge, Anbieter, Schwellen.
Katalog: [telemetrie.md](telemetrie.md).

## Offen

- NVDA- und VoiceOver-Prüfung der Hinweisliste und der Einstellungen durch den Nutzer.
- Preishinweise erscheinen erst, wenn Spur B `contract_price_alerts` füllt.
- Hinweise auf Startseite und in der Fristenliste (bewusst weggelassen).
