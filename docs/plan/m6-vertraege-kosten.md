# M6 – Verträge, Kosten & Versorger (Strom, Gas, Wasser, Fernwärme)

**Ziel:** Verträge sind eigene Objekte mit Kosten und Kündigungsfristen (ADR-0014). **Strom, Gas, Wasser und
Fernwärme** sind die ersten Vertragstypen: Verbrauch und Preise werden aus Rechnungen gelesen, per Hand, per Zählerfoto
oder aus Home Assistant erfasst und als **Verlauf** angezeigt. Preiserhöhungen werden erkannt und lösen eine
Sonderkündigungs-Frist aus. Kündigungsschreiben entstehen als PDF aus festen Vorlagen. Ein Preisvergleich öffnet CHECK24
nur **nach ausdrücklicher Bestätigung** mit Sparte, Jahresverbrauch und PLZ.
**Demo:** Stromrechnung scannen → Vertrag „Stadtwerke Strom“ wird vorgeschlagen → bestätigen → Verlauf zeigt
„Arbeitspreis 31,2 ct/kWh, Grundpreis 14,50 €/Monat, effektiv 36,9 ct/kWh, +12 % seit 2024“ (Diagramm, Tabelle, Text).
Brief „Preiserhöhung zum 01.02.“ → Hinweis mit altem/neuem Preis, Sonderkündigungs-Frist im Kalender → „Kündigung
vorbereiten“ → PDF → „Tarife vergleichen“ → Dialog zeigt wörtlich die Adresse mit Sparte, Verbrauch und PLZ → bestätigen →
CHECK24 öffnet sich im Browser. In Home Assistant: Sensoren „Strompreis“, „Jahreskosten“, „Tage bis Kündigungsfrist“.
**Voraussetzungen:** M5 (Fristen, Kalender, API-Token, HA-Integration), M3 (Erkennung, `LlmGate`), M4 (Kamera,
Data Protection), M4u (Design). **Größe:** L+.
**Grundlage:** [ADR-0014](../adr/0014-vertraege-und-kosten.md), [ADR-0029](../adr/0029-versorger-verbrauch-preise-check24.md)
(neu), [ADR-0002](../adr/0002-lokal-und-tailscale.md) (Ausnahme CHECK24), [ADR-0015](../adr/0015-data-protection-schluessel-verschluesselt.md),
[ADR-0010](../adr/0010-barrierefreiheit-grundregel.md), ADR-0012/0028 und ADR-0007 (aus M5).

Vom Nutzer entschieden (2026-12-03, nicht neu verhandeln):
- **Teil von M6**, **ein** Meilenstein, in Spuren parallel gebaut
- Sparten: **Strom, Gas, Wasser, Fernwärme**; **ein Zähler und eine Verbrauchsstelle je Vertrag**
- Datenquellen: **Rechnungen (OCR/LLM)**, **Handeingabe**, **Zählerfoto** (PWA-Kamera, Bestätigung, Vorlesen) und **Home
  Assistant** (einen Wert pro Tag und Zähler; **beide Richtungen**: HA sendet / NoMorePaper holt)
- Jede Messung behält ihre **Quelle**; Abweichungen werden **markiert**; Reihenfolge Hand › Rechnung › Foto › HA
- Rechnungswerte gelten **sofort**, sind aber **„zu prüfen“**; neue Verträge nur **als Vorschlag**
- Preis = **Arbeitspreis + Grundpreis getrennt + effektiver Bruttopreis je Einheit**; Boni nur vermerkt
- **Diagramm** mit Datenüberlagerung und Tastatursteuerung; Tabelle und Textzusammenfassung stehen immer dabei
- **Lokaler Vergleich** nur mit eigenem Verlauf und eigenem Wunschpreis
- **CHECK24:** Link mit **Sparte, Jahresverbrauch, PLZ**, nur nach **Bestätigung im Einzelfall**; Wasser ohne Vergleich
- **Preiserhöhung:** erkennen, Sonderkündigungs-Frist anlegen, Schreiben und Vergleich **anbieten**
- **Kündigungsschreiben:** feste bearbeitbare Vorlagen (ordentlich, Sonderkündigung, Umzug), Absender je Konto in den
  Einstellungen, PDF, Nutzer versendet selbst
