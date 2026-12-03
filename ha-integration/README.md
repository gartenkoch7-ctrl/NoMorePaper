# NoMorePaper für Home Assistant

Zeigt in Home Assistant, was im Dokumentenarchiv ansteht: Zahlen als Sensoren, Fristen als
Kalender und eine fertige Automatisierung (Blueprint), die dich an Fristen erinnert.

Es gehen nur **Zahlen** und **Fristen** (Art, Datum, Titel wie im Kalender, Link) an Home
Assistant, nie Dokumenttitel, Beträge oder Inhalte (ADR-0028). Die Erinnerung auf dem Handy läuft
über die Push-Dienste von Home Assistant und Apple; ihr Text ist der Titel der Frist. Das ist
die in ADR-0028 beschlossene Ausnahme von ADR-0002.

## Voraussetzungen

- Home Assistant 2025.1 oder neuer.
- Home Assistant erreicht den NoMorePaper-Server **über Tailscale** (Tailscale-Add-on in Home
  Assistant). Einen Zugang über das Heimnetz gibt es nicht.
- NoMorePaper mit der Einstellung `NoMorePaper:PublicUrl`, damit die Fristen einen Link zum
  Dokument haben (ohne sie funktioniert alles, nur ohne Link).

## Installation über HACS

1. In HACS: Menü oben rechts, **Benutzerdefinierte Repositories**.
2. Adresse `https://github.com/gartenkoch7-ctrl/NoMorePaper` eintragen, Typ **Integration**.
3. „NoMorePaper“ in HACS suchen, herunterladen und Home Assistant neu starten.

Ohne HACS: den Ordner `custom_components/nomorepaper` in den Ordner `custom_components` von
Home Assistant kopieren und neu starten.

## Zugriffsschlüssel anlegen

1. In NoMorePaper unter **Konto** den Abschnitt „Zugriffsschlüssel“ öffnen.
2. **Neuer Schlüssel**, Namen vergeben (zum Beispiel „Home Assistant“). Den Schalter „auch meine
   privaten Fristen“ nur einschalten, wenn Home Assistant sie sehen soll.
3. Den Schlüssel (beginnt mit `nmp_`) **sofort kopieren**: Er wird nur einmal angezeigt.

Ein Schlüssel öffnet nur die lesende Schnittstelle `/api/v1`, nie Dokumente. Widerrufst du ihn,
fragt Home Assistant nach einem neuen (Reparatur-Hinweis „Erneut anmelden“).

## Einrichten

**Einstellungen, Geräte & Dienste, Integration hinzufügen, NoMorePaper.** Eingeben:

- **Serveradresse**: die Tailscale-Adresse, zum Beispiel `https://nomorepaper.dein-tailnet.ts.net`
- **Zugriffsschlüssel**: der kopierte Schlüssel

Home Assistant prüft beides sofort. Fragt die Integration alle 5 Minuten ab.

## Was du bekommst

| Entität | Bedeutung |
|---|---|
| Sensor „Zu prüfen“ | Dokumente, deren Angaben auf Prüfung warten |
| Sensor „Neue Dokumente (7 Tage)“ | Dokumente der letzten sieben Tage |
| Sensor „Offene Fristen“ | offene Fristen, überfällige eingeschlossen |
| Sensor „Überfällige Fristen“ | offene Fristen, deren Tag vorbei ist |
| Sensor „Nächste Frist“ | Datum der nächsten Frist; Attribute `title`, `kind`, `link` |
| Sensor „Erinnerungen heute“ | Zahl der Fristen, an die heute erinnert wird; Attribut `deadlines` mit Titel, Art, Datum, Link |
| Sensor „Strompreis / Gaspreis / … <Anbieter>“ | aktueller Arbeitspreis brutto je aktivem Vertrag in ct/kWh (Wasser ct/m³) |
| Sensor „… Kosten dieses Jahr <Anbieter>“ | Jahreskosten des laufenden Jahres in der Vertragswährung; Attribut `estimated` (Hochrechnung) |
| Sensor „… Tage bis Kündigungsfrist <Anbieter>“ | Tage bis zum letzten Kündigungstag; unbekannt, wenn keiner ansteht; Attribut `cancellation_date` |
| Kalender „NoMorePaper Fristen“ | alle Fristen der nächsten 60 Tage als Ereignisse |

Die Vertragssensoren entstehen je aktivem Vertrag (private nur, wenn der Schlüssel private Dokumente sehen darf)
und werden „nicht verfügbar“, sobald der Vertrag endet. „Kosten dieses Jahr“ ist die Hochrechnung aus dem
Abschlag (`estimated` ist dann wahr). Ein älterer NoMorePaper-Server ohne Vertragsendpunkt
(`/api/v1/contracts`) liefert einfach keine Vertragssensoren.

Die Werte „Erinnerungen heute“ und „Nächste Frist“ rechnen mit dem Tag in Home Assistant und
ändern sich um Mitternacht mit der nächsten Abfrage (bis zu 5 Minuten später).

## Blueprint „Fristen-Erinnerung“

Schickt zur gewählten Uhrzeit für jede heutige Erinnerung eine Benachrichtigung; der Text ist
der Titel der Frist, zum Beispiel „Zahlung: Stadtwerke“.

1. Datei `ha-integration/blueprints/automation/nomorepaper/fristen_erinnerung.yaml` nach
   `config/blueprints/automation/nomorepaper/` in Home Assistant kopieren (oder in
   Einstellungen, Automatisierungen, Blueprints über die Adresse der Datei importieren).
2. Automatisierung aus dem Blueprint anlegen und wählen: den Sensor „Erinnerungen heute“, die
   Uhrzeit und den Benachrichtigungsdienst (zum Beispiel `notify.mobile_app_mein_iphone`).

## Entwickeln und testen

Die Tests brauchen Python 3.13 (wie aktuelles Home Assistant):

```powershell
python -m venv .venv-ha
.venv-ha\Scripts\pip install -r ha-integration/requirements_test.txt
cd ha-integration
..\.venv-ha\Scripts\ruff check .. ; ..\.venv-ha\Scripts\pytest
```

Die Tests laufen gegen einen nachgebauten Server (`aioclient_mock`) mit den exakten JSON-Formen
von `/api/v1/summary` und `/api/v1/deadlines` (siehe `src/NoMorePaper.Contracts/Integration/V1`).
CI (Job `ha-integration`) führt zusätzlich `hassfest` und die HACS-Prüfung aus. Die Python-Dateien
unterliegen der 300-Zeilen-Regel.
