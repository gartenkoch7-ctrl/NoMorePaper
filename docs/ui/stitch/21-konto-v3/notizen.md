# 21 – Konto v3 mit „Home Assistant“ (Stitch-Entwurf, Vorschlag M5)

- **Stitch-Screen:** `ac4711d4979242daace19f66d68797e9` (HTML-Datei `projects/17713397687229704853/files/67f07b956fd04735a179cc4e6b0e7d25`); ergänzt Konto v2 `4c56ae56917342f184414ee675bc3c8f` (09)
- **Dateien:** [code.html](code.html), [screen.png](screen.png)
- **Ziel im Code:** `WC/Accounts/ApiTokensCard.razor`, `Pages/Account.razor` (P3b)

## Übernehmen
- Abschnitt „Home Assistant“: Erklärsatz, Tabelle (Name, Angelegt, Zuletzt benutzt, Private Fristen, Aktion „Widerrufen“), Formular „Name des Schlüssels“ + „Auch meine privaten Fristen“ + „Neuen Schlüssel erstellen“.
- Einmalige Anzeige: H3, Warnsatz, Feld `readonly`, „Kopieren“ + „Kopiert“ (Symbol + Text).
- Rückfrage „Schlüssel … widerrufen?“ in der Seite, Abbrechen zuerst.

## Abgleich mit der App

| Im Entwurf | In NoMorePaper |
|---|---|
| Nummern „01“–„06“ an den Abschnitten | Zierde → weglassen |
| Passwortfelder ohne Auge-Knopf (v2 hatte ihn) | wie bestehende Konto-Seite |
| Widerrufen-Rückfrage ganz rot gefüllt | neutral wie `ConfirmBox` |
| Rückfrage und Schlüsselanzeige gleichzeitig | nie gleichzeitig; Rückfrage in der Zeile des Schlüssels |
| „Überall abmelden“ rot gefüllt | wie bestehende Seite |
| Abschnitt „Bearbeitete Dokumente“ | besteht seit M4b, unverändert |
| Kalender-Verbindung nicht im Konto | liegt in Fristen-Einstellungen (18) |

## Nicht mitnehmen (§2.5)
- `outline-none` ohne Ersatz (7×), kein „Zum Inhalt springen“, Tailwind-CDN und Google Fonts, Material-Symbols teils ohne `aria-hidden`. Zoom nicht gesperrt.
- `cursor-pointer` an Mail-Zeilen (3×): echte Knöpfe/Links.
- `code.html` von Hand übertragen (kein Byte-Abgleich).
