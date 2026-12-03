# M5 – Fristen, Kalender & Home Assistant

**Ziel:** Fristen aus Dokumenten (zahlen, kündigen, Termine, Abläufe …) werden vom lokalen LLM erkannt, stehen auf
einer eigenen Seite „Fristen“ und als „Nächste Fristen“ auf der Startseite. Bestätigte bzw. automatisch übernommene
Fristen landen als Termin mit **nur Titel und Link** im eigenen iCloud-Kalender (CalDAV, ADR-0012). Home Assistant
liest über einen **API-Token mit Leserechten** Zahlen und offene Fristen und erinnert über die Companion-App
(ADR-0007). Alles per Tastatur und Screenreader bedienbar.
**Demo:** Rechnung der Stadtwerke hochladen → Erkennung, danach Fristen-Durchlauf → „Fristen“ zeigt unter „Neu
erkannt“ „15.12.2026 · Zahlung: Stadtwerke, 84,20 € · automatisch erkannt“ → „Bestätigen“ → wenige Minuten später
steht „Zahlung: Stadtwerke“ mit Link und Alarm 3 Tage vorher im Kalender „NoMorePaper“ auf dem iPhone → „Erledigt“
→ Termin verschwindet. In Home Assistant: Sensor „Offene Fristen: 4“, Kalender „NoMorePaper Fristen“, am
Erinnerungstag eine Mitteilung auf dem iPhone.
**Voraussetzungen:** M3 (Erkennung, `LlmGate`), M4 (Data Protection für Geheimnisse, ADR-0015), M4u (Design),
M4b (Papierkorb-Filter, Stufen-Weiche `IStageRunner`). **Größe:** L.
**Grundlage:** [ADR-0012](../adr/0012-fristen-icloud-kalender-caldav.md),
[ADR-0007](../adr/0007-home-assistant-integration.md), [ADR-0014](../adr/0014-vertraege-und-kosten.md) (M6 legt
Kündigungsfristen als normale Fristen an), [ADR-0015](../adr/0015-data-protection-schluessel-verschluesselt.md),
[ADR-0023](../adr/0023-listen-sichtbarkeit-bearbeitungsrecht.md); neu: ADR-0028 (Schritt 0).

Vom Nutzer entschieden (2026-12-02, nicht neu verhandeln):
- **Ein Meilenstein, drei Spuren:** A Fristen (zuerst), danach B iCloud-Kalender (CalDAV) und C API-Token + HA-Integration
  parallel
- **Oberfläche:** neue Seite **„Fristen“** und Block **„Nächste Fristen“** auf der Startseite; Entwurf zuerst in Stitch,
  dann Code ([UI-Prozess](../kb/ui-prozess.md))
- **Erkennung:** eigener **zweiter LLM-Durchlauf** mit eigenem Prompt **nach** der bestehenden Erkennung, einzeln messbar
- Fristarten mit **Übernahme** (automatisch / nach Bestätigung – Werk / nie) und **Vorlauf** je Fristart; Fristen aus
  privaten Dokumenten nur im Kalender des Besitzers; Termin nur **Titel + Link**; einseitig, NoMorePaper ist führend
  (ADR-0012). HA-Integration mit eigenem **Token mit Leserechten**, versionierte Endpunkte (ADR-0007)

Daraus abgeleitet (Planer, aus Code und ADRs):
- Neue Stufe **`Deadlines`** in `processing_jobs` hinter `Recognition` (Weiche `IStageRunner`, keyed). Sie läuft auch,
  wenn die Angaben schon bestätigt sind; sie gibt nie ein Dokument auf (Fehlschlag im letzten Versuch → Auftrag weg,
  Dokument bleibt fertig). Ein Vorfilter (Signalwörter + Datum im Text) spart den LLM-Aufruf bei Dokumenten ohne Frist
- Eine Frist gehört **einem Dokument** (`deadlines.document_id`); sichtbar, wer das Dokument sieht; ändern, wer die
  Angaben ändern darf (`Document.CanEdit`, ADR-0023). Im Papierkorb unsichtbar (`TrashSql`, Architekturtest)
