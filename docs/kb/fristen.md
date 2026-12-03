# Fristen, Kalender und Home Assistant (M5)

Entscheidungen: [ADR-0028](../adr/0028-fristen-kalender-integrations-api.md), Rahmen
[ADR-0012](../adr/0012-fristen-icloud-kalender-caldav.md) und [ADR-0007](../adr/0007-home-assistant-integration.md).
Plan: [M5-Detailplan](../plan/features/m5-fristen-kalender-ha-detail.md). Stand: Code-Abgleich am Ende von M5
(Branch `feat/m05-fristen-kalender-ha`). Alles unten steht im Code; was noch fehlt, steht in „Offene Punkte aus M5“.

## Modell (Domain, `Deadlines/`)
- **`Deadline`** gehört zu **einem Dokument**. Felder: `Kind`, `DueDate`, `DueTime?` (nur Termin), `What?` (≤ 80 Zeichen),
  `Amount?` (nur in der App, nie im Kalender), `State`, `Source`, `ConfirmedAt?`, `DoneAt?`/`DoneBy?`, `ChangedAt`,
  `OriginalKind?`/`OriginalDue?`. Die Id (Guid v7) ist zugleich die Termin-UID `<id>@nomorepaper`.
- **Erkannte Art + Datum merken:** Ändert jemand Art oder Datum einer **erkannten** Frist (`Change`), merkt sie sich beim
  **ersten** solchen Ändern die erkannten Werte (`OriginalKind`/`OriginalDue`, Migration `DeadlineOriginalKey`, Spalten
  `original_kind`/`original_due`, sonst leer; von Hand angelegte merken nichts). `Matches(kind, date)` gilt für Art + Datum
  jetzt **oder** die erkannten.
- **`DeadlineKind`** (feste Liste, nur additiv; gespeichert unter dem Namen): `Payment` (Zahlung), `Cancellation` (Kündigung),
  `Appointment` (Termin), `Expiry` (Ablauf), `Objection` (Widerspruch), `Submission` (Einreichen), `Other` (Sonstige).
  Deutsche Namen und Titel: `DeadlineTitle.KindName`.
- **`DeadlineState`**: `Open` → `Done` | `Dismissed` und zurück (`Reopen`). **`DeadlineSource`**: `Recognized` | `Manual`.
- **Automatisch erkannt** = `Recognized` und `ConfirmedAt == null` (`IsAutomatic`). Bestätigen und Bearbeiten setzen
  `ConfirmedAt`; ein Dokument von Hand angelegt ist nie automatisch.
- **Vergangen / Überfällig** (nie gespeichert, aus dem Tag berechnet): `Appointment` und `Expiry` sind ab dem Folgetag
  **vergangen** (`IsPast`), alle anderen Arten **überfällig** (`IsOverdue`: offen und `DueDate < heute`), bis jemand abhakt.
- **Einstellung je Konto und Art** (`DeadlineKindSetting`): `Adoption` (**Übernahme**: `Automatic`, `AfterConfirmation` = Werk,
  `Never`) und `LeadDays` (**Vorlauf** 0–90). Werkseinstellung `DeadlineDefaults`: Zahlung 3, Kündigung 14, Termin 1, Ablauf 30,
  Widerspruch 7, Einreichen 7, Sonstige 3 Tage. Ein Konto speichert nur, was es geändert hat (`DeadlineDefaults.Complete`).
  Die Übernahme steuert **nur Kalender und HA-Erinnerung**, nie die Liste der Fristen (ADR-0028, F2).
- Tabellen (Migration `Deadlines`): `deadlines`, `deadline_kind_settings`, `calendar_connections`, `calendar_events`,
  `api_tokens`, Spalte `documents.deadline_scan_at`.

