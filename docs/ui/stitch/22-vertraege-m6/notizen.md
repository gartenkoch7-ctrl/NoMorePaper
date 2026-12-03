# 22 – Verträge, Verlauf, Messung, Kündigung, CHECK24, Einstellungen (M6, Entwürfe S0)

Erzeugt 2026-12-03 im Stitch-Projekt „NoMorePaper“ mit Design-System „Obsidian Slate“, nur erfundene Beispieldaten.
**Status: freigegeben durch den Nutzer 2026-12-03.** Bilder: `screen-22a.png` bis `screen-22h.png`. Vor der Umsetzung `code.html` und `screen.png` je Screen abholen
(`download_file`) und gegen die Prüfliste aus [ui-prozess.md](../../../kb/ui-prozess.md) prüfen.

| Nr | Seite | Stitch-Screen | Ziel im Code (Spur) |
|---|---|---|---|
| 22a | Verträge (Liste, Vorschläge, Kosten) | `5624e32eb19144ca98bea064db726939` | `/vertraege` (A) |
| 22b | Vertrag Detail | `ad2c97f35b32423dae5e6bf915a8d2e7` | `/vertraege/{id}` (A) |
| 22c | Vertrag anlegen / bestätigen | `bd49764221334bb4825554cb5795b1a8` | `/vertraege/neu` (A) |
| 22d | Verlauf (Diagramm + Tabelle) | `5fe40c0fc50a4fec83248c0c5b47a1ee` | `/vertraege/{id}/verlauf` (D) |
| 22e | Messung erfassen (Hand, Foto) | `3531f11e85ce4838857f5101d2bdb738` | `/vertraege/{id}/messung` (C) |
| 22f | Kündigung vorbereiten | `b47f4045765b41438098b7d90055a6e2` | `/vertraege/{id}/kuendigung` (E) |
| 22g | CHECK24-Dialog „Tarife vergleichen“ | `5ef6e526c8da40d782264f2a3d20f4a1` | Dialog im Vertrag (F) |
| 22h | Einstellungen „Verträge und Verbrauch“ | `bb8ee3ad4e15498aa6e504b80aab0e5f` | `/einstellungen` Abschnitt (C, E, G) |

## Beim Umsetzen beachten (aus der Sicht auf die Beschreibung, Bildprüfung folgt)
- Diagramm 22d: SVG mit Rovingtabindex und Pfeiltasten, die Tabelle liefert dieselben Zahlen (Plan Paket D). Hinweiszeile
  „Mit den Pfeiltasten …“ nur, wenn der Fokus im Diagramm ist oder als Beschriftung, nicht als Dauerlärm.
- Kein eigener Fokusrahmen (Lupe des Nutzers), Zoom nie sperren, jede Statusangabe Symbol + Wort.
- 22g: Adresse wörtlich zeigen, Link `target="_blank"` mit `rel="noopener noreferrer"`; im Entwurf steht Wasser/Fernwärme
  und Gas als eigene Hinweise, im Code je nach Sparte nur der passende Zustand (KB [check24-spike.md](../../../kb/check24-spike.md)).
- 22h: Zugangstoken-Schlüssel nie anzeigen; Anschrift verschlüsselt (Data Protection).
- 22h (Spur C umgesetzt): die HA-Karte und die Liste der Zugangstoken stehen auf der Unterseite `/einstellungen/zaehlerquelle` (Kachel auf `/einstellungen`), nicht als Abschnitt derselben Seite; im Handformular von 22e ist die Quelle Text („Von Hand“) statt Auswahl.
- Rückfall bei Abweichungen vom Entwurf: Entwurf zuerst in Stitch ändern (AGENTS.md §2.5).

## Beim Umsetzen beheben (Prüfung der Bilder 22a–22d, Nutzer hat so freigegeben)
- Seitenleiste „Verträge“ in 22b–22d als aktuelle Seite hervorheben (nur 22a zeigt es).
- Beispieldaten angleichen (Kündigungsfrist des Stromvertrags 30.09.2026 in der Liste, 30.09.2027 im Detail): in der App kommen die Werte aus den Daten.
- Datumsfelder im Format der Seitensprache; Validierungsbeispiel am Ende von 22c nicht übernehmen.
- Preiserhöhung (22b): Symbol + Text bleiben; Farbe nur aus dem bestehenden Theme (Warnfarbe), nie als einziger Träger.

## Nachtrag 2026-12-03: CHECK24-Dialog, weitere Zustände (Spur F)
- Stitch-Screen `9c4c64ab94a34e969e65ef4ce192f656` (Nachtrag zu 22g): „Ohne Vorbelegung“, „Gas von der Rechnung“ (Faktor kWh je m³), „Feldfehler“ (PLZ, Knopf nicht verfügbar).
- Spur F hat diese Zustände schon umgesetzt (Commit 95b1612 auf `feat/m06-f-check24`); **Freigabe des Nachtrags durch den Nutzer offen** (Abnahme).

