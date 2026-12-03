# Telemetrie

Regeln: [AGENTS.md §2.3](../../AGENTS.md) (jedes Feature bringt seine Telemetrie mit, keine Inhalte
des Nutzers) und §2.4 (nichts verlässt das eigene Netz). Geprüft durch
`tests/NoMorePaper.Architecture.Tests/TelemetryConventionTests.cs`.

## Grundsätze
- **Logs nur über `[LoggerMessage]`**: je Feature eine `internal static partial class <Feature>Log`
  im Feature-Ordner. Direkte Aufrufe wie `logger.LogInformation(…)` verhindert schon der Build
  (CA1848), `Console`/`Debug`/`Trace`-Ausgaben der Architekturtest.
- **Keine Nutzerinhalte**: keine Dokumentinhalte, Namen, Titel, Betreffzeilen, Mailadressen,
  vollen Pfade oder Zugangsdaten in Log-Platzhaltern oder Activity-Tags. Erlaubt sind Zahlen,
  Dauern, Zustände und technische Kennungen. Der Architekturtest weist Platzhalter mit
  verdächtigen Namen (`Path`, `File`, `Name`, `Title`, `Content`, `Mail`, `User`, `Token`, …) ab.
- **Je Projekt eine `ActivitySource` und ein `Meter`**, beide mit dem Projektnamen
  (`NoMorePaper.Server`, `NoMorePaper.Worker`, `NoMorePaper.Application`, `NoMorePaper.Infrastructure`), definiert in
  `<Projekt>/Telemetry/<Projekt>Telemetry.cs`.
- **Export nur auf Wunsch**: Ohne `OTEL_EXPORTER_OTLP_ENDPOINT` wird OpenTelemetry gar nicht
  registriert – es gibt keinen Export und keine Kosten. Ist die Variable gesetzt, gehen Traces,
  Metriken und Logs per OTLP an diesen Collector; er muss im eigenen Netz stehen.
- Aufrufe von `/health` erzeugen im Server keine Traces (Filter in der ASP.NET-Core-Instrumentierung),
  ebenso Pfade mit Einladungs- oder Rücksetz-Token (`/einladung/…`, `/passwort/…`, `/api/invitations/…`,
  `/api/password-reset/…`), damit kein Token als `url.path` beim Collector landet.
- **Konten:** Logs nennen nur Konto-Ids – nie Benutzernamen, Anzeigenamen, Passwörter, Cookies, Tokens oder
  Notfall-Codes. Tokens und Notfall-Codes werden nur als SHA-256 gespeichert.

## Namen
Activities und Messinstrumente heißen `nomorepaper.<feature>.<vorgang>`: nur Kleinbuchstaben,
Ziffern und `_`, mindestens drei Teile, z. B. `nomorepaper.worker.heartbeat`.

## EventId-Bereiche

| Projekt | Bereich |
|---|---|
| `NoMorePaper.Server` | 1000–1999 |
| `NoMorePaper.Worker` | 2000–2999 |
| `NoMorePaper.Infrastructure` | 3000–3999 |
| `NoMorePaper.Web.Client` | 4000–4999 |
| `NoMorePaper.Application` | 5000–5999, 6000–6999 (seit M6) |

Innerhalb eines Bereichs bekommt jedes Feature einen eigenen Hunderterblock (z. B. Server-Start
1000–1099). EventIds sind solutionweit eindeutig. Ausnahme seit M2 (Schritt 0): Verarbeitung (2101–2111)
und Annahme (3200–3204) sind nach Application umgezogen und haben ihre Nummern behalten; neue
Ereignisse der Verarbeitung bekommen Application 5000–5099 (seit M4b).

Blöcke der Eingänge (M4, [Detailplan](../plan/features/m4-eingaenge-detail.md)): Server 1400–1499
(Einstellungen, Eingangsstatus, Besitzer prüfen, Einrichtung), 1500–1599 (Seiten-Upload); Worker 2300–2399
(`InputScheduler`); Infrastructure 3600–3699 (Scanner-Ordner), 3700–3799 (IMAP), 3800–3899 (iCloud),
3900–3949 (PDF, Geheimnisse, LLM-Zugang); Web.Client 4600–4699 (Kamera), 4700–4799 (Eingänge, davon
4790–4799 die API-Clients); Application 5300–5399 (neue Ereignisse der Annahme), 5400–5499 (Mail-Prüfung).
Die Annahme behält 3200/3201 und nennt dort die Quelle.

Blöcke M4b ([Detailplan](../plan/features/m4b-scan-bearbeitung-detail.md)), belegt:
- Server 1600–1649 (Bearbeiten, `EditingLog`), 1650–1669 (Trennvorschlag annehmen/verwerfen, `SplitSuggestionLog`),
  1700–1749 (Papierkorb, `TrashLog`).
- Worker 2400–2499 (Stufe `Edit`, `EditingLog`), 2500–2599 (Aufräumdienst, `TrashPurgerLog`), 2600–2699 (Stufe
  `Separation`; eigene Ereignisse laufen über Application, Nummern 5700er).
- Infrastructure 3950–3969 (Seitenwerkzeuge: qpdf, Seitenanalyse; `EditingLog`), 3970–3989 (Papierkorb-Ablage
  `TrashStorageLog`, Bearbeitungsseiten, Auftragsübernahme 3976–3977 `QueueLog`, Veröffentlichung 3978 `StagingLog`),
  3990–3999 (LLM-Prüfung der Trennung, `SeparationAssessorLog`).
- Web.Client 4300–4349 (Seiten bearbeiten, `PageEditorLog`), 4350–4379 (Fassungen, `VersionsLog`), 4800–4849
  (Papierkorb, `TrashLog`), 4900–4919 (Trennvorschlag, `SplitSuggestionLog`).
- Application 5000–5099 (Verarbeitung, 5000 `StageRunnerMissing`), 5500–5599 (Bearbeitung, `EditingLog`),
  5600–5699 (Papierkorb, `TrashLog`), 5700–5799 (Stapel-Trennung, `SeparationLog`). 5255 ist entfallen und bleibt reserviert.

Block der Startseite (M4u Spur E): Web.Client 4950–4999 (Startseite).

Blöcke M5 ([Detailplan](../plan/features/m5-fristen-kalender-ha-detail.md)), reserviert in Schritt 0:
- Server 1800–1849 (Fristen, `DeadlinesLog`), 1850–1879 (Kalender, `CalendarLog`), 1900–1949 (Token und `/api/v1`,
  `IntegrationLog`).
- Worker 2700–2749 (Kalender-Abgleich, `CalendarSyncLog`), 2750–2769 (Fristen-Bestand, `DeadlineBacklogLog`).
- Infrastructure 3050–3099 (3051 App-Adresse `LinksLog`; CalDAV `CalDavLog` ab 3052), 3450–3469 (LLM-Prüfung der Fristen,
  `DeadlineAssessorLog`).
- Web.Client 4050–4099 (Fristen, Start, Viewer), 4150–4179 (Kalender-Abschnitt), 4250–4279 (Zugriffsschlüssel).
- Application 5800–5829 (Stufe `Deadlines`, `DeadlineStageLog`), 5830–5869 (Fristen, `DeadlineLog`), 5900–5949 (Kalender),
  5950–5979 (Token).

Blöcke M6 ([Detailplan](../plan/features/m6-vertraege-kosten-detail.md)), reserviert in Schritt 0. Application hatte
keinen freien Hunderterblock mehr und bekommt darum 6000–6999 dazu (Architekturtest `TelemetryConventionTests`):
- Server 1750–1799 (Verträge, Kündigung, CHECK24-Übergabe, `ContractsLog`), 1950–1999 (Messungen und
  `POST /api/v1/readings`, `ReadingsLog`).
- Worker 2800–2849 (HA-Abholer, `HaReadingPollerLog`), 2850–2869 (Verträge-Bestand).
- Infrastructure 3470–3489 (LLM-Prüfung der Verträge, `ContractAssessorLog`), 3490–3499 (Abruf bei Home Assistant, `ReadingHaLog`; der Vorschlag aus dem Zählerfoto loggt in Application 6210).
- Web.Client 4850–4899 (Verträge, Kündigung, CHECK24-Dialog), 4450–4499 (Messungen, Zählerfoto), 4550–4599
  (Verlauf, Diagramm).
- Application 6000–6099 (Stufe `Contracts`, `ContractsStageLog`), 6100–6199 (Verträge), 6200–6299 (Messungen,
  `ReadingIngest*`), 6300–6399 (Verlauf, Hinweise), 6400–6499 (Kündigung).
- Belegt durch Spur F (CHECK24): Server 1790–1799 (`Check24Log`), Web.Client 4890–4899 (`Check24Log`, darin
  `Check24Handoff*`). Die CHECK24-Logik in Application ist rein (`Check24LinkBuilder`) und loggt nicht; darum liegen die
  ursprünglich in 6400–6499 geplanten `Check24Handoff*` im Web.Client, 6400–6499 bleibt der Kündigung.
- Belegt durch Spur G (Hinweise): Server 1760–1763 (`AlertsLog`, aus dem Vertragsblock 1750–1799), Web.Client 4880–4884 (`AlertsClientLog`, aus dem Vertragsblock 4850–4899), Application 6310–6313 (`AlertsLog`).
- Belegt durch Spur D (Verlauf): Server 1780–1789 (`HistoryLog`, aus dem Vertragsblock 1750–1799), Web.Client 4550–4559 (`HistoryClientLog`), Application 6300–6309 (`HistoryLog`).

## Katalog

### Log-Ereignisse