- Erkannte Fristen gelten **sofort** (wie Felder, ADR-0023) und tragen „automatisch erkannt“; „Übernahme“ steuert nur
  Kalender und HA-Erinnerung. Ein neuer Durchlauf ersetzt nur unbestätigte erkannte Fristen; bestätigte, eigene,
  erledigte und verworfene bleiben (verworfene unterdrücken dieselbe Art + Datum)
- Kalender-Abgleich als **Soll/Ist-Abgleich** im Worker je Konto (Soll aus Fristen, Einstellungen, Privat-Regel; Ist aus
  `calendar_events`): Privat-Werden, Übergabe, Papierkorb, Erledigt und Löschen wirken ohne eigene Ereignisse
- API-Token: eigenes Authentifizierungsschema nur für `/api/v1/*` (GET); die bestehende Web-API bleibt Cookie-only
- Alle Tabellen in **einer** Migration in Schritt 0 (parallele Migrationen kollidieren im Model-Snapshot)

## Aufgaben

### 0. Gemeinsame Bausteine (Schritt 0)
- [x] ADR-0028 „Fristen, Kalender-Abgleich und Integrations-API“ (Antworten auf F1–F18)
- [x] Domain `Deadlines/`: `Deadline`, Fristarten, Zustände, Übernahme, Vorlauf, Werkswerte, Datumsauflösung, Regel
      „gehört in Kalender/Erinnerung von Konto X“ (rein, für B und C)
- [x] Schema + Migration `Deadlines`: `deadlines`, `deadline_kind_settings`, `calendar_connections`, `calendar_events`,
      `api_tokens`, `documents.deadline_scan_at`; `JobStage.Deadlines`; `SecretPurposes.CalendarPassword`
- [x] App-Adresse `NoMorePaper:PublicUrl` + Port `IAppLinks` (Link im Termin und in der API); Contracts aller Spuren
- [x] `scripts/check-file-length.ps1` prüft auch `.py`
- [x] Stitch-Nachtrag S0 (17 Fristen, 18 Fristen-Einstellungen, 05 Start, Seitenleiste, Viewer-Abschnitt, 09 Konto) →
      Freigabe; danach UI-Grundlagen (Texte, CSS-Dateien, API-Clients, Navigation „Fristen“)

### A. Fristen (zuerst)
- [x] Stufe `Deadlines`: Vorfilter, eigener Prompt + Schema, Prüfungen (Datum/Betrag im Text, Plausibilität), Abschluss
      in der Warteschlange; Übergabe/Bearbeitung/Erkennung neu setzen die Stufe richtig zurück
- [x] Bestand nachholen (nur bei F7 = ja), niedrige Priorität
- [x] Anwendungsfälle + Endpunkte: auflisten, nächste Fristen, je Dokument, bestätigen, verwerfen, erledigt/wieder offen,
      bearbeiten, von Hand anlegen (F8), Fristart-Einstellungen lesen/ändern
- [x] Seite `/fristen` (Gruppen, Aktionen, Bearbeiten in der Zeile), Abschnitt „Fristarten“ in `/fristen/einstellungen`
- [x] Startseite „Nächste Fristen“; Viewer-Abschnitt „Fristen“ (F8)
- [ ] Testsatz (20 erfundene Dokumente) + Messung mit echtem Ollama

### B. iCloud-Kalender (nach A)
- [x] CalDAV-Client (eigene Umsetzung, F10): Anmeldung, Kalender finden/anlegen (F11), Termin schreiben/löschen, ETags
      (P2a, gegen Fake-Server; Live-Test mit iCloud offen)
- [x] Termin als ICS: Titel (F9), Link, Ganztag bzw. Uhrzeit (Termin), Alarm nach Vorlauf
- [x] Abgleich im Worker (alle 5 min + täglicher Voll-Abgleich, der Änderungen im Kalender überschreibt)
- [x] Verbinden (Apple-ID + app-spezifisches Passwort, verschlüsselt), testen, trennen; Abschnitt „iCloud-Kalender“

