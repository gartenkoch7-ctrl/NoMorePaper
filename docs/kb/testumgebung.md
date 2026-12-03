# Testumgebung

## Automatisch geprüft

- **Entwicklungsrechner:** Windows 11 mit Docker (Rancher Desktop, WSL).
- **Browser:** Playwright Chromium, headless, für die automatischen Tests.
- **Barrierefreiheit (axe-core):** WCAG 2.0, 2.1 und 2.2, Stufen A und AA, dazu Best Practices.
  AAA-Kontrast (`color-contrast-enhanced`) seit M4u nicht mehr (ADR-0026). Geprüft werden alle
  Seiten in DE und EN.
- **Tastatur:** Skip-Link, Tab-Reihenfolge, Fokusziel. Die Breite des Fokusrahmens wird seit M4u
  nicht geprüft (kein eigener Rahmen, ADR-0026).
- **Datenbank:** Testcontainers mit `postgres:17-alpine`. Jeder Test hat eine eigene Datenbank;
  `Infrastructure.Tests` verbindet sich deshalb **ohne Pooling**. Ein Pool je Datenbank hält seine
  Verbindungen bis zum Ende des Laufs offen und sprengt ab etwa 80 Datenbanken die 100 Verbindungen
  des Servers (`53300: too many clients`, seit M3).

Befehle und Ablauf: [build-und-tooling.md](build-und-tooling.md).

## Nicht automatisch geprüft

Diese Punkte brauchen eine Sichtprüfung mit einem Screenreader: NVDA unter Windows, VoiceOver auf
dem iPhone.

- **Skip-Link:** Ansage des Skip-Links, und die Landung in `main`.
- **Sprachknöpfe:** Ansage „Deutsch/English, Umschalter, gedrückt“, in der Gruppe „Sprache“.
- **Sprachwechsel:** Ansage nach dem Neuladen.
- **Lade- und Fehlertext:** zweisprachig in `index.html`.
- **Fokus nach Navigation:** Der Fokus landet auf der H1.
- **Fokus mit Lupe:** Die Bildschirmlupe des Nutzers hebt den Fokus in der App sichtbar hervor (ADR-0026).
- **PWA-Installation:** auf iOS und Android.

Begründung: axe-core prüft nicht, ob Ansagen sinnvoll sind (siehe [AGENTS.md §2.5](../../AGENTS.md)).

## Erster Live-Test mit dem Compose-Stack (2026-12-03, Rancher Desktop)
- `docker compose up -d --build` mit eigenem Zertifikat (`scripts/new-keyring-certificate.ps1`) und `.env`; alle Container healthy, 13 Migrationen angewendet, fremder Hostname → 400. Der Worker lädt das Modell beim ersten Start selbst (6 GB, rund 10 Minuten); bis dahin bleiben Dokumente nach der OCR unerkannt und werden danach automatisch erkannt.
- Skriptzugriff ohne Browser: Änderungen unter `/api` brauchen den Header `X-NoMorePaper-Request: 1` (Cross-Site-Schutz), Erstanmeldung `POST /api/setup`, Upload `POST /api/documents` (multipart `file`).
- Erfundene Test-Rechnung (Stadtwerke, 84,20 EUR, zahlbar bis 15.12.2026): OCR + PDF/A in Sekunden, Erkennung ca. 58 s (Absender, Art „Rechnung“, Datum, Betrag), Fristenstufe ca. 40 s → Frist „Zahlung, 15.12.2026, Rechnungsbetrag überweisen“, automatisch erkannt (zu bestätigen). Seiten `/`, `/fristen`, `/fristen/einstellungen`, `/konto` antworten 200; Kalender „nicht verbunden“.
- Offen: Sichtprüfung der Seiten, iCloud, Home Assistant.