| EventId | Level | Klasse | Bedeutung |
|---|---|---|---|
| 1000 | Information | `Server/Startup/StartupLog` | Start-Aufgaben (Migration) fertig, Dauer in ms |
| 1001 | Critical | `Server/Startup/StartupLog` | Start-Aufgaben fehlgeschlagen, der Host beendet sich |
| 1100 | Information | `Server/Documents/DocumentsLog` | Upload angenommen: Dokument-Id, Größe, Medientyp (ohne Dateinamen) |
| 1101 | Warning | `Server/Documents/DocumentsLog` | Upload abgelehnt: Grund (`too-large`, `empty`, `type-not-allowed`, `not-multipart`, `malformed`, `duplicate`) und Größe |
| 1102 | Debug | `Server/Documents/DocumentsLog` | Erkannter Text eines Dokuments ausgeliefert: Dokument-Id und Zeichenzahl (nie der Text) |
| 1200 | Warning | `Server/Security/SecurityLog` | Ändernde API-Anfrage abgelehnt, mögliche fremde Seite: `Sec-Fetch-Site` als festes Wort (`cross-site`, `same-site`, `none`, `absent`, `other`) |
| 1300 | Information | `Server/Accounts/AccountsLog` | Konto angemeldet (Anmeldung, Einrichtung, Einladung angenommen, Passwort geändert): nur Konto-Id |
| 1301 | Warning | `Server/Accounts/AccountsLog` | Anmeldung fehlgeschlagen, falsches Passwort: Konto-Id |
| 1302 | Warning | `Server/Accounts/AccountsLog` | Anmeldung fehlgeschlagen, unbekanntes Konto (ohne Benutzername) |
| 1303 | Warning | `Server/Accounts/AccountsLog` | Anmeldung abgelehnt, Konto gesperrt: Konto-Id, Restsperre in s (`Retry-After`) |
| 1304 | Information | `Server/Accounts/AccountsLog` | Konto abgemeldet: Konto-Id |
| 1305 | Information | `Server/Accounts/AccountsLog` | Sitzung beendet, weil das Konto entfernt oder sein Security-Stamp erneuert wurde: Konto-Id |
| 1306 | Warning | `Server/Accounts/AccountsLog` | Passwortänderung abgelehnt, weil das Konto gesperrt ist (423): Konto-Id, `Retry-After` in Sekunden |
| 1400 | Information | `Server/Inputs/MailSettingsLog` | Postfach eingerichtet (`PUT /api/inputs/mail`): Konto-Id, Verschlüsselung (`Ssl`, `StartTls`), ob ein neues Passwort kam – nie Host, Benutzer, authserv-id oder Passwort |
| 1401 | Warning | `Server/Inputs/MailSettingsLog` | Postfach-Einrichtung abgelehnt: Konto-Id, Grund (`invalid`, `unencrypted`, `password-missing` – auch bei geändertem Server/Benutzer ohne neues Passwort –, `not-administrator`) |
| 1402 | Information | `Server/Inputs/MailSettingsLog` | Verbindung getestet (`POST /api/inputs/mail/test`): Konto-Id, Ergebnis (`Ok`, `SignInFailed`, `Unreachable`) |
| 1410 | Information | `Server/Inputs/InputsLog` | Einstellungen gespeichert (`PUT /api/account/preferences`): Konto-Id, Anzahl Absender-Adressen – nie die Adressen |
| 1411 | Warning | `Server/Inputs/InputsLog` | Einstellungen abgelehnt: Konto-Id, Grund (`empty`, `invalid`, `sender-taken`) |
| 1420 | Information | `Server/Inputs/InputsLog` | Besitzer-Prüfung beantwortet: Vorgang (`confirm`, `hand-over`), Dokument-Id, Ergebnis (`Changed`, `NotFound`, `Forbidden`, `Invalid`, `Conflict`, `AccountGone`) |
| 1421 | Warning | `Server/Inputs/InputsLog` | Weitergabe ohne Ziel-Konto abgelehnt (400): Dokument-Id |
| 1500 | Information | `Server/Documents/PageUploadLog` | Kamera-Seiten angenommen (`POST /api/documents/pages`): Dokument-Id, Anzahl Seiten, Größe in Bytes |
| 1501 | Warning | `Server/Documents/PageUploadLog` | Kamera-Seiten abgelehnt: Grund (`too-large`, `not-multipart`, `malformed`, `empty`, `too-many-pages`, `type-not-allowed`, `duplicate`) |
| 1502 | Warning | `Server/Documents/PageUploadLog` | Kamera-Seiten ließen sich nicht zu einem PDF machen (Bild nicht lesbar, 400): Anzahl Seiten, Ausnahmetyp |
| 1600 | Information | `Server/Editing/EditingLog` | Bearbeitungsanfrage angenommen: Aktion, Dokument-Id, Ergebnis |
| 1601 | Warning | `Server/Editing/EditingLog` | Bearbeitungsanfrage abgelehnt: Aktion, Dokument-Id, Grund |
| 1650 | Information | `Server/Editing/SplitSuggestionLog` | Antwort auf den Trennvorschlag: Aktion (annehmen, verwerfen), Dokument-Id, Ergebnis |
| 1700 | Debug | `Server/Trash/TrashLog` | Papierkorb aufgelistet: Anzahl Einträge |
| 1701 | Information | `Server/Trash/TrashLog` | Papierkorb-Anfrage beantwortet: Aktion, Eintrag-Id, Ergebnis |
| 1702 | Information | `Server/Trash/TrashLog` | Papierkorb geleert: Anzahl Einträge endgültig entfernt |
| 1750 | Debug | `Server/Contracts/ContractsLog` | Verträge aufgelistet: Anzahl Verträge, Anzahl Kostenzeilen |
| 1751 | Information | `Server/Contracts/ContractsLog` | Vertragsanfrage beantwortet: Aktion (`create`, `edit`, `confirm`, `end`, `discard`, `link`, `unlink`, `cancellation-deadline`, `confirm-tariff`, `confirm-reading`, `dismiss-price-alert`), Vertrags-Id, Ergebnis |
| 1752 | Debug | `Server/Contracts/ContractsLog` | Vertrag gelesen: Vertrags-Id, gefunden ja/nein |
| 1760 | Debug | `Server/Supply/Alerts/AlertsLog` | Hinweise eines Vertrags beantwortet (`GET /api/contracts/{id}/alerts`): Vertrags-Id, gefunden ja/nein, Anzahl Hinweise |
| 1761 | Debug | `Server/Supply/Alerts/AlertsLog` | Hinweis-Einstellungen beantwortet (`GET`/`PUT /api/alert-settings`): Aktion, Ergebnis |
| 1762 | Debug | `Server/Supply/Alerts/AlertsLog` | Hinweis-Einstellungen abgelehnt (400): Body ist keine vollständige Einstellung |
| 1763 | Debug | `Server/Supply/Alerts/AlertsLog` | Verträge der Integrations-API beantwortet (`GET /api/v1/contracts`): Schlüssel-Id, Anzahl Verträge – nie Anbieter oder Beträge |
| 1770 | Information | `Server/Cancellation/CancellationLog` | Kündigungsanfrage beantwortet (`preview`, `create`): Vertrags-Id, Ergebnis, Anzahl fehlender Pflichtangaben – nie Absender, Anschrift oder Text |
| 1771 | Debug | `Server/Cancellation/CancellationLog` | Kündigungsanfrage abgelehnt (400): Body ist keine vollständige Anfrage |
| 1772 | Debug | `Server/Cancellation/CancellationLog` | Anschriften-Anfrage (`get`, `put`) beantwortet: Ergebnis – nie Inhalte oder PLZ |
| 1780 | Debug | `Server/Supply/History/HistoryLog` | Verlauf beantwortet (`GET /api/history/contracts/{id}`): Vertrags-Id, gefunden ja/nein |
| 1781 | Debug | `Server/Supply/History/HistoryLog` | Verlaufsanfrage abgelehnt (400): Feld (`range`, `view`) ist keine bekannte Wahl |
| 1790 | Debug | `Server/Check24/Check24Log` | CHECK24-Adresse gebaut (`POST /api/check24/link`): Sparte, Ergebnis (`Prefilled`, `Fallback`, `NoComparison`, `Invalid`) – nie Verbrauch, PLZ oder Adresse |
| 1791 | Debug | `Server/Check24/Check24Log` | CHECK24-Anfrage abgelehnt (400): Body ist keine vollständige Anfrage |
| 1800 | Debug | `Server/Deadlines/DeadlinesLog` | Fristen aufgelistet: Umfang (`open`, `with-done`, `upcoming`, `document`), Anzahl Einträge |
| 1801 | Information | `Server/Deadlines/DeadlinesLog` | Fristenanfrage beantwortet: Aktion (`add`, `change`, `confirm`, `dismiss`, `done`, `reopen`), Frist- bzw. Dokument-Id, Ergebnis |
| 1802 | Information | `Server/Deadlines/DeadlinesLog` | Anfrage zu den Fristarten beantwortet: Aktion, Ergebnis |
| 1850 | Debug | `Server/Calendar/CalendarLog` | Kalender verbinden beantwortet: Ergebnis (`Connected`, `InvalidAppleId`, `InvalidPassword`, `AuthRefused`, `Unreachable`, `AccountGone`); nie Apple-ID oder Passwort |
| 1851 | Debug | `Server/Calendar/CalendarLog` | Kalender trennen beantwortet: Ergebnis (`Disconnected`, `NotConnected`, `Unreachable` = 502, `AccountGone`) |
| 1852 | Debug | `Server/Calendar/CalendarLog` | Kalender verbinden abgelehnt: Inhalt der Anfrage leer (`null`); unlesbares JSON lehnt schon das Framework mit 400 ab, ohne dieses Ereignis |
| 1900 | Warning | `Server/Integration/IntegrationLog` | Anfrage an `/api/v1` abgelehnt: Grund (`other-scheme`, `malformed`, `unknown`); nie das Token. Zähler `nomorepaper.api_tokens.rejected` |
| 1901 | Debug | `Server/Integration/IntegrationLog` | Anfrage an `/api/v1` angenommen: Konto-Id und Schlüssel-Id |
| 1902 | Information | `Server/Integration/IntegrationLog` | Anfrage an `/api/v1` ohne `Authorization`-Header abgelehnt (Browser oder vergessene Einstellung, Grund `missing` im Zähler) |
| 1950 | Debug | `Server/Supply/Readings/ReadingsLog` | Messungen eines Vertrags aufgelistet: Vertrags-Id, gefunden ja/nein |
| 1951 | Information | `Server/Supply/Readings/ReadingsLog` | Messung per Cookie-Anmeldung beantwortet: Vertrags-Id, Ausgang (`Added`, `Replaced`, `Kept`, `NeedsConfirmation`, Ablehnungsgrund) |
| 1952 | Information | `Server/Supply/Readings/ReadingsLog` | `POST /api/v1/readings` beantwortet: Schlüssel-Id, Ausgang |
| 1953 | Debug | `Server/Supply/Readings/ReadingsLog` | Anfrage an die HA-Quelle beantwortet: Aktion (`get`, `disconnect`) |
| 1954 | Information | `Server/Supply/Readings/ReadingsLog` | HA-Quelle speichern beantwortet: Ausgang |
| 1955 | Information | `Server/Supply/Readings/ReadingsLog` | Sensorzuordnung beantwortet: Ausgang |
| 1956 | Information | `Server/Supply/Readings/ReadingsLog` | HA-Verbindungstest beantwortet: Status |
| 1957 | Debug | `Server/Supply/Readings/ReadingsLog` | Vorschlag aus dem Zählerfoto beantwortet: Vertrags-Id, Status |
| 2000 | Information | `Worker/Heartbeat/HeartbeatLog` | Heartbeat gestartet, Intervall in s |
| 2001 | Warning | `Worker/Heartbeat/HeartbeatLog` | Heartbeat nicht geschrieben (nur der erste Fehler eines Ausfalls) |
| 2002 | Information | `Worker/Heartbeat/HeartbeatLog` | Heartbeat nach einem Ausfall wieder geschrieben |
| 2100 | Information | `Worker/Processing/ProcessingLog` | Verarbeitung gestartet, Abfrageintervall in s |
| 2101 | Information | `Application/Processing/ProcessingLog` | Dokument-Id wird verarbeitet, Versuch Nr. |
| 2102 | Information | `Application/Processing/ProcessingLog` | Dokument fertig: Dauer in ms, Seiten, Anzahl erkannter Zeichen |
| 2103 | Warning | `Application/Processing/ProcessingLog` | Versuch fehlgeschlagen: technischer Grund (Ausnahmetyp, ggf. Werkzeug + Exit-Code), Zeitpunkt des nächsten Versuchs |
| 2104 | Error | `Application/Processing/ProcessingLog` | Dokument endgültig `Failed` nach dem letzten Versuch oder einem dauerhaften Fehler, technischer Grund |
| 2105 | Warning | `Application/Processing/ProcessingLog` | Job konnte nicht geholt werden (nur Ausnahmetyp; nur der erste Fehler eines Ausfalls) |
| 2106 | Information | `Application/Processing/ProcessingLog` | Jobs holen klappt nach einem Ausfall wieder |
| 2107 | Error | `Application/Processing/ProcessingLog` | Fehlschlag konnte nicht gespeichert werden; der Job läuft nach Ablauf seiner Sperre erneut |
| 2108 | Information | `Application/Processing/ProcessingLog` | Verarbeitung (OCR oder Erkennung) durch Herunterfahren abgebrochen (auch wenn der Versuch dabei mit einem Fehler endete); der Job ist zurückgegeben und läuft beim nächsten Start ohne Versuchszählung |
| 2109 | Warning | `Application/Processing/ProcessingLog` | Arbeitsordner des Versuchs nicht gelöscht (nur Ausnahmetyp); ein Worker-Start nach einem Tag räumt ihn weg |
| 2110 | Warning | `Application/Processing/ProcessingLog` | Versuch hat seinen Job an einen anderen Worker verloren (Sperre abgelaufen); Ergebnis bzw. Fehlschlag wird verworfen |
| 2111 | Warning | `Application/Processing/ProcessingLog` | Job beim Herunterfahren nicht zurückgegeben (nur Ausnahmetyp); er läuft nach Ablauf seiner Sperre erneut |
| 2112 | Information | `Worker/Processing/ProcessingLog` | Beim Start Reste älter als einen Tag aus dem Arbeitsordner `/data/tmp` entfernt: Anzahl |
| 2113 | Warning | `Worker/Processing/ProcessingLog` | Rest im Arbeitsordner nicht entfernt (nur Ausnahmetyp); nur Platzverlust |
| 2200 | Information | `Worker/Recognition/RecognitionLog` | Worker-Start: Erkennungsmodell wird vorbereitet |
| 2201 | Warning | `Worker/Recognition/RecognitionLog` | Erkennungsmodell noch nicht bereit (nur Ausnahmetyp); nächster Versuch in s (30 s, verdoppelt bis 10 min) |
| 2202 | Information | `Worker/Recognition/RecognitionLog` | Erkennungsmodell bereit: Dauer in ms (mit Download beim ersten Start) |
| 2203 | Warning | `Worker/Recognition/RecognitionLog` | Bestand konnte nicht eingereiht werden (nur Ausnahmetyp); nächster Versuch in s |
| 2300 | Information | `Worker/Inputs/InputSchedulerLog` | Eingang gelaufen: Art (`ScannerFolder`, `Mail`, `ICloud`), angenommene und übersprungene Dokumente, Dauer in ms |
| 2301 | Warning | `Worker/Inputs/InputSchedulerLog` | Eingang meldet ein Problem (des ganzen Eingangs oder eines Kontos): Art, Problem (`InputProblemKind`), ob jemand handeln muss |
| 2302 | Error | `Worker/Inputs/InputSchedulerLog` | Eingang mit Ausnahme abgebrochen oder seine Quelle nicht baubar (nur Ausnahmetyp); Status `Failed`, nächster Lauf im Takt bzw. nach 1 min |
| 2303 | Warning | `Worker/Inputs/InputSchedulerLog` | Status eines Eingangs (ganzer Eingang oder eine Konto-Zeile) nicht gespeichert, auch beim Herunterfahren (nur Ausnahmetyp); der nächste Lauf speichert wieder |
| 2304 | Information | `Worker/Inputs/InputSchedulerLog` | Eingangs-Takt gestartet: Anzahl registrierter Eingänge, Prüfintervall in s (0 Eingänge: endet sofort) |
| 2305 | Error | `Worker/Inputs/InputSchedulerLog` | Eingangs-Takt konnte die registrierten Eingänge nicht lernen (nur Ausnahmetyp); kein Eingang läuft bis zum Neustart, der Worker läuft weiter |
| 2400 | Warning | `Worker/Editing/EditingLog` | Seitenbacklog nicht einreihbar: Ausnahmetyp, nächster Versuch in s |
| 2500 | Information | `Worker/Trash/TrashPurgerLog` | Endgültiges Löschen gestartet: Intervall in h |
| 2501 | Information | `Worker/Trash/TrashPurgerLog` | Endgültiges Löschen gelaufen: Anzahl Einträge, Dauer in ms |
| 2502 | Error | `Worker/Trash/TrashPurgerLog` | Endgültiges Löschen fehlgeschlagen: Ausnahmetyp; nächster Lauf zum nächsten Termin |
| 2700 | Information | `Worker/Calendar/CalendarSyncLog` | Kalender-Abgleich gestartet: Intervall in min (5) |
| 2702 | Error | `Worker/Calendar/CalendarSyncLog` | Lauf des Kalender-Abgleichs fehlgeschlagen (nur Ausnahmetyp, z. B. Datenbank nicht erreichbar); nächster Lauf im Takt, der Worker läuft weiter |
| 2750 | Information | `Worker/Deadlines/DeadlineBacklogLog` | Fristen-Bestand eingereiht (einmal je Worker-Start): Anzahl Dokumente der letzten 12 Monate |
| 2751 | Warning | `Worker/Deadlines/DeadlineBacklogLog` | Fristen-Bestand nicht einreihbar (nur Ausnahmetyp); nächster Versuch in s |
| 2800 | Information | `Worker/Supply/Readings/HaReadingPollerLog` | HA-Abholer gestartet: Prüfintervall in Minuten, Stunde, ab der abgeholt wird |
| 2801 | Warning | `Worker/Supply/Readings/HaReadingPollerLog` | HA-Abholung fehlgeschlagen (nur Ausnahmetyp); nächster Versuch bei der nächsten Prüfung |
| 3000 | Information | `Infrastructure/Persistence/PersistenceLog` | Migration beginnt, Anzahl bekannter Migrationen |
| 3001 | Information | `Infrastructure/Persistence/PersistenceLog` | Schema aktuell, Dauer in ms |
| 3002 | Error | `Infrastructure/Persistence/PersistenceLog` | Migration fehlgeschlagen |
| 3051 | Warning | `Infrastructure/Links/LinksLog` | App-Adresse `NoMorePaper:PublicUrl` fehlt (`missing`) oder ist keine gültige https-Adresse (`invalid`); Termine und `/api/v1` ohne Link. Einmal je Prozessstart, nie die Adresse selbst |
| 3052 | Information | `Infrastructure/Calendar/CalDavLog` | Eigener Kalender „NoMorePaper“ unter den Kalendern gefunden: Anzahl Kalender (nie Namen oder Adressen) |
| 3053 | Information | `Infrastructure/Calendar/CalDavLog` | Eigenen Kalender angelegt (`MKCALENDAR`) |
| 3054 | Warning | `Infrastructure/Calendar/CalDavLog` | Anlegen des Kalenders abgelehnt: HTTP-Status; er muss auf einem Gerät angelegt werden |
| 3055 | Warning | `Infrastructure/Calendar/CalDavLog` | iCloud hat die Zugangsdaten abgelehnt (401/403): Vorgang |
| 3056 | Warning | `Infrastructure/Calendar/CalDavLog` | iCloud bittet um Pause (429/503): Status, Vorgang, `Retry-After` in s (wird gelesen und geloggt, die Pause im Abgleich ist fest 30 min) |
| 3057 | Warning | `Infrastructure/Calendar/CalDavLog` | Unerwartete Antwort: Vorgang, Grund, HTTP-Status |
| 3058 | Warning | `Infrastructure/Calendar/CalDavLog` | iCloud nicht erreichbar: Vorgang, Ausnahmetyp |
| 3059 | Warning | `Infrastructure/Calendar/CalDavLog` | Zeitlimit überschritten: Vorgang, Limit in s (30) |
| 3060 | Warning | `Infrastructure/Calendar/CalDavLog` | Fehler auf der Seite von iCloud (5xx): Status, Vorgang |
| 3061 | Warning | `Infrastructure/Calendar/CalDavLog` | Eine Adresse außerhalb des Kalenderdienstes (nicht https oder fremde Domain) wurde nicht benutzt: Vorgang, Grund (`scheme`, `host`); die Zugangsdaten gingen nicht dorthin |
| 3062 | Debug | `Infrastructure/Calendar/CalDavLog` | Termin geschrieben: Bedingung (`New`, `Matching`, `Always`), HTTP-Status |
| 3063 | Information | `Infrastructure/Calendar/CalDavLog` | Schreiben verweigert (412): der Termin wurde im Kalender geändert oder war schon da; der Abgleich schreibt ohne Bedingung über |
| 3064 | Debug | `Infrastructure/Calendar/CalDavLog` | Termin gelöscht: HTTP-Status |
| 3065 | Debug | `Infrastructure/Calendar/CalDavLog` | Versionen der Termine gelistet (`REPORT`): Anzahl |
| 3100 | Information | `Infrastructure/Documents/DocumentStorageLog` | Datei gespeichert: Art, Dokument-Id, Bereich (`inbox`/`archive`), Größe in Bytes |
| 3101 | Warning | `Infrastructure/Documents/DocumentStorageLog` | Speichern fehlgeschlagen (nur Ausnahmetyp, keine Meldung mit Pfad); die halbe Datei wurde verworfen |
| 3102 | Information | `Infrastructure/Documents/DocumentStorageLog` | Original vom Eingang ins Archiv verschoben |
| 3103 | Warning | `Infrastructure/Documents/DocumentStorageLog` | Aufräumen (temporäre Datei, alter Eingangsordner) fehlgeschlagen; nur Platzverlust |
| 3200 | Information | `Application/Documents/DocumentIntakeLog` | Dokument angenommen und eingereiht: Id, Quelle (`Upload`, `Camera`, `ScannerFolder`, `Mail`, `ICloud`; seit M4), Größe, Medientyp |
| 3201 | Error | `Application/Documents/DocumentIntakeLog` | Annahme fehlgeschlagen: Id, Quelle (seit M4), nur Ausnahmetyp; die Eingangsdatei wird verworfen, außer 3203/3204 folgen |
| 3202 | Warning | `Application/Documents/DocumentIntakeLog` | Eingangsdatei nach einem Fehler nicht entfernbar; nur Platzverlust |
| 3203 | Warning | `Application/Documents/DocumentIntakeLog` | Speichern meldete einen Fehler, das Dokument steht aber in der Datenbank; die Eingangsdatei bleibt |
| 3204 | Warning | `Application/Documents/DocumentIntakeLog` | Nach einem Fehler nicht prüfbar, ob das Dokument gespeichert ist (nur Ausnahmetyp); die Eingangsdatei bleibt |
| 3210 | Information | `Infrastructure/Search/SearchLog` | Suche beantwortet: Trefferzahl, Dauer in ms, ob der Ähnlichkeits-Rückfall nötig war (nie die Anfrage) |
| 3300 | Debug | `Infrastructure/Ocr/OcrLog` | Werkzeug (`ocrmypdf`, `img2pdf`, `heif-convert`, `pdftotext`) beendet: Exit-Code, Dauer in ms |
| 3301 | Warning | `Infrastructure/Ocr/OcrLog` | Werkzeug hat sein Zeitlimit überschritten und wurde samt Kindprozessen beendet |
| 3302 | Information | `Infrastructure/Ocr/OcrLog` | Werkzeug wegen Abbruch (Herunterfahren) beendet |
| 3303 | Information | `Infrastructure/Ocr/OcrLog` | Erkannter Text auf die Höchstlänge (Zeichen) gekürzt |
| 3304 | Warning | `Infrastructure/Ocr/OcrLog` | OCR-Arbeitsordner nicht gelöscht (nur Ausnahmetyp); nur Platzverlust |
| 3400 | Information | `Infrastructure/Composition/KeyRingCertificateGuard` | Schlüsselring mit Zertifikat verschlüsselt, Fingerabdruck (kein Geheimnis) |
| 3401 | Warning | `Infrastructure/Composition/KeyRingCertificateGuard` | Kein Zertifikat konfiguriert, Schlüsselring unverschlüsselt (nur Development) |
| 3410 | Warning | `Infrastructure/Composition/UnencryptedKeyRevocation` | Unverschlüsselte Schlüssel von vor dem Zertifikat (vor M2) widerrufen: Anzahl; alle Sitzungen enden einmal |
| 3450 | Information | `Infrastructure/Recognition/DeadlineAssessorLog` | Modell hat die Ausschnitte nach Fristen gelesen: Länge der Ausschnitte (Zeichen), Prompt-Tokens, Dauer in ms, Zahl der Fristen |
| 3490 | Warning | `Infrastructure/HomeAssistant/ReadingHaLog` | Home Assistant antwortet nicht: Grund (Wort, nie die Adresse) |
| 3491 | Warning | `Infrastructure/HomeAssistant/ReadingHaLog` | Home Assistant antwortet mit unerwartetem Statuscode: Statuscode |
| 3492 | Warning | `Infrastructure/HomeAssistant/ReadingHaLog` | Home Assistant liefert eine Antwort, die keine Zustandsliste ist |
| 3451 | Information | `Infrastructure/Processing/DeadlineQueueLog` | Eine Bearbeitung hat die Fristenstufe des Dokuments übernommen (Id); ein laufender Versuch verliert seinen Anspruch. Seit M6 auch für die Vertragsstufe, die auf die Fristen folgt |
| 3470 | Information | `Infrastructure/Contracts/Recognition/ContractAssessorLog` | Modell hat die Ausschnitte nach Versorger-Angaben gelesen: Länge der Ausschnitte (Zeichen), Prompt-Tokens, Dauer in ms, Dokumentart (`Other`/`Bill`/`PriceChange`/`Contract`), Zahl der Zählerstände, ob Preise da sind; nie Namen, Nummern, Preise oder Werte. Fehler der Anfrage selbst melden die Ereignisse von `OllamaLog` (3520 ff.) |
| 3520 | Information | `Infrastructure/Recognition/OllamaLog` | Modell hat geantwortet: Dauer in ms, Tokens der Anfrage und der Antwort, Ladezeit des Modells in ms |
| 3521 | Warning | `Infrastructure/Recognition/OllamaLog` | Antwort des Modells unbrauchbar: Grund (`done-reason-length`, `done-reason-other`, `no-content`, `invalid-response`) |
| 3522 | Warning | `Infrastructure/Recognition/OllamaLog` | LLM-Dienst antwortete mit HTTP-Status (nur der Statuscode, nie der Text) |
| 3523 | Warning | `Infrastructure/Recognition/OllamaLog` | LLM-Dienst nicht erreichbar (nur Ausnahmetyp, nie der Host) |
| 3524 | Warning | `Infrastructure/Recognition/OllamaLog` | Zeitlimit der Anfrage überschritten (Sekunden); die Anfrage wurde abgebrochen |
| 3525 | Information | `Infrastructure/Recognition/OllamaLog` | Modell ist vorhanden (konfigurierter Modellname) |
| 3526 | Information | `Infrastructure/Recognition/OllamaLog` | Modell fehlt und wird geladen (`/api/pull`) |
| 3527 | Information | `Infrastructure/Recognition/OllamaLog` | Modell geladen: Dauer in ms |
| 3528 | Warning | `Infrastructure/Recognition/OllamaLog` | Anfrage füllt den Kontext (Tokens der Anfrage + 400 für die Antwort > 4096); Ollama hat womöglich den Anfang (Regeln, Listen) abgeschnitten |
| 3600 | Debug | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Scanner-Ordner gelesen: fertige Dateien, davon angenommen (Anzahlen) |
| 3601 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Datei nach `Fehler/` verschoben: Grund (`unknown-type`), nie der Name |
| 3602 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Angenommene Datei nicht löschbar (Ausnahmetyp); der nächste Lauf verwirft sie als Dublette |
| 3603 | Information | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Unterordner für ein Konto angelegt (Konto-Id) |
| 3604 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Unterordner ohne Konto: Anzahl; ihre Dateien bleiben liegen (Problem `UnknownFolder`) |
| 3605 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Datei nicht annehmbar (Ausnahmetyp, z. B. Datenbank weg); sie bleibt für den nächsten Lauf (Problem `Failed`) |
| 3606 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Scanner-Ordner fehlt oder ist nicht lesbar: Grund (`missing` oder Ausnahmetyp) |
| 3607 | Information | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Datei hat sich während der Annahme geändert; sie bleibt und wird neu gelesen |
| 3608 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Unterordner eines Kontos nicht anlegbar (Konto-Id, Ausnahmetyp) |
| 3609 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Datei nicht nach `Fehler/` verschiebbar (Ausnahmetyp oder `NameTaken`); sie bleibt |
| 3610 | Warning | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Unterordner trägt die Besitzermarke eines anderen (entfernten) Kontos: Konto-Id des Namens; nicht gelesen, Dateien bleiben (Problem `UnknownFolder`) |
| 3611 | Information | `Infrastructure/Inputs/ScannerFolder/ScannerFolderLog` | Unterordner von vor der Besitzermarke für das Konto seines Namens markiert (Konto-Id) |
| 3700 | Information | `Infrastructure/Inputs/Mail/ImapLog` | Am Postfach angemeldet: Dauer in ms (Verbinden + Anmelden) |
| 3701 | Warning | `Infrastructure/Inputs/Mail/ImapLog` | Mailserver hat die Anmeldung abgelehnt (oder das gespeicherte Passwort ist nicht lesbar) |
| 3702 | Warning | `Infrastructure/Inputs/Mail/ImapLog` | Mailserver nicht erreichbar: Ausnahmetyp – nie der Host |
| 3703 | Information | `Infrastructure/Inputs/Mail/ImapLog` | Postfach-Ordner angelegt und abonniert: Zweck (`Processed`, `Spam`, `Failed`) |
| 3704 | Warning | `Infrastructure/Inputs/Mail/ImapLog` | Mail nicht als MIME lesbar: Ausnahmetyp |
| 3705 | Information | `Infrastructure/Inputs/Mail/ImapLog` | Postfach nicht eingerichtet, nichts abzuholen |
| 3706 | Warning | `Infrastructure/Inputs/Mail/ImapLog` | Mailserver lehnte einen Befehl ab, der Lauf endet: Ausnahmetyp |
| 3707 | Information | `Infrastructure/Inputs/Mail/ImapLog` | Server ohne `MOVE`: Mail kopiert und als gelöscht markiert; ob nur diese UID gelöscht wurde (`UIDPLUS`) |
| 3710 | Information | `Infrastructure/Recognition/MailAssessorLog` | Modell hat eine Mail geprüft: Dauer in ms (Fehler der Anfrage: 3521–3524) |
| 3711 | Information | `Infrastructure/Recognition/MailAssessorLog` | Hinweis „Aus der Mail“ verworfen, weil er ein Datum oder eine lange Zahl (≥ 6 Ziffern) nennt, die nicht in der Mail steht |
| 3900 | Information | `Infrastructure/Documents/Pdf/PdfLog` | PDF erzeugt: Art (`images` = Kamera-Seiten, `text` = Mailtext), Seiten, Größe in Bytes, Dauer in ms – nie Text |
| 3901 | Warning | `Infrastructure/Security/SecretLog` | Gespeichertes Geheimnis nicht entschlüsselbar: Zweck (`MailPassword`, `ICloudSession`); es muss neu eingegeben werden |
| 3902 | Warning | `Infrastructure/Recognition/OllamaLog` | `LlmGate`: Ollama blieb belegt, eine Anfrage gab nach der Höchstwartezeit auf: Priorität (`Recognition`, `Mail`), Wartezeit in ms |
| 3903 | Warning | `Infrastructure/Documents/Pdf/PdfLog` | PDF konnte nicht erzeugt werden (z. B. Bild unlesbar): Art, Ausnahmetyp |
| 3950 | Information | `Infrastructure/Editing/EditingLog` | qpdf hat ein PDF aus Seiten zusammengesetzt: Seitenzahl, Dauer in ms |
| 3951 | Information | `Infrastructure/Editing/EditingLog` | Seiten analysiert: Seitenzahl, Dauer in ms, Anzahl vermutlich leerer Seiten, Anzahl Seiten mit Text im Original |
| 3952 | Information | `Infrastructure/Editing/EditingLog` | Werkzeug (poppler) endete mit Exit-Code; das Original gilt als ohne Textebene: Werkzeug, Exit-Code |
| 3953 | Warning | `Infrastructure/Editing/EditingLog` | Arbeitsordner der Seitenwerkzeuge nicht gelöscht (nur Ausnahmetyp); nur Platzverlust |
| 3954 | Warning | `Infrastructure/Editing/EditingLog` | Seitenanalyse (poppler) fehlgeschlagen (nur Ausnahmetyp, z. B. Werkzeug fehlt, Exit-Code, Zeitlimit); das Archiv wird ohne Seiteninformation gespeichert, der OCR-Versuch gilt als erfolgreich |
| 3970 | Information | `Infrastructure/Documents/TrashStorageLog` | Datei eines Dokuments in einen Papierkorb-Eintrag verschoben: Art (`DocumentFileKind`), Dokument-Id, Papierkorb-Eintrag-Id |
| 3971 | Information | `Infrastructure/Documents/TrashStorageLog` | Datei eines Dokuments aus einem Papierkorb-Eintrag zurückgeholt: Art, Dokument-Id, Eintrag-Id |
| 3972 | Information | `Infrastructure/Documents/TrashStorageLog` | Dateien eines Papierkorb-Eintrags endgültig entfernt: Eintrag-Id |
| 3973 | Information | `Infrastructure/Documents/TrashStorageLog` | Bild für eine ersetzte Seite einer Bearbeitung gespeichert: Seitennummer, Dokument-Id, Größe in Bytes |
| 3974 | Information | `Infrastructure/Documents/TrashStorageLog` | Seitenbilder einer Bearbeitung verworfen: Dokument-Id |
| 3975 | Warning | `Infrastructure/Documents/TrashStorageLog` | Bild für eine Seite nicht speicherbar (nur Ausnahmetyp); die halbe Datei wurde verworfen: Seitennummer, Dokument-Id |
| 3976 | Information | `Infrastructure/Processing/QueueLog` | Wartende Erkennung eines Dokuments von einer Bearbeitung übernommen; sie folgt der Bearbeitung: Dokument-Id |
| 3977 | Information | `Infrastructure/Processing/QueueLog` | Bearbeitung abgelehnt, weil noch ein anderer Job des Dokuments läuft oder wartet: Dokument-Id |
| 3978 | Information | `Infrastructure/Documents/StagingLog` | Neue Fassung nach der Bearbeitung veröffentlicht: Art, Dokument-Id |
| 3990 | Information | `Infrastructure/Recognition/SeparationAssessorLog` | Modell hat die Seiten eines Stapels gelesen: Seiten, Prompt-Tokens, Dauer in ms, Zahl der Grenzen |
| 3991 | Warning | `Infrastructure/Recognition/SeparationAssessorLog` | Vom Modell genannte Grenzen (außerhalb oder doppelt) verworfen: Anzahl |
| 3992 | Information | `Infrastructure/Recognition/SeparationAssessorLog` | Stapel hat n Seiten; das Modell liest die ersten m: Seiten, Obergrenze |
| 4000 | Information | `Web.Client/Telemetry/WebClientLog` | Kultur (Sprache) angewendet |
| 4001 | Warning | `Web.Client/Telemetry/WebClientLog` | Gespeicherte Sprache wird nicht unterstützt, Standard wird genommen |
| 4002 | Warning | `Web.Client/Telemetry/WebClientLog` | Sprachpräferenz nicht lesbar oder nicht speicherbar |
| 4003 | Information | `Web.Client/Telemetry/WebClientLog` | Sprachwechsel angefordert |
| 4050 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Seite „Fristen“ geladen: Anzahl offene, Anzahl erledigte |
| 4051 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist bestätigt |
| 4052 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist verworfen |
| 4053 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist erledigt |
| 4054 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist wieder geöffnet |
| 4055 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist geändert: Art (`Payment`, `Appointment`, …) |
| 4056 | Warning | `Web.Client/Deadlines/DeadlinesLog` | Aktion an einer Frist fehlgeschlagen: Aktion (`confirm`, `dismiss`, `done`, `reopen`, `edit`); Status steht in 4790 |
| 4057 | Information | `Web.Client/Deadlines/DeadlinesLog` | Aktion an einer Frist mit 409 abgelehnt (Dokument geändert oder in Bearbeitung); Liste neu geladen: Aktion |
| 4058 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Schalter „Erledigte zeigen“ umgestellt: `true`/`false` |
| 4059 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Fristformular nicht gesendet, Pflichtfeld fehlt: Feld (`date`) |
| 4060 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Fristarten-Einstellungen geladen: Anzahl Arten |
| 4061 | Information | `Web.Client/Deadlines/DeadlinesLog` | Fristarten-Einstellungen gespeichert: Anzahl `Automatic`, Anzahl `Never` |
| 4062 | Warning | `Web.Client/Deadlines/DeadlinesLog` | Fristarten-Einstellungen nicht gespeichert: Grund (`invalid-lead`, `refused`) |
| 4063 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Karte „Nächste Fristen“ der Startseite geladen: Anzahl gezeigt, Anzahl überfällig |
| 4064 | Warning | `Web.Client/Deadlines/DeadlinesLog` | Karte „Nächste Fristen“ nicht geladen; Status steht in 4790 |
| 4065 | Debug | `Web.Client/Deadlines/DeadlinesLog` | Fristen eines Dokuments im Viewer geladen: Anzahl |
| 4066 | Information | `Web.Client/Deadlines/DeadlinesLog` | Frist im Viewer von Hand hinzugefügt: Art |
| 4067 | Warning | `Web.Client/Deadlines/DeadlinesLog` | Frist im Viewer nicht hinzugefügt: Konflikt (`true` bei 409); Status steht in 4790 |
| 4068 | Warning | `Web.Client/Deadlines/DeadlinesLog` | Fristen eines Dokuments im Viewer nicht geladen; Status steht in 4790 |
| 4069 | Information | `Web.Client/Deadlines/DeadlinesLog` | Handfrist im Viewer ähnelt einer erkannten: Rückfrage gestellt |
| 4070 | Information | `Web.Client/Deadlines/DeadlinesLog` | Handfrist im Viewer war die erkannte: stattdessen bestätigt |
| 4100 | Information | `Web.Client/Documents/DocumentsLog` | Upload gestartet (Größe in Bytes) |
| 4101 | Information | `Web.Client/Documents/DocumentsLog` | Upload vom Server angenommen |
| 4102 | Warning | `Web.Client/Documents/DocumentsLog` | Upload abgelehnt (Grund: `empty`, `too-large`, `duplicate`) |
| 4103 | Warning | `Web.Client/Documents/DocumentsLog` | API-Aufruf mit HTTP-Fehlercode beantwortet (Vorgang, Statuscode) |
| 4104 | Warning | `Web.Client/Documents/DocumentsLog` | API nicht erreichbar oder unlesbare Antwort (Vorgang, Ausnahmetyp) |
| 4105 | Debug | `Web.Client/Documents/DocumentsLog` | Dokumentliste geladen (Anzahl) |
| 4106 | Information | `Web.Client/Documents/DocumentsLog` | Dokument hat den Verarbeitungsstatus gewechselt (neuer Status) |
| 4107 | Information | `Web.Client/Documents/DocumentsLog` | Suche beendet (Trefferzahl, ohne Suchbegriff) |
| 4108 | Debug | `Web.Client/Documents/DocumentsLog` | Liste fragt alle 3 s nach, solange Dokumente in Arbeit sind |
| 4109 | Information | `Web.Client/Documents/DocumentsLog` | Dokument privat gemacht oder wieder freigegeben (`true`/`false`) |
| 4110 | Debug | `Web.Client/Documents/DocumentsLog` | Zähler der Dokumentliste geladen (Treffer, Anzahl Arten; Fehler: 4103/4104 mit Vorgang `counts`) |
| 4111 | Debug | `Web.Client/Documents/DocumentsLog` | Dokumentliste blättert (Seite, Zeilen pro Seite) |
| 4112 | Information | `Web.Client/Documents/DocumentsLog` | Dokumentliste auf Tabelle oder Kacheln umgeschaltet (`table`/`tiles`) |
| 4150 | Debug | `Web.Client/Calendar/CalendarSectionLog` | Abschnitt „iCloud-Kalender“ geladen: Status (`NotConnected`, `Ok`, `AuthFailed`, `Throttled`, `Failing`); Fehler: 4790/4791 mit Vorgang `calendar` |
| 4151 | Information | `Web.Client/Calendar/CalendarSectionLog` | Kalender verbunden |
| 4152 | Debug | `Web.Client/Calendar/CalendarSectionLog` | Kalender nicht verbunden: abgelehntes Feld (`appleId`, `appPassword`, `none`); Status steht in 4790/4791 mit Vorgang `calendar-connect` |
| 4153 | Debug | `Web.Client/Calendar/CalendarSectionLog` | Kalender nicht verbunden, Pflichtfeld leer: Feld (`apple-id`, `password`); nichts gesendet |
| 4154 | Information | `Web.Client/Calendar/CalendarSectionLog` | Kalender getrennt |
| 4155 | Debug | `Web.Client/Calendar/CalendarSectionLog` | Kalender nicht getrennt; Status steht in 4790/4791 mit Vorgang `calendar-disconnect` |
| 4200 | Information | `Web.Client/Viewer/ViewerLog` | Viewer hat ein Dokument geöffnet (Seitenzahl, Renderer `webgl2`/`fallback`) |
| 4201 | Warning | `Web.Client/Viewer/ViewerLog` | WebGL2 nicht nutzbar, Rückfall auf den CSS-Filter (Grund: `no-webgl2`, `shader-error`, `context-lost`, `restore-failed`) |
| 4202 | Debug | `Web.Client/Viewer/ViewerLog` | sichtbarer Ausschnitt einer Seite gerendert (Dauer in ms, gerundet) |
| 4203 | Warning | `Web.Client/Viewer/ViewerLog` | Viewer konnte das Dokument nicht öffnen (technischer Fehlername von PDF.js, z. B. `InvalidPDFException`) |
| 4204 | Warning | `Web.Client/Viewer/ViewerLog` | Seite konnte nicht gerendert werden (technischer Fehlername) |
| 4205 | Information | `Web.Client/Viewer/ViewerLog` | Dokument hat noch kein PDF zum Anzeigen (Verarbeitungsstatus) |
| 4206 | Information | `Web.Client/Viewer/ViewerLog` | angezeigte Seite hat keine Textebene |
| 4207 | Information | `Web.Client/Viewer/ViewerLog` | Schalter „Originalfarben“ umgestellt (`on`/`off`) |
| 4208 | Warning | `Web.Client/Viewer/ViewerLog` | Browserspeicher für den Schalter „Originalfarben“ nicht nutzbar |
| 4209 | Warning | `Web.Client/Viewer/ViewerLog` | Vorschaubild konnte nicht gerendert werden (technischer Fehlername oder `interop`) |
| 4210 | Warning | `Web.Client/Viewer/ViewerLog` | WebGL-Kontext verloren (z. B. GPU-Reset); Viewer versucht den Neuaufbau |
| 4211 | Information | `Web.Client/Viewer/ViewerLog` | WebGL-Kontext wieder da, Seite neu gezeichnet |
| 4212 | Debug | `Web.Client/Viewer/ViewerLog` | Reiter der Dokumentseite gewählt: feste Wörter `fields`, `text`, `history` |
| 4213 | Information | `Web.Client/Viewer/ViewerLog` | Erkannter Text geladen: Zeichenzahl (nie der Text) |
| 4214 | Information | `Web.Client/Viewer/ViewerLog` | Erkannter Text in die Zwischenablage kopiert |
| 4215 | Warning | `Web.Client/Viewer/ViewerLog` | Kopieren des erkannten Textes ging nicht: Ausnahmetyp |
| 4216 | Information | `Web.Client/Viewer/ViewerLog` | Vollbild des Viewers umgeschaltet: `on` oder `off` |
| 4217 | Warning | `Web.Client/Viewer/ViewerLog` | Vollbild des Viewers fehlgeschlagen: Fehlertyp |
| 4250 | Information | `Web.Client/Accounts/ApiTokensLog` | Zugriffsschlüssel geladen: Anzahl |
| 4251 | Information | `Web.Client/Accounts/ApiTokensLog` | Zugriffsschlüssel erstellt: mit privaten Fristen `true`/`false` (nie Schlüssel oder Name) |
| 4252 | Information | `Web.Client/Accounts/ApiTokensLog` | Zugriffsschlüssel widerrufen |
| 4253 | Warning | `Web.Client/Accounts/ApiTokensLog` | Aufruf an den Zugriffsschlüsseln fehlgeschlagen: Vorgang (`list`, `create`, `revoke`); Status steht in 4790 |
| 4254 | Debug | `Web.Client/Accounts/ApiTokensLog` | Schlüssel in die Zwischenablage kopiert |
| 4255 | Warning | `Web.Client/Accounts/ApiTokensLog` | Kopieren des Schlüssels fehlgeschlagen (Ausnahmetyp) |
| 4256 | Debug | `Web.Client/Accounts/ApiTokensLog` | Einmalanzeige des Schlüssels verworfen, weil ein anderer Schlüssel erfolgreich widerrufen wurde |
| 4300 | Information | `Web.Client/Editing/PageEditorLog` | Seiten bearbeiten geladen: Seitenzahl |
| 4301 | Information | `Web.Client/Editing/PageEditorLog` | Seiten bearbeiten gespeichert: Schritte, Teile |
| 4302 | Information | `Web.Client/Editing/PageEditorLog` | Anhängen eines Dokuments angefordert |
| 4303 | Warning | `Web.Client/Editing/PageEditorLog` | Aufruf der Seitenbearbeitung fehlgeschlagen: Status |
| 4310 | Information | `Web.Client/Editing/PageEditorLog` | Zuschnitt einer Seite: Dauer in ms, Blatt gefunden (ja/nein) |
| 4311 | Warning | `Web.Client/Editing/PageEditorLog` | Seite nicht zuschneidbar: Grund |
| 4350 | Information | `Web.Client/Editing/VersionsLog` | Fassungsrichtlinie gespeichert: Richtlinie |
| 4351 | Warning | `Web.Client/Editing/VersionsLog` | Aufruf der Fassungen fehlgeschlagen: Vorgang |
| 4352 | Information | `Web.Client/Editing/VersionsLog` | Fertige Bearbeitung per Abfrage erkannt |
| 4400 | Information | `Web.Client/Accounts/AccountsLog` | Sitzungszustand geladen (`SignedIn`, `SignedOut`, `SetupNeeded`, `Unavailable`) |
| 4401 | Information | `Web.Client/Accounts/AccountsLog` | Server antwortete 401, Sitzung vorbei |
| 4402 | Information | `Web.Client/Accounts/AccountsLog` | angemeldet |
| 4403 | Information | `Web.Client/Accounts/AccountsLog` | abgemeldet (überall: ja/nein) |
| 4404 | Warning | `Web.Client/Accounts/AccountsLog` | Konto-Aufruf mit HTTP-Fehlercode beantwortet (Vorgang, Statuscode) |
| 4405 | Warning | `Web.Client/Accounts/AccountsLog` | Konto-Aufruf nicht erreichbar oder unlesbare Antwort (Vorgang, Ausnahmetyp) |
| 4406 | Information | `Web.Client/Accounts/AccountsLog` | Haushalt eingerichtet |
| 4407 | Information | `Web.Client/Accounts/AccountsLog` | Einladungslink erzeugt (nie der Link) |
| 4408 | Information | `Web.Client/Accounts/AccountsLog` | Einladung angenommen |
| 4409 | Information | `Web.Client/Accounts/AccountsLog` | Rücksetzlink erzeugt (nie der Link) |
| 4410 | Information | `Web.Client/Accounts/AccountsLog` | Mitglied entfernt |
| 4411 | Information | `Web.Client/Accounts/AccountsLog` | Passwort geändert (Weg: `account`, `reset-link`, `emergency-code`) |
| 4412 | Debug | `Web.Client/Accounts/AccountsLog` | nicht angemeldet, Weiterleitung zur Anmeldung |
| 4413 | Warning | `Web.Client/Accounts/AccountsLog` | Kopieren in die Zwischenablage fehlgeschlagen (Ausnahmetyp) |
| 4414 | Information | `Web.Client/Accounts/AccountsLog` | Hinweis „Passwort per Rücksetzlink des Verwalters geändert“ bestätigt |
| 4500 | Warning | `Web.Client/Classification/ClassificationLog` | Klassifikations-Aufruf mit HTTP-Fehlercode beantwortet (Vorgang, Statuscode) |
| 4501 | Warning | `Web.Client/Classification/ClassificationLog` | Klassifikations-Aufruf nicht erreichbar oder unlesbare Antwort (Vorgang, Ausnahmetyp) |
| 4502 | Debug | `Web.Client/Classification/ClassificationLog` | Angaben eines Dokuments geladen (Erkennungsstatus) |
| 4503 | Information | `Web.Client/Classification/ClassificationLog` | Angaben bearbeitet und damit bestätigt |
| 4504 | Information | `Web.Client/Classification/ClassificationLog` | Angaben bestätigt |
| 4505 | Information | `Web.Client/Classification/ClassificationLog` | Bearbeiter eines Dokuments geändert (Anzahl) |
| 4506 | Debug | `Web.Client/Classification/ClassificationLog` | Liste „Zu prüfen“ geladen (Anzahl) |
| 4507 | Information | `Web.Client/Classification/ClassificationLog` | mögliches Duplikat behalten |
| 4508 | Information | `Web.Client/Classification/ClassificationLog` | mögliches Duplikat gelöscht |
| 4509 | Information | `Web.Client/Classification/ClassificationLog` | Listeneintrag angelegt (Liste, nie der Name) |
| 4510 | Information | `Web.Client/Classification/ClassificationLog` | Listeneintrag umbenannt (Liste, nie der Name) |
| 4511 | Information | `Web.Client/Classification/ClassificationLog` | Listeneinträge zusammengeführt (Liste, Anzahl) |
| 4512 | Information | `Web.Client/Classification/ClassificationLog` | Dokumentfilter angewendet (Anzahl der Filter, Anzahl der Treffer) |
| 4513 | Information | `Web.Client/Classification/ClassificationLog` | Upload abgelehnt, weil die Datei schon vorhanden ist |
| 4514 | Debug | `Web.Client/Classification/ClassificationLog` | Anzahl der Dokumente „Zu prüfen“ für die Navigation nicht ladbar |
| 4515 | Information | `Web.Client/Classification/ClassificationLog` | Speichern oder Bestätigen mit 409 abgelehnt, weil die Angaben inzwischen erkannt oder bestätigt wurden; Angaben neu geladen |
| 4600 | Information | `Web.Client/Camera/CameraLog` | Kamera gestartet: Auflösung des Videos, ms bis die Kantenerkennung (OpenCV.js) bereit war |
| 4601 | Warning | `Web.Client/Camera/CameraLog` | Kamera-Fehler: Code (`unsupported`, `denied`, `no-camera`, `busy`, `opencv-failed`, `failed`, `ended`, `capture-failed`, `too-many-pages`) |
| 4602 | Information | `Web.Client/Camera/CameraLog` | Seite aufgenommen: Nummer, Dauer von Aufnahme, Entzerrung und JPEG in ms |
| 4603 | Information | `Web.Client/Camera/CameraLog` | Kamera-Dokument vom Server angenommen: Anzahl Seiten (Fehler: 4103/4104 mit Vorgang `pages`) |
| 4604 | Information | `Web.Client/Camera/CameraLog` | Kamera beendet: Anzahl analysierter Bilder, mittlere Dauer einer Analyse in ms (Leistung auf dem Handy) |
| 4605 | Warning | `Web.Client/Camera/CameraLog` | Browser-Speicher für den Schalter „Töne“ nicht verfügbar |
| 4700 | Information | `Web.Client/Inputs/InputsLog` | Seite „Eingänge“ geladen: Anzahl der Zeilen (nur der erste Ladevorgang, nicht die Auffrischungen) |
| 4701 | Information | `Web.Client/Inputs/InputsLog` | Einstellungen gespeichert (Konto-Seite): Anzahl der Absender-Adressen, nie die Adressen |
| 4702 | Warning | `Web.Client/Inputs/InputsLog` | Aktion der Seiten „Eingänge“, „Mail-Eingang“ (`load-mail-status`), Konto, Besitzer prüfen fehlgeschlagen: Code (`load-inputs`, `load-mail-status`, `load-preferences`, `save-preferences`, `load-household`, `owner-check`, `hand-over`) |
| 4703 | Information | `Web.Client/Inputs/InputsLog` | Dokument unklarer Herkunft weitergegeben (ohne Dokument- und Kontoname) |
| 4704 | Information | `Web.Client/Inputs/InputsLog` | Dokument unklarer Herkunft behalten („Passt so“) |
| 4720 | Information | `Web.Client/Pages/MailSettingsLog` | Seite „Mail-Eingang“ geladen: ob ein Passwort gespeichert ist |
| 4721 | Information | `Web.Client/Pages/MailSettingsLog` | Postfach gespeichert: ob ein neues Passwort dabei war |
| 4722 | Information | `Web.Client/Pages/MailSettingsLog` | Verbindung getestet: ob die Anmeldung klappte |
| 4790 | Warning | `Web.Client/Inputs/InputsLog` | Aufruf der Eingangs-/Einstellungs-API fehlgeschlagen: Vorgang (`preferences`, `save-preferences`, `inputs`, `owner-check`, `hand-over`, `mail-settings`, `save-mail-settings`, `test-mail-settings`; Fristen (`DeadlinesApi`): `deadlines`, `deadlines-upcoming`, `deadlines-document`, `deadline-add`, `deadline-confirm`, `deadline-dismiss`, `deadline-done`, `deadline-reopen`, `deadline-change`, `deadline-kinds`, `deadline-kinds-save`; Zugriffsschlüssel (`ApiTokensApi`): `api-tokens`, `api-token-create`, `api-token-revoke`; CHECK24 (`Check24Api`): `check24-link`), HTTP-Status |
| 4791 | Warning | `Web.Client/Inputs/InputsLog` | Eingangs-/Einstellungs-API nicht erreichbar: Vorgang, Ausnahmetyp |
| 4800 | Debug | `Web.Client/Trash/TrashLog` | Papierkorb geladen: Anzahl Einträge |
| 4801 | Information | `Web.Client/Trash/TrashLog` | Papierkorb-Eintrag wiederhergestellt |
| 4802 | Information | `Web.Client/Trash/TrashLog` | Papierkorb-Eintrag endgültig gelöscht |
| 4803 | Information | `Web.Client/Trash/TrashLog` | Papierkorb geleert: Anzahl Einträge |
| 4804 | Information | `Web.Client/Trash/TrashLog` | Dokument im Viewer in den Papierkorb gelegt |
| 4805 | Warning | `Web.Client/Trash/TrashLog` | Papierkorb-Aktion fehlgeschlagen: HTTP-Status |
| 4850 | Debug | `Web.Client/Contracts/ContractsLog` | Seite „Verträge“ geladen: Anzahl Verträge, Anzahl Vorschläge |
| 4851 | Debug | `Web.Client/Contracts/ContractsLog` | Vertrag geladen: Anzahl Dokumente, Anzahl Kostenjahre |
| 4852 | Information | `Web.Client/Contracts/ContractsLog` | Vertrag angelegt: Sparte |
| 4853 | Information | `Web.Client/Contracts/ContractsLog` | Vertrag geändert |
| 4854 | Information | `Web.Client/Contracts/ContractsLog` | Vertrag bestätigt |
| 4855 | Information | `Web.Client/Contracts/ContractsLog` | Vertrag beendet |
| 4856 | Information | `Web.Client/Contracts/ContractsLog` | Vertragsvorschlag verworfen |
| 4857 | Information | `Web.Client/Contracts/ContractsLog` | Dokument auf einen Vertrag gelegt |
| 4858 | Information | `Web.Client/Contracts/ContractsLog` | Dokument vom Vertrag gelöst |
| 4859 | Information | `Web.Client/Contracts/ContractsLog` | Kündigungsdatum als Frist eingetragen |
| 4860 | Warning | `Web.Client/Contracts/ContractsLog` | Vertragsaktion fehlgeschlagen: Aktion als festes Wort |
| 4861 | Debug | `Web.Client/Contracts/ContractsLog` | Vertragsformular nicht abgeschickt: Feld als festes Wort |
| 4862 | Debug | `Web.Client/Contracts/ContractsLog` | Verträge nach Sparte gefiltert: Anzahl angezeigte |
| 4863 | Debug | `Web.Client/Contracts/ContractsLog` | Aktion einer anderen Spur vor ihrem Bau benutzt (Platzhalter): Aktion als festes Wort |
| 4870 | Debug | `Web.Client/Cancellation/CancellationLog` | Seite „Kündigung vorbereiten“ geladen: Absender vorhanden ja/nein |
| 4871 | Debug | `Web.Client/Cancellation/CancellationLog` | Schreiben in der Vorschau: Art, Anzahl fehlender Pflichtangaben |
| 4872 | Information | `Web.Client/Cancellation/CancellationLog` | Schreiben als PDF am Vertrag abgelegt: Art |
| 4873 | Debug | `Web.Client/Cancellation/CancellationLog` | PDF auf der Seite abgelehnt, Pflichtangabe fehlt: Anzahl |
| 4874 | Warning | `Web.Client/Cancellation/CancellationLog` | Aufruf der Kündigungsseite fehlgeschlagen: Aktion als festes Wort (`preview`, `create`) |
| 4875 | Information | `Web.Client/Cancellation/CancellationLog` | Absender für Kündigungen gespeichert: gesetzt ja/nein |
| 4876 | Warning | `Web.Client/Cancellation/CancellationLog` | Aufruf der Absender-Einstellungen fehlgeschlagen: Aktion (`load`, `save`) |
| 4877 | Debug | `Web.Client/Cancellation/CancellationLog` | Absender-Einstellungen geladen: Absender vorhanden ja/nein |
| 4880 | Debug | `Web.Client/Supply/Alerts/AlertsClientLog` | Hinweise eines Vertrags geladen (`ContractAlertsLoaded`): Anzahl |
| 4881 | Warning | `Web.Client/Supply/Alerts/AlertsClientLog` | Hinweis-Aufruf fehlgeschlagen (`AlertsFailed`): Aktion (`load`, `settings-load`, `settings-save`); Status im Ereignis des API-Clients (4790) |
| 4882 | Debug | `Web.Client/Supply/Alerts/AlertsClientLog` | Hinweis-Einstellungen geladen (`AlertSettingsLoaded`) |
| 4883 | Information | `Web.Client/Supply/Alerts/AlertsClientLog` | Hinweis-Einstellungen gespeichert (`AlertSettingsSaved`): drei Schalter, nie die Schwellen |
| 4884 | Debug | `Web.Client/Supply/Alerts/AlertsClientLog` | Hinweis-Einstellungen nicht gesendet (`AlertSettingsNotSent`): Feld als festes Wort |
| 4890 | Debug | `Web.Client/Check24/Check24Log` | CHECK24-Dialog geöffnet (`Check24HandoffShown`): Sparte |
| 4891 | Information | `Web.Client/Check24/Check24Log` | CHECK24-Vergleich im Browser geöffnet (`Check24HandoffOpened`): Sparte, Ergebnis (`Prefilled`, `Fallback`) – nie Verbrauch, PLZ oder Adresse |
| 4892 | Information | `Web.Client/Check24/Check24Log` | Kein Vergleich für die Sparte (`Check24HandoffRejected`, Wasser/Fernwärme): Sparte, einmal je Dialog und Sparte |
| 4893 | Debug | `Web.Client/Check24/Check24Log` | CHECK24-Dialog ohne Öffnen geschlossen (`Check24HandoffCancelled`): Sparte |
| 4894 | Warning | `Web.Client/Check24/Check24Log` | CHECK24-Adresse nicht erhalten (`Check24LinkFailed`): Sparte; Status im Ereignis des API-Clients (4790) |
| 4895 | Warning | `Web.Client/Check24/Check24Log` | CHECK24-Dialog ließ sich nicht öffnen/schließen (JS): Ausnahmetyp |
| 4900 | Debug | `Web.Client/Classification/SplitSuggestionLog` | Trennvorschlag angezeigt: Teile, leere Seiten |
| 4901 | Information | `Web.Client/Classification/SplitSuggestionLog` | Trennvorschlag in „Zu prüfen“ angenommen |
| 4902 | Information | `Web.Client/Classification/SplitSuggestionLog` | Trennvorschlag in „Zu prüfen“ verworfen |
| 4903 | Warning | `Web.Client/Classification/SplitSuggestionLog` | Antwort auf den Trennvorschlag fehlgeschlagen: Code |
| 4950 | Debug | `Web.Client/Start/StartLog` | Teil der Startseite geladen: Teil (`recent`, `inputs`), Anzahl der Einträge |
| 4951 | Warning | `Web.Client/Start/StartLog` | Teil der Startseite nicht ladbar: Teil (`recent`, `inputs`) |
| 4450 | Debug | `Web.Client/Readings/ReadingsClientLog` | Letzte Messungen geladen: Anzahl |
| 4451 | Information | `Web.Client/Readings/ReadingsClientLog` | Messung gespeichert: Quelle (`manual`, `photo`), Ausgang |
| 4452 | Information | `Web.Client/Readings/ReadingsClientLog` | Wert sieht ungewöhnlich aus, Bestätigung erfragt: Art der Auffälligkeit |
| 4453 | Debug | `Web.Client/Readings/ReadingsClientLog` | Messformular nicht gesendet: Grund (`value`, `day`) |
| 4454 | Warning | `Web.Client/Readings/ReadingsClientLog` | Messungs-Aufruf fehlgeschlagen: Vorgang (`load`, `save`, `photo-upload`, `photo-proposal`, `photo-save`); Status steht in 4790 |
| 4460 | Information | `Web.Client/Readings/ReadingsClientLog` | Zählerfoto hochgeladen |
| 4461 | Information | `Web.Client/Readings/ReadingsClientLog` | Vorschlag aus dem Zählerfoto da: Status (`Found`, `NotFound`), Anzahl Abfragen |
| 4462 | Warning | `Web.Client/Readings/ReadingsClientLog` | Vorschlag aus dem Zählerfoto nach der letzten Abfrage nicht fertig: Anzahl Abfragen |
| 4463 | Debug | `Web.Client/Readings/ReadingsClientLog` | Vorschlag aus dem Zählerfoto zur Korrektur ins Handformular übernommen |
| 4470 | Debug | `Web.Client/Readings/ReadingsClientLog` | HA-Quelle geladen: Token gespeichert ja/nein, Anzahl Verträge |
| 4471 | Information | `Web.Client/Readings/ReadingsClientLog` | HA-Quelle gespeichert: Token geändert ja/nein |
| 4472 | Information | `Web.Client/Readings/ReadingsClientLog` | HA-Quelle entfernt |
| 4473 | Information | `Web.Client/Readings/ReadingsClientLog` | Sensorzuordnung geändert: zugeordnet ja/nein |
| 4474 | Information | `Web.Client/Readings/ReadingsClientLog` | HA getestet: Verbindungsstatus, Anzahl angebotener Sensoren |
| 4475 | Warning | `Web.Client/Readings/ReadingsClientLog` | HA-Aufruf fehlgeschlagen: Vorgang (`load`, `save`, `test`, `mapping`, `disconnect`); Status steht in 4790 |
| 4550 | Debug | `Web.Client/Supply/History/HistoryClientLog` | Verlauf geladen: Zeitraum, Ansicht, Anzahl Zeilen, Anzahl Diagrammpunkte |
| 4551 | Warning | `Web.Client/Supply/History/HistoryClientLog` | Verlauf nicht geladen; Status steht in 4790 |
| 4552 | Debug | `Web.Client/Supply/History/HistoryClientLog` | Diagramm per Tastatur bedient: Taste, neuer Punkt (Index), Anzahl Punkte – nie der Wert |
| 4553 | Debug | `Web.Client/Supply/History/HistoryClientLog` | Verlauf ohne Diagramm (zu wenige Werte): Ansicht, Anzahl Werte |
| 5000 | Error | `Application/Processing/ProcessingLog` | Für die Stufe des geholten Jobs ist kein `IStageRunner` registriert: Stufe, Dokument-Id, Ergebnis (`RetryScheduled`, `GivenUp`, `ClaimLost`); der Versuch zählt als Fehlschlag mit Wartezeit, die Warteschlange läuft weiter (Fehler beim Speichern: 2107) |
| 5001 | Information | `Application/Processing/ProcessingLog` | Dokument wurde während seines Versuchs endgültig entfernt (Papierkorb); die Dateien, die der Versuch danach noch schrieb, sind gelöscht: Dokument-Id |
| 5002 | Warning | `Application/Processing/ProcessingLog` | Nach einem Versuch nicht prüfbar, ob das Dokument noch existiert, oder dessen übrige Dateien nicht löschbar: Dokument-Id, Ausnahmetyp; übrige Dateien kosten nur Platz |
| 5100 | Information | `Application/Accounts/AccountsLog` | Haushalt eingerichtet: Verwalter-Id, Anzahl übernommener Dokumente ohne Besitzer (M1) |
| 5101 | Warning | `Application/Accounts/AccountsLog` | Einrichtung abgelehnt, Haushalt schon eingerichtet |
| 5102 | Information | `Application/Accounts/AccountsLog` | Einladung erzeugt: Konto-Id des Verwalters, Ablaufzeit (nie der Link) |
| 5103 | Information | `Application/Accounts/AccountsLog` | Einladung angenommen: Id des neuen Mitglieds |
| 5104 | Information | `Application/Accounts/AccountsLog` | Mitglied entfernt: Konto-Id des Verwalters, Id des Mitglieds |
| 5105 | Information | `Application/Accounts/AccountsLog` | Rücksetzlink erzeugt: Konto-Id des Verwalters, Id des Mitglieds, Ablaufzeit |
| 5106 | Information | `Application/Accounts/AccountsLog` | Passwort per Rücksetzlink neu gesetzt: Konto-Id |
| 5107 | Warning | `Application/Accounts/AccountsLog` | Passwort per Notfall-Code neu gesetzt, neuer Code ausgegeben: Konto-Id |
| 5108 | Warning | `Application/Accounts/AccountsLog` | Notfall-Reset abgelehnt (unbekanntes Konto oder falscher Code) |
| 5109 | Information | `Application/Accounts/AccountsLog` | Passwort geändert: Konto-Id |
| 5110 | Information | `Application/Accounts/AccountsLog` | „Auf allen Geräten abmelden“: Konto-Id |
| 5111 | Warning | `Application/Accounts/AccountsLog` | Verwalter-Aktion eines Mitglieds abgelehnt (403): Konto-Id, Aktion (`invite`, `list-members`, `remove-member`, `reset-link`) |
| 5112 | Information | `Application/Accounts/AccountsLog` | Hinweis auf Zurücksetzen durch den Verwalter bestätigt: Konto-Id |
| 5113 | Warning | `Application/Accounts/AccountsLog` | Änderung abgelehnt, weil das angemeldete Konto entfernt wurde (Cookie noch nicht geprüft): Konto-Id, Vorgang (`upload`, `set-privacy`, `change-password`, `acknowledge-reset`, `edit-fields`, `confirm`, `set-editors`, `keep-duplicate`, `delete-duplicate`, `create-entry`, `rename-entry`, `merge-entries`) |
| 5114 | Information | `Application/Accounts/AccountsLog` | Einstellung „Nach dem Bearbeiten behalten“ geändert: Konto-Id, Fassungsregel (`VersionPolicy`: `KeepBoth`, `EditedOnly`, `OriginalOnly`) |
| 5115 | Warning | `Application/Accounts/AccountsLog` | Mitglied entfernt, obwohl sein iCloud-Kalender nicht getrennt werden konnte (M5; nur nach gelungenem Löschen des Kontos, direkt vor 5104): Konto-Id des Verwalters, Id des Mitglieds, Grund (`unreachable` = Netz/Drosselung, `timeout` = Zeitbudget von 20 s verbraucht (zählt ab Beginn des Trennens, bricht aber nur iCloud-Anfragen ab), `reconnected` = das Mitglied hat dreimal während des Trennens neu verbunden, sonst Ausnahmetyp), Anzahl gemerkter Termine, die höchstens im Kalender bleiben (ein abgebrochener Durchgang behält schon gelöschte gemerkt; `(null)`, wenn nicht zählbar). Entfernen hat Vorrang; das Löschen des Kontos nimmt Verbindung und gemerkte Termine mit. Bei Netz/Drosselung steht vorher 5920; gelingt das Trennen, steht statt 5115 nur 5919 (beide mit der Id des Mitglieds) |
| 5120 | Information | `Application/Documents/DocumentPrivacyLog` | Besitzer hat „privat“ umgestellt: Dokument-Id, neuer Wert, Konto-Id |
| 5200 | Information | `Application/Recognition/RecognitionLog` | Erkennung beginnt: Dokument-Id, Versuch Nr. |
| 5201 | Information | `Application/Recognition/RecognitionLog` | Dokument erkannt: Dauer in ms, Anzahl Beispiele, Anzahl von den Prüfungen verworfener Werte |
| 5202 | Information | `Application/Recognition/RecognitionLog` | Erkennung übersprungen: Dokument-Id, Grund (`confirmed`, `no-owner`, `no-text`) |
| 5203 | Warning | `Application/Recognition/RecognitionLog` | Erkennungsversuch fehlgeschlagen: technischer Grund (Ausnahmetyp, ggf. HTTP-Status), Zeitpunkt des nächsten Versuchs |
| 5204 | Warning | `Application/Recognition/RecognitionLog` | Erkennung nach dem letzten Versuch aufgegeben; das Dokument bleibt „Done“ ohne Angaben |
| 5205 | Information | `Application/Recognition/RecognitionLog` | Dokument wurde während der Erkennung bestätigt; Ergebnis verworfen |
| 5206 | Debug | `Application/Recognition/RecognitionLog` | erkannter Wert verworfen, weil der Text ihn nicht stützt: Feld (`correspondent`, `date`, `amount`, `tags`), Dokument-Id – nie der Wert |
| 5207 | Information | `Application/Recognition/RecognitionLog` | Dokument als mögliches Duplikat markiert: Dokument-Id, Id des ähnlichen Dokuments |
| 5208 | Warning | `Application/Recognition/RecognitionLog` | Duplikatprüfung fehlgeschlagen (nur Ausnahmetyp); das Dokument bleibt ohne Hinweis |
| 5209 | Information | `Application/Recognition/RecognitionLog` | Bestand zur Erkennung eingereiht: Anzahl |
| 5210 | Warning | `Application/Recognition/RecognitionLog` | Erkennungsversuch hat seinen Job verloren (anderer Worker oder Dokument gelöscht); Ergebnis verworfen |
| 5211 | Error | `Application/Recognition/RecognitionLog` | Fehlschlag der Erkennung nicht gespeichert (nur Ausnahmetyp); der Job läuft nach Ablauf seiner Sperre erneut |
| 5212 | Information | `Application/Recognition/RecognitionLog` | Dokument wurde während der Erkennung geteilt; Ergebnis verworfen, Job sofort erneut mit den Listen des Haushalts (ADR-0023, Nachtrag) |
| 5213 | Information | `Application/Recognition/RecognitionLog` | Dokument wurde während der Erkennung weitergegeben; Ergebnis verworfen, Job zurückgegeben (zählt nicht), läuft mit den Listen des neuen Besitzers (ADR-0024) |
| 5214 | Information | `Application/Recognition/RecognitionLog` | Erkennung zurückgegeben, weil Ollama länger als erlaubt belegt war (`LlmBusyException`): Dokument-Id, ob zurückgegeben; Versuch zählt nicht |
| 5250 | Information | `Application/Classification/ClassificationLog` | Angaben eines Dokuments bearbeitet (gelten als bestätigt): Dokument-Id, Konto-Id |
| 5251 | Information | `Application/Classification/ClassificationLog` | Angaben bestätigt: Dokument-Id, Konto-Id |
| 5252 | Information | `Application/Classification/ClassificationLog` | Bearbeiter gesetzt: Dokument-Id, Konto-Id des Besitzers, Anzahl Bearbeiter |
| 5253 | Information | `Application/Classification/ClassificationLog` | Mögliches Duplikat behalten (Hinweis entfernt): Dokument-Id, Konto-Id |
| 5254 | Information | `Application/Classification/ClassificationLog` | Mögliches Duplikat vom Besitzer in den Papierkorb gelegt (statt gelöscht): Dokument-Id, Konto-Id |
| 5255 | – | – | entfallen (M4b); Nummer bleibt reserviert, nicht wiederverwenden (das Dokument geht in den Papierkorb, siehe 5254 und 5600) |
| 5256 | Warning | `Application/Classification/ClassificationLog` | Änderung an einem Dokument abgelehnt: Konto-Id, Ergebnis (`NotFound`, `Forbidden`, `Invalid`, `Conflict`), Vorgang (`edit-fields`, `confirm`, `set-editors`, `keep-duplicate`, `delete-duplicate`, `move-to-trash`, …), Dokument-Id; `Conflict` bei `edit-fields`/`confirm`: Erkennungsstatus anders als der, mit dem die Seite die Angaben geladen hat; bei `move-to-trash`/`delete-duplicate` auch: eine gespeicherte Bearbeitung verschiebt noch ihre Dateien |
| 5257 | Information | `Application/Classification/ClassificationLog` | Listeneintrag gefunden oder angelegt: Konto-Id, Eintrag-Id, Liste (`Correspondent`, `DocumentType`, `Tag`) – nie der Name |
| 5258 | Information | `Application/Classification/ClassificationLog` | Listeneintrag umbenannt: Konto-Id, Eintrag-Id, Liste |
| 5259 | Information | `Application/Classification/ClassificationLog` | Listeneinträge zusammengeführt: Konto-Id, Anzahl Quellen, Liste, Ziel-Id |
| 5260 | Warning | `Application/Classification/ClassificationLog` | Listenänderung abgelehnt: Konto-Id, Ergebnis (`NotFound`, `Forbidden`, `Invalid`), Vorgang (`create-entry`, `rename-entry`, `merge-entries`), Liste |
| 5261 | Information | `Application/Classification/ClassificationLog` | „Passt so“: Besitzer behält ein Dokument unklarer Herkunft: Dokument-Id, Konto-Id |
| 5280 | Information | `Application/Documents/DocumentIntakeLog` | Upload abgelehnt, weil der Hochladende dieselbe Datei (SHA-256 des Originals) schon sehen darf: Konto-Id, Id des vorhandenen Dokuments |
| 5300 | Information | `Application/Documents/DocumentIntakeLog` | Datei eines Hintergrund-Eingangs still verworfen, weil der Besitzer sie schon hat (SHA-256): Quelle, Konto-Id, Id des vorhandenen Dokuments – kein Dateiname |
| 5301 | Warning | `Application/Documents/DocumentIntakeLog` | Datei nicht angenommen, Besitzer entfernt: Quelle, Konto-Id |
| 5302 | Warning | `Application/Documents/DocumentIntakeLog` | Datei unbekannten Besitzers nicht angenommen, weil es keinen Verwalter gibt: Quelle |
| 5303 | Information | `Application/Documents/DocumentIntakeLog` | Dokument unklarer Herkunft weitergegeben: Konto-Id, Dokument-Id, neuer Besitzer, ob die Erkennung neu eingereiht wurde, Anzahl verworfener Listeneinträge (für die Zielsicht unsichtbar) |
| 5400 | Information | `Application/Inputs/Mail/MailLog` | Mail verarbeitet: Anzahl neuer Dokumente, Ergebnis (`document`, `no-document`, `spam`, `already-imported`, `already-spam`) – nie Absender, Betreff, Text |
| 5401 | Warning | `Application/Inputs/Mail/MailLog` | LLM-Prüfung einer Mail unbrauchbar (zählt als Fehlschlag der Mail): Ausnahmetyp |
| 5402 | Information | `Application/Inputs/Mail/MailLog` | Teil einer Mail ist kein Dokument und wurde ausgelassen: angegebener Medientyp ohne Parameter (z. B. `image/png`) – nie der Dateiname |
| 5403 | Warning | `Application/Inputs/Mail/MailLog` | Verschieben einer Mail fehlgeschlagen: Ziel (`Processed`, `Spam`, `Failed`), Ausnahmetyp; ein späterer Lauf verschiebt sie |
| 5404 | Warning | `Application/Inputs/Mail/MailLog` | Mail nach 3 Fehlschlägen in `NoMorePaper-Fehler` gelegt: Anzahl Fehlschläge |
| 5405 | Warning | `Application/Inputs/Mail/MailLog` | Annahme einer Mail fehlgeschlagen: Ausnahmetyp, Fehlschlag n von 3 |
| 5406 | Warning | `Application/Inputs/Mail/MailLog` | Lokales LLM nicht verfügbar, Lauf endet: Anzahl Mails, die unberührt im Posteingang bleiben |
| 5407 | Information | `Application/Inputs/Mail/MailLog` | Zeitbudget des Laufs (5 min) erreicht: Anzahl verarbeiteter Mails |
| 5408 | Information | `Application/Inputs/Mail/MailLog` | Lauf über das Postfach: Mails, neue Dokumente, ohne Dokument, aussortiert, Dauer in ms |
| 5409 | Warning | `Application/Inputs/Mail/MailLog` | Mails nicht aus dem Posteingang verschiebbar: Anzahl; sie bleiben, der nächste Lauf versucht nur das Verschieben (Problem `StuckItems`) |
| 5500 | Information | `Application/Editing/EditingLog` | Bearbeitung eingereiht: Art, Konto-Id, Dokument-Id |
| 5501 | Information | `Application/Editing/EditingLog` | Bearbeitung abgelehnt, weil ein Auftrag des Dokuments läuft oder wartet: Art, Dokument-Id |
| 5502 | Warning | `Application/Editing/EditingLog` | Bearbeitung abgelehnt: Art, Grund |
| 5503 | Information | `Application/Editing/EditingLog` | Eigentümer hat die Fassungswahl für ein Dokument getroffen: Richtlinie, Dokument-Id |
| 5504 | Warning | `Application/Editing/EditingLog` | Datei im Papierkorb, aber nicht verschiebbar: Art, Eintrag-Id, Ausnahmetyp |
| 5505 | Information | `Application/Editing/EditingLog` | Bearbeitung läuft: Art, Dokument-Id, Versuch |
| 5506 | Information | `Application/Editing/EditingLog` | Bearbeitung gespeichert: Art, Dauer in ms, Seiten |
| 5507 | Warning | `Application/Editing/EditingLog` | Versuch der Bearbeitung fehlgeschlagen: Grund, nächster Versuch |
| 5508 | Error | `Application/Editing/EditingLog` | Bearbeitung nach dem letzten Versuch aufgegeben; die bisherige Fassung bleibt |
| 5509 | Information | `Application/Editing/EditingLog` | Bearbeitung abgeschlossen: Dateien an ihrem Platz |
| 5510 | Information | `Application/Editing/EditingLog` | Zerlegung: Teil n ist das Dokument mit Id |
| 5511 | Information | `Application/Editing/EditingLog` | Seiteninformation gespeichert: Seiten |
| 5512 | Information | `Application/Editing/EditingLog` | Seitenbacklog: Anzahl wartender Dokumente |
| 5513 | Warning | `Application/Editing/EditingLog` | Dateien einer Bearbeitung nicht entfernbar: Ausnahmetyp; nur Platz geht verloren |
| 5514 | Information | `Application/Editing/EditingLog` | Wartende Seitenanalyse durch eine Bearbeitung ersetzt: Dokument-Id |
| 5515 | Information | `Application/Editing/EditingLog` | Richtlinie gewählt, ein neues Archiv ist eingereiht: Richtlinie, Dokument-Id |
| 5516 | Information | `Application/Editing/EditingLog` | Richtlinie des Dokuments umgestellt, weil die Bearbeitung die bearbeitete Fassung behält (Anhängen unter „nur Original“ → „beides“): Art, Richtlinie, Dokument-Id |
| 5600 | Information | `Application/Trash/TrashLog` | Besitzer hat ein Dokument in den Papierkorb gelegt: Dokument-Id, Konto-Id, Papierkorb-Eintrag-Id |
| 5601 | Information | `Application/Trash/TrashLog` | Auftrag und geplante Bearbeitung eines Dokuments verworfen, weil es in den Papierkorb ging: Dokument-Id |
| 5610 | Information | `Application/Trash/TrashLog` | Eintrag des Papierkorbs wiederhergestellt: Eintrag-Id, Art, Dokument-Id |
| 5611 | Information | `Application/Trash/TrashLog` | Bearbeitete Fassung in den Papierkorb, gegen die wiederhergestellte getauscht: Eintrag-Id |
| 5612 | Information | `Application/Trash/TrashLog` | Dokument aus dem Papierkorb zurück, Auftrag der Stufe neu eingereiht: Stufe, Dokument-Id |
| 5613 | Information | `Application/Trash/TrashLog` | Archiv aus der wiederhergestellten bearbeiteten Fassung neu erzeugt: Dokument-Id |
| 5614 | Information | `Application/Trash/TrashLog` | Dokument behält wieder beide Fassungen: Art, Dokument-Id |
| 5615 | Warning | `Application/Trash/TrashLog` | Konto abgewiesen: Ergebnis, Aktion, Eintrag-Id, Grund |
| 5616 | Error | `Application/Trash/TrashLog` | Wiederherstellen fehlgeschlagen; die Dateien wurden zurückverschoben: Ausnahmetyp |
| 5617 | Error | `Application/Trash/TrashLog` | Wiederherstellen und Zurückverschieben fehlgeschlagen: Ausnahmetyp; Archivordner prüfen |
| 5618 | Information | `Application/Trash/TrashLog` | Papierkorb-Eintrag endgültig entfernt: Art, Eintrag-Id |
| 5619 | Information | `Application/Trash/TrashLog` | Dokument endgültig gelöscht: Anzahl Papierkorb-Einträge |
| 5620 | Warning | `Application/Trash/TrashLog` | Dateien nach dem endgültigen Entfernen übrig: Ausnahmetyp; sie kosten nur Platz |
| 5621 | Information | `Application/Trash/TrashLog` | Konto hat einen Eintrag endgültig entfernt: Konto-Id, Eintrag-Id |
| 5622 | Information | `Application/Trash/TrashLog` | Konto hat den Papierkorb geleert: Konto-Id, Anzahl |
| 5623 | Information | `Application/Trash/TrashLog` | Fällige Einträge endgültig entfernt: Anzahl |
| 5624 | Warning | `Application/Trash/TrashLog` | Eintrag nennt ein Dokument, das nicht im Papierkorb liegt; nur der Eintrag wurde entfernt |
| 5625 | Information | `Application/Trash/TrashLog` | Eintrag bleibt vorerst: eine Bearbeitung des Dokuments ist geplant oder läuft |
| 5700 | Information | `Application/Separation/SeparationLog` | Suche nach Dokumenten im Stapel gestartet: Dokument-Id, Versuch |
| 5701 | Information | `Application/Separation/SeparationLog` | Stapel enthält vermutlich n Dokumente: Teile, leere Seiten, Dauer in ms |
| 5702 | Information | `Application/Separation/SeparationLog` | Stapel ist ein Dokument: Seiten, Dauer in ms |
| 5703 | Warning | `Application/Separation/SeparationLog` | Lokales LLM ohne Antwort (Ausnahmetyp); nur die Seitenzeichen zählen |
| 5704 | Warning | `Application/Separation/SeparationLog` | LLM beschäftigt; Trennung wartet auf den nächsten Anspruch: Dokument-Id, zurückgegeben (ja/nein) |
| 5705 | Warning | `Application/Separation/SeparationLog` | Trennungsversuch fehlgeschlagen: Versuch, Grund, nächster Versuch |
| 5706 | Warning | `Application/Separation/SeparationLog` | Trennung nach dem letzten Versuch übersprungen; die Erkennung läuft ohne Vorschlag weiter |
| 5707 | Warning | `Application/Separation/SeparationLog` | Trennungsversuch hat den Anspruch verloren; Ergebnis verworfen |
| 5708 | Error | `Application/Separation/SeparationLog` | Ergebnis der Trennung nicht speicherbar: Ausnahmetyp |
| 5710 | Information | `Application/Separation/SeparationLog` | Konto hat den Trennvorschlag angenommen: Konto-Id, Dokument-Id, Teile |
| 5711 | Information | `Application/Separation/SeparationLog` | Konto hat den Trennvorschlag verworfen: Konto-Id, Dokument-Id |
| 5800 | Information | `Application/Deadlines/DeadlineStageLog` | Fristensuche beginnt: Dokument-Id, Versuch |
| 5801 | Information | `Application/Deadlines/DeadlineStageLog` | Fristen gefunden: Dokument-Id, Anzahl, Dauer in ms, Zahl der von den Prüfungen verworfenen Werte |
| 5802 | Information | `Application/Deadlines/DeadlineStageLog` | Kein Signalwort mit Datum; das LLM wurde nicht gefragt: Dokument-Id |
| 5803 | Information | `Application/Deadlines/DeadlineStageLog` | Fristenstufe übersprungen: Dokument-Id, Grund (`no-owner`/`no-text`) |
| 5804 | Debug | `Application/Deadlines/DeadlineStageLog` | Wert einer erkannten Frist verworfen, der Text belegt ihn nicht: Feld (`kind`/`date`/`past`/`time`/`amount`), Dokument-Id |
| 5805 | Warning | `Application/Deadlines/DeadlineStageLog` | LLM beschäftigt; Fristen warten auf den nächsten Anspruch: Dokument-Id, zurückgegeben (ja/nein) |
| 5806 | Warning | `Application/Deadlines/DeadlineStageLog` | Fristenversuch fehlgeschlagen: Versuch, Dokument-Id, technischer Grund (Ausnahmetyp, bei `RecognitionException` mit festem Text wie HTTP-Status), nächster Versuch |
| 5807 | Warning | `Application/Deadlines/DeadlineStageLog` | Fristenstufe nach dem letzten Versuch aufgegeben; das Dokument bleibt fertig |
| 5808 | Warning | `Application/Deadlines/DeadlineStageLog` | Fristenversuch hat den Anspruch verloren; Ergebnis verworfen |
| 5809 | Error | `Application/Deadlines/DeadlineStageLog` | Ergebnis der Fristenstufe nicht speicherbar: Ausnahmetyp; der Auftrag läuft nach Ablauf der Sperre erneut |
| 5830 | Information | `Application/Deadlines/DeadlineLog` | Frist bestätigt: Frist-, Dokument-, Konto-Id |
| 5831 | Information | `Application/Deadlines/DeadlineLog` | Frist verworfen: Frist-, Dokument-, Konto-Id |
| 5832 | Information | `Application/Deadlines/DeadlineLog` | Frist erledigt: Frist-, Dokument-, Konto-Id |
| 5833 | Information | `Application/Deadlines/DeadlineLog` | Frist wieder geöffnet: Frist-, Dokument-, Konto-Id |
| 5834 | Information | `Application/Deadlines/DeadlineLog` | Frist geändert: Frist-, Dokument-, Konto-Id, Art (nie Text, Datum, Betrag) |
| 5835 | Information | `Application/Deadlines/DeadlineLog` | Frist von Hand angelegt: Frist-, Dokument-, Konto-Id, Art |
| 5836 | Warning | `Application/Deadlines/DeadlineLog` | Friständerung abgelehnt: Konto-Id, Ergebnis (`NotFound`, `Invalid`, `Conflict`), Aktion, Frist-Id (leer beim Anlegen); ein unsichtbares oder nicht bearbeitbares Dokument meldet `DocumentChangeGuard` mit der Dokument-Id (Klassifizierungs-Ereignis) |
| 5837 | Information | `Application/Deadlines/DeadlineLog` | Fristarten eines Kontos gespeichert: Konto-Id, Anzahl Arten |
| 5838 | Warning | `Application/Deadlines/DeadlineLog` | Änderung der Fristarten abgelehnt: Konto-Id, Ergebnis |
| 5839 | Information | `Application/Deadlines/DeadlineLog` | Frist von Hand angelegt, die das Dokument genau so schon automatisch erkannt offen hat (gleiche Art, Datum, Uhrzeit und Beschreibung): statt einer zweiten wurde die erkannte bestätigt; Frist-, Dokument-, Konto-Id, Art |
| 5900 | Debug | `Application/Calendar/CalendarSyncLog` | Abgleich eines Kontos beginnt: Konto-Id, ob die Versionen verglichen werden (täglich) |
| 5901 | Information/Debug | `Application/Calendar/CalendarSyncLog` | Kalender eines Kontos abgeglichen: Konto-Id, geschrieben, gelöscht, unverändert, Dauer in ms (Information nur, wenn etwas geschrieben oder gelöscht wurde; der Abgleich läuft alle 5 min). Auch wenn Termine übersprungen wurden (dann folgt 5903) oder die Verbindung erst beim Festhalten des Ergebnisses als getrennt erkannt wird (dann folgt 5907); fällt die Trennung schon beim Schreiben oder vor dem Löschen auf, steht nur 5907; ein übersprungener Termin wird im nächsten Lauf wieder versucht. Wurde er beim täglichen Vergleich übersprungen, gilt der Vergleich als nicht erledigt: Dann vergleicht jeder Lauf die Versionen, bis alle Termine angenommen sind |
| 5902 | Debug | `Application/Calendar/CalendarSyncLog` | Kalender nicht abgeglichen: Konto-Id, Status (`AuthFailed` bis zur neuen Eingabe, `Throttled` 30 min ab der letzten Meldung) |
| 5903 | Warning | `Application/Calendar/CalendarSyncLog` | Abgleich eines Kontos fehlgeschlagen: Konto-Id, Problemwort (`auth`/`refused`/`conflict`/`throttled`/`no-calendar`/`network`/`protocol`/`secret`/`host`), neuer Status; ist die Verbindung inzwischen getrennt oder neu verbunden, statt dessen 5907 |
| 5904 | Warning | `Application/Calendar/CalendarSyncLog` | Gespeicherte Kalender-Zugangsdaten nicht lesbar (Schlüssel verloren oder Daten beschädigt): Konto-Id; Status `AuthFailed`, Problem `secret` |
| 5905 | Error | `Application/Calendar/CalendarSyncLog` | Host kann keine Termine schreiben (Zeitzone unbekannt): Ausnahmetyp; Status `Failing`, Problem `host`; nach dem Beheben den Worker neu starten (die Zeitzone wird nur einmal je Prozess gesucht) |
| 5906 | Information | `Application/Calendar/CalendarSyncLog` | Kalender unter neuer Adresse gefunden: Konto-Id. Anderer Pfad (gelöscht und neu angelegt): die alten Termine werden, soweit möglich, aus dem alten Kalender genommen und alle neu geschrieben. Gleicher Pfad auf anderem iCloud-Host: die Termine bleiben, nur ihre Adressen wechseln den Host; der nächste Lauf vergleicht die Versionen |
| 5907 | Information | `Application/Calendar/CalendarSyncLog` | Kalender während des Abgleichs getrennt oder ein anderer verbunden: Konto-Id; ein noch nicht geschriebener Termin wird nicht geschrieben, ein gerade geschriebener wieder gelöscht |
| 5908 | Debug | `Application/Calendar/CalendarSyncLog` | Termin im Kalender nicht wie erwartet (412, oder 404 beim Ändern eines Termins, der auf einem Gerät gelöscht wurde): Konto-Id; er wird überschrieben |
| 5909 | Debug | `Application/Calendar/CalendarSyncLog` | Abgleich aller Konten fertig: Konten, abgeglichen, fehlgeschlagen, Dauer in ms |
| 5910 | Error | `Application/Calendar/CalendarSyncLog` | Abgleich eines Kontos mit Ausnahme abgebrochen: Konto-Id, Ausnahmetyp; die anderen Konten laufen weiter. Die Verbindung bekommt, wenn möglich, Status `Failing`, Problem `internal` (ein Konto mit `AuthFailed` wird gar nicht erst abgeglichen) |
| 5911 | Information | `Application/Calendar/CalendarSyncLog` | Täglicher Vergleich: Anzahl im Kalender fehlender oder geänderter Termine, Konto-Id; sie werden neu geschrieben |
| 5912 | Debug | `Application/Calendar/CalendarSyncLog` | Kalender hat einen Termin nicht angenommen oder den täglichen Versionsvergleich nicht beantwortet: Konto-Id, Aktion (`put`/`delete`/`report`; bei `report` laufen Schreiben und Löschen ohne Vergleich weiter, der Vergleich bleibt fällig), Problem (`CalendarProblem`: `Refused` = 403/507, `Protocol` = andere Antwort, `NoCalendar` = 404/409 eines Termins, während der Kalender antwortet); die anderen laufen weiter, am Ende 5903 mit dem ersten Problemwort (`refused`/`protocol`), der Termin wird im nächsten Lauf wieder versucht |
| 5913 | Warning | `Application/Calendar/CalendarSyncLog` | Termin, der während des Trennens geschrieben wurde, nicht wieder löschbar: Konto-Id, Problem (`CalendarProblem`); er bleibt im alten Kalender |
| 5916 | Information | `Application/Calendar/CalendarConnectLog` | Kalender verbunden (iCloud hat die Zugangsdaten angenommen, beide verschlüsselt gespeichert): Konto-Id; nie Apple-ID, Passwort oder Kalenderadresse |
| 5917 | Information | `Application/Calendar/CalendarConnectLog` | Kalender verbinden fehlgeschlagen, nichts gespeichert: Konto-Id, Problem (`CalendarProblem`; `Auth` → Feld Passwort, alles andere → „nicht erreichbar“ am Feld Apple-ID) |
| 5918 | Debug | `Application/Calendar/CalendarConnectLog` | Kalender verbinden abgelehnt, ohne iCloud zu fragen: Apple-ID oder Passwort leer oder zu lang (254/128 Zeichen); Konto-Id, Ergebnis (`InvalidAppleId`/`InvalidPassword`) |
| 5919 | Information/Warning | `Application/Calendar/CalendarConnectLog` | Kalender getrennt, Verbindung und gemerkte Termine entfernt: Konto-Id, Anzahl gelöschter Termine, Anzahl im Kalender gebliebener (Warning, wenn > 0; auch Termine, die ein laufender Abgleich nach drei Durchgängen noch schrieb). Vorgemerkte, nie geschriebene Termine zählen nicht. Die Verbindung geht erst, wenn kein neu gemerkter Termin mehr da ist (Zeilensperre gegen den Abgleich); wurde inzwischen neu verbunden (anderer Tab), bleibt die neue Verbindung und es gibt kein 5919. Auch beim Entfernen eines Mitglieds durch den Verwalter (Konto-Id = Mitglied) |
| 5920 | Warning | `Application/Calendar/CalendarConnectLog` | Trennen verschoben, iCloud nicht erreichbar (`Network`/`Throttled`): Konto-Id, Problem; die Verbindung bleibt, damit die Termine später noch gelöscht werden können; auch die in diesem Durchgang schon gelöschten bleiben gemerkt (der nächste Versuch findet sie mit 404; der tägliche Vergleich 5911 kann sie bis dahin wieder anlegen). Beim Entfernen eines Mitglieds folgt 5115: Die Verbindung geht dann mit dem Konto, die Termine bleiben im Kalender |
| 5921 | Warning | `Application/Calendar/CalendarConnectLog` | Termine beim Trennen nicht löschbar: Konto-Id, erstes Problemwort (`auth`/`refused`/`protocol`/…/`secret` = Zugangsdaten nicht lesbar); sie bleiben im Kalender, die Verbindung wird trotzdem entfernt |
| 5950 | Information | `Application/Integration/IntegrationLog` | Zugriffsschlüssel angelegt: Konto-Id, Schlüssel-Id, ob private Fristen eingeschlossen sind; nie Name oder Token |
| 5951 | Warning | `Application/Integration/IntegrationLog` | Zugriffsschlüssel nicht angelegt: Konto-Id, Grund (`invalid-name`, `limit`) |
| 5952 | Information | `Application/Integration/IntegrationLog` | Zugriffsschlüssel widerrufen: Konto-Id, Schlüssel-Id |
| 5953 | Warning | `Application/Integration/IntegrationLog` | Widerruf eines Schlüssels, den das Konto nicht hat: Konto-Id, Schlüssel-Id |
| 5954 | Debug | `Application/Integration/IntegrationLog` | Schlüssel benutzt, Zeit der letzten Benutzung (auf die Stunde) geschrieben: Schlüssel-Id, Konto-Id, Stunde |
| 5955 | Debug | `Application/Integration/IntegrationLog` | `/api/v1/summary` beantwortet: Konto-Id, Zu prüfen, Neue (7 Tage), Offene, Überfällige |
| 5956 | Debug | `Application/Integration/IntegrationLog` | `/api/v1/deadlines` beantwortet: Konto-Id, Anzahl gelieferte von Anzahl offener Fristen |
| 6000 | Information | `Application/Contracts/Recognition/ContractsStageLog` | Vertragsstufe beginnt: Dokument-Id, Versuch |
| 6001 | Information | `Application/Contracts/Recognition/ContractsStageLog` | Dokument einem Vertrag zugeordnet: Dokument-, Vertrags-Id, wodurch (`linked`/`contract-number`/`meter-number`/`provider`/`new`), ob neuer Vorschlag, Zahl der Tarife (0/1) und Zählerstände, ob Preiserhöhung, Dauer in ms, Zahl verworfener Werte |
| 6002 | Information | `Application/Contracts/Recognition/ContractsStageLog` | Vertragsstufe hat nichts übernommen: Dokument-Id, Grund (`no-hints`, `no-owner`, `no-text`, `no-utility-document`, `none` = ohne Anbieter oder verknüpfter Vertrag nicht sichtbar, `ambiguous` = mehrere gleich gute Verträge, `linked` = verknüpfter Vertrag anderer Sparte, `new` = Vorschlag nicht anlegbar, `blocked` = Dokument wurde vom Vertrag gelöst oder der Vorschlag verworfen: kein neuer Vorschlag) |
| 6003 | Debug | `Application/Contracts/Recognition/ContractsStageLog` | Ein gelesener Wert steht so nicht im Text und wurde verworfen: Feld als festes Wort (`provider`, `contract-number`, `meter-number`, `period`, `consumption`, `meter-value`, `working-price`, `base-price`, `prices-from`, `old-price`, `cancel-by`, `vat`), Dokument-Id; nie der Wert |
| 6004 | Warning | `Application/Contracts/Recognition/ContractsStageLog` | LLM blieb belegt: Dokument-Id, ob der Auftrag zurückgegeben wurde; der Versuch zählt nicht |
| 6005 | Warning | `Application/Contracts/Recognition/ContractsStageLog` | Versuch fehlgeschlagen: Versuch, Dokument-Id, Grund (Ausnahmetyp oder fester Grund), nächster Versuch |
| 6006 | Warning | `Application/Contracts/Recognition/ContractsStageLog` | Vertragsstufe nach dem letzten Versuch aufgegeben: Dokument-Id, Versuch, Grund; das Dokument bleibt fertig, frühere Werte bleiben |
| 6007 | Warning | `Application/Contracts/Recognition/ContractsStageLog` | Versuch hat seinen Anspruch verloren (Bearbeitung, Erkennung neu, Papierkorb): Versuch, Dokument-Id; das Ergebnis wird verworfen |
| 6008 | Error | `Application/Contracts/Recognition/ContractsStageLog` | Ergebnis nicht speicherbar: Dokument-Id, Ausnahmetyp; der Auftrag läuft nach Ablauf der Sperre wieder |
| 6009 | Information | `Application/Contracts/Recognition/ContractsStageLog` | Besitzer, Privat-Schalter oder Vertrag des Dokuments änderte sich während der Stufe: Dokument-Id; nichts übernommen, der Auftrag ist sofort wieder fällig |
| 6010 | Information | `Application/Contracts/Recognition/ContractsStageLog` | Preiserhöhung angekündigt: Dokument-, Vertrags-Id, ob eine Sonderkündigungs-Frist geplant ist |
| 6100 | Information | `Application/Contracts/ContractLog` | Vertrag angelegt: Konto-Id, Vertrags-Id, Sparte |
| 6101 | Information | `Application/Contracts/ContractLog` | Vertrag bestätigt: Konto-Id, Vertrags-Id |
| 6102 | Information | `Application/Contracts/ContractLog` | Vertrag geändert: Konto-Id, Vertrags-Id |
| 6103 | Information | `Application/Contracts/ContractLog` | Vertrag beendet: Konto-Id, Vertrags-Id |
| 6104 | Information | `Application/Contracts/ContractLog` | Vertragsvorschlag verworfen: Konto-Id, Vertrags-Id |
| 6105 | Information | `Application/Contracts/ContractLog` | Dokument auf einen Vertrag gelegt: Konto-, Vertrags-, Dokument-Id |
| 6106 | Information | `Application/Contracts/ContractLog` | Dokument vom Vertrag gelöst: Konto-, Vertrags-, Dokument-Id |
| 6107 | Warning | `Application/Contracts/ContractLog` | Änderung am Vertrag abgelehnt: Konto-Id, Ergebnis (`NotFound`, `Forbidden`, `Invalid`, `Conflict`), Aktion als festes Wort, Vertrags-Id |
| 6108 | Information | `Application/Contracts/ContractLog` | Frist „Kündigung“ für das nächste Kündigungsdatum angelegt: Frist-, Vertrags-, Dokument-, Konto-Id |
| 6109 | Information | `Application/Contracts/ContractLog` | Frist „Kündigung“ angefragt, gibt es schon: Frist-, Vertrags-, Konto-Id |
| 6110 | Information | `Application/Contracts/ContractLog` | Tarif geprüft (bestätigt): Konto-, Tarif-, Vertrags-Id |
| 6111 | Information | `Application/Contracts/ContractLog` | Zählerwert geprüft (bestätigt): Konto-, Wert-, Vertrags-Id |
| 6112 | Information | `Application/Contracts/ContractLog` | Preishinweis ausgeblendet: Konto-, Hinweis-, Vertrags-Id |
| 6200 | Information | `Application/Supply/Readings/ReadingIngestLog` | Messung gespeichert: Zähler-Id, Quelle, Ausgang, Konflikt ja/nein |
| 6201 | Information | `Application/Supply/Readings/ReadingIngestLog` | Messung abgelehnt: Quelle, Grund |
| 6202 | Information | `Application/Supply/Readings/ReadingIngestLog` | Messung sieht ungewöhnlich aus, Rückfrage: Zähler-Id, Quelle, Art |
| 6203 | Warning | `Application/Supply/Readings/ReadingIngestLog` | Zweiter Schreiber war schneller (gleicher Tag und Zähler): Zähler-Id, erneuter Versuch |
| 6210 | Debug | `Application/Supply/Readings/ReadingIngestLog` | Vorschlag aus dem Zählerfoto: Vertrags-Id, Status |
| 6220 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | HA-Quelle gespeichert: Konto-Id, Zugang ersetzt ja/nein |
| 6221 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | HA-Quelle nicht gespeichert: Konto-Id, Grund |
| 6222 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | HA-Quelle entfernt: Konto-Id |
| 6223 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | Sensorzuordnung gespeichert: Vertrags-Id, zugeordnet ja/nein |
| 6224 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | Sensorzuordnung abgelehnt: Vertrags-Id, Grund |
| 6225 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | HA getestet: Konto-Id, Status, Anzahl geprüfter Sensoren |
| 6226 | Warning | `Application/Supply/Readings/HomeAssistant/HaLog` | Zugangstoken nicht lesbar (Schlüsselring verloren?): Konto-Id; muss neu eingegeben werden |
| 6227 | Warning | `Application/Supply/Readings/HomeAssistant/HaLog` | Sensor lieferte keinen Wert: Vertrags-Id, Status |
| 6228 | Information | `Application/Supply/Readings/HomeAssistant/HaLog` | HA-Abholung beendet: Anzahl gespeicherter Werte, Anzahl fehlgeschlagener Sensoren |
| 6229 | Warning | `Application/Supply/Readings/HomeAssistant/HaLog` | HA-Abholung für ein Konto oder einen Sensor fehlgeschlagen (nur Ausnahmetyp; Konto-Id oder leer bei Sensor); die anderen laufen weiter |
| 6400 | Debug | `Application/Cancellation/CancellationLog` | Schreiben in der Vorschau: Konto-, Vertrags-Id, Art, Anzahl fehlender Pflichtangaben |
| 6401 | Information | `Application/Cancellation/CancellationLog` | Kündigungsschreiben als PDF erzeugt und am Vertrag abgelegt: Konto-, Vertrags-, Dokument-Id, Art |
| 6402 | Information | `Application/Cancellation/CancellationLog` | PDF abgelehnt, Pflichtangaben fehlen: Konto-, Vertrags-Id, Art, Anzahl |
| 6403 | Warning | `Application/Cancellation/CancellationLog` | Schreiben nicht abgelegt: Konto-, Vertrags-Id, Grund als festes Wort (Intake-/Verknüpfungsergebnis) |
| 6404 | Information | `Application/Cancellation/CancellationLog` | Anschriften des Kontos gespeichert: Konto-Id, Absender gesetzt, Lieferstelle gesetzt – nie Inhalte |
| 6405 | Debug | `Application/Cancellation/CancellationLog` | Anschriften des Kontos gelesen: Konto-Id |
| 6406 | Warning | `Application/Cancellation/CancellationLog` | Speichern der Anschriften abgelehnt, ein Wert zu lang: Konto-Id |
| 6300 | Debug | `Application/Supply/History/HistoryLog` | Verlauf gebaut: Vertrags-Id, Zeitraum, Ansicht, Schritt (Monat/Jahr), Anzahl Punkte, Zusammenfassung ja/nein – nie Preis, Verbrauch, Datum oder Anbieter |
| 6310 | Debug | `Application/Supply/Alerts/AlertsLog` | Hinweise eines Vertrags berechnet: Vertrags-Id, Anzahl Hinweise – nie Beträge oder Anbieter |
| 6311 | Information | `Application/Supply/Alerts/AlertsLog` | Hinweis-Einstellungen gespeichert: Konto-Id, drei Schalter (nie die Schwellen) |
| 6312 | Information | `Application/Supply/Alerts/AlertsLog` | Hinweis-Einstellungen abgelehnt, Schwelle außerhalb des Bereichs: Konto-Id |
| 6313 | Debug | `Application/Supply/Alerts/AlertsLog` | Verträge für die Integrations-API gelistet: Konto-Id, Anzahl |

