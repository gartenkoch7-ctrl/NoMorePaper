# M5 – Detailplan „Fristen, Kalender & Home Assistant“

Gehört zu [m5-fristen-kalender-ha.md](../m5-fristen-kalender-ha.md). Regeln: [AGENTS.md §12](../../../AGENTS.md),
[Vorlage](../detailplan-vorlage.md), [UI-Prozess](../../kb/ui-prozess.md). Muster: [M4b-Detailplan](m4b-scan-bearbeitung-detail.md).

**Erstellt von:** Opus (Stufe 3) · **Datum:** 2026-12-02 (Stand `develop` `f882daa`) · **Offene Designfragen:** F1–F18 im
Meilensteinplan. Dieser Plan nimmt **alle Empfehlungen** an; jede andere Antwort nennt dort die Pakete, die sich ändern.
P0 startet erst nach den Antworten.

## Code-Abgleich (2026-12-02)

- Keine Fristen im Code: weder Felder noch Tabellen (README-Hinweis „Fristen-Felder aus M3“ war veraltet). Die Erkennung
  liefert nur Titel, Absender, Art, Datum, Betrag, Zusammenfassung, Tags (`RecognitionPrompt`).
- Muster für einen zweiten LLM-Durchlauf: `SeparationStageRunner` + `OllamaSeparationAssessor`/`SeparationPrompt`/
  `SeparationSchema`/`SeparationAnswer` + `ISeparationQueue` (Teil von `JobQueue`, registriert in `RecognitionRegistration`).
  `LlmGate` mit `LlmPriority.Recognition`, `num_ctx` = `OllamaRecognizer.ContextTokens`, `LlmBusyException` → Auftrag zurück.
- `JobQueue.CompleteRecognitionAsync` **löscht** heute den Auftrag; `ClaimNextAsync(…, includeLlmStages)` holt LLM-Stufen
  nur bei bereitem Modell; `RequeueRecognitionAsync` setzt nur Stufe `Recognition` (und Analyse-`Edit`) zurück;
  `JobQueue.Enqueue` übernimmt nur einen wartenden `Recognition`-Auftrag.
- Anmeldung: `AccountCookie` → `AddAuthentication(Cookie)`; `/api` mit `RequireAuthorization()` (Standardrichtlinie = Cookie).
  `CrossSiteRequestGuard` prüft nur ändernde Anfragen. Geheimnisse: `ISecretProtector` + `SecretPurposes`; Konto-Tabellen mit
  FK `AccountUser` cascade (`AccountPreferencesConfiguration`).
- Worker-Hintergrunddienste: `InputScheduler` (PeriodicTimer, `TimeProvider`), `PageBacklogStartup` (Bestand beim Start).
- UI: `Start/StartReviewCard.razor` (Karte), `Layout/NavItem`/`NavSection`/`SideNav`, `Pages/Settings.razor` (Kacheln),
  `Design/*` (`ConfirmBox`, `NoticeBox`, `Badge`, `StatusText`), `Documents/ApiResult`, UI-Helfer `FakeReview`, `StartPageMocks`, `AxeCheck`.
- Kein `ha-integration/`, keine Python-Prüfung in CI; `check-file-length.ps1` kennt `.cs .razor .ps1 .js .css`.

## Entschieden (Planer – nicht neu fragen)

- **Stufenfolge:** `Ocr → (Separation) → Recognition → Deadlines`. `CompleteRecognitionAsync` ruft `MoveOn(job, doc,
  Deadlines)` statt zu löschen, wenn das Dokument Text und Besitzer hat (auch bei bestätigten Angaben). `RequeueRecognitionAsync`
  setzt auch einen Auftrag in `Deadlines` auf `Recognition` zurück; `EnqueueEditAsync` übernimmt auch einen wartenden
  `Deadlines`-Auftrag (`recognize_after`); `GiveUpAsync` bei `Deadlines` löscht nur den Auftrag.
- **Vorfilter** `DeadlineHints` (rein): Signalwörter (zahlbar, fällig, bis zum, spätestens, Frist, kündig, Termin, gültig bis,
  Widerspruch, Einspruch, einreichen, Zahlungsziel …, DE + EN) **und** ein Datum oder eine relative Angabe im Text. Ohne Treffer
  kein LLM-Aufruf (`outcome=no-hints`). Ans LLM gehen nur Ausschnitte ±300 Zeichen um Treffer, zusammen ≤ 2 500 Zeichen, plus
  Absender und Dokumentdatum aus den Feldern.
- **Schema** `{deadlines:[{kind, date|null, relative:{amount,unit}|null, time|null, what, amount|null, currency|null}]}`, höchstens
  5; `kind` aus der festen Liste (F1); `what` ≤ 80 Zeichen Deutsch. Lastschrift-Regel steht im Prompt (F5).
- **Prüfungen** `DeadlineChecks` (rein, wie `RecognitionChecks`): Tag+Monat im Text (`DateNotation` erweitert um „15. Dezember“,
  „15.12.“), Jahr im Text oder ergänzt (F6); Betrag im Text (`AmountNotation`); Datum ≥ Dokumentdatum und ≥ heute − 60 Tage;
  Dubletten (Art + Datum) zusammengefasst; Uhrzeit nur bei `Appointment`.
- **Ersetzen:** `CompleteDeadlinesAsync` sperrt Dokument, dann Auftrag; löscht unbestätigte erkannte Fristen, legt neue an, außer
  gleiche Art + Datum existiert schon (bestätigt, eigen, erledigt, verworfen); setzt `documents.deadline_scan_at`; Auftrag weg.
- **Zustände:** `Open`, `Done`, `Dismissed` + `Source` (`Recognized`, `Manual`) + `ConfirmedAt?`. „Automatisch erkannt“ =
  `Recognized && ConfirmedAt == null`. Bearbeiten bestätigt. `Appointment`/`Expiry` gelten ab dem Folgetag als `Past` (berechnet,
  nicht gespeichert).
- **Kalender-/Erinnerungs-Regel** `DeadlineEligibility.For(deadline, document, account, setting)` (rein, Domain): offen, nicht
  vorbei, Dokument nicht im Papierkorb, Konto sieht das Dokument (privat → nur Besitzer), Übernahme `Automatic` oder (`AfterConfirmation`
  und bestätigt/eigen), nicht `Never`. `RemindOn = DueDate − LeadDays`. B (Kalender) und C (HA) nutzen dieselbe Regel.
- **Termin:** UID `<deadlineId>@nomorepaper`; Ganztag `DTSTART;VALUE=DATE`; Termin mit Uhrzeit 1 h in UTC; `SUMMARY` = Titel
  (F9), `URL` + `DESCRIPTION` = Link `{PublicUrl}/dokumente/{documentId}`; `VALARM` `ACTION:DISPLAY` 9:00 Ortszeit am Erinnerungstag
  (Ganztag: `TRIGGER:-P{n-1}DT15H`, n = 0: `TRIGGER:PT9H`). Inhalts-Hash je Termin → nur bei Änderung `PUT`.