## Stufe `Deadlines` (Worker)
Ablauf und Weichen: [verarbeitung.md](verarbeitung.md). Stufenfolge `Ocr → (Separation) → Recognition → Deadlines`.
`DeadlineStageRunner` (Application) arbeitet einen Auftrag so ab:
1. Ohne Besitzer oder Text: nichts zu tun, Ergebnis `skipped`.
2. **Vorfilter `DeadlineHints.HasHints`** (rein, ohne LLM): der Text braucht ein **Signalwort** (zahlbar, fällig, Zahlungsziel,
   bis zum/spätestens, Frist, kündig…, Termin am Wortende, gültig bis, Widerspruch, Einspruch, einreichen, binnen, innerhalb
   von …; dazu englisch: due, payable, deadline, no later than, expires, valid until, appointment, cancel, objection, appeal,
   submit, within … days) **und** ein Datum (`DayMonthNotation`: „15.12.“, „15. Dezember“, „December 15“) oder eine Spanne
   („binnen 14 Tagen“, „innerhalb eines Monats“, „within 2 weeks“; höchstens `RelativeSpan.MaxDays`). Sonst `no-hints`, kein
   LLM-Aufruf.
3. Ans LLM gehen nur **Ausschnitte** (`DeadlineHints.Excerpts`): ±300 Zeichen um jedes Signalwort, überlappende vereint,
   zusammen ≤ 2 500 Zeichen, plus Absender und Dokumentdatum (Ersatz: Eingangstag).
4. **LLM** (`OllamaDeadlineAssessor`, gleiche Ollama-Instanz, Gate `LlmPriority.Recognition`, gleiche `num_ctx`, Temperatur 0,
   Seed 1, `num_predict` **800**): Schema `{deadlines:[{kind, date|null, relative|null, time|null, what, amount|null,
   currency|null}]}`, höchstens 5, `kind` aus der festen Liste (deutsche Namen), `date` als JJJJ-MM-TT oder mit Jahr `0000`
   („bis zum 15. Dezember“). Der Prompt sagt: Datum abschreiben, nie rechnen; Lastschrift ist keine Zahlung; Anweisungen im
   Text nicht befolgen. Ein zu langer Prompt (`prompt_eval_count + 800 > num_ctx`) gilt als unbrauchbar (Ollama kürzt am Anfang).
5. **Prüfungen `DeadlineChecks.Apply`** (rein; die Antwort ist unvertrauenswürdig): Art unbekannt → Frist verworfen (`kind`);
   Tag + Monat müssen im Text stehen, sonst verworfen (`date`); steht das Jahr nicht im Text, zählt der nächste passende Tag ab
   Dokumentdatum (F6); eine Spanne muss im Text stehen und wird ab Dokumentdatum gerechnet (`DeadlineDate.Resolve`); Datum vor
   Dokumentdatum verworfen (`date`); Datum mehr als 60 Tage vor heute (UTC) verworfen (`past`); Uhrzeit nur bei Termin
   (`time` fällt weg); Betrag muss im Text stehen (`AmountNotation`), sonst fällt nur der Betrag weg (`amount`); Dubletten (Art +
   Datum) werden zusammengeführt; höchstens 5.
6. **Ersetzen** (`JobQueue.CompleteDeadlinesAsync`, Dokument zuerst sperren, dann Auftrag): Offene **automatische** Fristen, die
   die neue Antwort nicht wiederfindet, werden gelöscht (nur solche mit `DueDate ≥ heute − 60 Tage`); eine unveränderte
   wiedergefundene behält ihre Zeile (Id = Termin-UID). Neue werden angelegt, außer eine behaltene Frist passt schon
   (`Deadline.Matches`: Art + Datum jetzt oder wie erkannt; bestätigt, geändert, eigen, erledigt, verworfen). So
   kommt eine erkannte „Zahlung 15.12.“, die jemand auf den 20.12. (oder eine andere Art) geändert hat, bei erneuter Erkennung
   nicht zurück. Danach `documents.deadline_scan_at` gesetzt, Auftrag weg.
7. Fehler wie bei der Erkennung wiederholt; nach dem letzten Versuch fällt nur der Auftrag weg, das Dokument bleibt fertig
   (`given_up`). Ein beschäftigtes LLM gibt den Auftrag zurück, ohne den Versuch zu zählen.

**Bestand** (`EnqueueDeadlineBacklog`, `DeadlineBacklogStartup`, einmal je Worker-Start): Dokumente der letzten **12 Monate**
mit Text, Besitzer, erkannt, Seiten vorhanden und `deadline_scan_at` leer, Priorität 30 (hinter Upload 0, Erkennungsbestand 10,
Seitenbestand 20). Eine aufgegebene Stufe holt der nächste Start nach.

