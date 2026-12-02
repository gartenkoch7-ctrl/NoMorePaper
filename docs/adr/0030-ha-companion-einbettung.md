# ADR-0030: NoMorePaper in der Home-Assistant-Companion-App (Einbettung, Upload, Kurzbefehl)

- **Status:** Angenommen
- **Datum:** 2026-12-03

Ergänzt [ADR-0007](0007-home-assistant-integration.md), [ADR-0020](0020-https-ueber-tailscale-serve.md) und
[ADR-0021](0021-konten-mit-identity-und-cookies.md). Entschieden vom Nutzer am 2026-12-03 (Plan
[M5b](../plan/m5b-ha-einbettung.md)).

## Kontext
Eine eigene iOS-App würde ein Apple-Entwicklerkonto (99 € im Jahr) erfordern. Der Hauptnutzer hat Home Assistant OS mit
Tailscale-Add-on und die Companion-App auf dem iPhone. Die Companion-App ist schon signiert und kann Webseiten in einer
Dashboard-Ansicht zeigen.

## Entscheidung
- Die **komplette Oberfläche** von NoMorePaper soll als Eintrag in der HA-Seitenleiste der Companion-App nutzbar sein.
- **Weg 1 (zuerst, Spike S1):** HA-Dashboard in Panel-Ansicht mit **Webseiten-Karte** (iframe). Das iPhone erreicht
  NoMorePaper per HTTPS über Tailscale Serve (ADR-0020). **Weg 2 (nur wenn der Spike scheitert):** ein
  **Ingress-Add-on** reicht NoMorePaper durch HA durch (gleicher Ursprung wie HA, keine Drittanbieter-Cookies).
- **Anmeldung** bleibt die normale NoMorePaper-Anmeldung (ADR-0021). Ein API-Schlüssel in der Adresse ist
  ausgeschlossen (Logs, Verlauf). Das Cookie wird für den Einbettungsfall `SameSite=None; Secure` gesetzt, **nur** wenn die
  Einbettung aktiviert ist.
- **Einbettungsschutz:** Standardmäßig ist Einbetten verboten (`frame-ancestors 'none'`, `X-Frame-Options`). Ein
  Einstellungsfeld „Home-Assistant-Adresse für Einbettung“ erlaubt **genau diese Adresse** (`frame-ancestors <Adresse>`).
- **Upload auf dem iPhone:** Fotos und Dokumente laufen über das **System-Auswahlfenster** des Datei-Felds
  („Foto aufnehmen“, „Fotomediathek“, „Dateien“). Das braucht keine Kamera-Freigabe im Frame und ist der Pflichtweg. Die
  **Live-Kamera** (`getUserMedia`, M4) im Frame ist **optional** und wird im Spike geprüft. Dateien auf dem iPhone sind nur
  zugänglich, wenn der Nutzer sie ausdrücklich auswählt.
- **Scannen per Kurzbefehl:** Ein iOS-Kurzbefehl nutzt den eingebauten **Dokumenten-Scanner** und sendet das PDF per
  **API-Token** an die Upload-Schnittstelle. Dafür bekommt der Token (M5, bisher nur Lesen) einen **zweiten Bereich
  „Dokumente hochladen“**. Der Kurzbefehl wird vom Nutzer **nach Anleitung** angelegt; NoMorePaper liefert keine signierte
  Datei (ohne Apple-Werkzeuge nicht erzeugbar).
- **Abnahme:** Spike-Pflicht: Anmeldung bleibt nach App-Neustart, Viewer mit Invertierung und scharfem Zoom,
  Datei-/Foto-Upload. Für den **Meilenstein** zusätzlich VoiceOver und Bildschirmlupe (AGENTS.md §2.5).

## Verworfen
Eigene iOS-App (Entwicklerkonto), Sideloading (7-Tage-Ablauf), Token in der Adresse, Einbetten für jede Herkunft,
Ingress-Add-on als erste Wahl (mehr Aufwand, eigene Stolpersteine), HA als reine Anzeige von Sensoren (geht schon über M5).

## Folgen
- Der Server liest die Einbettungs-Adresse aus den Einstellungen und setzt Header und Cookie-Attribute passend;
  Architekturtest/Unit-Test prüft, dass ohne Einstellung nie eingebettet werden darf.
- Die Token-Tabelle (M5) braucht den Bereich „Dokumente hochladen“; Lese-Token bleiben unverändert.
- Falls Weg 2 nötig wird: neues Verzeichnis `ha-addon/` (Add-on-Konfiguration mit `ingress: true`, Reverse-Proxy auf die
  NoMorePaper-Adresse); eigener Plan-Eintrag.
- Das Ergebnis des Spikes wird in `docs/kb/ha-einbettung.md` festgehalten (nur Beobachtungen, keine Inhalte).