- **Abgleich:** je verbundenem Konto: Soll (Regel) vs. Ist (`calendar_events`): neu → `PUT If-None-Match:*`, geändert →
  `PUT If-Match` (412 → ohne Bedingung überschreiben), weg → `DELETE` (404 = erledigt). Alle 5 min; täglich zusätzlich `REPORT`
  der ETags: fehlende/geänderte Termine werden neu geschrieben. 401 → Status `AuthFailed`, keine Wiederholung bis neues Passwort;
  429/503 → Pause 30 min. Trennen löscht unsere Termine, dann die Verbindung (der Kalender bleibt).
- **Token:** `nmp_` + 32 Byte Base32; gespeichert nur SHA-256; je Konto ≤ 10; kein Ablauf, widerrufen = Zeile löschen;
  `last_used_at` höchstens stündlich geschrieben. Schema `ApiToken` (Header `Authorization: Bearer`), Richtlinie `ApiRead` nur für
  `app.MapGroup("/api/v1")` – außerhalb der Cookie-Gruppe; Konto muss noch existieren.
- **Fristen-Einstellungen:** Seite `/fristen/einstellungen` entsteht in P0u mit zwei Abschnitts-Komponenten als Stub
  (`DeadlineKindsSection` → A2, `CalendarSection` → B), damit A2 und B keine gemeinsame Datei ändern.

## Stitch-Nachtrag (S0) – vor den UI-Paketen

Prompts in `docs/ui/stitch/prompts.md` §4.4 ergänzen (Seitenbeschreibung, Zustände, „Gibt es nicht“), Screens **einzeln** mit
`generate_screen_from_text` + Design-System, Prüfung nach ui-prozess Schritt 4, dann Freigabe durch den Nutzer.

| Screen | Inhalt | gebraucht von |
|---|---|---|
| 17 Fristen (Desktop + Mobil) | H1, Gruppen „Neu erkannt“, „Überfällig“, „Diese Woche“, „Später“, „Erledigt“ (zugeklappt); Eintrag: Datum groß, Satz „Zahlung: Stadtwerke, 84,20 €“, Art, Abzeichen „Automatisch erkannt“, „Im Kalender“ (Symbol + Wort), Link Dokument, Knöpfe Bestätigen/Verwerfen/Erledigt/Bearbeiten; Bearbeiten in der Zeile; leer; Fehler | P1d |
| 18 Fristen-Einstellungen | Tabelle Fristarten (Übernahme als Auswahl, Vorlauf Tage); Abschnitt „iCloud-Kalender“: nicht verbunden (Apple-ID, app-spezifisches Passwort, Erklärung), verbunden (Status, letzter Abgleich, Fehler, „Trennen“ mit Rückfrage) | P1d, P2c |
| 05 Startseite v? | Karte „Nächste Fristen“ (bis 5 Einträge, „n überfällig“, Link „Alle Fristen“) + Seitenleiste mit „Fristen“ | P1e, P0u |
| 16 Viewer v? | Abschnitt „Fristen“ im Reiter „Angaben“ (Liste, „Frist hinzufügen“ als Formular in der Seite) | P1e |
| 09 Konto v? | Karte „Home Assistant“: Zugriffsschlüssel (Name, angelegt, zuletzt benutzt), „Neuer Schlüssel“, einmalige Anzeige mit „Kopieren“, „Widerrufen“ mit Rückfrage | P3b |

**Wer:** steuernde Sitzung (Opus), Abholen Haiku. Backend-Pakete warten nicht darauf.

## Einschätzung

| Paket | Umfang | Risiko | Neuheit | Klarheit | Prüfbarkeit | Stufe |
|---|---|---|---|---|---|---|
| P0 Backend-Bausteine | ~45 Dateien, ~1 600 Z. | Migration, Regel für B und C | teils Muster | nach F1–F18 | Unit + Postgres + Arch | 3 |
| P0u UI-Grundlagen | ~15 Dateien, ~450 Z. | gering | Muster M4b P0u | nach S0 | Build | 2 |
| P1a Fristen-Logik rein | 6 Dateien, ~700 Z. | gering | Muster `RecognitionChecks` | entschieden | Unit | 2 |
| P1b Stufe `Deadlines` + LLM | ~14 Dateien, ~1 300 Z. | Stufenfolge, Gate, Wettläufe | Muster Trennung | entschieden | Unit + Postgres + Live | 3 |
| P1c Anwendungsfälle + API | ~16 Dateien, ~1 100 Z. | Rechte, Sichtbarkeit | Muster `Classification` | entschieden | AT + ST + IT | 2 (+ Opus-Review) |
| P1d Seite Fristen + Fristarten | ~10 Dateien, ~1 100 Z. | viele Zustände, Fokus | Muster Papierkorb | nach S0 | UI + axe | 3 (Lehre P2b) |
| P1e Start + Viewer | ~6 Dateien, ~450 Z. | gering | Muster Start/Fassungen | nach S0 | UI + axe | 2 |
| P2a CalDAV-Client + ICS | ~8 Dateien, ~900 Z. | Interop, ⚠️ iCloud | neu | entschieden | Fake-Server + Live | 3 |
| P2b Abgleich im Worker | ~8 Dateien, ~800 Z. | externer Zustand, Uhr | Muster `InputScheduler` | entschieden | WT + IT | 3 |
| P2c Verbinden + Abschnitt | ~8 Dateien, ~600 Z. | Geheimnis | Muster Mail-Einstellungen | nach S0 | ST + UI | 2 (+ Opus-Review) |
| P3a Token + `/api/v1` | ~14 Dateien, ~900 Z. | Sicherheit | neu (Auth-Schema) | entschieden | ST | 3 |
| P3b Karte Zugriffsschlüssel | ~5 Dateien, ~350 Z. | gering | Muster Konto | nach S0 | UI + axe | 2 |
| P3c HA-Integration (Python) | ~20 Dateien, ~1 300 Z. | neuer Stack | Muster HA-Doku | entschieden | pytest, hassfest, HACS | 2 (+ Opus-Review) |
| P4 Doku, Katalog, Häkchen | ~10 Dateien | keins | – | entschieden | Lesen + Code-Abgleich | 2 (Lehre P5) |
| P5 Review + Abnahme | – | – | – | – | Review, NVDA, iPhone, HA | 3 |

## Abkürzungen, Telemetrie, Sperren

Pfade wie M4b: `D/` Domain, `App/` Application, `Inf/` Infrastructure, `Srv/` Server, `Wrk/` Worker, `Ctr/` Contracts,
`WC/` Web.Client; Tests `DT AT IT ST WT ArchT UI WCT`. Blöcke (geprüft 2026-12-02, alle frei):

