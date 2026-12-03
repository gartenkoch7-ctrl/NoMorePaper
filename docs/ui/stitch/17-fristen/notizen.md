# 17 – Fristen (Stitch-Entwurf, Vorschlag M5)

- **Stitch-Screens:** Projekt `17713397687229704853`; Desktop `985c640850bf46a19c4d09b865c64b39` (HTML-Datei `projects/17713397687229704853/files/319765afabc14bbfbc988ebd467b591d`), Mobil `ebb52375241b479d8ff44acf84cdc8e7` (HTML-Datei `…/files/40c5c6822e744f78bc12f0158893bde6`)
- **Dateien:** [code.html](code.html), [screen.png](screen.png), [code-mobil.html](code-mobil.html), [screen-mobil.png](screen-mobil.png)
- **Ziel im Code:** `WC/Pages/Deadlines.razor`, `WC/Deadlines/DeadlineEntry.razor`, `DeadlineEditForm.razor` (P1d), Route `/fristen`
- **Grundlage:** [m5-fristen-kalender-ha-detail.md](../../../plan/features/m5-fristen-kalender-ha-detail.md) (S0, P1d), prompts.md §4.4

## Übernehmen
- H1 + Link „Einstellungen“ + Zählsatz; Gruppen als H2 mit Anzahl; je Frist eine Fläche mit **H3 = Datum lang**, Satz, „Art: …“, Abzeichen „Automatisch erkannt“ (Symbol + Text), „Im Kalender“ (Symbol + Text), Dokument-Link, Knopfgruppe mit Text.
- „Bestätigen“ (weiß) nur in „Neu erkannt“; „Überfällig seit n Tagen“ mit Warnsymbol + Text; **Bearbeiten in der Zeile** (Art, Datum, Uhrzeit, Beschreibung); **Rückfrage in der Zeile** (Abbrechen zuerst); „Erledigte zeigen (n)“ als zugeklappter Schalter.
- Mobil: Karten untereinander, Knöpfe umbrechen, ≥ 48 px.

## Abgleich mit der App

| Im Entwurf | In NoMorePaper |
|---|---|
| Edit-Zeile zeigt „Uhrzeit (nur für Termin)“ immer | Uhrzeit nur bei Art Termin einblenden |
| Edit-Zeile mit Abzeichen „Bearbeiten“ rechts oben | weglassen (Zustand ergibt sich aus dem Formular) |
| Beschreibung im Feld abgeschnitten | Feld volle Breite, Text nicht abschneiden |
| Mobil: Kopf „Menü“ + untere Leiste mit „Scannen“ | wie bestehende Navigation der App, keine neue untere Leiste |
| Symbol „Fristen“: Kalender (17), Uhr (19–21) | ein Symbol, einheitlich |
| Rückfrage „Verwerfen“ rot gefüllt | neutral wie `ConfirmBox` (M4b-Entscheid), Rot nur für Text/Symbol |
| Leer- und Fehlerzustand fehlen im Bild | „Keine offenen Fristen.“, „Fristen konnten nicht geladen werden.“ + „Erneut versuchen“ (Plan) |

## Nicht mitnehmen (§2.5)
- `outline-none` ohne Ersatz (5×), kein „Zum Inhalt springen“, Tailwind-CDN und Google Fonts im `<head>`, Material-Symbols teils ohne `aria-hidden` → Bedienlogik und Fokus kommen aus dem App-Code (ADR-0026: kein eigener Fokusrahmen). Zoom nicht gesperrt.
- Knopfgruppen als `role=group` mit Namen, Live-Region + Fokus nach jeder Aktion (P1d).
- `code.html` wurde von einem Haiku-Agenten per Hand übertragen (kein Byte-Abgleich); Bild und Stitch bleiben maßgeblich.

## Nachtrag 2026-12-03: Link „Fristen-Einstellungen“ (M5-Folgeaufgabe)
- Neuer Stitch-Screen „Fristen (Desktop)“ `0be96c440a0d429588082e572ace3ed2`: Link im Seitenkopf heißt „Fristen-Einstellungen“ mit Zahnrad (aria-hidden), damit er nicht mit dem Seitenleisten-Punkt „Einstellungen“ (andere Seite) verwechselt wird. Umgesetzt; EN „Deadline settings“.
