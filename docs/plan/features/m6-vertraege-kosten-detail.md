# M6 – Detailplan (Verträge, Kosten & Versorger)

**Erstellt von:** Opus (Stufe 3) · **Datum:** 2026-12-03 · **Offene Designfragen:** keine (Q1–Q23 entschieden, siehe
[Plan](../m6-vertraege-kosten.md))

**Stand und Vorbehalt:** M5 liegt zur Planungszeit noch nicht in `develop`. Dateinamen und Muster (`IStageRunner`,
`LlmGate`, Token-Schema, `DeadlineKind`) stammen aus dem M5-Branch und aus ADR-0028. **Vor dem Start von Schritt 0**
gleicht die steuernde Sitzung die Pfade mit `develop` ab und ergänzt die Spalte „Was genau“ dort, wo M5 anders
geworden ist. Pfadkürzel: `D` = `src/NoMorePaper.Domain`, `A` = `…Application`, `I` = `…Infrastructure`,
`S` = `…Server`, `W` = `…Web.Client`, `C` = `…Contracts`, `T` = `tests/…`.

## Einschätzung

| Aufgabenpunkt | Umfang | Risiko | Neuheit | Klarheit | Prüfbarkeit | Stufe |
|---|---|---|---|---|---|---|
| Domain Verträge, Messungen, Preise | ~12 Dateien, ~900 Zeilen | gering (Rechenlogik) | Muster `Deadlines/` | entschieden | Unit-Tests | 2 |
| Migration, Schema, Contracts | ~8 Dateien | mittel (Snapshot) | Muster M5 | entschieden | Build + Tests | 2 |
| Stufe `Contracts`, Prompt, Zuordnung | ~8 Dateien | mittel (LLM) | Muster Stufe `Deadlines` | entschieden | Messkorpus | 3 |
| Messungen: Hand, API, HA-Abholer | ~14 Dateien | mittel (Token, Sync) | teils neu | entschieden | Tests | 2 |
| Zählerfoto | ~5 Dateien | hoch (OCR) | neu | entschieden | Messung | 3 |
| Diagramm (SVG, Tastatur, Screenreader) | ~6 Dateien | hoch | neues Terrain | entschieden | Sichtprüfung NVDA/VoiceOver | 3 |
| Verlauf-Tabelle, Text, Vergleich | ~5 Dateien | gering | Muster Listen | entschieden | Unit + UI-Tests | 2 |
| Kündigung: Vorlagen, PDF | ~8 Dateien | mittel (PDF) | vorhandene PDF-Bibliothek prüfen | entschieden | Tests | 2 |
| CHECK24-Dialog | ~4 Dateien | mittel (Datenschutz) | neu | entschieden | Tests auf Adresse | 3 |
| Hinweise, HA-Sensoren (Python) | ~8 Dateien | gering | Muster M5 | entschieden | Tests | 2 |
| Texte, Katalog, KB, Häkchen | ~10 Dateien | keins | Muster | entschieden | Build | 1 |
| Stitch-Entwürfe S0 | 8 Screens | gering | Muster | Freigabe Nutzer | Sichtprüfung | 3 |
| Spike F0 CHECK24 | 1 KB-Datei | mittel | neu | offen bis Prüfung | Prüfung | 3 |

## Paket P0 – Schritt 0 · Modell: **Opus** · Effort: `high` (steuernde Sitzung)