| Block | Projekt | Paket | Block | Projekt | Paket |
|---|---|---|---|---|---|
| 1800–1849 | Server | P1c Fristen (`DeadlinesLog`) | 4050–4099 | Web.Client | P1d/P1e Fristen, Start, Viewer |
| 1850–1879 | Server | P2c Kalender (`CalendarLog`) | 4150–4179 | Web.Client | P2c Kalender-Abschnitt |
| 1900–1949 | Server | P3a Token, v1 (`IntegrationLog`) | 4250–4279 | Web.Client | P3b Zugriffsschlüssel |
| 2700–2749 | Worker | P2b Abgleich (`CalendarSyncLog`) | 5800–5829 | Application | P1b Stufe (`DeadlineStageLog`) |
| 2750–2769 | Worker | P1b Bestand (`DeadlineBacklogLog`) | 5830–5869 | Application | P1c Fristen (`DeadlineLog`) |
| 3050–3099 | Infrastructure | P2a CalDAV (`CalDavLog`) | 5900–5949 | Application | P2b/P2c Kalender |
| 3450–3469 | Infrastructure | P1b LLM (`DeadlineAssessorLog`) | 5950–5979 | Application | P3a Token |

Activities `nomorepaper.deadlines.document`, `nomorepaper.calendar.sync`. Messwerte `nomorepaper.deadlines.completed` (Tag
`nomorepaper.deadlines.outcome`: `found`/`none`/`no-hints`/`skipped`), `nomorepaper.deadlines.duration`,
`nomorepaper.deadlines.rejected_values` (Tag `nomorepaper.deadlines.field`), `nomorepaper.calendar.writes` (Tag `…operation`:
`put`/`delete`), `nomorepaper.calendar.failed` (Tag `…problem`: `auth`/`throttled`/`protocol`/`network`),
`nomorepaper.api_tokens.rejected` (Tag `…reason`). Nur Ids, Zahlen, Zustände – nie Apple-ID, Token, Titel, Absender, URLs.

**Nach P0/P0u gesperrt:** `Strings*.resx`, `index.html`, `_Imports.razor`, `Design/*`, `design*.css`, `Layout/*`, alle `Ctr/`,
Migration, `AppDbContext.cs`, `D/Deadlines/*`. Fehlt etwas → Spur stoppt, steuernde Sitzung ergänzt.

---

## Paket P0 – Backend-Bausteine · Modell: **Opus** · Effort: `high`

Integrationsbranch, steuernde Sitzung. Reihenfolge: ADR → Domain → Schema/Migration → Ports/Links → Contracts → Zeilenprüfung.

| Datei | neu/ändern | Was genau | Tests | ca. Z. |
|---|---|---|---|---|
| `docs/adr/0028-fristen-kalender-integrations-api.md` | neu | Antworten F1–F18; Push-Ausnahme (F14); HACS-Ablage (F15) präzisiert ADR-0007-Folge | – | 80 |
| `D/Deadlines/DeadlineKind.cs`, `DeadlineState.cs`, `DeadlineSource.cs`, `DeadlineAdoption.cs` | neu | Enums nach F1/Entschieden; `DeadlineAdoption { Automatic, AfterConfirmation, Never }` | – | 4 × 15 |
| `D/Deadlines/Deadline.cs` | neu | Entität: `Id, DocumentId, Kind, DueDate, DueTime?, What?, Money? Amount, State, Source, ConfirmedAt?, DoneAt?, DoneBy?, ChangedAt`; `Recognize(…)`, `CreateManual(…)`, `Confirm(at)`, `Dismiss()`, `MarkDone(actor, at)`, `Reopen()`, `Change(kind, date, time, what)` (bestätigt), `IsPast(today)`, `IsAutomatic`; Uhrzeit nur `Appointment` | DT | 140 |
| `D/Deadlines/DeadlineKindSetting.cs`, `DeadlineDefaults.cs` | neu | `record DeadlineKindSetting(DeadlineKind, DeadlineAdoption, int LeadDays)` (0–90); Werkswerte F1, `AfterConfirmation` | DT | 30 + 40 |
| `D/Deadlines/DeadlineDate.cs` | neu | rein: `Resolve(DateOnly? date, RelativeSpan? rel, int? day, int? month, DateOnly documentDate)` → Datum oder `null` (F6) | DT | 90 |
| `D/Deadlines/DeadlineEligibility.cs`, `DeadlineTitle.cs` | neu | Regel + `RemindOn` (Entschieden); Titel „Art: Absender“ aus Art-Namen DE (F9) | DT | 70 + 40 |
| `D/Documents/Document.cs` | ändern | `DeadlineScanAt?` | – | 3 |
| `App/Processing/JobStage.cs` | ändern | `Deadlines` | – | 5 |
| `App/Security/SecretPurposes.cs` | ändern | `CalendarPassword` | – | 3 |
| `App/Links/IAppLinks.cs`, `Inf/Links/ConfiguredAppLinks.cs` | neu | `Uri? Document(Guid id)`; aus `NoMorePaper:PublicUrl` (nur https, sonst `null` + Log 3051) | IT | 15 + 40 |
| `Inf/Deadlines/DeadlineConfiguration.cs`, `DeadlineKindSettingRow.cs`, `…Configuration.cs` | neu | `deadlines` (FK documents cascade; Index `(document_id)`, `(state, due_date)`; `what` varchar 80; `amount` numeric(12,2), `currency` char 3); `deadline_kind_settings` PK `(account_id, kind)`, FK `AccountUser` cascade | MigrationTests | 60 + 50 |
| `Inf/Calendar/CalendarConnectionRow.cs`, `CalendarEventRow.cs`, `CalendarTablesConfiguration.cs` | neu | `calendar_connections(account_id PK FK cascade, calendar_url, status, problem, last_sync_at, last_full_sync_at, secret bytea, updated_at)`; `calendar_events(account_id, deadline_id, href, etag, content_hash, synced_at)` PK `(account_id, deadline_id)`, **ohne** FK auf `deadlines` (Löschen im Kalender braucht die Zeile) | MigrationTests | 30 + 30 + 50 |
| `Inf/Integration/ApiTokenRow.cs`, `ApiTokenConfiguration.cs` | neu | `api_tokens(id, account_id FK cascade, name varchar 60, hash bytea(32) unique, include_private, created_at, last_used_at)` | MigrationTests | 25 + 35 |
| `Inf/Documents/DocumentConfiguration.cs`, `Inf/Persistence/AppDbContext.cs` | ändern | `deadline_scan_at`; DbSets | – | 10 |
| `Inf/Persistence/Migrations/<ts>_Deadlines.cs` | neu | `dotnet ef migrations add Deadlines` | MigrationTests | gen. |
| `Inf/Composition/InfrastructureServiceCollectionExtensions.cs` | ändern (Hotspot) | `IAppLinks` | – | 2 |
| `Ctr/Deadlines/*` | neu | `DeadlineKindDto`, `DeadlineStateDto`, `DeadlineAdoptionDto`, `DeadlineDto(Id, DocumentId, DocumentTitle, Kind, DueDate, DueTime?, What?, MoneyDto? Amount, State, bool Automatic, bool Past, bool CanEdit, bool InCalendar, string? Correspondent)`, `DeadlineChangeDto`, `DeadlineCreateDto(DocumentId, …)`, `UpcomingDeadlinesDto(int Overdue, IReadOnlyList<DeadlineDto> Next)`, `DeadlineKindSettingDto` | – | 9 × 12 |
| `Ctr/Calendar/*` | neu | `CalendarStatusDto { NotConnected, Ok, AuthFailed, Throttled, Failing }`, `CalendarConnectionDto(Status, LastSyncAt?, int EventCount)`, `CalendarConnectRequestDto(AppleId, AppPassword)` | – | 3 × 10 |
| `Ctr/Integration/V1/*` | neu | `SummaryV1Dto(ToReview, NewDocuments7Days, OpenDeadlines, OverdueDeadlines)`, `DeadlineV1Dto(Id, Kind, DueDate, DueTime?, Title, Link?, RemindOn, Confirmed, Overdue)`; `Ctr/Accounts/ApiTokenDto`, `ApiTokenCreateDto(Name, IncludePrivate)`, `ApiTokenCreatedDto(ApiTokenDto, string Secret)` | – | 5 × 12 |
| `scripts/check-file-length.ps1` | ändern | `.py` in `$extensions` | lokal laufen | 1 |

