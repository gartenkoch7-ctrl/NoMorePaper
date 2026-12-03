# M5b – NoMorePaper in der Home-Assistant-Companion-App

**Ziel:** Du öffnest in der Companion-App auf dem iPhone den Eintrag „NoMorePaper“ in der HA-Seitenleiste und bedienst die
Oberfläche vollständig dort: suchen, Dokumente ansehen, Fristen, Eingang. Fotos und Dokumente vom iPhone lassen sich
direkt hochladen. Zusätzlich gibt es einen iOS-Kurzbefehl, der mit dem Dokumenten-Scanner scannt und an NoMorePaper
schickt. **Kein Apple-Entwicklerkonto, keine eigene iOS-App.**
**Demo:** Companion-App → Seitenleiste „NoMorePaper“ → angemeldet (bleibt nach App-Neustart) → „Hochladen“ → „Foto
aufnehmen“ → Dokument erscheint → Viewer invertiert, Zoom scharf. Kurzbefehl „Scannen“ im Teilen-Menü → PDF kommt an.
**Voraussetzungen:** M5 (API-Token, HA-Integration, `NoMorePaper:PublicUrl`), M4u (Design), M4 (Upload).
**Größe:** M. **Grundlage:** [ADR-0030](../adr/0030-ha-companion-einbettung.md) (neu),
[ADR-0007](../adr/0007-home-assistant-integration.md), [ADR-0020](../adr/0020-https-ueber-tailscale-serve.md),
[ADR-0021](../adr/0021-konten-mit-identity-und-cookies.md), [ADR-0010](../adr/0010-barrierefreiheit-grundregel.md).

Vom Nutzer entschieden (2026-12-03, nicht neu verhandeln):
- **Komplette Oberfläche** in HA; **erst iframe-Spike, bei Scheitern Ingress-Add-on**
- Erreichbarkeit: **Tailscale läuft dauerhaft auf dem iPhone**, HA und NoMorePaper im selben Tailnet
- **Normale NoMorePaper-Anmeldung** im Frame, kein Schlüssel in der Adresse
- Einbetten **standardmäßig verboten**, nur die eingetragene HA-Adresse ist erlaubt
- **Pflicht im Spike:** Anmeldung bleibt, Viewer (Invertierung, scharfer Zoom), Datei-/Foto-Upload. VoiceOver/Lupe sind
  **Abnahme des Meilensteins** (AGENTS.md §2.5). **Live-Kamera im Frame optional**
- **Kurzbefehl** mit Dokumenten-Scanner als eigene Spur; Upload per Token-Bereich „Dokumente hochladen“
- Eigener kleiner Meilenstein, **parallel zu M6**

Daraus abgeleitet (Planer):
- Der Upload-Dialog bekommt auf kleinen Bildschirmen drei klar beschriftete Schaltflächen „Foto aufnehmen“,
  „Aus Fotos wählen“, „Datei wählen“ (ein Datei-Feld mit `accept`/`capture`-Varianten); **Entwurf zuerst in Stitch**.
- **Ehrliche Grenze:** Ich kann die Companion-App nicht selbst testen. Der Spike besteht aus einer Testseite und einer
  Anleitung; der Nutzer meldet die Ergebnisse zurück (Tabelle unten). Auch den Kurzbefehl baut der Nutzer nach Anleitung.

## Aufgaben

### 0. Gemeinsame Bausteine (Schritt 0)
- [ ] ADR-0030 anwenden; Einstellung `Embedding:HomeAssistantOrigin` (leer = aus) und Seite „Einstellungen“-Feld
- [ ] Token-Bereich „Dokumente hochladen“ (M5-Tabelle `api_tokens.scope`; wenn M6 schon eine Spalte `scope` angelegt hat,
      nur den Wert ergänzen)
- [x] Stitch-Nachtrag S0 (Entwürfe 29–30 freigegeben 2026-12-03, siehe docs/ui/stitch): Upload (mobil, drei Schaltflächen), Einstellungen (Einbettung), Token mit Bereich → Freigabe

### A. Server (Einbettungsschutz, Cookie, Token)
- [ ] Middleware: `Content-Security-Policy: frame-ancestors` und `X-Frame-Options` je Einstellung; Standard verboten
- [ ] Cookie-Attribute für Einbettung (`SameSite=None; Secure`) nur bei gesetzter Adresse
- [ ] `POST /api/v1/documents` mit Token-Bereich „Dokumente hochladen“ (nutzt die bestehende Annahme)
- [ ] Tests: ohne Einstellung nie einbettbar; Lese-Token darf nicht hochladen; Upload-Token darf nicht lesen

### B. Upload-Oberfläche mobil
- [ ] Schaltflächen „Foto aufnehmen“, „Aus Fotos wählen“, „Datei wählen“ mit zugänglichen Namen; Statusmeldung
      (`aria-live`) nach dem Hochladen; Fotos laufen in die Verarbeitung wie Scans (ohne Live-Kantenerkennung)

### C. Spike S1 und Anleitung (zuerst, Nutzer testet)
- [ ] Testseite `/hilfe/ha-einbettung` mit Prüfpunkten; Anleitung in `docs/kb/ha-einbettung.md`: Dashboard in
      Panel-Ansicht, Webseiten-Karte, HTTPS-Adresse, Einstellung setzen