| Datei | neu/ändern | Was genau | Tests | ca. Zeilen |
|---|---|---|---|---|
| `D/Supply/Commodity.cs`, `Unit.cs` | neu | Enums Strom/Gas/Wasser/Fernwärme, kWh/m³/MWh | – | 40 |
| `D/Supply/Reading.cs`, `ReadingSource.cs` | neu | Messung: Datum, Wert, Quelle, `NeedsReview`; Reihenfolge Hand › Rechnung › Foto › HA | `ReadingTests` | 90 |
| `D/Supply/Tariff.cs`, `PriceComponent.cs` | neu | Arbeitspreis, Grundpreis (Periode), Bruttopreis; `EffectivePricePerUnit(consumption, period)` | `TariffTests` | 110 |
| `D/Contracts/UtilityContract.cs` | neu | Vertrag: Anbieter, Sparte, Nummer, Laufzeit, Frist; `NextCancellationDate(today)` | `UtilityContractTests` | 120 |
| `D/Supply/Analysis/*.cs` | neu | `PriceTrend`, `PrepaymentCheck` (±25 %), `HighUsageDetector` (3 × Median 30 d), `ReadingConflict` | je eine Testdatei | 4×80 |
| `I/Persistence/Migrations/…_Contracts.cs` | neu | Tabellen aus Plan Schritt 0; `api_tokens.scope`; Konto-Anschrift verschlüsselt | Migrationstest | gen. |
| `C/Contracts/*.cs`, `C/Supply/*.cs` | neu | DTOs je Spur (Records) | – | 200 |
| `A/Processing/JobStage.cs` | ändern | `Contracts` ergänzen | `JobStageTests` | 3 |
| `docs/kb/verarbeitung.md`, `telemetrie.md` | ändern | Stufe, Bereich 1700–1999 (nach Katalog prüfen) | – | 30 |
| `docs/kb/check24-spike.md` | neu | Ergebnis F0: aktuelle Adressform, Parameter, Grenzen | – | 40 |

- **Reihenfolge:** Domain + Tests → Migration → Contracts → Spike F0 → Stitch S0 → Freigabe
- **Akzeptanz:** `dotnet build NoMorePaper.slnx`, `dotnet test --solution NoMorePaper.slnx`, `scripts/check-file-length.ps1`
- **Telemetrie:** keine Inhalte; Namen `ContractsStage*`, `ReadingIngest*`, `Check24Handoff*` im Katalog

## Paket PA – Verträge, Kosten (Spur A) · Modell: **Sonnet** · Effort: `medium`
Dateien (je ≤300 Zeilen): `A/Contracts/{CreateContract,ConfirmContract,AttachDocument,ListContracts,CostOverview}.cs`,
`I/Contracts/Efcontract*Repository.cs`, `S/Contracts/ContractsEndpoints.cs`, `W/Pages/Contracts/*.razor` (Liste, Detail,
Kosten), Texte, Tests. Muster: Fristen-Seite aus M5. **Akzeptanz:** Tests für Kostensummen, Kündigungsfrist → Frist,
Sichtbarkeit nach ADR-0023. **Eskalation:** zwei rote Läufe → melden.

## Paket PB – Erkennung (Spur B) · Modell: **Opus** · Effort: `high`
`A/Contracts/Recognition/{ContractsStageRunner,ContractsPrompt,ContractsParser,ContractMatcher,PriceIncreaseDetector}.cs`
(Muster `DeadlinesStageRunner`), `I/Llm/ContractsSchema.cs`, `tests/…/Contracts/*`, Korpus
`tests/…/Fixtures/Invoices/*.pdf` (erfunden, mind. 8 Anbieter-Layouts). **Akzeptanz:** Korpus-Test: Vertragsnummer,
Zeitraum, Verbrauch, Arbeitspreis, Grundpreis ≥ vereinbarte Trefferquote (Schwelle im Test festhalten); Vorfilter
spart den LLM-Aufruf. **Telemetrie:** `ContractsStageStarted/Skipped/Matched`.

## Paket PC – Messungen (Spur C) · Modell: **Sonnet** · Effort: `medium`; Teil PC3 (Zählerfoto): **Opus**/`high`
- **PC1:** `A/Readings/AddReading.cs`, `S/Readings/ReadingsEndpoints.cs` (`POST /api/v1/readings`, Scope-Prüfung),
  Konfliktlogik aufrufen, Tageswert ersetzen; Handformular in `W/Pages/Readings/`.