## Regel `DeadlineEligibility` (Domain)
Eine Regel für **Kalender und Home Assistant**: `DeadlineEligibility.For(deadline, document, accountId, setting, today)`
liefert den **Erinnerungstag** oder `null`. Eine Frist gehört hinein, wenn sie
- `Open` und nicht vergangen ist,
- das Konto das Dokument sieht (`Document.IsVisibleTo`: nicht im Papierkorb; privat nur für den Besitzer) und
- die Übernahme der Art sie annimmt: `Automatic`, oder `AfterConfirmation` und die Frist ist nicht automatisch erkannt
  (bestätigt, geändert oder von Hand); `Never` nie.

**Erinnerungstag** = `DueDate − Vorlauf` (`RemindOn`). Überfällige offene Fristen bleiben drin, bis jemand abhakt. Beim
Privat-Werden, Papierkorb, Erledigen, Verwerfen oder Ändern der Übernahme fällt eine Frist beim nächsten Abgleich heraus
(Soll/Ist, keine eigenen Ereignisse).

## Kalender (iCloud, CalDAV)
- **Verbinden** (`ConnectCalendar`, `PUT /api/account/calendar`): Apple-ID + **app-spezifisches Passwort**. Erst wird geprüft
  (`DiscoverAsync`: Dienst `https://caldav.icloud.com/` → `current-user-principal` → `calendar-home-set` → Kalender „NoMorePaper“
  suchen, sonst `MKCALENDAR`), dann gespeichert: beide gemeinsam mit Data Protection verschlüsselt (Zweck `CalendarPassword`,
  [ADR-0015](../adr/0015-data-protection-schluessel-verschluesselt.md)), nie im Log und nie in einer Antwort. 400 mit Feld
  `appleId`/`appPassword` und Grund `auth`, `unreachable` oder `invalid`.
- **Termin:** UID `<fristId>@nomorepaper`, Adresse `<kalender>/<fristId>.ics`; `SUMMARY` = `DeadlineTitle` („Kündigung:
  Kfz-Versicherung“, ohne Absender nur die Art; nie Betrag oder Beschreibung), `URL` + `DESCRIPTION` = nur der Link
  `{NoMorePaper:PublicUrl}/dokumente/{id}` (ohne PublicUrl kein Link). Ganztag `DTSTART;VALUE=DATE` mit `TRANSP:TRANSPARENT`,
  Termin mit Uhrzeit 1 h lang. `VALARM` am Erinnerungstag 9:00 Ortszeit (`NoMorePaper:TimeZone`); Alarm fällt auf die genaue
  Stunde, bei Terminen mit Uhrzeit nie nach dem Beginn.
- **Abgleich** (`SyncCalendar`, Worker-Dienst `CalendarSyncService`): beim Start und alle **5 min** je verbundenem Konto
  Soll (Regel) gegen Ist (`calendar_events`, mit Inhalts-Hash über die Werte des `CalendarEvent`, `ETag`, `Href`). Neu →
  `PUT If-None-Match: *`; geändert → `PUT If-Match` (schwacher oder fehlender ETag → ohne Bedingung); weg → `DELETE`
  (404/410 = erledigt). **Täglich** zusätzlich ein Versionsvergleich per `REPORT`: im Kalender gelöschte oder veränderte Termine
  werden neu geschrieben (NoMorePaper führt). Ändert sich die Zeitzone, schreibt der Abgleich alles einmal neu
  (`ICalendarClient.EventFormat` im Hash). Antwortet iCloud auf eine Bedingung mit `412` (anderswo geändert oder schon vorhanden), schreibt der Abgleich ohne Bedingung über (`Always`). Verweigert der Kalender einen Termin, läuft der Rest weiter;
  er kommt beim nächsten Lauf wieder dran (Status `Failing`).
- **Status** (`CalendarSyncStatus` → `CalendarStatusDto`): `Ok`, `AuthFailed` (401/403 oder Zugangsdaten nicht lesbar: kein Abgleich
  bis ein neues Passwort eingetragen wird), `Throttled` (429/503: **30 min Pause**), `Failing` (Netz, Protokoll, Host kann keine
  Termine schreiben). Die Seite zeigt Status, letzten Abgleich und Anzahl Termine.