- [ ] Prüftabelle für den Nutzer: Anmeldung bleibt · Viewer · Datei-/Foto-Upload · Live-Kamera · VoiceOver · Lupe
- [ ] **Entscheidung nach dem Spike:** bleibt es bei iframe, oder wird Spur E (Add-on) gestartet

### D. Kurzbefehl
- [ ] Anleitung „Kurzbefehl anlegen“ (Aktionen: Dokumente scannen → PDF → Inhalte von URL abrufen mit Token) in
      `docs/kb/ha-einbettung.md`; Token mit Bereich „Dokumente hochladen“ im Konto erzeugen
- [ ] Beispiel-`curl` zum Testen des Endpunkts

### E. Ingress-Add-on (nur wenn der Spike scheitert)
- [ ] `ha-addon/` mit `config.yaml` (`ingress: true`), Reverse-Proxy auf die NoMorePaper-Adresse, Basispfad in Blazor
- [ ] Eigener Detailplan vor dem Start (Modell **Opus**/`high`), da Stolpersteine (Session, 401, Basispfad) bekannt sind

### Abschluss
- [ ] Gesamt-Review (AGENTS.md §8); KB `ha-einbettung.md`; Status in der Roadmap
- [ ] VoiceOver- und Lupen-Prüfung durch den Nutzer

## Parallelisierung
**Schritt 0** (steuernde Sitzung auf `feat/m05b-ha-einbettung`): ADR, Einstellung, Token-Bereich, Stitch S0.

| Spur | Inhalt | Branch | Start | wartet auf |
|---|---|---|---|---|
| A | Server (Header, Cookie, Token) | `feat/m05b-a-server` | nach Schritt 0 | – |
| B | Upload-Oberfläche mobil | `feat/m05b-b-upload-ui` | nach Schritt 0 (Stitch-Freigabe) | – |
| C | Spike, Testseite, Anleitung | `feat/m05b-c-spike` | nach A | A |
| D | Kurzbefehl-Anleitung | `feat/m05b-d-kurzbefehl` | nach A | A |
| E | Add-on | `feat/m05b-e-addon` | nur nach C-Ergebnis | C |

**Exklusiv-Dateien:** A: `Server/Embedding/*`, Token-Endpunkt; B: `Web.Client/Pages/Upload*`; C/D/E: Docs, Testseite,
`ha-addon/`. **Hotspots:** Einstellungsseite, Texte, Telemetrie-Katalog, `Program.cs`. **Merge-Reihenfolge:** A, B, C, D,
(E). Schnell nutzbar ist A + C: danach kann der Nutzer den Spike am iPhone fahren.

## Detailplan (Stufe-Einschätzung)

**Erstellt von:** Opus · **Datum:** 2026-12-03 · **Vorbehalt:** Pfade nach dem M5-Merge gegen `develop` abgleichen.

| Paket | Dateien (grob) | Modell | Effort | Akzeptanz |
|---|---|---|---|---|
| P0 Schritt 0 | `docs/adr`, Einstellungen, Token-Scope, Stitch | **Opus** | `high` | Build, Tests, Freigabe Stitch |
| PA Server | `Server/Embedding/FrameHeadersMiddleware.cs` (~60 Zeilen), `EmbeddingOptions.cs`, `Documents/TokenUploadEndpoint.cs`, `T/Embedding/*Tests.cs` | **Sonnet** | `medium` | Tests: Standard verboten, nur gesetzte Adresse erlaubt, Token-Bereiche getrennt |
| PB Upload-UI | `Web.Client/Pages/Upload*.razor`, `wwwroot/css/upload.css`, Texte | **Sonnet** | `medium` | UI-Test: drei Schaltflächen mit Namen; Sichtprüfung |
| PC Spike | `Web.Client/Pages/Help/EmbeddingCheck.razor`, `docs/kb/ha-einbettung.md` | **Sonnet** | `medium` | Nutzer fährt Prüftabelle |
| PD Kurzbefehl | `docs/kb/ha-einbettung.md` (Abschnitt), Beispiel-Skript | **Haiku** | `low` | Nutzer legt den Kurzbefehl an, PDF kommt an |
| PE Add-on | `ha-addon/*` | **Opus** | `high` | Eigener Detailplan |
| PT Texte, Katalog, KB, Häkchen | diverse | **Haiku** | `low` | Build grün |

**Telemetrie:** `EmbeddingHeadersApplied` (ohne Adresse im Klartext, nur „gesetzt/leer“), `TokenUploadAccepted` (Größe,
Medientyp, ohne Dateinamen).

## Offene Fragen / Risiken
- **iframe in der Companion-App** zeigt laut Berichten auf iOS oft Leerseiten oder hängt (Cookies von Drittseiten, HTTPS) →
  Spike S1 zuerst, Add-on als Rückfall.
- **Ingress** hat eigene Stolpersteine (Session, 401, Basispfad) → eigener Detailplan.
- Ob die **Live-Kamera** im Frame funktioniert, hängt von der Companion-App ab; der Upload per Auswahlfenster ist der
  Pflichtweg, der Kurzbefehl der Ersatz.
- **VoiceOver im verschachtelten Frame** kann zusätzliche Navigation kosten → Abnahme am Gerät.
- Die Annahme „Tailscale immer an“ bestimmt Weg 1; fehlt sie, bleibt nur Weg 2.
