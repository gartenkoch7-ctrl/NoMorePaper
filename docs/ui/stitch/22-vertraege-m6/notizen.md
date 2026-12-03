# 22 – Verträge, Verlauf, Messung, Kündigung, CHECK24, Einstellungen (M6, Entwürfe S0)

Erzeugt 2026-12-03 im Stitch-Projekt „NoMorePaper“ mit Design-System „Obsidian Slate“, nur erfundene Beispieldaten.
**Status: Entwurf, Freigabe durch den Nutzer offen.** Vor der Umsetzung `code.html` und `screen.png` je Screen abholen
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
- Rückfall bei Abweichungen vom Entwurf: Entwurf zuerst in Stitch ändern (AGENTS.md §2.5).