- **Telemetrie:** 3051 (Adresse fehlt/ungültig). **Akzeptanz:** Build ohne Warnungen, alle Tests grün; DT für Datum (alle F6-Fälle),
  Regel (privat, Papierkorb, jede Übernahme, vorbei), Titel; MigrationTests mit neuen Tabellen.
- **Umgesetzt (2026-12-02), Abweichungen – gelten für die Spuren:**
  - `Deadline`: `Dismiss(at)`, `Reopen(at)` (aus `Done` **und** `Dismissed`), `Change(kind, date, time, what, at)`; `Confirm`,
    `Dismiss`, `MarkDone` nur aus `Open`; zusätzlich `IsOverdue(today)` (offen, Tag vorbei, nicht Termin/Ablauf).
  - `Document.MarkDeadlinesScanned(at)` setzt `DeadlineScanAt`.
  - `RelativeSpan(amount, RelativeUnit { Days, Weeks, Months })` für `DeadlineDate.Resolve`; Datum > Tag+Monat > relativ.
  - `DeadlineEligibility.For(deadline, document, accountId, setting, today)` → `DateOnly?` (Erinnerungstag oder `null`);
    Überladung `For(deadline, bool documentVisible, setting, today)` für Abfragen, die Sichtbarkeit schon filtern;
    `RemindOn(deadline, setting)`. `DeadlineDefaults.Complete(stored)` → eine Einstellung je Art.
  - `deadlines.amount` `numeric(18,4)` wie `documents.amount` (statt 12,2: `Money` erlaubt 4 Nachkommastellen).
  - `calendar_connections.status`/`problem` als Text (`Ok`/`AuthFailed`/`Throttled`/`Failing`; Problem-Klasse ≤ 32);
    `calendar_events` mit FK auf `calendar_connections` (cascade) und Index `deadline_id`. `api_tokens`: Check `octet_length(hash) = 32`.
  - `DeadlineCreateDto(Kind, DueDate, DueTime?, What?)` **ohne** `DocumentId` (steht in der Route). V1: eigenes `DeadlineKindV1Dto`.
    `CalendarConnectRequestDto` und `ApiTokenCreatedDto` geben in `ToString()` nichts Geheimes aus.
  - `WorkerCompositionTests`: `JobStage.Deadlines` steht in `s_stagesWithoutRunnerYet` – **P1b entfernt den Eintrag**.
  - `docker-compose.yml`/`.env.example`: `NOMOREPAPER_PUBLIC_URL` → `NoMorePaper__PublicUrl` (Server und Worker).
    `NoMorePaper:TimeZone` ist noch nicht angelegt (P1d/P2b).

## Paket P0u – UI-Grundlagen · Modell: **Sonnet** · Effort: `medium`

Nach P0 **und** Freigabe S0. Muster: M4b P0u.

| Datei | neu/ändern | Was genau | ca. Z. |
|---|---|---|---|
| `WC/Deadlines/DeadlinesApi.cs`, `WC/Calendar/CalendarApi.cs`, `WC/Accounts/ApiTokensApi.cs` | neu | Muster `ApiResult`: Liste, nächste, je Dokument, bestätigen, verwerfen, erledigt, wieder offen, ändern, anlegen, Einstellungen lesen/ändern; Kalender Status/verbinden/trennen; Token Liste/anlegen/widerrufen | 130 + 50 + 50 |
| `WC/Layout/NavItem.cs`, `NavSection.cs`, `SideNav.razor` | ändern | `Deadlines` zwischen `Review` und `Settings`; `"fristen"` → `Deadlines` | 10 |
| `WC/Pages/DeadlineSettings.razor`, `WC/Deadlines/DeadlineKindsSection.razor`, `WC/Calendar/CalendarSection.razor` | neu | `@page "/fristen/einstellungen"`, Breadcrumb „Fristen › Einstellungen“, H1, zwei Stub-Komponenten | 30 + 2 × 5 |
| `WC/Documents/DocumentLinks.cs`, `WC/Program.cs`, `WC/_Imports.razor` | ändern | `Deadlines`, `DeadlineSettings`; drei APIs registrieren; Usings | 12 |
| `WC/wwwroot/css/{deadlines,deadline-settings,api-tokens}.css`, `index.html` | neu/ändern | Kopfkommentar `/* … (Stitch NN), M5 Spur X. */`; einbinden | 6 + 3 |
| `WC/Localization/Strings*.resx` | ändern | **alle** Texte P1d–P3b (Präfixe `Dl*`, `Cal*`, `Tok*`, Fristarten-Namen), Wortlaut aus den freigegebenen Entwürfen | +80 je Datei |

- **Akzeptanz:** Build ohne Warnungen, alle UI-Tests grün (Navigation: `/fristen` markiert „Fristen“).

---

## Spur A1 – Fristen-Erkennung und API (`feat/m05-a1-fristen`)

**Exklusiv:** `App/Deadlines/*`, `Inf/Deadlines/*`, `Inf/Recognition/*Deadline*`, `Inf/Processing/JobQueue.Deadlines.cs`,
`JobQueue.Recognition.cs`, `JobQueue.Enqueue.cs`, `JobQueue.Failure.cs`, `Inf/Composition/RecognitionRegistration.cs`,
`Srv/Deadlines/*`, `Wrk/Deadlines/*`, Tests `*/Deadlines/*`.