Web.Client: Die Ereignisse erscheinen nur in der Browser-Konsole und enthalten nur Sprachkürzel,
Größen, Anzahlen, Statuscodes, Dauern und technische Fehlernamen – nie Dateinamen, Titel,
Suchbegriffe oder Dokumentinhalte.
In WASM gibt es keine `ActivitySource` und kein `Meter` (kein Exporter).

### Activities

| Name | Quelle | Ablauf |
|---|---|---|
| `nomorepaper.server.startup` | `NoMorePaper.Server` | Start-Aufgaben des Servers vor dem ersten Request |
| `nomorepaper.database.migrate` | `NoMorePaper.Infrastructure` | EF-Core-Migrationen anwenden (Kind von `server.startup`) |
| `nomorepaper.storage.write` | `NoMorePaper.Infrastructure` | eine Dokumentdatei atomar schreiben (Tag `nomorepaper.storage.kind`) |
| `nomorepaper.storage.archive_original` | `NoMorePaper.Infrastructure` | Original vom Eingang ins Archiv verschieben |
| `nomorepaper.documents.receive` | `NoMorePaper.Application` | ein Dokument annehmen (`IntakeDocument`, jede Quelle): Besitzer bestimmen, Eingang speichern, Dokument und Auftrag eintragen |
| `nomorepaper.inputs.run` | `NoMorePaper.Worker` | ein Lauf eines Hintergrund-Eingangs (`InputScheduler`); Tag `nomorepaper.inputs.kind` |
| `nomorepaper.search.query` | `NoMorePaper.Infrastructure` | eine Suche ausführen (Stämme, ggf. Ähnlichkeits-Rückfall) |
| `nomorepaper.worker.heartbeat` | `NoMorePaper.Worker` | ein Heartbeat in `worker_heartbeats` schreiben |
| `nomorepaper.processing.document` | `NoMorePaper.Application` | ein Verarbeitungsversuch eines Dokuments (OCR, Archiv speichern, abschließen); Tag `nomorepaper.processing.attempt` |
| `nomorepaper.recognition.document` | `NoMorePaper.Application` | ein Erkennungsversuch (Listen, Beispiele, LLM, Prüfungen, Zuordnung); Tag `nomorepaper.recognition.attempt` |
| `nomorepaper.separation.document` | `NoMorePaper.Application` | ein Versuch der Stapel-Trennung (Seitenzeichen, LLM, Vorschlag speichern); Tag `nomorepaper.separation.attempt` |
| `nomorepaper.deadlines.document` | `NoMorePaper.Application` | ein Versuch der Fristenstufe (Vorfilter, LLM, Prüfungen, Ersetzen); Tag `nomorepaper.deadlines.attempt` |
| `nomorepaper.contracts.document` | `NoMorePaper.Application` | ein Versuch der Vertragsstufe (Vorfilter, LLM, Prüfungen, Zuordnung, Schreiben); Tag `nomorepaper.contracts.attempt` |
| `nomorepaper.calendar.sync` | `NoMorePaper.Application` | Abgleich des Kalenders eines Kontos (`SyncCalendar`); Tag `nomorepaper.calendar.full` (Versionsvergleich ja/nein); Status `Error`, wenn der Abgleich fehlschlug oder abbrach |

