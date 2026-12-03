# 18 – Fristen-Einstellungen (Stitch-Entwurf, Vorschlag M5)

- **Stitch-Screen:** `cdfc5cdb75274d20bb66642662ff7735` (HTML-Datei `projects/17713397687229704853/files/7fb8bcbb3ad84b17b6dfd27322644f37`)
- **Dateien:** [code.html](code.html), [screen.png](screen.png)
- **Ziel im Code:** `WC/Pages/DeadlineSettings.razor` (`/fristen/einstellungen`), `WC/Deadlines/DeadlineKindsSection.razor` (P1d), `WC/Calendar/CalendarSection.razor` (P2c)

## Übernehmen
- Breadcrumb „Fristen / Einstellungen“, H1, zwei H2-Abschnitte.
- Tabelle mit Beschriftung, `th` Art / Übernahme / Vorlauf (Tage), je Zeile Auswahl und Zahlenfeld; ein „Speichern“ + „Gespeichert“ (Symbol + Text).
- iCloud-Kalender: Erklärsatz (nur Titel + Link), Felder Apple-ID und App-spezifisches Passwort mit Hinweis, „Verbinden“; verbunden: Status, Apple-ID, letzter Abgleich, Anzahl, Fehlerzeile mit Symbol, „Trennen“ mit Rückfrage.

## Abgleich mit der App

| Im Entwurf | In NoMorePaper |
|---|---|
| Beide Kalender-Zustände nebeneinander | in der App **immer nur ein** Zustand; Bild zeigt beide nur zur Ansicht |
| Seitenleiste: „Fristen“ nicht als aktuell markiert | „Fristen“ aktiv (F17: Unterseite von Fristen) |
| Platzhalter „XXXX-XXXX-XXXX-XXXX“ im Passwortfeld | `type=password`, `autocomplete=off`, kein Platzhalterwert |
| Fehlerzeile rot gefüllt | Symbol + Text, Fläche neutral oder Fehlerfläche des Designsystems |
| Tabelle auf schmalen Schirmen | ab 375 px als Liste mit Beschriftung je Feld (Plan P1d) |

## Nicht mitnehmen (§2.5)
- `outline-none` ohne Ersatz (17×), kein „Zum Inhalt springen“, Tailwind-CDN und Google Fonts, Material-Symbols teils ohne `aria-hidden` (ADR-0026: kein eigener Fokusrahmen). Zoom nicht gesperrt.
- `code.html` von Hand übertragen (kein Byte-Abgleich); Bild und Stitch bleiben maßgeblich.

## Nachtrag 2026-12-03: Zustand „Anmeldung abgelehnt“
- Stitch-Screen `af8847e2c6ec4211b61ac6dac1039e87` (Projekt „NoMorePaper“): Etikett mit Warn-Icon und Wort „Anmeldung abgelehnt“, Erklärtext, Passwortfeld, „Neu verbinden“, „Trennen“.
- Umsetzung weicht bewusst ab: zusätzlich das Feld Apple-ID, weil die API die Apple-ID nie zurückgibt und PUT beide Werte braucht. Von der Abnahme (Schritt 8) durch den Nutzer noch zu bestätigen.

## Nachtrag 2026-12-03: Zustände „Pausiert“ und „Gestört“ (M5-Folgeaufgabe)
- Stitch-Screen `858bbb3e02f9406eaf012eb52e9aef3a`: Etikett mit Uhr-Symbol + „Pausiert“ (iCloud bittet um Pause) bzw. Warnsymbol + „Gestört“ (Abgleich fehlgeschlagen), jeweils mit Meldung darunter und „Trennen“. Umgesetzt (`CalendarSection`); EN „Paused“ / „Disturbed“.
