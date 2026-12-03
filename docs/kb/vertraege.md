# Verträge und Kosten (M6, Spur A)

Entscheidungen: [ADR-0014](../adr/0014-vertraege-und-kosten.md), [ADR-0029](../adr/0029-versorger-verbrauch-preise-check24.md),
Sichtbarkeit [ADR-0023](../adr/0023-listen-sichtbarkeit-bearbeitungsrecht.md). Plan: [M6](../plan/m6-vertraege-kosten.md), Abschnitt A.
Stitch-Entwürfe: [22-vertraege-m6](../ui/stitch/22-vertraege-m6/notizen.md) (22a Liste, 22b Detail, 22c Formular).
Stand: Spur A (Branch `feat/m06-a-vertraege`). Erkennung (B), Messungen (C), Verlauf (D), Kündigung (E) und CHECK24 (F) sind
andere Spuren.

## Aufbau
- **Domain** `Contracts/Costs/`: `YearCostCalculator` (Kosten je Kalenderjahr) und `ContractYearCost`. Reine Logik.
- **Application** `Contracts/`: `IContractStore` (Port), Anwendungsfälle `ListContracts`, `GetContract`, `CreateContract`,
  `ChangeContract` (bearbeiten, bestätigen, beenden, verwerfen), `ChangeContractDocuments` (zuordnen, lösen),
  `SetCancellationDeadline`; `CostOverview` (Summe je Sparte und Jahr), `ContractViews` (aktueller Tarif, nächste Kündigung).
  Log `ContractLog` 6100–6109.
- **Infrastructure** `Contracts/EfContractStore` (zwei Dateien): vier Abfragen laden Verträge samt Zähler, Tarifen, Ablesungen.
- **Server** `Contracts/ContractsEndpoints`, `ContractMapping`, `ContractsLog` 1750–1752.
- **Web.Client** `Contracts/`: Seiten `ContractList` (`/vertraege`), `ContractDetail` (`/vertraege/{id}`), `ContractCreate`
  (`/vertraege/neu`), gemeinsames Formular `ContractForm`, Kostentabelle `ContractCostsTable`; reine Logik in
  `ContractFormValues`, `ContractCostTable`, `ContractLabels`, `ContractFocus`, `ContractLinks`. Log `ContractsLog` 4850–4862.

## API (alle unter `/api/contracts`, Anmeldung nötig)
| Aufruf | Antwort |
|---|---|
| `GET /` | Liste mit Kostenübersicht (`ContractListDto`) |
| `POST /` | 201 mit `ContractDetailDto`; Vertrag zählt sofort (Aktiv), Zähler entsteht mit |
| `GET /{id}` | `ContractDetailDto` (Vertrag, aktueller Tarif, Dokumente, Jahre, Preiswarnung, Kündigungsfrist-Id) |
| `PUT /{id}` | 204; Sparte ändert sich nie (400) |
| `POST /{id}/confirm` | 204; nur Vorschläge, sonst 409; legt fehlenden Zähler an, bestätigt vorgeschlagene Dokument-Zuordnungen |
| `POST /{id}/end` | 204; `{ "lastDay" }`; vor dem Beginn 400, nicht Aktiv 409 |
| `DELETE /{id}` | 204; nur Vorschläge (sonst 409). Bestätigte Verträge werden beendet, nie gelöscht |
| `POST /{id}/documents` | 204; ein Dokument gehört zu höchstens einem Vertrag (409), nicht sichtbares 404 |
| `DELETE /{id}/documents/{documentId}` | 204 oder 404; löst das Dokument samt ungeprüfter Tarife, Rechnungswerte und Preishinweis, sperrt die erneute automatische Zuordnung (`contract_link_blocks`) |
| `POST /{id}/tariffs/{tariffId}/confirm` | 204; prüft einen Tarif des Vertrags, der noch „zu prüfen“ ist (nur der Besitzer; unsichtbarer Vertrag oder fremder Tarif 404, sichtbar aber nicht Besitzer 403). Ersetzt ein Neulauf des Dokuments den Tarif währenddessen, 404 statt 500 |
| `POST /{id}/readings/{readingId}/confirm` | 204; prüft einen Zählerstand des Vertrags (gleiche Sichtbarkeit und gleiche Antwort bei verlorenem Wert) |
| `POST /{id}/price-alerts/{alertId}/dismiss` | 204; blendet den Preishinweis aus (ADR-0023 wie oben; Hinweis eines anderen Vertrags oder inzwischen ersetzter Hinweis 404) |
| `POST /{id}/cancellation-deadline` | 201 mit `DeadlineDto` (Art Kündigung); gleiches Datum nochmal: dieselbe Frist |

Statuscodes wie bei den Fristen: 400 ungültig oder fehlender Wert (strenger Leser `DeadlineRequestBody`), 403 gesehen, aber
nicht Besitzer, 404 unbekannt **oder** privat eines anderen (ADR-0023), 409 Zustand passt nicht.