- Hinweise: Kündigungsfrist/Vertragsende, Ablesetermin, Abschlag, hoher Verbrauch
- **HA-Ausgabe:** Sensoren aktueller Preis, Jahreskosten, Tage bis Kündigungsfrist
- Abnahme der Erkennung: **erfundene Beispielrechnungen im Repo** plus **einmalige lokale Messung** mit echten Rechnungen
  (Trefferquote in die KB, nie Inhalte)

Daraus abgeleitet (Planer, vor der Umsetzung gegen den M5-Stand prüfen):
- Neue Stufe `Contracts` in `processing_jobs` hinter `Deadlines` (wie M5: keyed `IStageRunner`, gibt nie ein Dokument
  auf, Vorfilter spart den LLM-Aufruf). Ein Dokument gehört zu **höchstens einem** Vertrag.
- Die Frist „Kündigung“ ist die **M5-Fristart**; M6 legt sie an, ändert M5 aber nicht.
- Der **API-Token** aus M5 ist nur lesend (`GET /api/v1/*`). Dazu kommt ein zweiter Bereich **„Messungen schreiben“**
  (`POST /api/v1/readings`), nur für diesen Zweck. Das ändert die M5-Token-Tabelle um eine Spalte, in **Schritt 0**.
- Zählerfoto-Erkennung nutzt dieselbe OCR; ein Foto liefert nie einen endgültigen Wert, sondern immer einen
  Vorschlag, den die Oberfläche vorliest und bestätigen lässt.
- „Ungewöhnlich hoher Verbrauch“: Tagesverbrauch > 3 × gleitender Median der letzten 30 Tage; Schwelle ist eine
  **Einstellung** (Werkswert 3), damit sie nachjustiert werden kann.
- „Abschlag zu hoch/niedrig“: Abschlag × 12 gegen Jahreskosten der letzten Abrechnung; Hinweis ab ±25 %
  (Einstellung).

## Aufgaben

### 0. Gemeinsame Bausteine (Schritt 0, nacheinander)
- [ ] ADR-0029 anwenden/ergänzen; ADR-0002 um Verweis auf die Ausnahme ergänzen
- [x] Domain `Contracts/` und `Supply/`: `UtilityContract`, `Meter`, `Reading` (+ `ReadingSource`), `Tariff`,
      `PriceComponent`, Einheiten (kWh, m³, MWh), Berechnungen (effektiver Preis, Abweichung, Anstieg, Abschlag-Prüfung,
      Hoch-Verbrauch) – rein, mit Unit-Tests. Ordner heißt `Supply/` statt `Utilities/`: `Utilities` ist als
      Ordner- und Namespace-Teil verboten (`ConventionTests`); gilt für alle Projekte und Spuren
- [x] Schema + **eine** Migration `Contracts`: `contracts`, `contract_documents`, `meters`, `readings`, `tariffs`,
      `contract_price_alerts`, `api_tokens.scope`, `account_postal_addresses` (verschlüsselt, ADR-0015)
- [x] Contracts (DTOs) aller Spuren, soweit klar benennbar; `JobStage.Contracts`; `SecretPurposes.HaToken`
- [x] Spike **F0** (2026-12-03, [check24-spike.md](../kb/check24-spike.md)): aktuelle CHECK24-Adressform für Strom und Gas prüfen (Parameter, Vorbelegung); Ergebnis in die KB.
      **Scheitert er, bleibt F ohne Vorbelegung** (nur CHECK24 öffnen), Plan bleibt gültig
- [x] Stitch-Nachtrag S0 (8 Entwürfe erzeugt 2026-12-03, [22-vertraege-m6](../ui/stitch/22-vertraege-m6/notizen.md); **freigegeben 2026-12-03**): Verträge (Liste, Detail, Anlegen/Bestätigen), Verlauf (Diagramm, Tabelle), Messung erfassen
      (Hand/Foto), Kündigung vorbereiten, CHECK24-Dialog, Einstellungen (Absender, Schwellen, HA-Quelle); Freigabe durch
      den Nutzer; danach UI-Grundlagen (Texte, CSS, API-Clients, Navigation)