| Paket | Modell / Effort | Dateien und Inhalt | Tests |
|---|---|---|---|
| **P1a** Fristen-Logik rein | **Sonnet** / `medium` | `App/Deadlines/DeadlineHints.cs` (Signalwörter DE/EN, Datums-/Relativ-Muster, `Excerpts(text, 2500)`), `DeadlineChecks.cs` (Entschieden „Prüfungen“, gibt `(IReadOnlyList<Deadline>, rejected fields)`), `DeadlineCandidate.cs`, `DeadlineAssessment.cs`; neu `App/Recognition/DayMonthNotation.cs` (`AppearsIn(day, month, text)`: „15.12.“, „15. Dezember“, „December 15“; `DateNotation` bleibt unverändert) | AT: jede Regel und jedes Datumsmuster DE/EN; Lastschrift-Rechnung trifft den Vorfilter (Ausschluss macht der Prompt, belegt im Testsatz) |
| **P1b** Stufe + LLM | **Opus** / `high` | `App/Deadlines/IDeadlineAssessor.cs`, `IDeadlineQueue.cs` (`CompleteDeadlinesAsync(claim, found, ct)`), `DeadlineStageRunner.cs` (keyed `Deadlines`, Aufbau wie `SeparationStageRunner`: Lesen, Vorfilter, LLM, Prüfungen, Abschluss; `LlmBusyException` → zurück; letzter Fehlversuch → Auftrag weg), `DeadlineStageLog.cs` (5800–5812, Activity, Messwerte); `Inf/Recognition/OllamaDeadlineAssessor.cs`, `DeadlinePrompt.cs`, `DeadlineSchema.cs`, `DeadlineAnswer.cs`, `DeadlineAssessorLog.cs` (3450–3456) nach `OllamaSeparationAssessor` (Gate `Recognition`, gleiche `num_ctx`, `AnswerTokens` 500, Temperatur 0, Seed 1); `Inf/Processing/JobQueue.Deadlines.cs` (Entschieden „Ersetzen“); `JobQueue.Recognition.cs` (`MoveOn` statt Löschen, `RequeueRecognitionAsync` + Stufe `Deadlines`, Bestand `EnqueueDeadlineBacklogAsync(priority, since, now)`), `JobQueue.Enqueue.cs` (Übernahme auch `Deadlines`), `JobQueue.Failure.cs` (Aufgeben bei `Deadlines`); `RecognitionRegistration.cs` (+ Assessor, `IDeadlineQueue`); `App/Composition/…Extensions.cs` (Runner keyed, Hotspot); `Wrk/Deadlines/DeadlineBacklogStartup.cs` + Log 2750–2752 (Muster `PageBacklogStartup`, F7: 12 Monate), `WorkerComposition.cs` (Hotspot); Testsatz `IT/Deadlines/Samples/*.txt` + `expected.json` (20 erfundene Dokumente: Rechnung mit Zahlungsziel, Lastschrift, Mahnung, Kündigungsbestätigung, Arzttermin mit Uhrzeit, Bescheid „binnen eines Monats“, Ausweis, Werbung, Vertrag, Brief ohne Frist …), `DeadlineLiveTests.cs` (nur mit `NOMOREPAPER_TEST_OLLAMA`, Ziele aus Akzeptanz) | AT (Fakes), IT (`FakeOllamaHandler`; Postgres: Stufenfolge Ocr→Recognition→Deadlines→fertig, bestätigte Angaben → trotzdem Fristen, Ersetzen-Regeln, Übergabe während `Deadlines` → wieder `Recognition`, Bearbeiten übernimmt, Aufgeben, Papierkorb), Live-Messung |
| **P1c** Anwendungsfälle + API | **Sonnet** / `medium` | `App/Deadlines/IDeadlineStore.cs` (`ListVisibleAsync(account, from?, to?, includeDone)`, `ForDocumentAsync`, `UpcomingAsync(account, today, days 14, max 5)`, `LockAsync(id)`, `AddAsync`, Einstellungen lesen/schreiben), `ListDeadlines.cs`, `GetUpcomingDeadlines.cs`, `ListDocumentDeadlines.cs`, `ChangeDeadline.cs` (bestätigen, verwerfen, erledigt, wieder offen, ändern – `DocumentChangeGuard` + `CanEdit`), `AddDeadline.cs`, `GetDeadlineSettings.cs`, `ChangeDeadlineSettings.cs`, `DeadlineLog.cs` (5830–5845); `Inf/Deadlines/EfDeadlineStore.cs` (Sichtbarkeit wie `VisibilitySql`, `TrashSql`, `InCalendar` = `EXISTS calendar_events` des Kontos, Absendername über Join), `Inf/Composition/…Extensions.cs` (Hotspot); `Srv/Deadlines/DeadlineEndpoints.cs` (`GET /api/deadlines?done=`, `GET /api/deadlines/upcoming`, `GET /api/documents/{id}/deadlines`, `POST /api/documents/{id}/deadlines`, `POST /api/deadlines/{id}/confirm|dismiss|done|reopen`, `PUT /api/deadlines/{id}`; 400/403/404/409), `DeadlineSettingsEndpoints.cs` (`GET/PUT /api/account/deadline-kinds`), `DeadlineMapping.cs`, `DeadlinesLog.cs` (1800–1810); `Srv/Program.cs` (Hotspot) | AT (Rechte, Zustände), IT (fremd privat unsichtbar, Papierkorb, Bearbeiter nach Privat-Werden ohne Recht), ST (Statuscodes, DTO) |

- **Telemetrie:** 1800–1810, 2750–2752, 3450–3456, 5800–5845. **Akzeptanz:** AT/IT/ST/WT grün; Live-Messung in KB (P4).
  **Review:** Opus-Review von P1c vor dem Merge (Lehre M4b).

## Spur A2 – Fristen-Oberfläche (`feat/m05-a2-fristen-ui`)

**Exklusiv:** `WC/Pages/Deadlines.razor(.cs)`, `WC/Deadlines/*` (außer `DeadlinesApi.cs`), `WC/Start/StartDeadlinesCard.razor`,
`WC/Pages/Home.razor`, `WC/Pages/DocumentViewer.razor`, `deadlines.css`, `deadline-settings.css`, `start.css`, `UI/Deadlines/*`,
`WCT/Deadlines/*`. Arbeitet gegen Playwright-Mocks; braucht A1 nicht.