## Regeln
- **Rechte:** Sehen: eigene und nicht private Verträge. Ändern, bestätigen, beenden, Dokumente zuordnen: **nur der Besitzer**.
  Ein privates Dokument des Besitzers erscheint an einem geteilten Vertrag nur ihm (Filter in der SQL-Abfrage).
- **Kosten je Jahr (`YearCostCalculator`):** Gerechnet = Tarifpreise × Verbrauch, wenn für **jeden Tag** des Jahres ein
  Tarif gilt und Ablesungen den Verbrauch für jeden Tag liefern (Tarifwechsel teilt das Jahr in Abschnitte). Sonst
  **geschätzt** = Abschlag × 12 × Anteil des Jahres, mit Kennzeichen `Estimated`. Ohne beides kein Wert für das Jahr.
  Vorschläge haben keine Kosten; beendete Verträge zählen bis zum letzten Tag; höchstens die neuesten 10 Jahre.
  Beträge brutto, auf Cent gerundet. Die Übersicht summiert je Sparte, Jahr und Währung.
- **Kündigung → Frist:** Eine Frist gehört zu einem **Dokument** (M5). Die Frist „Kündigung“ (Datum = letzter Tag zum
  Kündigen) wird am neuesten Dokument des Vertrags angelegt, das der Besitzer bearbeiten darf. Ohne Dokument oder ohne bekannte
  Kündigungsmöglichkeit: 409. Die Taste „Als Frist eintragen“ erscheint nur bei Aktiv + bekannter nächster Kündigung.
- **Zähler:** Jeder Vertrag hat genau einen (ADR-0029). Einheit beim Anlegen: Gas m³, sonst die Preiseinheit der Sparte.

## Oberfläche und Zugänglichkeit
- Seitenleiste: Eintrag „Verträge“ (`NavItem.Contracts`, Pfad `vertraege`), auf allen drei Seiten und auf den Seiten der
  anderen Spuren (`vertraege/{id}/messung|kuendigung|verlauf`) als aktuelle Seite markiert.
- Status immer Symbol **und** Wort (Vorschlag, Aktiv, Beendet; „geschätzt“ ausgeschrieben). Datumsformat der Sprache.
- Nach jeder Aktion: Ergebnis im Live-Bereich, Fokus an einen benannten Ort (`ContractFocus`): nach Bestätigen auf „Meine
  Verträge“, nach Verwerfen auf den nächsten Vorschlag, nach Lösen auf das nächste Dokument. Kein eigener Fokusrahmen.
- Verwerfen und Beenden fragen im Bereich nach (`ConfirmBox`, Escape bricht ab, Abbrechen zuerst).
- Formular: jedes Feld mit Beschriftung, Hinweis und Fehlertext mit Symbol; Fokus auf das erste falsche Feld.

## Abweichungen und offene Punkte
- **Kostenübersicht** zeigt Sparte × Jahr (Stitch 22a), **nicht** nach Monat. Monatswerte ergeben sich erst mit Verbrauch je
  Monat (Spur D, Verlauf).
- **Tarife** (Arbeits-/Grundpreis) werden in Spur A nur **angezeigt**; erfasst werden sie durch Erkennung (B) und Verlauf (D).
  Das Formular hat darum nur Anbieter, Nummer, Laufzeit, Frist, Abschlag, Zielpreis, Sichtbarkeit.
- **Nicht in den Stitch-Entwürfen gestaltet** und deshalb nachzuziehen: die Dokument-Auswahlliste („Dokument verknüpfen“, die
  neuesten 50 Dokumente als einfache Auswahl), der Dialog „Vertrag beenden“ (Datumsfeld), der Hinweis-Text für „Tarife
  vergleichen“ (öffnet den CHECK24-Dialog, siehe check24.md).
- Aktionen anderer Spuren sind Verweise auf feste Pfade (`ContractLinks`); die Zielseiten bauen die Spuren C, D, E.
- **Erkennung (Spur B):** Die Vertragsstufe legt Vorschläge (`Suggested`) mit Zähler an, hängt Dokumente als
  vorgeschlagene Verknüpfung an (`contract_documents.suggested`), schreibt Tarife und Zählerstände „zu prüfen“ und
  Preishinweise mit Sonderkündigungs-Frist. Die Liste und das Detail von Spur A zeigen das ohne Änderung
  (`ListVisibleAsync`, `DocumentsAsync`, `OpenPriceAlertAsync`; geprüft in `ContractStageTests`). Ablauf:
  [erkennung.md](erkennung.md#vertragsstufe-m6).
- Die Testnamespaces `Contracts` kollidieren mit `Contracts.…`-Verweisen in älteren Tests; dort ist der volle Name
  `NoMorePaper.Contracts.…` nötig (so in `DeadlineApiTests`, `DeadlineFocus`).
