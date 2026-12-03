# ADR-0028: Fristen, Kalender-Abgleich und Integrations-API

- **Status:** Angenommen
- **Datum:** 2026-12-02

Ergänzt [ADR-0012](0012-fristen-icloud-kalender-caldav.md) (iCloud-Kalender) und
[ADR-0007](0007-home-assistant-integration.md) (Home Assistant); entschieden vom Nutzer am 2026-12-02 (Fragen F1–F18 im
[Meilensteinplan M5](../plan/m5-fristen-kalender-ha.md)).

## Kontext
M5 macht aus Dokumenten Fristen, schreibt sie in den iCloud-Kalender und gibt sie an Home Assistant weiter. ADR-0012 und
ADR-0007 legen nur den Rahmen fest (CalDAV, Titel + Link, Übernahme je Fristart, eigener Token, versionierte Endpunkte).
Offen waren: welche Fristarten, wie Daten gerechnet werden, wer was sieht, wie der Abgleich läuft, wie die API aussieht und
wo die HA-Integration liegt.

## Entscheidung

**Fristen**
- **Feste Liste von Fristarten** (F1) mit Vorlauf ab Werk: Zahlung 3 Tage, Kündigung 14, Termin 1, Ablauf 30, Widerspruch 7,
  Einreichen 7, Sonstige 3. Gespeichert unter ihrem Namen; neue Arten nur additiv.
- Eine Frist gehört **einem Dokument**: sichtbar, wer das Dokument sieht; ändern (bestätigen, verwerfen, erledigen, bearbeiten,
  von Hand anlegen), wer die Angaben ändern darf (ADR-0023). Im Papierkorb unsichtbar.
- Erkannte Fristen gelten sofort und tragen „automatisch erkannt“, bis jemand sie bestätigt oder ändert. **„Übernahme“**
  (automatisch / nach Bestätigung – Werk / nie) steuert **nur Kalender und HA-Erinnerung**, nicht die Liste (F2). Einstellungen
  gelten **je Konto** (F3).
- Fristen aus **geteilten** Dokumenten landen im Kalender **jedes Kontos**, das das Dokument sieht und einen Kalender verbunden
  hat, je nach dessen Einstellung; private nur beim Besitzer (F4).
- **Erledigt** abhaken darf, wer die Angaben ändern darf; rückgängig möglich. Erledigt löscht den Termin. **Termin** und
  **Ablauf** gelten ab dem Folgetag als vorbei (nicht überfällig); die anderen Arten bleiben überfällig, bis jemand abhakt.
  Eine Rechnung mit **Lastschrift** ergibt keine Zahlungsfrist (F5).
- **Daten** (F6): Das LLM liefert ein Datum mit Jahr, Tag + Monat ohne Jahr oder eine relative Angabe (Tage/Wochen/Monate ab
  Dokumentdatum); **die App rechnet**. Ohne Jahr gilt der nächste passende Tag ab dem Dokumentdatum. Tag und Monat müssen im
  Text stehen. Fristen mehr als 60 Tage vor heute werden nicht angelegt; eine Uhrzeit nur bei „Termin“.
- **Bestand** (F7): Dokumente der letzten 12 Monate werden mit niedrigster Priorität nachgeholt.
- Fristen **von Hand** anlegen und im Viewer zeigen gehört zu M5 (F8). Bestätigt wird auf der Seite „Fristen“ und im Viewer;
  „Zu prüfen“ bleibt unverändert (F18). „Fristen“ ist ein eigener Hauptpunkt der Seitenleiste zwischen „Zu prüfen“ und
  „Einstellungen“ (F17).

**Kalender**
- **Termin-Titel** „Fristart: Absender“ (z. B. „Kündigung: Kfz-Versicherung“), ohne Absender nur die Fristart; nie Betrag oder
  Beschreibung. Beschreibung und URL = nur der Link zum Dokument (F9). Der Link nutzt die Einstellung `NoMorePaper:PublicUrl`
  (nur https, Adresse im Tailnet); ohne sie gibt es keinen Link.
- **CalDAV selbst** mit `HttpClient` + `System.Xml` und kleiner ICS-Ausgabe (RFC 5545-Teilmenge), kein neues Paket (F10). Die
  App legt im iCloud-Kalender einen eigenen Kalender „NoMorePaper“ an; lehnt iCloud das ab, findet sie einen von Hand
  angelegten am Namen (F11).
- Abgleich als **Soll/Ist-Vergleich** im Worker je Konto (alle 5 Minuten, täglich ein Voll-Abgleich der ETags, der Änderungen
  im Kalender überschreibt). Die Zuordnung Frist ↔ Termin (`calendar_events`) hat keinen Fremdschlüssel auf die Frist, damit
  ein Termin auch nach dem Löschen der Frist entfernt werden kann.

**Integrations-API und Home Assistant**
- Nur die Token-API ist versioniert: **`/api/v1/`** mit eigenen DTOs; Änderungen nur additiv, ein Bruch bekommt `/api/v2/`.
  Die Web-API der App bleibt unversioniert (F12).
- Ein **Token** gehört einem Konto und sieht, was das Konto sieht, **ohne private Dokumente**; je Token ein Schalter „auch meine
  privaten Fristen“ (aus ab Werk, F13). Gespeichert wird nur der SHA-256; widerrufen löscht ihn. Er öffnet nur `GET /api/v1/*`.