| Paket | Modell / Effort | Dateien und Inhalt | Tests |
|---|---|---|---|
| **P1d** Seite Fristen + Fristarten | **Opus** / `high` | `WC/Deadlines/DeadlineGroups.cs` (rein: Neu erkannt, Überfällig, Diese Woche (bis Sonntag), Später, Erledigt; `Past` nie überfällig), `DeadlineSentence.cs` (rein: „Zahlung: Stadtwerke, 84,20 €“ – Betrag nur in der App), `Pages/Deadlines.razor` + `.razor.cs` (`@page "/fristen"`, H1, Link „Einstellungen“, je Gruppe `section aria-labelledby` H2 mit Anzahl, `ul` mit `DeadlineEntry`; „Erledigte zeigen“ als Schalter; lädt/Fehler/leer; `LiveRegion` + `PendingFocus` nach jeder Aktion: gleiche Stelle der Liste, sonst H2), `DeadlineEntry.razor` (`article` mit H3 = Datum lang „Dienstag, 15. Dezember 2026“, Satz, Art, `Badge` „Automatisch erkannt“, `StatusText` „Im Kalender“, Link Dokument, Knopfgruppe `role=group` mit sichtbarem Text; Verwerfen mit `ConfirmBox` neutral), `DeadlineEditForm.razor` (Art `select`, Datum `input type=date`, Uhrzeit nur Termin, Beschreibung; Speichern/Abbrechen, Fehler am Feld), `DeadlineKindsSection.razor` (Tabelle `caption`, `th scope`, je Art `select` Übernahme + `input type=number` Vorlauf 0–90 mit Label je Zeile; ein „Speichern“; ab 375 px als Liste), `DeadlinesLog.cs` (4050–4062), `deadlines.css`, `deadline-settings.css` (< 250 Z.) | WCT `DeadlineGroupsTests`, `DeadlineSentenceTests`; UI `FakeDeadlines.cs` (Muster `FakeReview`), `DeadlinesPageTests`, `DeadlinesKeyboardTests`, `DeadlineKindsTests`, `DeadlinesAccessibilityTests` (axe DE/EN: Liste, Bearbeiten offen, Rückfrage, leer, 375 px) |
| **P1e** Start + Viewer | **Sonnet** / `medium` | `WC/Start/StartDeadlinesCard.razor` (Muster `StartReviewCard`: H2 „Nächste Fristen“, „n überfällig“ als Text, bis 5 Einträge mit Datum + Satz + Link, „Alle Fristen“), `Pages/Home.razor` (eine Zeile nach `StartReviewCard`), `start.css`; `WC/Deadlines/DocumentDeadlines.razor` (Abschnitt H2 „Fristen“ im Reiter „Angaben“: Liste mit `DeadlineEntry` kompakt, „Frist hinzufügen“ → `DeadlineEditForm`), `Pages/DocumentViewer.razor` (eine Zeile), Logs 4063–4068 | UI `StartDeadlinesTests` (Muster `StartPageMocks`), `DocumentDeadlinesTests`; axe DE/EN; bestehende Viewer-/Start-Tests grün |

- **Akzeptanz:** `--filter-namespace NoMorePaper.UI.Tests.Deadlines` + `Start` + `Viewer` grün, WCT grün. **Review:** Opus nach der Spur.

## Spur B – iCloud-Kalender (`feat/m05-b-kalender`, nach Merge A1+A2)

**Exklusiv:** `App/Calendar/*`, `Inf/Calendar/*`, `Srv/Calendar/*`, `Wrk/Calendar/*`, `WC/Calendar/*` (außer `CalendarApi.cs`),
Tests `*/Calendar/*`.

| Paket | Modell / Effort | Dateien und Inhalt | Tests |
|---|---|---|---|
| **P2a** CalDAV-Client + ICS | **Opus** / `high` | `App/Calendar/ICalendarClient.cs` (`DiscoverAsync(creds)` → Kalender-URL (sucht „NoMorePaper“, sonst `MKCALENDAR`), `PutAsync(url, uid, ics, etag?)` → neues ETag, `DeleteAsync`, `ListEtagsAsync`), `CalendarCredentials.cs`, `CalendarProblem.cs`, `CalendarEvent.cs`; `Inf/Calendar/CalDavClient.cs` (Basic-Auth, `https://caldav.icloud.com/` → `current-user-principal` → `calendar-home-set`; Zeitlimit 30 s; Fehlerklassen 401/403/412/429/503/Netz), `CalDavXml.cs` (Anfragen + Auswertung mit `System.Xml`, Namensräume DAV/CalDAV/CS), `IcsWriter.cs` (rein: Zeilen falten 75 Oktette, `\,;` maskieren, CRLF; Entschieden „Termin“), `CalDavLog.cs` (3052–3065) | IT `CalDavClientTests` mit `FakeCalDavHandler` (aufgezeichnete iCloud-Antworten erfunden nach RFC 4791), `IcsWriterTests` (Falten, Umlaute, Ganztag, Uhrzeit, Alarm n = 0/1/14), `ICloudCalDavLiveTests` nur mit `NOMOREPAPER_TEST_CALDAV_USER/_PASSWORD` (nie im Repo) |
| **P2b** Abgleich im Worker | **Opus** / `high` | `App/Calendar/ICalendarStore.cs` (Verbindungen, Termine, Soll-Quelle `EligibleAsync(accountId, today)` – Fristen + Dokument + Einstellung → `DeadlineEligibility`), `SyncCalendar.cs` (ein Konto: Soll/Ist, Hash, PUT/DELETE, Status; täglich ETag-Vergleich; Entschieden „Abgleich“), `SyncAllCalendars.cs`, `CalendarSyncLog` in App 5900–5915, Activity, Messwerte; `Inf/Calendar/EfCalendarStore.cs` (+ `TrashSql`); `Wrk/Calendar/CalendarSyncService.cs` (BackgroundService nach `InputScheduler`, 5 min, eigener Scope, Fehler beenden den Host nie), `CalendarSyncLog.cs` (2700–2705), `WorkerComposition.cs` (Hotspot) | AT (`FakeCalendarClient`: neu, geändert, erledigt → DELETE, privat geworden → DELETE beim anderen Konto, 412, 401 → Stopp, 429 → Pause), IT (Postgres: Soll-Abfrage, Papierkorb), WT (`ManualTimeProvider`) |
| **P2c** Verbinden + Abschnitt | **Sonnet** / `medium` | `App/Calendar/ConnectCalendar.cs` (Prüfen per `DiscoverAsync`, dann speichern; Apple-ID + Passwort gemeinsam verschlüsselt `CalendarPassword`), `DisconnectCalendar.cs` (Termine löschen, dann Zeile), `GetCalendarStatus.cs`, Logs 5916–5925; `Srv/Calendar/CalendarEndpoints.cs` (`GET/PUT/DELETE /api/account/calendar`, 400 mit Grund `auth`/`unreachable`), `CalendarLog.cs` (1850–1856); `Srv/Program.cs`, `App/…Extensions.cs`, `Inf/…Extensions.cs` (Hotspots); `WC/Calendar/CalendarSection.razor` (nicht verbunden: Erklärung + `FormField` Apple-ID + Passwort `type=password autocomplete=off`, „Verbinden“; verbunden: `StatusText`, letzter Abgleich, Anzahl, „Trennen“ mit `ConfirmBox`), Logs 4150–4156 | AT, ST (Passwort nie in Antwort/Log), UI `CalendarSectionTests` + axe DE/EN |

