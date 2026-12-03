# Glossar

| Begriff | Bedeutung |
|---|---|
| Dokument | Ein abgelegtes Schriftstück: Original + PDF/A + Metadaten |
| Original | Die unverändert gespeicherte Eingangsdatei |
| PDF/A | Archivformat mit eingebettetem OCR-Text, durchsuchbar |
| Eingang | Quelle, aus der Dokumente kommen (Upload, Kamera, Ordner, IMAP, iCloud) |
| Zuordnung | Automatisches Füllen von Feldern und Tags durch das LLM |
| Feld | Feste Eigenschaft: Absender, Dokumentart, Datum, Betrag |
| Tag | Freies Schlagwort, mehrere je Dokument |
| Frist | Datum, bis zu dem etwas zu tun ist (Zahlung, Kündigung, Termin …), gehört zu einem Dokument; erkannt vom LLM oder von Hand angelegt ([fristen.md](fristen.md)) |
| Privat | Markierung: Dokument nur für das anlegende Konto sichtbar |
| Haushalt | Gruppe von Konten, die einen gemeinsamen Bestand teilen |
| Worker | Eigener Prozess für Verarbeitung und Abholen |
| Intelligent invertiert | Darstellung: Helligkeit umgedreht, Farbton erhalten, Fotos original |
| Fristart | Kategorie einer Frist (Zahlung, Kündigung, Termin, Ablauf …) mit eigener Übernahme- und Vorlauf-Einstellung |
| CalDAV | Standardprotokoll zum Lesen/Schreiben von Kalendern, von iCloud unterstützt |
| Version | Eine Datei eines Dokuments: Original oder bearbeitete Fassung |
| Papierkorb | Ablage entfernter Versionen/Dokumente, 30 Tage wiederherstellbar |
| Stapel | Mehrere Briefe in einem Scan, werden in Einzeldokumente getrennt |
| Vertrag | Objekt mit Anbieter, Kosten, Laufzeit, Kündigungsfrist und zugehörigen Dokumenten |
| Preiserhöhung | Neuer Betrag eines Vertrags ist höher als der bisherige |
| Spike | Zeitbegrenzter Versuch, der eine technische Frage klärt |
| Übernahme | Einstellung je Konto und Fristart: kommt die Frist in Kalender und HA-Erinnerung – automatisch, nach Bestätigung (Werk) oder nie. Die Liste der Fristen zeigt immer alle |
| Vorlauf | Tage vor der Fälligkeit, an denen Kalender-Alarm und HA-Erinnerung kommen (Erinnerungstag = Fälligkeit − Vorlauf; 0–90, Werk je Art) |
| Automatisch erkannt | Frist, die das LLM fand und die noch niemand bestätigt oder geändert hat |
| Überfällig | Offene Frist, deren Tag vorbei ist; bleibt, bis jemand abhakt. Termin und Ablauf sind stattdessen ab dem Folgetag **vergangen** |
| API-Token (Zugriffsschlüssel) | `nmp_…`, nur lesend für `/api/v1`, gehört einem Konto, gespeichert als SHA-256; z. B. für Home Assistant |
| Erinnerungstag | Tag, an dem Kalender und Home Assistant an eine Frist erinnern |