### A. Verträge und Kosten (Kern)
- [x] Vertragsliste, Vertragsdetail, Anlegen/Bestätigen/Bearbeiten, Dokumente zuordnen/lösen
- [x] Kostenübersicht nach Kategorie, Monat, Jahr (ADR-0014) — Sparte und Jahr; Monat folgt mit Spur D, siehe [vertraege.md](../kb/vertraege.md)
- [x] Kündigungsfrist aus Laufzeit/Frist → Frist „Kündigung“ (M5)

### B. Erkennung (nach A.1)
- [x] Stufe `Contracts`: Vorfilter, Prompt + Schema, Zuordnung (Vertragsnummer/Absender), Vorschlag „neuer Vertrag / zu
      Vertrag X“; Preis- und Verbrauchswerte als `Reading`/`Tariff` „zu prüfen“ — nur Zählerstände als `Reading`
      (Entscheidung „Messart“); kein Rückstand für alte Dokumente, siehe [erkennung.md](../kb/erkennung.md#vertragsstufe-m6)
- [x] Preiserhöhung erkennen → `contract_price_alerts`, Sonderkündigungs-Frist (M5), Hinweis
- [ ] Messkorpus erfundener Rechnungen; Messung echter Rechnungen lokal; Trefferquote in die KB — Korpus (11 erfundene
      Dokumente) und Live-Messung erledigt (99 % der Werte), **echte Rechnungen** misst der Nutzer lokal (offen)

### C. Messungen (parallel zu B)
- [x] Handeingabe (barrierefreies Formular), Plausibilität, Quelle „Hand“
- [x] Zählerfoto: PWA-Kamera → OCR → Vorschlag → vorlesen → bestätigen
- [x] HA-Weg 1: `POST /api/v1/readings` (Token-Bereich), ein Wert je Tag und Zähler (Duplikat = ersetzt den Tageswert)
- [x] HA-Weg 2: Worker holt Sensorwerte aus HA (Token verschlüsselt, Sensorzuordnung je Vertrag in den Einstellungen)
- [x] Abweichungs-Markierung zwischen Quellen

### D. Verlauf (nach A und C)
- [x] Tabelle (Hauptinformation) + Textzusammenfassung („Preis seit 2024 um 12 % gestiegen“) — [verlauf.md](../kb/verlauf.md)
- [x] Diagramm: eigenes SVG in Blazor, Pfeiltasten springen von Punkt zu Punkt, jeder Punkt hat zugänglichen Namen,
      Überlagerung, schwarzer Hintergrund/hoher Kontrast, Lupe-tauglich; Tabelle immer erreichbar — NVDA/VoiceOver durch den Nutzer offen (Abschluss)
- [x] Lokaler Vergleich: Wunschpreis, Anstieg gegen frühere Tarife

### E. Kündigung (nach A)
- [x] Vorlagen (ordentlich, Sonderkündigung, Umzug) als Dateien mit Platzhaltern; Absender je Konto
- [x] Vorschau (Text nur lesbar, Bearbeiten über die Absenderfelder), PDF-Erzeugung (kein LLM), als Dokument am Vertrag ablegen — siehe [kuendigung.md](../kb/kuendigung.md)
- [x] Hinweis „keine Rechtsberatung“ im Dialog

### F. CHECK24-Weitergabe (nach A, klein)
- [x] Bestätigungsdialog mit **wörtlicher** Adresse, Sparte-Auswahl, Wasser ohne Vergleich
      (`Check24Dialog`, eigenständig; Einbindung in die Vertragsdetailseite und Playwright-Test des Dialogs durch Spur A,
      siehe [check24.md](../kb/check24.md) „Offen“)
- [x] Link im Browser öffnen, Telemetrie ohne Werte

### G. Hinweise und Home Assistant (nach C, D)
- [x] Hinweise: Ablesetermin (berechneter Hinweis statt Frist-Zeile), Abschlag zu hoch/niedrig, ungewöhnlich hoher
      Verbrauch, Preiserhöhung; Einstellungen je Konto; Zustellung auf der Vertragsseite
      (siehe [hinweise.md](../kb/hinweise.md))
- [x] HA-Integration (aus M5): Sensoren aktueller Preis, Jahreskosten, Tage bis Kündigungsfrist

### Abschluss
- [ ] Gesamt-Review nach AGENTS.md §8; KB aktualisiert; Akzeptanzprüfung; Status in der Roadmap
- [ ] NVDA- und VoiceOver-Prüfung durch den Nutzer (Diagramm, Zählerfoto, Dialoge)

## Parallelisierung

**Schritt 0** (nacheinander, steuernde Sitzung auf `feat/m06-vertraege-kosten`): ADR, Domain, Migration, Contracts,
Spike F0, Stitch S0.

| Spur | Inhalt | Branch | Start | wartet auf |
|---|---|---|---|---|
| A | Verträge, Kosten | `feat/m06-a-vertraege` | nach Schritt 0 | – |
| B | Erkennung, Preiserhöhung | `feat/m06-b-erkennung` | nach Schritt 0 | A.1 (Entität) |
| C | Messungen (Hand/Foto/HA) | `feat/m06-c-messungen` | nach Schritt 0 | – |
| D | Verlauf, Diagramm | `feat/m06-d-verlauf` | nach A und C | A, C |
| E | Kündigung | `feat/m06-e-kuendigung` | nach Schritt 0 | A.1 |
| F | CHECK24 | `feat/m06-f-check24` | nach Schritt 0 | – |
| G | Hinweise, HA | `feat/m06-g-hinweise-ha` | nach C, D | C, D |

```
Schritt 0 ─┬─► A ─┬─► B
           │      ├─► D ─► G
           │      └─► E
           ├─► C ─┴────────┘
           └─► F
```

**Exklusiv-Dateien:** je Spur der eigene Feature-Ordner (`Contracts/`, `Supply/Recognition/`, `Supply/Readings/`,
`Supply/History/`, `Cancellation/`, `Check24/`, `Supply/Alerts/`) in Application, Infrastructure, Server, Web.Client
und deren Tests. **Hotspots:** `Program.cs`-Registrierung, Texte (de/en), Telemetrie-Katalog, Einstellungsseite,
HA-Integration (nur G), Navigation. **Merge-Reihenfolge:** A, C, F, B, E, D, G; nach jedem Merge Build und Tests.
Spur G ändert die HA-Integration von M5; vorher M5 in `develop` haben.

## Entscheidungen während der Umsetzung

- **2026-12-03, Messart:** `Reading` speichert nur **Zählerstände**; Verbrauch wird daraus berechnet (ADR-0029 nennt „Zählerstand oder Verbrauch“, hier enger gefasst). Rechnungen, die nur Verbrauch nennen, liefern keinen Zählerstand und gehen als Verbrauchsangabe in die Kostenrechnung, nicht in `readings`. Home Assistant muss den Gesamtzähler (steigender Zählerstand) senden. Grund: ein Modell, keine Doppelwahrheit; Zählerstände erlauben Konflikterkennung. Vom Nutzer nicht gesondert entschieden, Rückfrage bei Abnahme.

## Offene Fragen / Risiken
- **CHECK24-Adressform** ist unbekannt und kann sich ändern → Spike F0. Ohne Vorbelegung bleibt F nutzbar.
- **Diagramm mit Tastatursteuerung** ist der aufwendigste Oberflächenteil; Screenreader verhalten sich bei SVG
  unterschiedlich → NVDA-/VoiceOver-Abnahme, Tabelle als sichere Alternative.
- **Zählerfoto** (Rollenzähler, Spiegelungen) fehleranfällig → nur Vorschlag mit Bestätigung.
- **Sonderkündigungsrecht** hängt vom Vertrag ab (Frist, Grundversorgung); die Vorlagen sind keine Rechtsberatung.
- LLM-Qualität bei Rechnungen verschiedener Anbieter: Messung vor dem Merge, Ergebnis hier eintragen. — Spur B,
  2026-12-03: erfundener Korpus 116 von 117 Werten richtig (ministral-3:8b), Einzelheiten in
  [erkennung.md](../kb/erkennung.md#vertragsstufe-m6); echte Rechnungen offen.
- **Entscheidung offen (Spur B):** Wird ein geteiltes Dokument später privat, bleiben die daraus gelesenen Tarife,
  Zählerstände und Preishinweise an einem geteilten Vertrag sichtbar (ADR-0023). Vorschlag: beim Privat-Schalten
  ungeprüfte Werte und offene Hinweise an nicht privaten Verträgen entfernen; für geprüfte Werte entscheidet der Nutzer.
- Abhängigkeit von M5: API-Token-Schema und HA-Integration müssen in `develop` stehen, bevor G beginnt.