- **Akzeptanz:** Tests grün; Live-Test mit dem iCloud-Konto des Nutzers (er gibt die Daten selbst ein) inkl. iPhone-Sichtprüfung.
  **Review:** Opus nach der Spur (Geheimnis, Löschen).
- **P2a umgesetzt (2026-12-02, `feat/m05-b-kalender`), Abweichungen – gelten für P2b/P2c:**
  - `ICalendarClient`: `DiscoverAsync(creds)` → Kalender-URL; `PutAsync(creds, calendar, CalendarEvent, CalendarPrecondition)` →
    `RemoteCalendarEvent(Href, ETag?)`; `DeleteAsync(creds, href)` (404/410 = erledigt); `ListEtagsAsync(creds, calendar)`.
    Statt `ics` + `etag?` nimmt `PutAsync` das `CalendarEvent` (App kennt kein ICS; `IcsWriter` bleibt in Inf) und eine
    `CalendarPrecondition` (`New` = `If-None-Match: *`, `Matching(etag)` = `If-Match`, `Always` = ohne Bedingung nach 412).
    Inhalts-Hash in P2b daher über die Werte von `CalendarEvent` (Record), nicht über den ICS-Text.
  - `CalendarEvent(DeadlineId, Title, Link?, Date, Time?, LeadDays, Stamp)`; UID `<id>@nomorepaper`, Adresse `<calendar>/<id>.ics`;
    `Stamp` (= `Deadline.ChangedAt`) wird `DTSTAMP`, damit gleiche Frist = gleicher Text.
  - Fehler als `CalendarException(Problem, RetryAfter?)`; `CalendarProblem { Auth, Refused, Conflict, Throttled, NoCalendar,
    Protocol, Network }` (Metrik-Tag in P2b: `auth`/`throttled`/`protocol`/`network`; 5xx außer 501/503/507 = `Network`).
    `NoCalendar`: MKCALENDAR abgelehnt (403/405/409/501) oder Kalender weg (PUT 404 bzw. 409 ohne `DAV:error`, REPORT 404);
    PUT 403/409 mit `DAV:error` (z. B. `no-uid-conflict`) und 507 = `Refused`. Unbekannte Zeitzone → `InvalidOperationException`.
  - `ListEtagsAsync` liefert nur Ressourcen (nie eine Sammlung), `DeleteAsync` lehnt Sammlungen ab (kein Löschen des Kalenders).
    Kalender wird am Namen nur gefunden, wenn er Termine (VEVENT) führt; eine gleichnamige Erinnerungsliste zählt nicht.
  - Ganztag n = 1 als `TRIGGER:-PT15H` (gleichwertig zu `-P0DT15H`); n = 0 klingelt an den zwei Umstelltagen um 10 bzw. 8 Uhr
    (hingenommen). Termin mit Uhrzeit: Alarm 9:00 Ortszeit am Erinnerungstag als genaue Stunden (`-PT41H30M`), liegt der nicht
    vor Beginn → 1 h vorher. Ganztag zusätzlich `TRANSP:TRANSPARENT`.
  - Weiterleitungen folgt der Client selbst (`AllowAutoRedirect = false`, höchstens 3); Zugangsdaten gehen nur per https an den
    Root-Host oder Geschwister derselben Domain (`*.icloud.com`), auch für Adressen aus Antworten. XML ohne DTD.
  - Registrierung `Inf/Calendar/CalendarRegistration.AddCalendar` (Singleton, beide Hosts), eine Zeile in `AddInfrastructure`.
    `NoMorePaper:TimeZone` (Werk `Europe/Berlin`) steht vorerst als `CalDavSettings.TimeZoneKey`; die Zone wird erst beim
    Schreiben gesucht (⚠️ `Dockerfile.server` ist Alpine, dort fehlen evtl. Zeitzonendaten – Server schreibt keine Termine).
  - Keine Metriken in P2a (P2b: `nomorepaper.calendar.writes`/`failed`). Logs 3052–3065.

## Spur C – API-Token + Home Assistant (`feat/m05-c-ha`, nach Merge A1+A2)

**Exklusiv:** `App/Integration/*`, `Inf/Integration/*`, `Srv/Integration/*`, `WC/Accounts/ApiTokensCard.razor`, `api-tokens.css`,
`Pages/Account.razor`, `custom_components/nomorepaper/*`, `hacs.json`, `ha-integration/*`, `.github/workflows/ci.yml`, Tests `*/Integration/*`.