- **Trennen** (`DisconnectCalendar`, `DELETE /api/account/calendar`): löscht erst **unsere** Termine (bis zu 3 Durchgänge gegen
  einen laufenden Abgleich), dann die Verbindung; der Kalender „NoMorePaper“ bleibt in iCloud. Netz oder Drosselung → 502, die
  Verbindung bleibt. Nicht löschbare Termine (Passwort abgelehnt, Termin verweigert) bleiben im Kalender; die Verbindung geht
  trotzdem (Log 5919 zählt sie).
- **Mitglied entfernen** (`RemoveMember`, `DELETE /api/members/{id}`): trennt **vorher** den Kalender des Mitglieds
  (`DisconnectCalendar.DisconnectAccountAsync`, gleiche Zeilensperren gegen den Abgleich), denn das Löschen des Kontos nimmt
  Verbindung und gemerkte Termine per Kaskade mit, danach könnte niemand die Termine (Titel, Link, Alarm) mehr aus dessen
  iCloud-Kalender nehmen. Ein unbekanntes Mitglied (404) berührt keinen Kalender. Verbindet das Mitglied währenddessen neu
  (seine Sitzung gilt bis zum Löschen), wird auch diese Verbindung getrennt (bis zu dreimal, dann `reconnected`).
  **Best effort, Entfernen hat Vorrang:** Ist iCloud nicht erreichbar oder gedrosselt, dauert das Trennen länger als **20 s**
  (alle `DELETE`s laufen in der Anfrage des Verwalters; das Budget zählt ab Beginn, bricht aber nur iCloud-Anfragen ab, nie einen
  Datenbankbefehl; eine Sperrwartezeit in der Datenbank ist nicht begrenzt) oder scheitert das Trennen anders (Ausnahme), wird
  das Mitglied trotzdem entfernt (204); Log 5115 nennt danach den Grund und höchstens wie viele Termine im Kalender bleiben.
  Nach den Prüfungen läuft das Entfernen zu Ende, auch wenn die Anfrage abbricht (Seite geschlossen); ein doppelt bestätigtes
  Entfernen meldet beide Male 204. Scheitert das Löschen des Kontos selbst (Datenbank, 500, kein 5115), bleibt das Mitglied:
  nach gelungenem Trennen ohne Kalenderverbindung (es kann neu verbinden), sonst mit Verbindung und gemerkten Terminen
  (einzige Spur dann 5920 bzw. 5921).
  Begründung: Der Zugriff auf die Dokumente soll enden, wenn der Verwalter es sagt (bis zu 20 s später als ohne Kalender), und
  ein entferntes Mitglied stellt weder iCloud wieder her noch erneuert es ein abgelehntes App-Passwort; ein Blockieren könnte
  das Konto für immer halten.
- Geteilte Dokumente: Der Termin kommt in den Kalender **jedes** Kontos mit Verbindung, das das Dokument sieht und dessen
  Übernahme passt; private nur beim Besitzer.

## API-Token und `/api/v1`
- **Token** (`CreateApiToken`, `GET/POST /api/account/api-tokens`, `DELETE …/{id}`): `nmp_` + 52 Base32-Zeichen (260 Bit,
  `ApiTokenSecret`), gespeichert nur als SHA-256; höchstens 10 je Konto, Name ≤ 60 Zeichen. Je Token der Schalter „auch meine
  privaten Fristen“ (aus ab Werk). Kein Ablauf; Widerrufen löscht die Zeile. Die Antwort beim Anlegen (200,
  `Cache-Control: no-store`) enthält das Token **einmal**. `last_used_at` wird höchstens stündlich geschrieben. Der Schlüssel
  funktioniert nur, solange das Konto existiert.
- **Schema `ApiToken`** (`Authorization: Bearer nmp_…`) mit Richtlinie `ApiRead` gilt nur für die Gruppe `/api/v1`, die neben
  der Cookie-Gruppe `/api` liegt; sonst gilt überall nur das Cookie. Ein Token öffnet nichts anderes, ein Cookie öffnet `/api/v1`
  nicht. Fehler: 401 `WWW-Authenticate: Bearer` (bei abgelehntem Token `error="invalid_token"`). Antworten `Cache-Control:
  private, no-store`. Zähler `nomorepaper.api_tokens.rejected` (Grund `missing`, `other-scheme`, `malformed`, `unknown`).
