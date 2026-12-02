# 19 – Startseite mit „Nächste Fristen“ (Stitch-Entwurf, Vorschlag M5)

- **Stitch-Screen:** `da1e6dc4da734f079ec14dfd9b10f101` (HTML-Datei `projects/17713397687229704853/files/27d69a71643340b99b772cb6e86e8138`); ergänzt Start `f4ee99bb221f4809ba95c39afb54a2e6` (05)
- **Dateien:** [code.html](code.html), [screen.png](screen.png)
- **Ziel im Code:** `WC/Start/StartDeadlinesCard.razor`, `Pages/Home.razor` (P1e); `Layout/SideNav` + `NavItem` (P0u)

## Übernehmen
- Seitenleiste mit sechstem Punkt **„Fristen“** zwischen „Zu prüfen“ und „Einstellungen“.
- Karte „Nächste Fristen“: H2, „1 überfällig“ als Symbol + Text, bis 5 Zeilen (Datum, Satz, „Dokument öffnen“), Link „Alle Fristen“, direkt nach „Zu prüfen“.

## Abgleich mit der App

| Im Entwurf | In NoMorePaper |
|---|---|
| Text „Haushaltsarchiv“ rechts neben H1 | erfunden → weglassen |
| „Überfällig“ doppelt (Kopf + Zeile) | beides erlaubt, jeweils als Text |
| „Dokument öffnen“ in jeder Zeile gleich | Linktext nennt das Dokument (eindeutiger Name) |
| Datum „Fr., 11.12.2026“ | wie Entwurf; Screenreader bekommt Langform (`<time>`/`aria-label`) |
| Symbol „Fristen“ Uhr | einheitlich mit 17 (Kalender) |

## Nicht mitnehmen (§2.5)
- `outline-none` ohne Ersatz, kein „Zum Inhalt springen“, Tailwind-CDN und Google Fonts, Material-Symbols ohne einheitliches `aria-hidden`. Zoom nicht gesperrt.
- `truncate` (5 Treffer) an Listenzeilen: Titel nicht abschneiden.
- `code.html` von Hand übertragen (kein Byte-Abgleich).