| Paket | Modell / Effort | Dateien und Inhalt | Tests |
|---|---|---|---|
| **P3a** Token + `/api/v1` | **Opus** / `high` | `App/Integration/IApiTokenStore.cs`, `CreateApiToken.cs` (`ISecretGenerator`, `SecretHash`), `ListApiTokens.cs`, `RevokeApiToken.cs`, `ResolveApiToken.cs` (Hash → Konto, Konto existiert, `last_used_at` stündlich), `GetIntegrationSummary.cs`, `ListIntegrationDeadlines.cs` (Regel `DeadlineEligibility`, `include_private`, Titel `DeadlineTitle`, Link `IAppLinks`, 60 Tage), Logs 5950–5960; `Inf/Integration/EfApiTokenStore.cs`, `EfIntegrationQueries.cs` (`TrashSql`); `Srv/Integration/ApiTokenAuthenticationHandler.cs` (Schema `ApiToken`, nur `Bearer nmp_…`, Fehlversuch → Zähler, kein Token im Log), `ApiTokenRegistration.cs` (Schema + Richtlinie `ApiRead`; Standardrichtlinie bleibt Cookie), `IntegrationEndpointsV1.cs` (`GET /api/v1/summary`, `GET /api/v1/deadlines`), `ApiTokenEndpoints.cs` (Cookie: `GET/POST /api/account/api-tokens`, `DELETE …/{id}`), `IntegrationLog.cs` (1900–1912); `ServerComposition.cs`, `Srv/Program.cs` (eigene Gruppe `/api/v1`), Hotspots App/Inf | ST: Token an `/api/documents` → 401, Cookie an `/api/v1` → 401, widerrufen → 401, fremdes Konto entfernt → 401, private nur mit Schalter, Papierkorb unsichtbar; AT |
| **P3b** Karte Zugriffsschlüssel | **Sonnet** / `medium` | `WC/Accounts/ApiTokensCard.razor` (Liste, „Neuer Schlüssel“ mit Name + Schalter „auch meine privaten Fristen“, einmalige Anzeige in `NoticeBox` mit Feld `readonly` + „Kopieren“ (Clipboard-API, Ansage), „Widerrufen“ mit `ConfirmBox`), `Pages/Account.razor` (eine Zeile), `api-tokens.css`, Logs 4250–4256 | UI `ApiTokensCardTests` + axe DE/EN |
| **P3c** HA-Integration | **Sonnet** / `medium` | `custom_components/nomorepaper/`: `manifest.json` (`config_flow`, `iot_class: local_polling`, Version), `__init__.py`, `const.py`, `api.py` (aiohttp, `Authorization: Bearer`, Fehlerklassen), `config_flow.py` (URL + Token, prüft `/api/v1/summary`; Reauth bei 401), `coordinator.py` (`DataUpdateCoordinator`, 5 min), `sensor.py` (zu prüfen, neue Dokumente 7 Tage, offene Fristen, überfällige Fristen, nächste Frist als Datum, „Erinnerungen heute“ mit Liste im Attribut), `calendar.py` (Kalender „NoMorePaper Fristen“ aus `DeadlineV1Dto`), `strings.json`, `translations/de.json`, `en.json`; `hacs.json`; `ha-integration/blueprints/automation/nomorepaper/fristen_erinnerung.yaml` (Uhrzeit + Benachrichtigungsdienst wählbar, Text = Titel), `ha-integration/tests/*` (pytest-homeassistant-custom-component, Apache-2.0), `ha-integration/requirements_test.txt`, `ha-integration/README.md` (Deutsch: Installation über HACS benutzerdefiniertes Repository, Tailscale, Token); `ci.yml` Job `ha-integration` (Python, ruff, pytest, `home-assistant/actions/hassfest`, `hacs/action`) | pytest: Einrichtung ok/401/nicht erreichbar, Reauth, Sensoren, Kalender, keine Daten in Logs; CI grün |

- **Akzeptanz:** ST/AT/UI grün, CI-Job grün; Abnahme P5 auf dem HA des Nutzers. **Review:** Opus nach P3a (Sicherheit) und nach P3c.
- **P3a umgesetzt (2026-12-02, `feat/m05-c-ha`), Abweichungen – gelten für P3b/P3c und P4:**
  - Token-Zufall aus eigenem Port `IApiTokenGenerator`/`RandomApiTokenGenerator` (52 Zeichen Base32 = 260 Bit), nicht
    `ISecretGenerator` (Accounts nicht exklusiv); Form und Hash in `ApiTokenSecret` (rein), Grenzen in `ApiTokenRules`.
  - „60 Tage“: gelistet wird, wessen **Erinnerungstag** ≤ heute + 60 liegt (deckt alle Fälligkeiten der nächsten 60 Tage);
    überfällige bleiben, bis jemand abhakt. `summary` zählt offene/überfällige Fristen **ohne** Übernahme-Regel (wie die Liste, F2).
  - „Heute“ = lokaler Tag des Servers, bis `NoMorePaper:TimeZone` existiert (P1d/P2b).
  - `ToReview` wiederholt die Regel aus `EfDocumentFieldsStore.ReviewFor` (dort nicht exklusiv) – in P4/Gesamt-Review zusammenführen.
  - Token-Principal trägt eigene Claims (`nmp:api-account`), nicht `NameIdentifier`: `ICurrentAccount` hält einen Token nie für ein angemeldetes Konto.
  - `POST /api/account/api-tokens` → 200 + `Cache-Control: no-store`; 400/409 als Validierungsproblem auf `name` (`invalid`/`limit`).
    v1-Antworten `Cache-Control: private, no-store`; 401 mit `WWW-Authenticate: Bearer` (bei abgelehntem Token `error="invalid_token"`).
  - Program.cs: eine Zeile `app.MapApiTokens(api)` (Verwaltung in `/api`, v1 als eigene Gruppe).
  - Telemetrie: Server 1900–1902, Application 5950–5956 (+ vorhandenes 5113 „Konto entfernt“), Zähler
    `nomorepaper.api_tokens.rejected` (Tag `nomorepaper.api_tokens.reason`: `missing`/`other-scheme`/`malformed`/`unknown`).

---

## Paket P4 – Doku, Katalog, Häkchen · Modell: **Sonnet** · Effort: `medium`

Nach allen Merges, mit Code-Abgleich (Lehre M4b P5). `docs/kb/fristen.md` (neu: Modell, Stufe, Vorfilter, Prüfungen, Regel,
Kalender, Token, HA), `telemetrie.md` (Blöcke oben, Zeilen aus allen `*Log.cs`, Activities, Messwerte), `verarbeitung.md` (Stufe
`Deadlines`), `erkennung.md` (Messwerte Testsatz), `oberflaeche.md`, `architektur.md` (Datenfluss 5., `/api/v1`), `glossar.md`
(Übernahme, Vorlauf, API-Token), `betrieb.md` (`NoMorePaper:PublicUrl`, `TimeZone`, HA im Tailnet), Stitch-README, Häkchen im Plan.

## Paket P5 – Review und Abnahme · Modell: **Opus** · Effort: `high` (steuernde Sitzung)

- Spur-Reviews (oben) + Gesamt-Review §8 bis ohne Befund; Nahtstellen prüfen: Stufenfolge × Bearbeiten/Übergabe/Papierkorb,
  Regel in B und C gleich, Privat-Werden entfernt Termine und HA-Fristen, Token öffnet nichts außer v1.
- Abnahme UI-Prozess Schritt 8 (Playwright-Bilder 1440/375 px in `TestResults/abnahme-m5/`, Zoom 200/400 %, Tastaturweg);
  NVDA, iPhone-Kalender und HA durch den Nutzer. Merge nach `develop` nur mit Freigabe (§8.5).

## Risiken (Detail)

- `IJobQueue` (174 Z.) nicht erweitern → eigenes `IDeadlineQueue`; `JobQueue.Recognition.cs` (142 Z.) wächst um ~40.
- Testsatz und Prompt bestimmen die Qualität: erst P1a/P1b mit `FakeOllamaHandler`, dann Live-Messung; Prompt-Änderungen nur
  mit erneuter Messung. Wird das Ziel verfehlt → Eskalation an die steuernde Sitzung (nicht Schwellen senken).
- Ganztags-Alarm auf iOS und ETag-Verhalten von iCloud ⚠️ erst im Live-Test sichtbar → P2a mit Live-Test vor P2b abschließen.
- HACS-/hassfest-Prüfung braucht Versionen und Lizenzdatei im Wurzelverzeichnis (MIT vorhanden); Release-Tag für HACS erst in M7.

### Rückblick (nach Abschluss)
| Paket | geplante Stufe | passend? | Anmerkung |
|---|---|---|---|