## Nachtrag 2026-12-03: Verlauf 22d v2 (Spur D)
- Stitch-Screen `4c41d15d58534ea2b432b32a18ddefe8` („nomorepaper – Verlauf: Strom (Desktop)“), Bild `screen-22d-v2.png`.
  Erfundene Beispieldaten. Ergänzt gegenüber 22d, was die Umsetzung braucht:
  - Vergleichssätze unter der Zusammenfassung (Wunschpreis, voriger und erster Tarif; Plan D „Lokaler Vergleich“).
  - Tabelle mit allen Zahlen je Monat: Arbeitspreis, Grundpreis je Monat, effektiver Preis, Verbrauch, Kosten, Änderung;
    fehlende Werte „–“ (Screenreader: „keine Angabe“), erste Zeile „Erster Wert“, Pille „zu prüfen“ am Monat.
  - Zeile unter dem Diagramm mit dem Punkt im Fokus bzw. unter dem Mauszeiger (Überlagerung aus dem Plan) und die
    Tastatur-Hinweiszeile als Beschriftung des Diagramms.
  - Zustand „zu wenige Werte“ mit klarer Aussage und Link „Messung erfassen“.
- Im Code (nicht im Bild): Überschriften „Zusammenfassung“ und „Vergleich“ nur für Screenreader; Hinweiszeile ist
  `aria-hidden` und dient als Beschreibung des Diagramms (`aria-describedby`); Seitenleiste „Verträge“ aktuell.
- **Freigabe des Nachtrags durch den Nutzer offen** (Abnahme, Bild groß ansehen).

## Nachtrag 2026-12-03: Diagramm mit Lücken (Spur D, Review-Fix)
- Fehlt für eine Periode ein Wert, bekommt sie einen eigenen Platz im Diagramm und die Linie bricht dort ab (statt Nachbarmonate zusammenzuschieben). Sichtbare Änderung gegenüber 22d, **Abnahme durch den Nutzer offen**.

## Offene Abweichungen zur Freigabe (UI-Review 2026-12-03)
Im Code anders als im Stitch-Bild, **ohne** Änderung von Layout, Reihenfolge oder Überschriften; Entwurf in Stitch ändern
und Freigabe durch den Nutzer stehen aus (AGENTS.md §2.5, UI-Prozess).
- **Seitenleiste:** „Verträge“ steht nach „Fristen“; 22a/22h zeigen es **vor** „Fristen“.
- **Zählerquelle (22h):** Die Token-Karte heißt „Home Assistant“ (`TokHeading`), 22h zeigt „Zugangstoken für Messungen“; auf der
  Seite stehen zwei H2, die beide mit „Home Assistant“ beginnen.
- **Einstellungen (22h):** Der Abschnittstitel „Verträge und Verbrauch“ fehlt; die Abschnitte (Absender, Hinweise) hängen ohne
  Gruppenüberschrift unter den Kacheln.
- **Zuordnungstabelle (22h):** Neben der Sensor-Auswahl steht je Zeile ein Knopf „Zuordnen“. Der Browser meldet „geändert“
  schon bei jedem Pfeil in der geschlossenen Auswahl; gespeichert wird erst mit dem Knopf (Review-Fix).
- **Vertrag (22b):** Bei angekündigter Preiserhöhung steht im Hinweis ein Knopf „Tarife vergleichen“ (Plan: Vergleich bei
  Preiserhöhung anbieten); der Hinweis „Preiserhöhung“ erscheint nur dort, nicht noch einmal im Abschnitt „Hinweise“.
- **Messung (22e):** Fehlertexte stehen mit Symbol am Feld (Zählerstand, Tag), nicht nur in der Ansage; Pfad enthält den
  Vertrag („Verträge › Anbieter – Sparte › Messung erfassen“).

## Nachträge v2 (2026-12-03, Review-Fixes) – Freigabe durch den Nutzer offen
Bilder: `screen-22b-v2.png`, `screen-22e-v2.png`, `screen-22h-v2.png`.
| Screen | Stitch-ID | Änderung |
|---|---|---|
| 22b v2 Vertrag | `c3f9e342779145fc8ec943c9a9f3fbd6` | Knopf „Tarife vergleichen“ im Preishinweis; Hinweis nur dort |
| 22e v2 Messung | `6539c3a6d3ce44bf9b1415312a5b0434` | Fehlertexte mit Symbol am Feld; Pfad mit Vertrag |
| 22h v2 Zählerquelle | `30e9579024f1456781c73f8b4ad54f06` | Knopf „Zuordnen“ je Sensor |