### C. API-Token + Home Assistant (nach A, parallel zu B)
- [x] Token anlegen (einmal angezeigt, nur SHA-256 gespeichert), auflisten, widerrufen; Karte im Konto
- [x] Schema `ApiToken` + Richtlinie; `/api/v1/summary`, `/api/v1/deadlines` (F12–F14)
- [x] HA-Integration (HACS, F15): Einrichtung (Adresse + Token), Sensoren, Kalender, Blueprint „Fristen-Erinnerung“;
      pytest, hassfest, HACS-Prüfung in CI (⚠️ Python-Tests lokal nicht gelaufen: nur Python 3.9; erster CI-Lauf entscheidet)
- [ ] Abnahme mit dem echten Home Assistant des Nutzers (F16)

### D. Tests und Doku
- [x] Unit (Datumsauflösung, Prüfungen, Vorfilter, Kalender-Regel, ICS, Gruppierung), Postgres (Sichtbarkeit, Papierkorb,
      Stufenfolge), Server (Token nur für v1), Worker (Abgleich mit gestellter Uhr), UI axe DE/EN + Tastatur
- [x] KB `fristen.md` (neu), `telemetrie.md`, `verarbeitung.md`, `erkennung.md` (Messwerte), `oberflaeche.md`,
      `architektur.md`, `glossar.md`; Stitch-README

## Akzeptanzkriterien
- [ ] Testsatz: ≥ 80 % der Fristen mit richtiger Art und richtigem Datum, höchstens 2 falsche Fristen auf 20 Dokumente;
      Dokumente ohne Signalwort lösen keinen LLM-Aufruf aus; Dauer der Stufe (Median) in KB `erkennung.md` (⚠️ messen)
- [x] Fristen bestätigen, verwerfen, bearbeiten, erledigen per Tastatur; Startseite zeigt die nächsten Fristen
- [ ] Im Papierkorb oder privat (fremd) liegende Dokumente zeigen ihre Fristen niemandem sonst
- [ ] Echtes iCloud-Konto: Termin mit Titel, Link und Alarm erscheint auf dem iPhone; Ändern/Erledigen/Löschen wirkt
      binnen 5 min; Änderung im Kalender wird beim täglichen Abgleich überschrieben; private Frist nur beim Besitzer
- [x] Token liest nur `/api/v1/*`; jede andere API mit Token → 401; widerrufen → sofort 401
- [ ] HA: Integration per HACS installiert, Sensoren und Kalender zeigen Werte, Erinnerung kommt auf dem iPhone an
- [ ] axe 0 Verstöße DE/EN; NVDA-Prüfung „Fristen“, „Fristen-Einstellungen“, Startseite durch den Nutzer
- [ ] CI grün (inkl. Python-Job)

## Parallelisierung

Integrationsbranch `feat/m05-fristen-kalender-ha` von `develop` (`f882daa`). Pakete, Modelle, Exklusiv-Dateien:
[Detailplan](features/m5-fristen-kalender-ha-detail.md).

| Spur | Inhalt | Pakete (Modell) | Branch | Start | wartet auf |
|---|---|---|---|---|---|
| 0 | Schritt 0 Backend | P0 (Opus) | `feat/m05-fristen-kalender-ha` | nach F1–F18 | Antworten des Nutzers |
| S | Stitch-Nachtrag | S0 (Opus, Abholen Haiku) | – (`docs/ui/stitch/`) | sofort, parallel zu 0 | – |
| 0u | UI-Grundlagen | P0u (Sonnet) | `feat/m05-fristen-kalender-ha` | nach 0 | Freigabe S0 |
| A1 | Fristen-Erkennung + API | P1a (Sonnet), P1b (Opus), P1c (Sonnet) | `feat/m05-a1-fristen` | nach 0 | – |
| A2 | Fristen-Oberfläche | P1d (Opus), P1e (Sonnet) | `feat/m05-a2-fristen-ui` | nach 0u | – (gegen Mocks) |
| B | iCloud-Kalender | P2a (Opus), P2b (Opus), P2c (Sonnet) | `feat/m05-b-kalender` | nach Merge A1+A2 | – |
| C | API-Token + HA | P3a (Opus), P3b (Sonnet), P3c (Sonnet) | `feat/m05-c-ha` | nach Merge A1+A2 | – |