- An HA gehen nur **Zahlen** (zu prüfen, neue Dokumente der letzten 7 Tage, offene und überfällige Fristen) und **Fristen**
  (Art, Datum, Titel wie im Kalender, Erinnerungstag, Link) – keine Dokumenttitel, Beträge oder Inhalte (F14).
- **Push-Ausnahme** (F14): Die Erinnerung der HA-Companion-App läuft über die Push-Dienste von Home Assistant und Apple. Ihr
  Text ist der Termin-Titel. Das ist dieselbe bewusste Ausnahme von ADR-0002 wie der Termin in ADR-0012 und nicht weiter.
- **HACS-Ablage** (F15, präzisiert die Folge aus ADR-0007): HACS verlangt die Integration im Wurzelverzeichnis des Repos. Sie
  liegt daher unter `custom_components/nomorepaper/` mit `hacs.json` im Wurzelverzeichnis; Tests, Blueprint und Doku liegen
  unter `ha-integration/`. Python-Dateien unterliegen der 300-Zeilen-Regel.
- Home Assistant erreicht den Server **über das Tailnet** (Tailscale-Add-on, `https://nomorepaper.<tailnet>.ts.net`); es gibt
  keinen zusätzlichen LAN-Zugang (F16, ADR-0002).

## Begründung
- Eine feste Liste hält Prompt, Einstellungen und M6 (Kündigungsfristen aus Verträgen) einfach; eigene Arten wären eine
  weitere Liste mit Pflege-Oberfläche.
- Kleine Modelle rechnen unzuverlässig; Daten aus dem Text abschreiben und in der App rechnen ist prüfbar.
- Der Soll/Ist-Abgleich braucht keine eigenen Ereignisse für Privat-Werden, Übergabe, Papierkorb oder Löschen und heilt sich
  selbst nach Ausfällen.
- Eine Regel (rein, Domain) für Kalender und HA verhindert, dass beide auseinanderlaufen.
- Verworfen: eigene Fristarten (F1), „nie“ blendet Fristen aus (F2), haushaltsweite Einstellungen (F3), `Ical.Net` (F10),
  ganze API versioniert (F12), Token sieht alles (F13), zweites Repo für die HA-Integration (F15), LAN-Zugang für HA (F16).

## Folgen
- Eine Migration `Deadlines` legt `deadlines`, `deadline_kind_settings`, `calendar_connections`, `calendar_events`,
  `api_tokens` und `documents.deadline_scan_at` an; neue Stufe `Deadlines` hinter `Recognition`.
- Neue Einstellungen `NoMorePaper:PublicUrl` (Links) und `NoMorePaper:TimeZone` (Werk `Europe/Berlin`: „Diese Woche“,
  Alarmzeit, Termin-Uhrzeit).
- Apple-ID und app-spezifisches Passwort werden gemeinsam mit Data Protection verschlüsselt (`CalendarPassword`, ADR-0015),
  nie geloggt.
- Ein zweites Authentifizierungsschema (`ApiToken`) gilt nur für die Gruppe `/api/v1`; die Standardrichtlinie bleibt das
  Cookie. Serverseitige Tests belegen, dass ein Token nichts außer v1 öffnet.
- CI bekommt einen Python-Job (ruff, pytest, hassfest, HACS-Prüfung).

## Nachtrag (2026-12-03): Abweichungen in der Umsetzung
Geprüft beim Code-Abgleich am Ende von M5; Einzelheiten und offene Punkte in [fristen.md](../kb/fristen.md). Die Entscheidung
selbst bleibt.
- **Zeitzone:** `NoMorePaper:TimeZone` bestimmt nur die **Uhrzeit** von Terminen und den **Alarm 9:00** der geschriebenen
  Termine. „Diese Woche“ rechnet der Browser mit seinem Tag. „Heute“ im Server ist nicht überall derselbe Tag: Stufe und
  Startkarte zählen mit dem UTC-Tag, Abgleich und `/api/v1` mit dem lokalen Tag der Container-Zeitzone.
- **Token:** `nmp_` + 52 Base32-Zeichen (260 Bit) statt 32 Byte, mit eigenem Port `IApiTokenGenerator`; Hash und Form in
  `ApiTokenSecret`.
- **„60 Tage“ in `/api/v1/deadlines`:** gelistet wird, wessen **Erinnerungstag** höchstens 60 Tage voraus liegt; überfällige
  bleiben. `/api/v1/summary` zählt offene und überfällige Fristen wie die Liste, also **ohne** Übernahme-Regel (F2).
- **LLM-Antwort:** `num_predict` 800 statt 500 (fünf volle Fristen); Prüfungen und Ersetzen wie entschieden, ersetzt werden aber
  nur offene automatische Fristen mit Datum ab heute − 60 Tage.
- **Abgleich:** `ICalendarClient.PutAsync` bekommt ein `CalendarEvent` statt fertigem ICS (ICS schreibt nur Infrastructure);
  der Inhalts-Hash steht über dessen Werten und dem `EventFormat` des Clients. `Retry-After` wird gelesen, die Pause bei
  429/503 ist aber fest 30 min.
- **Alpine:** `Dockerfile.server` hat keine Zeitzonendaten; der Server schreibt keine Termine ([betrieb.md](../kb/betrieb.md)).