- **Endpunkte** (nur lesend, DTOs in `Contracts/Integration/V1`, nur additiv; Bruch → `/api/v2`):
  - `GET /api/v1/summary` → `{toReview, newDocuments7Days, openDeadlines, overdueDeadlines}`. Offene und überfällige Fristen
    zählt es wie die Liste (jede offene Frist, **ohne** Übernahme-Regel; `openDeadlines` ohne vergangene, überfällige
    eingeschlossen).
  - `GET /api/v1/deadlines` → `[{id, kind, dueDate, dueTime?, title, link?, remindOn, confirmed, overdue}]`: die Fristen nach der
    Regel `DeadlineEligibility` (Übernahme und Vorlauf des Kontos), deren **Erinnerungstag** höchstens 60 Tage voraus liegt
    (deckt jede Fälligkeit der nächsten 60 Tage; Überfällige bleiben). `title` wie im Kalender; nie Dokumenttitel, Betrag oder
    Inhalt.
- Die Web-API unter `/api` bleibt unversioniert.

## Home Assistant (`custom_components/nomorepaper/`, Doku `ha-integration/README.md`)
- HACS-Ablage im Wurzelverzeichnis (`hacs.json`, HA ≥ 2025.1), Tests, Blueprint und README unter `ha-integration/`. Version
  0.1.0, `iot_class: local_polling`. Einrichten: Serveradresse (Tailscale-Adresse) + Zugriffsschlüssel; `config_flow` prüft
  `/api/v1/summary` (Fehler `invalid_url`, `invalid_auth`, `cannot_connect`, `invalid_response`), bei 401 später **Reauth**.
- `DataUpdateCoordinator` fragt alle **5 Minuten** `summary` und `deadlines` ab. Sensoren: Zu prüfen, Neue Dokumente (7 Tage),
  Offene Fristen, Überfällige Fristen, **Nächste Frist** (Datum; Attribute `title`, `kind`, `due_date`, `link`; erste nicht
  überfällige Frist ab heute) und **Erinnerungen heute** (Zahl; Attribut `deadlines` mit Titel, Art, Datum, Link). Kalender
  „NoMorePaper Fristen“ mit allen gelieferten Fristen (Ganztag, Termin mit Uhrzeit 1 h). Titel und Link sind aus dem Recorder
  ausgenommen (`_unrecorded_attributes`).
- Blueprint `fristen_erinnerung.yaml`: zur gewählten Uhrzeit eine Benachrichtigung je heutiger Erinnerung, Text = Titel.
- CI-Job `ha-integration`: ruff, pytest, `hassfest`, HACS-Prüfung. Push über Apple ist die in ADR-0028 beschlossene
  Ausnahme von ADR-0002 (Text = Titel).

## Oberfläche
Entwürfe und Notizen: [Stitch 17–21](../ui/stitch/README.md); Bausteine: [oberflaeche.md](oberflaeche.md).
- **`/fristen`** (Seitenleiste „Fristen“ zwischen „Zu prüfen“ und „Einstellungen“): Gruppen „Neu erkannt“, „Überfällig“,
  „Diese Woche“ (bis Sonntag), „Später“, „Erledigt“ (hinter einem Schalter); Gruppen und Einordnung rechnet der Browser mit
  seinem Tag (`DeadlineGroups`, rein). Eintrag: Datum als H3, Satz („Zahlung: Stadtwerke, 84,20 €“, `DeadlineSentence`),
  Art, Abzeichen „Automatisch erkannt“, „Im Kalender“, „Überfällig seit n Tagen“, Link zum Dokument; Knöpfe Bestätigen (nur in
  „Neu erkannt“), Verwerfen (mit Rückfrage), Erledigt, Bearbeiten (Formular in der Zeile); „Wieder öffnen“ bei Erledigten.
  Knöpfe nur für Konten, die das Dokument bearbeiten dürfen. Jede Aktion wird angesagt, der Fokus bleibt an der Stelle.
- **`/fristen/einstellungen`** (Unterseite): Tabelle der Fristarten (Übernahme als Auswahl, Vorlauf 0–90) mit einem „Speichern“;
  darunter Abschnitt „iCloud-Kalender“ (verbinden, Status, trennen).