```
F1–F18 ─► 0 ──┬─► A1 ───────────┐
              │                 ├─► Merge A1, A2 ─┬─► B ─┐
S ──► 0u ─────┴─► A2 ───────────┘                 └─► C ─┴─► Merge C, B ─► P4 Doku ─► P5 Review/Abnahme
```

- **Schritt 0** (nacheinander, steuernde Sitzung): P0 mit Review-Schleife; nach Freigabe von S0 dann P0u. A1 startet nach
  P0, A2 nach P0u. A ist **eine** Spur des Nutzers, intern in Backend (A1) und Oberfläche (A2) mit getrennten Dateien
  geteilt; beide werden vor B und C gemergt.
- **Exklusiv-Dateien:** je Spur im Detailplan; wichtig: `JobQueue.Deadlines.cs`, `Inf/Recognition/*Deadline*`,
  `RecognitionRegistration.cs` nur A1; `Pages/Home.razor`, `DocumentViewer.razor` nur A2; `Inf/Calendar/*`,
  `Wrk/Calendar/*`, `CalendarSection.razor` nur B; `Srv/Integration/*`, `Pages/Account.razor`, `custom_components/*`,
  `ha-integration/*`, `.github/workflows/ci.yml` nur C.
- **Nach Schritt 0 gesperrt** (Lehre M4u/M4b): `Strings*.resx`, `index.html`, `_Imports.razor`, `Design/*`, `design*.css`,
  alle Contracts, Migration, `AppDbContext.cs`, Domain `Deadlines/*`, `Layout/*`. Fehlt etwas → Spur meldet, steuernde
  Sitzung ergänzt im Integrationsbranch.
- **Hotspots** (nur ergänzen, je eine Zeile): `Srv/Program.cs` (A1, B, C), `ApplicationServiceCollectionExtensions.cs`
  (A1, B, C), `InfrastructureServiceCollectionExtensions.cs` (A1, B, C), `WorkerComposition.cs` (A1 Bestand, B),
  `ServerComposition.cs` (C). `docs/kb/*` nur in P4.
- **Merge-Reihenfolge:** A1 → A2 → C → B (B zuletzt: Abgleich mit externem Dienst, größtes Risiko). Nach jedem Merge
  Build und alle Tests.
- **Last:** höchstens zwei Spuren mit Playwright-Läufen gleichzeitig (B und C haben nur kleine UI-Teile).
- Möglich, aber nicht geplant (nur mit Zustimmung des Nutzers): P2a (CalDAV-Client) und P3a (Token) hängen nicht an A und
  könnten nach P0 starten.

## Detailplan
Eigene Datei: [features/m5-fristen-kalender-ha-detail.md](features/m5-fristen-kalender-ha-detail.md)

## Offene Fragen / Risiken

**Entschieden 2026-12-02 (Nutzer):** Alle Empfehlungen F1–F18 gelten. F16: Home Assistant läuft im Tailnet. F8: manuelles
Anlegen im Viewer ist in M5 enthalten. Stitch-Nachtrag S0 vom Nutzer freigegeben (2026-12-02).

**Fragen an den Nutzer** (je mit Empfehlung; der Detailplan nimmt die Empfehlung an, eine andere Antwort ändert die
genannten Pakete). P0 startet erst nach den Antworten (AGENTS §12.1).