- **PC2:** `I/HomeAssistant/HaReadingPoller.cs` (Worker, einmal täglich), HA-Token mit Data Protection, Sensorzuordnung.
- **PC3:** `W/wwwroot/js/readings/meter-photo.js` + `A/Readings/MeterPhotoRecognition.cs`; Vorschlag, Vorlesen
  (`aria-live`), Bestätigung.
- **Akzeptanz:** Tests Token-Scope (Lese-Token darf nicht schreiben), Tageswert-Ersatz, HA-Abholer mit Fake-HA.

## Paket PD – Verlauf (Spur D) · Modell: **Opus** · Effort: `high` (Diagramm), Rest **Sonnet**
`W/Pages/Supply/HistoryTable.razor`, `HistorySummary.razor`, `HistoryChart.razor` (SVG, Rovingtabindex, Pfeiltasten,
Home/End, `aria-label` je Punkt: „Januar 2025, 31,2 ct/kWh, Arbeitspreis“), `A/Supply/History/*`.
**Akzeptanz:** bUnit-/UI-Tests für Tastatur; Sichtprüfung mit NVDA/VoiceOver; Tabelle liefert dieselben Zahlen wie das Diagramm.

## Paket PE – Kündigung (Spur E) · Modell: **Sonnet** · Effort: `medium`
`A/Cancellation/{TemplateRenderer,CancellationLetter,SenderProfile}.cs`, `I/Cancellation/PdfLetterWriter.cs`,
`src/…/Cancellation/Templates/{ordentlich,sonderkuendigung,umzug}.txt`, `W/Pages/Contracts/Cancel.razor`, Tests.
**Akzeptanz:** Platzhalter vollständig ersetzt, fehlende Pflichtangabe blockiert, PDF öffnet, Dokument am Vertrag.

## Paket PF – CHECK24 (Spur F) · Modell: **Opus** · Effort: `high`
`A/Check24/{HandoffRequest,Check24LinkBuilder}.cs` (reine Logik), `W/Pages/Contracts/Check24Dialog.razor`.
**Akzeptanz:** Test, dass die Adresse **nur** Sparte, Verbrauch, PLZ enthält (kein Anbieter/Tarif/Name); Wasser lehnt ab;
Dialog zeigt die Adresse wörtlich. **Eskalation:** keine Entscheidung zur Adressform nebenbei.

## Paket PG – Hinweise, HA (Spur G) · Modell: **Sonnet** · Effort: `medium`
`A/Supply/Alerts/*` (nutzt `Analysis/*`), `ha-integration/custom_components/nomorepaper/sensor.py` (Preis,
Jahreskosten, Tage), Python-Tests; Zeilenprüfung auch `.py`. **Akzeptanz:** Tests je Hinweis, HA-Integration lädt.

## Paket PT – Texte, Katalog, KB · Modell: **Haiku** · Effort: `low`
Texte DE/EN je Spur, Telemetrie-Katalog, KB-Seiten (`docs/kb/vertraege.md` neu), Häkchen in der Meilensteindatei,
Roadmap-Status. **Akzeptanz:** Build grün, Katalog vollständig.

## Rückblick (nach Abschluss)
| Paket | geplante Stufe | passend? | Anmerkung |
|---|---|---|---|

## Review-Korrekturen (Backend, Branch fix/m06-backend-review)
- Korpus der Erkennungsmessung (E6): 11 Beispiele als `.txt`-OCR-Texte (9 Versorgerdokumente), keine PDFs; weniger als 8 Layouts. Verbrauchsschwelle 0,75.
- B4 nur Backend (Tarif/Wert bestätigen, Preishinweis ausblenden); die Oberfläche folgt zuerst als Stitch-Entwurf.
- E2/E3: Migration `ContractLinkBlocks` (Sperre je Dokument), unvermeidbar. E7: ADR-0031 als Vorschlag, Entscheidung offen.