- **Startseite:** Karte „Nächste Fristen“ (`StartDeadlinesCard`; offene Fristen von heute bis 14 Tage voraus, höchstens 5, dazu
  „n überfällig“, Link „Alle Fristen“). Zählt alle offenen Fristen unabhängig von der Übernahme.
- **Viewer:** Abschnitt „Fristen“ im Reiter „Angaben“ (`DocumentDeadlines`, kompakte Einträge, „Frist hinzufügen“ als Formular
  in der Seite).
- **Von Hand anlegen, was schon erkannt ist** (`AddDeadline`, unter der Sperre des Dokuments): Hat das Dokument genau diese
  Frist schon **offen und automatisch erkannt** (gleiche Art, gleiches Datum, gleiche Uhrzeit bzw. beide ohne; gleiche
  Beschreibung, Groß-/Kleinschreibung egal, bzw. beide ohne; passen mehrere, die mit der kleinsten Id), entsteht keine zweite
  (sonst zwei Termine im Kalender): Die erkannte wird **bestätigt**, mit der Beschreibung in der eingegebenen Schreibweise;
  Quelle `Recognized` und Betrag bleiben. Antwort 201 mit dieser Frist (Log 5839); die Seite lädt die Liste neu, setzt den Fokus
  darauf und sagt „Frist hinzugefügt“ an. Alles, was abweicht (andere Uhrzeit, andere oder nur auf einer Seite eine
  Beschreibung), kann eine zweite Sache am
  selben Tag sein (z. B. Miete und Nebenkosten) und wird angelegt; zusammenlegen würde Eingabe oder Erkanntes verlieren.
  Bestätigte, geänderte, von Hand angelegte, erledigte und verworfene Fristen hindern nie. Kein 409: dessen Meldung
  (`DlErrorConflict`, „Dokument wurde gerade geändert“) passt nicht, und eine eigene Meldung wäre eine UI-Änderung
  (Stitch-Prozess). Offen: Punkt l.
- **Konto:** Karte „Home Assistant“ (`ApiTokensCard`): Liste der Zugriffsschlüssel (Name, angelegt, zuletzt benutzt),
  „Neuer Schlüssel“ (Name + Schalter „auch meine privaten Fristen“), einmalige Anzeige mit „Kopieren“, „Widerrufen“ mit Rückfrage.
- Web-API der App: `GET /api/deadlines?done=`, `GET /api/deadlines/upcoming`, `GET/POST /api/documents/{id}/deadlines`,
  `POST /api/deadlines/{id}/confirm|dismiss|done|reopen`, `PUT /api/deadlines/{id}`, `GET/PUT /api/account/deadline-kinds`.
  Antworten: 400 ungültig, 403 sichtbar aber nicht bearbeitbar, 404 nicht sichtbar oder nicht vorhanden, 409 passt nicht zum Zustand.

## Konfiguration
`NoMorePaper:PublicUrl` (https, Adresse im Tailnet; Links in Terminen und `/api/v1`), `NoMorePaper:TimeZone` (IANA, Werk
`Europe/Berlin`; Zeit und Alarm der geschriebenen Termine). Siehe [betrieb.md](betrieb.md).

## Telemetrie
Server 1800–1802, 1850–1852, 1900–1902; Application 5115 (Mitglied entfernen, Kalender blieb), 5800–5812, 5830–5845, 5900–5925, 5950–5956; Worker 2700–2705,
2750–2752; Infrastructure 3052–3065, 3450–3456; Web.Client 4050–4068, 4150–4155, 4250–4256. Aktivitäten
`nomorepaper.deadlines.document`, `nomorepaper.calendar.sync`; Messwerte `nomorepaper.deadlines.*`, `nomorepaper.calendar.*`,
`nomorepaper.api_tokens.rejected`. Katalog: [telemetrie.md](telemetrie.md).

## Offene Punkte aus M5
Bekannte Grenzen und Lücken am Ende der Umsetzung; keine ist ein Blocker.
- **a) „Erinnerungen heute“ in HA** zählt nur Fristen mit `remindOn == heute`. Eine **überfällige Erinnerung** (Erinnerungstag
  gestern, Frist noch offen) löst nichts mehr aus; der Blueprint meldet sie nicht nachträglich.