| Nr. | Frage | Empfehlung | Bei der anderen Antwort |
|---|---|---|---|
| F1 | Welche Fristarten soll es geben, und mit welchem Vorlauf ab Werk? | Feste Liste: **Zahlung** (3 Tage), **Kündigung** (14), **Termin** (1), **Ablauf** (z. B. Ausweis, 30), **Widerspruch** (Einspruch gegen Bescheid, 7), **Einreichen** (Unterlagen, Rückmeldung, 7), **Sonstige** (3). Feste Liste, weil Einstellungen, Prompt und M6 (Kündigung) daran hängen. | Eigene Arten pflegbar wie Listen: eigene Tabelle, Prompt mit Liste, mehr UI (P0, P1b, P1d) |
| F2 | Gilt „Übernahme“ (automatisch / nach Bestätigung / nie) nur für Kalender und HA-Erinnerung, oder auch für die Liste? | **Nur Kalender und Erinnerung.** Die Seite „Fristen“ zeigt jede erkannte Frist mit „automatisch erkannt“, damit nichts unbemerkt verloren geht. | „nie“ = Art wird gar nicht erkannt/angezeigt (P1b filtert) |
| F3 | Gelten Fristart-Einstellungen je Konto oder für den ganzen Haushalt? | **Je Konto:** jeder hat seinen eigenen Kalender und seine eigenen Erinnerungen. | Haushaltsweit, nur der Verwalter ändert (P1c, P1d) |
| F4 | Fristen aus **geteilten** Dokumenten: in wessen Kalender? | In den Kalender **jedes Kontos, das das Dokument sieht und einen Kalender verbunden hat**, je nach dessen Einstellung (wer nicht will, stellt die Art auf „nie“). Private nur beim Besitzer (ADR-0012). | Nur Besitzer und Bearbeiter (Regel in P0 ändern) |
| F5 | Erledigt: Wer darf abhaken, was passiert im Kalender, erledigt sich etwas von selbst? | Abhaken darf, **wer die Angaben ändern darf**; rückgängig möglich. Erledigt → **Termin wird gelöscht**. **Termin** und **Ablauf** gelten am Tag nach dem Datum als vorbei (nicht „überfällig“); Zahlung, Kündigung, Widerspruch, Einreichen bleiben überfällig, bis jemand abhakt. Rechnung mit **Lastschrift** ergibt **keine** Zahlungsfrist. | Termin bleibt mit „Erledigt:“ im Titel; keine Automatik (P0, P2b) |
| F6 | Datumsformate und relative Fristen („binnen 14 Tagen nach Zugang“, „bis 15. Dezember“ ohne Jahr)? | Das LLM gibt ein Datum `JJJJ-MM-TT` **oder** eine relative Angabe (Tage/Wochen/Monate ab Dokumentdatum); **die App rechnet**. Fehlt das Jahr, nimmt die App das nächste passende nach dem Dokumentdatum. Tag und Monat müssen im Text stehen (wie `DateNotation`). Fristen > 60 Tage vor heute werden nicht angelegt. Uhrzeit nur bei „Termin“. | Nur absolute Daten mit Jahr (weniger Treffer, Testsatz neu bewerten) |
| F7 | Fristen für **vorhandene** Dokumente nachholen? | **Ja**, für Dokumente der letzten **12 Monate** (Eingang), niedrigste Priorität, nur wenn sonst nichts zu tun ist. | Nur neue Dokumente (P1b ohne Bestand) |
| F8 | Fristen **von Hand** anlegen und im Viewer zeigen – schon in M5? | **Ja:** Abschnitt „Fristen“ im Reiter „Angaben“ des Viewers (Liste + „Frist hinzufügen“); das LLM übersieht manches. | Nur Seite „Fristen“, keine eigenen Fristen bis M6 (P1e kleiner, S0 ohne Viewer) |
| F9 | Was steht im Termin-Titel? | **„Fristart: Absender“** (z. B. „Kündigung: Kfz-Versicherung“ wie in ADR-0012), ohne Betrag und Beschreibung; ohne Absender nur die Fristart. Beschreibung = nur Link zum Dokument. | Nur Fristart („Zahlung“) – nichts über den Absender bei Apple |
| F10 | CalDAV selbst umsetzen oder Bibliothek? | **Selbst** mit `HttpClient` + `System.Xml` (PROPFIND, MKCALENDAR, PUT, DELETE, REPORT) und kleiner ICS-Ausgabe (RFC 5545-Teilmenge); kein neues Paket. Kein gepflegtes .NET-CalDAV-Paket mit passender Lizenz; Umfang ~500 Zeilen, gut testbar mit Fake-Server (Linie von ADR-0005). | `Ical.Net` (MIT) nur für ICS; CalDAV bleibt selbst |
| F11 | Darf die App im iCloud-Kalender einen eigenen Kalender „NoMorePaper“ anlegen? | **Ja** (MKCALENDAR). Lehnt iCloud das ab (⚠️ unverifiziert), legst du ihn einmal am iPhone an und die App findet ihn am Namen. | Termine in einen vorhandenen Kalender nach Wahl |
| F12 | Wie wird die API versioniert? | Nur die Token-API unter **`/api/v1/`**, eigene DTOs; Änderungen nur additiv, Bruch → `/api/v2/`. Die Web-API der App bleibt unversioniert (nur der eigene Client nutzt sie). | Ganze API versionieren (großer Umbau) |
| F13 | Was sieht ein HA-Token? | Token gehört einem **Konto** und sieht, was das Konto sieht, **ohne private Dokumente** (HA-Oberflächen sieht der ganze Haushalt). Schalter je Token „auch meine privaten Fristen“ (aus ab Werk). | Token sieht alles des Kontos |
| F14 | Welche Daten gehen an HA, und welcher Text in die Erinnerung? | Nur **Zahlen** (zu prüfen, neue Dokumente 7 Tage, offene/überfällige Fristen) und **Fristen** (Art, Datum, Titel wie im Kalender, Link). Keine Dokumenttitel, Beträge, Inhalte. Die Mitteilung der Companion-App läuft über Push-Dienste (Apple/HA) – gleiche Ausnahme wie ADR-0012, steht in ADR-0028. | Erinnerung ohne Absender („Frist morgen: Zahlung“) |
| F15 | HACS verlangt `custom_components/<name>/` im Wurzelverzeichnis des Repos. Wo liegt die Integration? | **`custom_components/nomorepaper/`** im Wurzelverzeichnis + `hacs.json`; Tests und Blueprint unter `ha-integration/`. ADR-0028 präzisiert die Folge aus ADR-0007. | Eigenes Repo `nomorepaper-ha` (zweites Repo, eigene Releases) |
| F16 | Wie erreicht Home Assistant den Server? Der Server ist nur über Tailscale erreichbar. | HA ist im Tailnet (Tailscale-Add-on) und nutzt `https://nomorepaper.<tailnet>.ts.net`. **Läuft HA schon im Tailnet?** | Zusätzlicher LAN-Zugang (Port, `AllowedHosts`) – widerspricht ADR-0002 teilweise, eigenes ADR |
| F17 | „Fristen“ als sechster Hauptpunkt der Seitenleiste? | **Ja**, zwischen „Zu prüfen“ und „Einstellungen“ (prompts.md §2 sieht das vor); Fristen-Einstellungen als Unterseite. | Unter „Einstellungen“ (dann markiert `/fristen` „Start“) |
| F18 | Wo bestätigt man erkannte Fristen? | Auf der Seite **„Fristen“** (Gruppe „Neu erkannt“ oben) und im Viewer-Abschnitt; „Zu prüfen“ bleibt unverändert. | Zusätzlich Zeile in „Zu prüfen“ (Review-Dateien, S0 06) |

