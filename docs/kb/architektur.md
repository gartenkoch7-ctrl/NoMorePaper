# Architektur

Regeln: [AGENTS.md §2.2](../../AGENTS.md), Entscheidung: [ADR-0001](../adr/0001-stack-dotnet-blazor-postgres.md).

## Projekte

| Projekt | Rolle | Kennt |
|---|---|---|
| `NoMorePaper.Domain` | Reine Logik: Dokument, Felder, Tags, Fristen, Duplikat-Regeln | – |
| `NoMorePaper.Application` | Anwendungsfälle, Interfaces für Speicher, OCR, LLM, Eingänge | Domain |
| `NoMorePaper.Infrastructure` | EF Core/Postgres, Dateiablage, OCR, Ollama, IMAP, iCloud, Ordner | Application |
| `NoMorePaper.Contracts` | DTOs der API | – |
| `NoMorePaper.Server` | ASP.NET Core API, Anmeldung, liefert Web.Client aus; Composition Root | Infrastructure, Contracts |
| `NoMorePaper.Worker` | Verarbeitung und Abholen; Composition Root | Infrastructure |
| `NoMorePaper.Web.Client` | Blazor WASM + MudBlazor, PWA | Contracts |
| `custom_components/nomorepaper/` (+ `ha-integration/`) | Home-Assistant-Integration (Python, HACS im Wurzelverzeichnis; Tests, Blueprint, README unter `ha-integration/`), spricht nur `/api/v1` | – |

## Laufzeit (Docker Compose)

```
Handy/PC ──Tailscale──► server ──► postgres ◄── worker ──► ollama
                           │                      │
                           └──── /data (Volume) ──┘   worker holt ab: SMB-Ordner, IMAP, iCloud
```

## Datenfluss eines Dokuments
1. **Eingang** (Upload, Kamera, Ordner, IMAP, iCloud) → Original in `/data/inbox`, Job in
   Postgres-Warteschlange.
2. **Worker:** Prüfsumme → Duplikat? → OCR → PDF/A → LLM-Zuordnung (Felder, Tags) → Stufe `Deadlines` (Vorfilter, LLM, Prüfungen, Fristen; [fristen.md](fristen.md)).
3. **Ablage:** Original + PDF/A in lesbarer Ordnerstruktur unter `/data/archive`, Metadaten und
   Volltext in Postgres.
4. **Nutzer** prüft/korrigiert in der Web-App; Fristen erscheinen auf der Seite „Fristen“, auf der Startseite, im Viewer und – über `/api/v1` mit API-Token – in HA.
5. **Kalender:** Der Worker (`CalendarSyncService`, alle 5 min, täglich mit Versionsvergleich) schreibt die Fristen, die `DeadlineEligibility` zulässt (je Konto: bestätigt bzw. automatisch übernommen), per CalDAV
   in den iCloud-Kalender des Kontos und merkt sich die Termin-UID (ADR-0012).

## Anwendungsfälle und Ports (seit M2)
- **Application** enthält die Anwendungsfälle als Klassen mit einer Methode: `ReceiveDocument`,
  `ListDocuments`, `GetDocument`, `OpenDocumentFile`, `SearchDocuments` (Server) und
  `ProcessNextDocument` (Worker). Sie arbeiten nur über Ports aus Application: `IDocumentRepository`,
  `IDocumentStorage`, `ISearchIndex`, `IJobQueue`, `IOcrEngine`, `IWorkingFolder`; für Betrieb
  `IHeartbeatStore`, `ISchemaMigrator`, `IDatabaseProbe`.
- **Infrastructure** setzt die Ports um (`EfDocumentRepository`, `FileSystemDocumentStorage`,
  `PostgresSearchIndex`, `JobQueue`, `OcrMyPdfEngine`, …); `IWorkingFolder` setzt der Worker selbst um.
- **Registrierung:** `AddInfrastructure` (Ports), `AddApplication` (Anwendungsfälle des Servers),
  `AddDocumentProcessing` (`ProcessNextDocument`, nur Worker, braucht OCR und Arbeitsordner).
- Server und Worker nennen Infrastructure-Typen nur in `Composition/` (Architekturtest). Grenzen
  wie Seitengröße 1–100, Suchlimit 1–50 und Anfrage ≤ 200 Zeichen setzen die Anwendungsfälle.

## Dokumentablage und Schema (M1)
- **Ablage** (`IDocumentStorage`, umgesetzt von `FileSystemDocumentStorage`): Wurzel aus
  `NoMorePaper:DataPath` (Werk `/data`). Eingang `inbox/<id>/original.<ext>`, Archiv
  `archive/<jjjj>/<mm>/<id>/original.<ext>` und `archive.pdf`. Jahr und Monat stammen aus dem
  Zeitstempel der Guid-v7-Id (UTC), die Endung nur aus der bereinigten Endung des Eingangsnamens
  (`[a-z0-9]{1,10}`, sonst `bin`) – Nutzer-Dateinamen landen nie im Pfad.