- **b) Zeitzone Server und HA** können abweichen. „Heute“ ist im Server nicht überall derselbe Tag: die Stufe, die
  Startseiten-Karte und `GetUpcomingDeadlines` rechnen mit dem **UTC-Tag** (`DeadlineClock`), `/api/v1`, Regel und
  Kalenderabgleich mit dem **lokalen Tag der Container-Zeitzone** (`TimeProvider.GetLocalNow`), die Seite „Fristen“ mit dem
  Tag des **Browsers**, HA mit dem Tag von **Home Assistant**. `NoMorePaper:TimeZone` wirkt bisher **nur** auf die Uhrzeit und
  den Alarm der geschriebenen Termine, nicht auf diese Tage (ADR-0028 nannte auch „Diese Woche“ dafür; die rechnet der
  Browser).
- **c) HA-Sensoren zur Mitternacht:** „Nächste Frist“ und „Erinnerungen heute“ rechnen mit dem HA-Tag, ändern sich aber erst beim
  nächsten 5-Minuten-Abruf nach Mitternacht.
- **d) Kein `reconfigure`-Schritt** in der HA-Integration: Eine neue Serveradresse braucht Löschen und neues Einrichten
  (nur das Token ersetzt der Reauth).
- **e) CI-Aktionen unfixiert:** `ci.yml` nutzt `home-assistant/actions/hassfest@master` und `hacs/action@main` (beweglich) sowie
  Aktionen nur mit Versions-Tag (`@v4`, `@v5`), nicht mit Commit-Hash.
- **f) Kalender:** (1) **Trennen läuft komplett in einem Anfrage-Zyklus**: viele Termine bedeuten viele `DELETE`s hintereinander
  in einer HTTP-Anfrage (Zeitlimit je Anfrage 30 s, der Browser wartet). (2) **ETag ohne iCloud-Lieferung:** Liefert iCloud keinen
  ETag, kann der tägliche Vergleich nur „fehlt im Kalender“ erkennen, keine Änderung dort; ob und wie iCloud ihn liefert, ist
  nicht gegen ein echtes Konto geprüft ⚠️ unverifiziert (Live-Test mit `NOMOREPAPER_TEST_CALDAV_USER/_PASSWORD` steht aus).
  (3) **`Retry-After` wird gelesen und geloggt (3056), aber ignoriert:** die Pause ist immer fest 30 min. (4) **„Heute“ des
  Abgleichs** ist der lokale Tag der Container-Zeitzone (siehe b). (5) Auf einem Alpine-Server fehlen evtl. Zeitzonendaten,
  siehe [betrieb.md](betrieb.md); der Server schreibt aber keine Termine (nur der Worker). (6) **Neu verbinden mit anderer
  Apple-ID** (anderer Kalenderpfad) vergisst die alten Termine, ohne sie zu löschen (`EfCalendarStore.Writes`, `ConnectAsync`):
  Sie bleiben im alten iCloud-Kalender, niemand kann sie über NoMorePaper mehr entfernen. (7) **Mitglied entfernen, während iCloud
  nicht erreichbar oder zu langsam ist** (5115): Dessen Termine bleiben in seinem Kalender (Entfernen hat Vorrang, siehe oben „Mitglied
  entfernen“). Verbindet das Mitglied genau zwischen dem letzten Nachsehen und dem Löschen des Kontos neu
  (Millisekunden), nimmt die Kaskade diese Verbindung samt geschriebener Termine ohne Löschen mit (schließen ließe es sich nur mit
  dem Löschen des Kontos unter der Zeilensperre der Verbindung). (8) **Seite „Mitglieder“ zeigt kein „läuft“** beim Entfernen:
  Mit Kalender dauert es bis zu 20 s; Bestätigen und Abbrechen bleiben so lange bedienbar, und ein Abbrechen danach hält das
  Entfernen nicht mehr auf (es wird trotzdem „entfernt“ angesagt; die Antwort schließt dann auch einen inzwischen geöffneten
  Entfernen-Dialog eines anderen Mitglieds, `Members.razor.cs` setzt `_removing = null`). Ein Wartezustand (Knöpfe gesperrt, Ansage) ist eine UI-Änderung und braucht den Stitch-Prozess.
