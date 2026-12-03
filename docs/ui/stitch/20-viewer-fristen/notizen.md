# 20 – Viewer mit Abschnitt „Fristen“ (Stitch-Entwurf, Vorschlag M5)

- **Stitch-Screen:** `b7b7f84471a443bca40cc8f5d04e9716` (HTML-Datei `projects/17713397687229704853/files/d162b9834c0f4ad9a4bcfbe54677fc26`); ergänzt 03/16
- **Dateien:** [code.html](code.html), [screen.png](screen.png)
- **Ziel im Code:** `WC/Deadlines/DocumentDeadlines.razor`, `Pages/DocumentViewer.razor` (P1e)

## Übernehmen
- H2 „Fristen“ im Reiter „Angaben“ unter den Angaben; kompakte Einträge mit Datum, Satz, Abzeichen, Knöpfen; erledigte Frist mit „Erledigt“ (Symbol + Text) und „Wieder öffnen“.
- „Frist hinzufügen“ öffnet das Formular **in der Seite** (Art, Datum, Uhrzeit nur bei Termin, Beschreibung, Speichern/Abbrechen); Fehler am Feld mit Symbol + Text.

## Abgleich mit der App

| Im Entwurf | In NoMorePaper |
|---|---|
| Formular offen und Knopf „Frist hinzufügen“ gleichzeitig | Knopf blendet Formular ein, Fokus ins erste Feld; Fehler erst nach „Speichern“ |
| Uhrzeit-Feld immer sichtbar | nur bei Art Termin |
| Werkzeugleiste umbricht auf drei Zeilen | wie bestehender Viewer (M4u), nicht aus dem Entwurf |
| „Verwerfen“ rote Schrift | neutral + Rückfrage in der Zeile |
| Rechnungsvorschau | nur Platzhalter; echter Viewer bleibt |

## Nicht mitnehmen (§2.5)
- `outline-none` ohne Ersatz (5×), kein „Zum Inhalt springen“, Tailwind-CDN und Google Fonts, Material-Symbols teils ohne `aria-hidden`. Zoom nicht gesperrt.
- `code.html` von Hand übertragen (kein Byte-Abgleich).

## Nachtrag 2026-12-03: Rückfrage bei ähnlicher Handfrist (M5-Folgeaufgabe)
- Stitch-Screen „Fristen im Viewer“ `f7d6d48360a243119fa4148bcd0dccce`: Rückfragebox „Diese Frist gibt es schon?“ (Knöpfe „Trotzdem hinzufügen“ / „Zurück zum Formular“) und Meldung „Die erkannte Frist wurde bestätigt.“
- Umsetzung rein im Client: `DeadlineDuplicates` vergleicht mit den geladenen Fristen (erkannt, offen, gleiche Art + Tag); Rückfrage nur bei anderer Uhrzeit/Beschreibung, bei identischer Frist bestätigt der Server und die Seite sagt es. Logs 4069/4070.