- **Atomar:** Schreiben in `.<guid>.tmp` im Zielordner, `fsync`, dann Umbenennen. Ein Abbruch
  hinterlässt keine halbe Datei. Das Original wandert per `ArchiveOriginalAsync` (Umbenennen,
  wiederholbar) vom Eingang ins Archiv.
- **Dauerhaft:** Unter Linux überlebt ein umbenannter Eintrag einen Stromausfall erst, wenn auch
  der Ordner geflusht ist. `IDirectorySync` ruft nach jedem Umbenennen `fsync` auf Zielordner und
  dessen Elternordner auf (`LibcDirectorySync`, unter glibc und musl/Alpine geprüft); unter Windows
  wählt `AddInfrastructure` `NoDirectorySync`, das nichts tut.
- **Annahme:** `ReceiveDocument` committet mit `CancellationToken.None` – ein abgebrochener Upload
  darf einen schon laufenden Commit nicht abbrechen. Nach einem Fehler beim Commit wird die
  Eingangsdatei nur gelöscht, wenn sicher keine Zeile in `documents` existiert (Ereignisse 3203/3204).
- **Windows-Eigenheit:** Eine Datei, die gerade gelesen wird, lässt sich unter Windows nicht
  ersetzen (auch nicht mit `FileShare.Delete`); unter Linux schon. Produktion läuft auf Linux.
- **Tabellen:** `documents` (`id`, `title`, `received_at`, `state`, `content_text`,
  `failure_reason`, generiert `search_vector`), `document_files` (Schlüssel `document_id` + `kind`),
  `processing_jobs` (Schlüssel `document_id`, `attempt`, `next_attempt_at`, `locked_until`,
  `last_error`). Zustände und Dateiarten stehen als Text (`Queued`, `Original`, …) in der Tabelle.
- **Suche:** `search_vector` = Titel deutsch (Gewicht A) + Text deutsch + Text englisch, GIN-Index;
  `pg_trgm` mit GIN-Trigramm-Index auf `content_text` für OCR-Fehler. Der Rückfall filtert mit
  `q <% content_text` (nutzt den Index, `word_similarity(...) > x` nicht) und setzt die Schwelle
  per `SET LOCAL pg_trgm.word_similarity_threshold = 0.4` in einer eigenen Transaktion.

## Schutz der API ohne Anmeldung (M1)
M1 hat keine Anmeldung; der Server ist nur über `127.0.0.1` (und später Tailscale) erreichbar.
Damit keine fremde Webseite im Browser des Nutzers die API benutzt:
- **Hostnamen:** `AllowedHosts` (Werk in `appsettings.json`: `localhost;127.0.0.1`) – andere
  `Host`-Header bekommen 400. Das stoppt DNS-Rebinding. Für den Zugriff über einen weiteren Namen
  (z. B. Tailscale) die Umgebungsvariable `AllowedHosts` setzen, z. B.
  `AllowedHosts=localhost;127.0.0.1;nomorepaper.<tailnet>.ts.net`.
- **Ändernde Anfragen** (alles außer GET/HEAD unter `/api`, `CrossSiteRequestGuard`): erlaubt nur
  mit `Sec-Fetch-Site: same-origin` oder – ohne diesen Header – mit `X-NoMorePaper-Request: 1`;
  sonst 403 ProblemDetails. Fremde Seiten können den eigenen Header nicht ohne CORS-Preflight
  setzen, und CORS ist nicht freigegeben. Web.Client sendet den Header immer; Skripte und später
  die HA-Integration müssen ihn senden.

## Darstellung im Client
Web.Client rendert PDFs im Browser, ein WebGL-Shader invertiert intelligent (ADR-0011). Server
und Speicher kennen nur Originale bzw. PDF/A – die Darstellung ist reine Client-Sache.

## Ordnerstruktur im Code
Nach **Feature**, nicht nach Typart: `Ingestion/Imap/`, `Ingestion/ICloud/`, `Recognition/`,
`Search/`, `Deadlines/`, `Calendar/`, `Contracts/`, `PageEditing/`, `Trash/`, `Viewer/`, `Backup/`.

## Versionen und Papierkorb
Ein Dokument hat eine oder mehrere **Dateiversionen** (Original, bearbeitete PDF/A). Suche und OCR
gelten für die aktuelle Version. Entfernte Versionen kommen in den Papierkorb, ein täglicher Job im
Worker löscht sie nach 30 Tagen endgültig (ADR-0013).

## Verträge
Ein **Vertrag** verweist auf viele Dokumente. Kündigungsfristen und Kosten berechnet die Domain;
die Kündigungsfrist wird als normale Frist angelegt und läuft so in Kalender und HA (ADR-0014).