**Freigabe erteilt 2026-12-02:** Stitch-Nachtrag S0 (Screens 17–21). UI-Pakete dürfen starten.

**Risiken:**
- **Dauer je Dokument:** der zweite LLM-Durchlauf kostet geschätzt 15–40 s (Erkennung: 43 s Median). Gegenmittel:
  Vorfilter ohne LLM, nur Textstellen um Signalwörter (≤ 2 500 Zeichen) statt des ganzen Textes, gleiches Modell und
  `num_ctx` (kein Neuladen). ⚠️ messen; Ziel Median ≤ 25 s
- **Kleines Modell und Daten:** relative Fristen und fehlende Jahre sind fehleranfällig → App rechnet (F6), Prüfungen
  verwerfen Daten, die nicht im Text stehen; jede erkannte Frist trägt „automatisch erkannt“
- **iCloud-CalDAV:** MKCALENDAR, Alarm in Ganztagsterminen und ETag-Verhalten sind ⚠️ unverifiziert; app-spezifisches
  Passwort läuft nie ab, kann aber vom Nutzer widerrufen werden → Status „Anmeldung fehlgeschlagen“ in der App. 429/503
  → lange Pausen, nie sofort wiederholen (wie ADR-0018)
- **Datenschutz:** Titel und Link bei Apple (ADR-0012), Erinnerungstext über Push-Dienste (F14); Apple-ID ist eine
  Mailadresse → nur verschlüsselt (mit dem Passwort), nie in Logs
