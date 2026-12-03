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
| Vertrag | Objekt mit Anbieter, Kosten, Laufzeit, Kündigungsfrist und zugehörigen Dokumenten; in M6 ein **Versorgervertrag** (`UtilityContract`) einer Sparte. Ein Dokument gehört zu höchstens einem Vertrag |
| Preiserhöhung | Neuer Betrag eines Vertrags ist höher als der bisherige; bei Versorgern ein höherer Arbeits- oder Grundpreis ab einem Stichtag (Preisalarm) |
| Spike | Zeitbegrenzter Versuch, der eine technische Frage klärt |
| Übernahme | Einstellung je Konto und Fristart: kommt die Frist in Kalender und HA-Erinnerung – automatisch, nach Bestätigung (Werk) oder nie. Die Liste der Fristen zeigt immer alle |
| Vorlauf | Tage vor der Fälligkeit, an denen Kalender-Alarm und HA-Erinnerung kommen (Erinnerungstag = Fälligkeit − Vorlauf; 0–90, Werk je Art) |
| Automatisch erkannt | Frist, die das LLM fand und die noch niemand bestätigt oder geändert hat |
| Überfällig | Offene Frist, deren Tag vorbei ist; bleibt, bis jemand abhakt. Termin und Ablauf sind stattdessen ab dem Folgetag **vergangen** |
| API-Token (Zugriffsschlüssel) | `nmp_…` für `/api/v1`, gehört einem Konto, gespeichert als SHA-256; z. B. für Home Assistant. Hat genau einen **Token-Bereich** |
| Token-Bereich | Was ein API-Token darf (`api_tokens.scope`): „lesend“ (Werk, auch für alle Tokens aus M5) oder „Messungen schreiben“ (nur `POST /api/v1/readings`) |
| Erinnerungstag | Tag, an dem Kalender und Home Assistant an eine Frist erinnern |
| Sparte | Art der Versorgung eines Vertrags: Strom, Gas, Wasser, Fernwärme; legt die erlaubten Einheiten fest (Gas m³ oder kWh, Fernwärme kWh oder MWh) |
| Zähler | Gerät, dessen Stände erfasst werden; höchstens einer je Versorgervertrag. Bei Gas in m³ mit Umrechnungsfaktor kWh je m³ |
| Messung (Zählerstand) | Stand eines Zählers an einem Tag; ein Wert je Zähler und Tag. Verbrauch wird aus Ständen berechnet, nie gespeichert |
| Quelle (einer Messung) | Herkunft eines Zählerstands mit Vorrang: von Hand › Rechnung › Zählerfoto › Home Assistant. Eine schwächere Quelle ersetzt nie eine stärkere; Werte aus Rechnungen sind zu prüfen |
| Widerspruch (Messung) | Zwei Quellen nennen für denselben Tag Werte, die mehr als die Toleranz auseinanderliegen. Die Toleranz ist absolut in der Einheit des Zählers: der mittlere Tagesverbrauch (Median) der 30 Tage davor, mindestens 1 kWh bzw. 1 m³ (bei MWh 0,001 MWh). Kein Anteil am Zählerstand, sonst fiele eine falsch gelesene Ziffer bei einem alten Zähler nie auf |
| Tarif | Preise eines Vertrags ab einem Stichtag: Arbeitspreis, Grundpreis, Währung, brutto oder netto mit Steuersatz |
| Arbeitspreis | Preis je verbrauchter Einheit (kWh oder m³) |
| Grundpreis | Fester Preis je Tag, Monat oder Jahr, unabhängig vom Verbrauch; wird taggenau je Kalenderjahr anteilig gerechnet |
| Effektiver Preis | Gesamtkosten (Arbeits- plus anteiliger Grundpreis, brutto) geteilt durch den Verbrauch eines Zeitraums, auf 4 Stellen |
| Abschlag | Monatliche Vorauszahlung an den Versorger; „passt“, solange sie weniger als 25 % (einstellbar) von den Kosten der letzten Abrechnung abweicht |
| Wunschpreis | Bruttopreis je Einheit, den der Nutzer zahlen möchte; Vergleichswert nur in NoMorePaper |
| Hoher Verbrauch | Tagesverbrauch über Faktor × gleitendem Median der letzten 30 Tage (Werk Faktor 3, mindestens 7 Tage Verlauf) |
| Kündigungsfenster | Nächster Tag, bis zu dem gekündigt sein muss, und das Ende, zu dem die Kündigung wirkt; aus Laufzeit, Verlängerung und Kündigungsfrist |