M6 (ADR-0029), Stand Schritt 0:
- **Ordner:** Domain `Contracts/` (`UtilityContract`, `ContractTerm`, `NoticePeriod`, `CancellationWindow`) und
  `Supply/` (`Commodity`, `Unit`, `Meter`, `Reading`, `ReadingPriority`, `Tariff`, `TariffPrices`, `PriceComponent`,
  `BillingPeriod`), Analysen rein in `Supply/Analysis/` (`PriceTrend`, `PrepaymentCheck`, `DailyUsageSeries`,
  `HighUsageDetector`, `ReadingConflict`). Infrastructure `Contracts/`, `Supply/`, `Accounts/` (Anschrift);
  DTOs in `Contracts/Contracts/` und `Contracts/Supply/`, `/api/v1`-DTO `ReadingV1Dto`. CHECK24 (Spur F) als eigener
  Feature-Ordner `Check24/` in Application (rein), Contracts (`PriceComparison*Dto`), Server und Web.Client
  ([check24.md](check24.md)).
- **Tabellen (Migration `Contracts`):** `contracts` (Besitzer ohne Fremdschlüssel wie `documents`), `contract_documents`
  (Schlüssel ist die Dokument-Id: ein Dokument gehört zu höchstens einem Vertrag), `meters` (eindeutig je Vertrag),
  `readings` (eindeutig je Zähler und Tag), `tariffs` (eindeutig je Vertrag und erstem Tag), `contract_price_alerts`, `account_postal_addresses` (eine Zeile
  je Konto, Absender- und Lieferstellen-Anschrift gemeinsam verschlüsselt, Zweck `SecretPurposes.PostalAddress`,
  ADR-0015) und `api_tokens.scope` (Werk `Read`). `meters.commodity` wiederholt die unveränderliche Sparte des
  Vertrags, damit der Zähler seinen Umrechnungsfaktor selbst prüft.
- **Token-Bereich:** Die Prüfung des Bereichs (`WriteReadings` darf nur `POST /api/v1/readings`, nichts lesen;
  `Read` nicht schreiben) kommt mit Spur C in die Token-Auflösung; bis dahin gibt es nur `Read`-Tokens.
- **Löschen:** Ein Vertrag nimmt Zähler, Stände, Tarife, Zuordnungen und Preisalarme mit. Wird ein Dokument endgültig
  gelöscht, verschwindet nur seine Zuordnung; Stände, Tarife und Alarme bleiben, ihr Dokumentverweis wird leer.
- Vertragsdokumente und Preisalarme sind reine Infrastructure-Zeilen; Regeln dazu kommen mit den Spuren. Preisalarme
  haben keinen eindeutigen Schlüssel: Die Stufe `Contracts` (Spur B) läuft nach jeder Bearbeitung erneut und muss einen
  Alarm desselben Vertrags, Stichtags und Dokuments ersetzen statt verdoppeln (vgl. M5, doppelte Fristen).
- `Reading.Replace` nimmt das Ergebnis „Widerspruch“ von `ReadingConflict.Decide` mit, damit die Markierung „zu prüfen“
  beim Ersetzen nicht verloren geht.

## Fristen, Kalender und Integrations-API (M5)
Ausführlich: [fristen.md](fristen.md), Entscheidung [ADR-0028](../adr/0028-fristen-kalender-integrations-api.md).
- **Ordner:** `Deadlines/`, `Calendar/`, `Integration/` je in Domain (nur `Deadlines/`), Application, Infrastructure, Server
  (und `Calendar/`, `Deadlines/` in Worker und Web.Client). Die eine Regel für Kalender und HA (`DeadlineEligibility`) liegt in
  der Domain.
- **Ports (Application):** `IDeadlineAssessor` (LLM), `IDeadlineQueue` (Stufe; `JobQueue` setzt ihn zusätzlich zu `IJobQueue`
  um), `IDeadlineStore`, `ICalendarClient`, `ICalendarStore`, `IApiTokenStore`, `IIntegrationQueries`, `IAppLinks`
  (Link aus `NoMorePaper:PublicUrl`). `IJobQueue` selbst wurde nicht erweitert.
- **Worker-Dienste:** `DeadlineBacklogStartup` (einmal je Start), `CalendarSyncService` (`BackgroundService`, alle 5 min,
  eigener Scope je Lauf, ein Fehler beendet den Host nie). Der Server schreibt nie in den Kalender, er verbindet und trennt nur.
- **Zwei Authentifizierungsschemata:** Standard ist das Cookie (`/api`). Die Gruppe **`/api/v1`** liegt daneben, ist nur durch das
  Schema `ApiToken` (Richtlinie `ApiRead`, `Authorization: Bearer nmp_…`) erreichbar und sperrt das Cookie aus. Ein Token
  öffnet nichts außerhalb von `/api/v1`. Die Token-Verwaltung liegt hinter dem Cookie. `/api/v1` ist nur lesend und nur additiv
  versioniert; die DTOs liegen in `Contracts/Integration/V1`.
- **Nebenläufigkeit:** Ändert jemand eine Frist oder schließt die Stufe ab, sperrt beides zuerst das **Dokument** (dieselbe
  Reihenfolge wie bei der Erkennung), dann den Auftrag bzw. liest die Frist. So wird eine Bestätigung nie von einer
  gleichzeitig fertigen Erkennung überschrieben.
- `calendar_events` hat bewusst keinen Fremdschlüssel auf die Frist, damit ein Termin auch nach dem Löschen der Frist aus dem
  Kalender entfernt werden kann.