- **Zeitzone:** „Diese Woche“, Alarmzeit 9 Uhr und Termin-Uhrzeit brauchen eine Zeitzone → Einstellung
  `NoMorePaper:TimeZone` (Werk `Europe/Berlin`); Termin mit Uhrzeit in UTC (kein `VTIMEZONE`)
- **Stufenfolge:** `RequeueRecognitionAsync` (Übergabe), `EnqueueEditAsync` (Bearbeiten) und `GiveUpAsync` kennen die neue
  Stufe noch nicht – ohne Anpassung bliebe ein Dokument nach Übergabe ohne Erkennung (Lehre M4b P6)
- **M6:** Kündigungsfristen aus Verträgen haben kein Dokument → `deadlines.document_id` wird dort nullbar plus
  `contract_id`; die Kalender-Regel bleibt gleich
- **HA-Seite:** HACS-Struktur (F15), Mindestversion von HA (⚠️ beim Nutzer prüfen), Python-Tests in CI neu
- **Dateien nahe 250 Zeilen:** `IJobQueue.cs` (174), `DocumentViewer.razor.cs` (187), `JobQueue.cs` (190) – Neues in eigene
  Dateien (`IDeadlineQueue`, `JobQueue.Deadlines.cs`, Viewer-Abschnitt als Komponente)

### Rückblick (nach Abschluss)
| Paket | geplante Stufe | passend? | Anmerkung |
|---|---|---|---|
| P1d Fristen-Seite | Opus/high | passend | 6 Review-Runden; viele Randfälle (Fokus, mehrere Formulare, Busy) |
| P1e Startkarte/Viewer | Sonnet/medium | passend | nutzte P1d-Bausteine; 4 Nits offen |
| P2b/P2c Kalender | Opus/high (beide in einer Spur) | passend, aber lang | 8 Review-Runden, ~4 h; Trennen/Race-Fälle hätten ein eigenes Paket verdient |
| P3b Token-Karte | Sonnet/medium | passend | |
| P3c HA-Integration | Sonnet/medium | zu knapp | pytest lokal nicht lauffähig (Python 3.9); erster CI-Lauf entscheidet. Zweite Review-Runde fehlte |
| Gesamt-Review (2 Opus-Prüfer) | Opus/high | lohnend | fand Mitglied-entfernen-Lücke und Doppel-Frist nach Ändern; beides behoben |

**Stand 2026-12-03:** alles umgesetzt und im Integrationsbranch; Vollauf 2903 Tests, 0 Fehler (21 übersprungen = Live-Tests).
**Fristen-Live-Messung erledigt 2026-12-03** (Prompt nachgeschärft, bestanden; siehe erkennung.md).
**Offen, nur mit dem Nutzer/echten Systemen:** iCloud-Live-Test, HA-Abnahme, NVDA-Prüfung, UI-Abnahme Schritt 8, erster CI-Lauf (Python-Job).
**Folgeaufgaben (Stitch-Entwurf + Umsetzung 2026-12-03, Abnahme offen):** Wartezustand „Mitglieder“ beim Entfernen (`ConfirmBox.Busy`); Link „Fristen-Einstellungen“; Kalender-Etikett „Pausiert“/„Gestört“; Rückfrage bei ähnlicher Handfrist (`DeadlineDuplicates`).

**Zurückgestellt (Nutzerwunsch 2026-12-03):** Home-Assistant-Integration (HACS-Installation, Sensoren, Erinnerungen, HA-Abnahme) wird erst **nach** den ersten Live-Tests des lokal installierten Systems gemacht. Steht damit als letzter offener Punkt.