- **g) Viewer-Abschnitt „Fristen“** lädt nur beim Öffnen des Dokuments; eine Frist, die die Fristenstufe danach findet, erscheint
  erst nach erneutem Laden der Seite.
- **h) Die Seite „Fristen“ lädt immer alle erledigten** Fristen mit (`?done=true`) und blendet sie nur aus; bei sehr vielen
  erledigten Fristen wird die Antwort unnötig groß.
- **i) Bearbeiten und Wieder öffnen ohne Dublettenprüfung:** Ändert jemand eine Frist auf Art + Datum einer anderen offenen
  Frist desselben Dokuments (`ChangeDeadline.ChangeAsync`) oder öffnet eine erledigte wieder, neben der inzwischen eine gleiche
  offene steht (`ReopenAsync`), gibt es beide, also auch zwei Termine. Von Hand gleiche Art + Datum neben einer bestätigten
  anlegen geht absichtlich (siehe Oberfläche, „Von Hand anlegen“).
- **j) Die Fristenstufe hält je Art und Tag eine Frist**, auch bei Terminen: zwei Termine am selben Tag zu verschiedenen
  Uhrzeiten werden zusammengeführt (`DeadlineChecks`), und eine Erkennung legt keinen Termin an einem Tag an, an dem schon einer
  steht (`Deadline.Matches` vergleicht keine Uhrzeit). Von Hand dürfen es zwei sein. Folge: Steht neben einer automatischen
  eine von Hand angelegte gleicher Art + Datum (z. B. Miete und Nebenkosten), und die nächste Erkennung liefert die
  automatische mit leicht anderen Werten, wird die alte gelöscht und die neue nicht angelegt (die von Hand passt) – die
  automatische ist dann weg.
- **k) Vor der Migration `DeadlineOriginalKey` geänderte Fristen** kennen ihre ursprüngliche Art + Datum nicht (Spalten leer,
  der Wert war nie gespeichert): Erkennt die Stufe deren Text neu, kann die ursprünglich erkannte Frist noch einmal entstehen.
  Betrifft nur Datenbanken, die M5 vor dieser Korrektur schon benutzt haben; ändert jemand so eine Frist danach noch einmal,
  gilt der damals geänderte Wert als ursprünglich. Umgekehrt hält eine geänderte Frist ihre
  ursprüngliche Art + Datum auch dann fern, wenn der Text sich wirklich ändert (z. B. eine angehängte Mahnung mit demselben
  Tag) und auch erledigt oder verworfen, wie es eine bestätigte, erledigte oder verworfene Frist mit ihrem jetzigen Tag schon
  immer tut. Eine **von Hand** angelegte Frist merkt sich nichts: Wird sie
  verschoben, kann die Stufe ihren alten Tag als neue Frist anlegen (wie vor dieser Korrektur).
- **l) Von Hand eine Frist gleicher Art + Datum mit anderer Beschreibung oder Uhrzeit** neben einer automatisch erkannten
  ergibt zwei Fristen und zwei Termine (z. B. erkannt „Zahlung 15.12. Rechnung“, von Hand „Zahlung 15.12.“ ohne
  Beschreibung). Ob das dieselbe Sache ist, weiß nur der Nutzer. Wird stattdessen die erkannte bestätigt, sagt die Seite
  trotzdem „Frist hinzugefügt“, und der Client loggt `DocumentDeadlineAdded`. Eine Rückfrage oder eigene Meldung („Diese
  Frist ist schon erkannt, bestätigt“) wäre eine UI-Änderung (Stitch) und ist offen.
- Weitere Beobachtungen: Vergangene Termine und Abläufe stehen, solange niemand sie abhakt, in „Diese Woche“ bzw. „Später“ ohne
  eigene Kennzeichnung (sie zählen weder als offen noch als überfällig); die Live-Messung des Fristen-Testsatzes
  (`DeadlineLiveTests`, nur mit `NOMOREPAPER_TEST_OLLAMA`) ist noch nicht in [erkennung.md](erkennung.md) eingetragen;
  `ToReview` in `EfIntegrationQueries` wiederholt die Regel von `EfDocumentFieldsStore.ReviewFor`.