### Messwerte

| Name | Art | Meter | Bedeutung |
|---|---|---|---|
| `nomorepaper.worker.heartbeat_failures` | Counter | `NoMorePaper.Worker` | nicht geschriebene Heartbeats |
| `nomorepaper.upload.rejected` | Counter | `NoMorePaper.Server` | abgelehnte Uploads, Tag `nomorepaper.upload.reason` (siehe Ereignis 1101) |
| `nomorepaper.request_guard.rejected` | Counter | `NoMorePaper.Server` | abgelehnte ändernde API-Anfragen, Tag `nomorepaper.request_guard.fetch_site` (siehe Ereignis 1200) |
| `nomorepaper.auth.sign_ins` | Counter | `NoMorePaper.Server` | Anmeldeversuche, Tag `nomorepaper.auth.outcome` (`succeeded`/`failed`/`locked`) |
| `nomorepaper.cancellation.letters` | Counter | `NoMorePaper.Application` | als PDF erzeugte Kündigungsschreiben, Tag `nomorepaper.cancellation.kind` (`Ordinary`, `PriceIncrease`, `Relocation`, seit M6) |
| `nomorepaper.documents.received` | Counter | `NoMorePaper.Application` | angenommene Dokumente, Tag `nomorepaper.inputs.source` (Quelle, seit M4) |
| `nomorepaper.inputs.skipped` | Counter | `NoMorePaper.Application` | nicht angenommene Dateien, Tags `nomorepaper.inputs.source`, `nomorepaper.inputs.reason` (`duplicate`, `owner-gone`, `no-administrator`) |
| `nomorepaper.inputs.received` | Counter | `NoMorePaper.Worker` | von Hintergrund-Eingängen angenommene Dokumente, Tag `nomorepaper.inputs.source` (`ScannerFolder`, `Mail`, `ICloud`) |
| `nomorepaper.inputs.failed` | Counter | `NoMorePaper.Worker` | Läufe mit Problem, Tags `nomorepaper.inputs.source`, `nomorepaper.inputs.problem` (`InputProblemKind`) |
| `nomorepaper.mail.assessed` | Counter | `NoMorePaper.Application` | vom LLM geprüfte Mails, Tag `nomorepaper.mail.verdict` (`spam`, `document`, `no-document`) |
| `nomorepaper.search.duration` | Histogramm (ms) | `NoMorePaper.Infrastructure` | Dauer einer Suche |
| `nomorepaper.storage.stored_bytes` | Counter (By) | `NoMorePaper.Infrastructure` | in die Dokumentablage geschriebene Bytes, Tag `nomorepaper.storage.kind` (`Original`/`Archive`/`Edited`) |
| `nomorepaper.processing.completed` | Counter | `NoMorePaper.Application` | erfolgreich verarbeitete Dokumente |
| `nomorepaper.processing.failed` | Counter | `NoMorePaper.Application` | fehlgeschlagene Versuche, Tag `nomorepaper.processing.outcome` (`retry`/`failed` = aufgegeben) |
| `nomorepaper.processing.duration` | Histogram (s) | `NoMorePaper.Application` | Dauer eines Versuchs, Tag `nomorepaper.processing.outcome` (`done`/`retry`/`failed`) |
| `nomorepaper.recognition.completed` | Counter | `NoMorePaper.Application` | Erkennungsstufen beendet, Tag `nomorepaper.recognition.outcome` (`recognized`/`skipped`) |
| `nomorepaper.recognition.failed` | Counter | `NoMorePaper.Application` | fehlgeschlagene Erkennungsversuche, Tag `nomorepaper.recognition.outcome` (`retry`/`given_up`) |
| `nomorepaper.recognition.duration` | Histogram (s) | `NoMorePaper.Application` | Dauer eines Erkennungsversuchs, Tag `nomorepaper.recognition.outcome` |
| `nomorepaper.recognition.rejected_values` | Counter | `NoMorePaper.Application` | von den Prüfungen verworfene Werte, Tag `nomorepaper.recognition.field` (`correspondent`/`date`/`amount`/`tags`) |
| `nomorepaper.recognition.duplicates` | Counter | `NoMorePaper.Application` | als mögliches Duplikat markierte Dokumente (Inhalt) |
| `nomorepaper.recognition.llm_duration` | Histogram (s) | `NoMorePaper.Infrastructure` | Dauer einer Anfrage an das lokale LLM (`/api/chat`) |
| `nomorepaper.separation.completed` | Counter | `NoMorePaper.Application` | beendete Trennstufen, Tag `nomorepaper.separation.outcome` (`suggested`/`none`/`skipped`) |
| `nomorepaper.separation.duration` | Histogram (s) | `NoMorePaper.Application` | Dauer eines Trennversuchs, Tag `nomorepaper.separation.outcome` (`suggested`/`none`) |
| `nomorepaper.deadlines.completed` | Counter | `NoMorePaper.Application` | beendete Fristenstufen, Tag `nomorepaper.deadlines.outcome` (`found`/`none`/`no-hints`/`skipped` = ohne Besitzer oder Text/`given_up` = nach dem letzten Fehlversuch) |
| `nomorepaper.deadlines.duration` | Histogram (s) | `NoMorePaper.Application` | Dauer eines Fristenversuchs, Tag `nomorepaper.deadlines.outcome` (wie oben, dazu `retry` = Fehlversuch mit weiteren Versuchen) |
| `nomorepaper.deadlines.rejected_values` | Counter | `NoMorePaper.Application` | von den Prüfungen verworfene Fristen oder Werte, Tag `nomorepaper.deadlines.field` (`kind`/`date`/`past`/`time`/`amount`) |
| `nomorepaper.contracts.completed` | Counter | `NoMorePaper.Application` | beendete Vertragsstufen, Tag `nomorepaper.contracts.outcome` (`matched`/`suggested`/`none`/`no-hints`/`skipped`/`given_up`) |
| `nomorepaper.contracts.duration` | Histogram (s) | `NoMorePaper.Application` | Dauer eines Versuchs der Vertragsstufe, Tag `nomorepaper.contracts.outcome` (wie oben, dazu `retry`) |
| `nomorepaper.contracts.rejected_values` | Counter | `NoMorePaper.Application` | von den Prüfungen verworfene Werte, Tag `nomorepaper.contracts.field` (Feldnamen wie bei 6003) |
| `nomorepaper.contracts.price_increases` | Counter | `NoMorePaper.Application` | gefundene Preiserhöhungen (je gespeichertem Ergebnis, ein Wiederholungslauf zählt erneut) |
| `nomorepaper.calendar.writes` | Counter | `NoMorePaper.Application` | in Kalender geschriebene oder dort gelöschte Termine, Tag `nomorepaper.calendar.operation` (`put`/`delete`) |
| `nomorepaper.calendar.failed` | Counter | `NoMorePaper.Application` | fehlgeschlagene Abgleiche eines Kontos, Tag `nomorepaper.calendar.problem` (`auth`/`throttled`/`network`/`protocol`; `internal` = Abgleich mit unerwartetem Fehler abgebrochen, siehe 5910) |
| `nomorepaper.api_tokens.rejected` | Counter | `NoMorePaper.Server` | abgelehnte Anfragen an `/api/v1`, Tag `nomorepaper.api_tokens.reason` (`missing`/`other-scheme`/`malformed`/`unknown`) |

## Health
- **Server** `/health`: 200, wenn die Datenbank erreichbar ist, sonst 503.
- **Worker** `/health` (interner Port 8080, nicht veröffentlicht): 200, wenn der letzte Heartbeat
  in der Datenbank höchstens 60 s alt ist (Intervall 15 s). Prüft so Schleife und Datenbank.
- Docker-Healthchecks rufen beide Endpunkte im Container auf (`docker-compose.yml`): der Server
  (Alpine) per `wget`, der Worker (Ubuntu-Image wegen OCRmyPDF) per `curl`.
