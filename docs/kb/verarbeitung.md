# Verarbeitung: Pipeline vom Upload bis Done

Beschreibt, wie ein Dokument im Worker verarbeitet wird. Entscheidung und Begründung der Werkzeuge:
[ADR-0016](../adr/0016-ocrmypdf-und-ubuntu-worker-image.md).

## Ablauf

1. **Upload:** Die API nimmt die Datei an (max. 100 MB) und legt sie im Eingangsordner `inbox`
   ab. Dazu gibt es einen Eintrag in der Warteschlange `processing_jobs`.
2. **Warteschlange:** Der Worker holt den fälligen Job mit der kleinsten `priority`, bei
   Gleichstand den frühesten (`next_attempt_at`), mit `FOR UPDATE SKIP LOCKED` und zählt dabei
   `attempt` hoch. Die Sperre hält 15 Minuten. Neue Uploads haben Priorität 0, der Bestand der
   Erkennung 10 (seit M3).
3. **Worker:**
   1. `StartProcessing` setzt den Status auf „Processing“.
   2. Das Original wird in einen eigenen Arbeitsordner `/data/tmp/attempt-<guid>` kopiert. OCR
      läuft dort, Ergebnis ist `archive.pdf`.
   3. Das Original wird ins Archiv verschoben.
   4. Status „Done“. Der Job wird nicht gelöscht, sondern geht in derselben Transaktion in die
      Stufe `Recognition` über (`stage`, `attempt = 0`, sofort fällig). Nur ohne Text oder ohne
      Besitzer wird er gelöscht, weil es nichts zu erkennen gibt.
   5. Der Arbeitsordner wird gelöscht, auch nach einem Fehler.
   6. Prüfung auf inhaltliche Duplikate (Trigramme), danach die Erkennung als eigene Stufe mit
      eigenen Wiederholungen: [erkennung.md](erkennung.md), Abschnitt „Umsetzung im Worker“.
   Der erkannte Text ist über `GET /api/documents/{id}/text` lesbar (`null` vor „Done“, leer ohne Text;
   Sichtbarkeit wie das Dokument, fremde private Dokumente liefern 404).
4. **Fehler:** Der Job wird nach 1, 5 und 30 Minuten erneut versucht. Nach 4 Versuchen steht er
   auf „Failed“. Gespeichert wird nur der technische Grund, ohne Dokumentinhalt.
5. **Dauerhafte Fehler:** Kann die Eingabe selbst nicht verarbeitet werden, steht das Dokument
   sofort auf „Failed“, ohne weitere Versuche. Das gilt für OCRmyPDF-Exit-Code 2 (ungültige
   Eingabe) und 8 (verschlüsseltes PDF) und für nicht unterstützte Medientypen.

## Stufen (M4b)

`processing_jobs.stage` kennt `Recognition`, `Edit`, `Separation`, `Deadlines` (M5) und `Contracts` (M6) (`JobStage`). Jede Stufe hat einen
Ausführer `IStageRunner` (`RunAsync(queue, claim, stoppingToken)`), registriert als Schlüsseldienst je
Stufe. `ProcessNextDocument` löst den Ausführer über den Scope des Auftrags auf und ruft ihn auf; fehlt er,
schreibt die Verarbeitung Fehler 5000 (`StageRunnerMissing`), und der Versuch zählt als fehlgeschlagen.

- `Edit` (`EditStageRunner`): geplante Seitenbearbeitung, qpdf, OCR ohne Drehung und Geraderichtung,
  danach neues Archiv. Ablauf: [scan-bearbeitung.md](scan-bearbeitung.md).
- `Separation` (`SeparationStageRunner`): Trennvorschlag bei mehrseitigen Scans nach der OCR, vor der Erkennung.
  Scheitert der letzte Versuch, läuft die Erkennung ohne Vorschlag weiter. Ablauf: [scan-bearbeitung.md](scan-bearbeitung.md).
- Die Weiche zwischen den Stufen liegt in der Warteschlange (`JobQueue.CompleteAsync`, `SeparationHeuristics.IsScannedStack`): Nach der OCR
  folgt `Separation`, wenn der Scan mehrseitig ist und keine eigene Textebene hat und kein Teil eines Splits ist
  (`Document.SplitFrom`); sonst direkt `Recognition`.
- `Deadlines` (`DeadlineStageRunner`, M5, ADR-0028; Vorfilter, Prüfungen, Ersetzen und Bestand: [fristen.md](fristen.md)): Fristen per lokalem LLM. Folgt jeder Erkennung und jeder
  geplanten Bearbeitung; direkt nach OCR bzw. Trennung bei bestätigten Feldern. Nach einer aufgegebenen Erkennung,
  oder Bearbeitung, wenn der Text noch nicht nach Fristen durchsucht ist (`deadline_scan_at` leer, Text und
  Besitzer), gleich wie alt;
  nach einer Seitenanalyse nur, wenn der Fristen-Rückstand das Dokument nähme (zusätzlich erkannt und eingegangen in
  den letzten 12 Monaten). Der Fristen-Rückstand lässt Dokumente ohne Seiteninformation dem Seiten-Rückstand,
  dessen Analyse dann zu den Fristen weitergeht; so nimmt beim Start keiner dem anderen ein Dokument weg. Wer die Stufe
  betritt oder neuen Text bekommt (OCR, Bearbeitung), verliert `deadline_scan_at`: Eine aufgegebene Stufe holt so
  der Rückstand beim nächsten Start nach. Ohne Text oder Besitzer gibt es keinen Auftrag; ohne Text gehen die offenen
  automatischen Fristen gleich mit (der Text, aus dem sie stammen, ist weg), ohne auf das Modell zu warten. Scheitert
  der letzte Versuch der Stufe, geht der Auftrag zur Vertragsstufe weiter (oder endet), das Dokument bleibt ungescannt.
- `Contracts` (`ContractsStageRunner`, M6, ADR-0029; Ablauf und Messung: [erkennung.md](erkennung.md#vertragsstufe-m6)):
  Vertrag, Zählerstand und Tarif aus Rechnungen, Preisänderungen und Vertragsschreiben, per lokalem LLM. Folgt
  `Deadlines` nur, wenn der Text eine Sparte und einen Versorgerbegriff nennt (`ContractHints`, Weiche in
  `JobQueue.EndOrLookForContractsAsync`, auch nach aufgegebenen Fristen) und das Dokument einen Besitzer hat und nicht
  im Papierkorb liegt; sonst endet der Auftrag nach den Fristen wie bisher, und ungeprüfte Werte aus einem früheren
  Lauf gehen (der Text nennt keinen Versorger mehr). Eine Bearbeitung übernimmt auch einen Vertragsauftrag (wie den Fristenauftrag,
  3451), eine neue Erkennung setzt ihn zurück. Scheitert der letzte Versuch, wird nur der Auftrag entfernt. Ein
  Rückstand für alte Dokumente fehlt (keine Markierung „Verträge gelesen“ in `documents`).
- Eine Bearbeitung übernimmt einen wartenden Erkennungs- oder Trennauftrag des Dokuments (3976): die Erkennung folgt
  der Bearbeitung. Einen Fristenauftrag übernimmt sie auch, wenn ein Worker ihn hält (3451); dessen Versuch verliert
  den Anspruch, die Fristen folgen der Bearbeitung. Läuft ein anderer Auftrag des Dokuments oder wartet einer, wird
  die Bearbeitung abgelehnt (3977).
- Erkennung neu anstoßen (`RequeueRecognitionAsync`, z. B. beim Übergeben): ein Erkennungsauftrag beginnt neu, eine
  wartende oder laufende Seitenanalyse (Stufe `Edit` ohne geplante Bearbeitung) wird zur Erkennung; einer geplanten
  Bearbeitung wird `recognize_after` gesetzt, OCR und Trennung führen ohnehin zur Erkennung. Sonst bliebe ein
  übergebenes Dokument ohne Angaben, bis der Rückstand beim nächsten Start sie nachholt.
- Wird ein Dokument endgültig entfernt (Papierkorb), während der Worker noch an ihm arbeitet, schreibt der Versuch
  seine Dateien unter Umständen erst nach dem Löschen der Ordner. `ProcessNextDocument` prüft darum nach jedem Versuch,
  ob das Dokument noch existiert, und löscht sonst seine Ordner (5001).

## Besitz eines Jobs

- Jedes Holen schreibt eine neue, zufällige `claim_id` (uuid) in den Job. Sie ist der Ausweis
  des Workers. Starten, Abschließen, Fehlschlag und Zurückgeben wirken nur, solange der Job noch
  diese `claim_id` hat (`WHERE document_id = … AND claim_id = …`, Zeile mit `FOR UPDATE`
  gesperrt). Ein geplanter neuer Versuch und das Zurückgeben setzen sie auf `NULL`.
- `attempt` zählt nur die Versuche und ist kein Ausweis, denn die Nummer kann sich wiederholen
  (siehe Zurückgeben). Eine `claim_id` wiederholt sich nie.
- Läuft die Sperre ab und holt ein anderer Worker den Job, zählt er einen neuen Versuch. Der alte
  Worker ändert danach nichts mehr an Job und Dokument, sein Ergebnis wird verworfen (Log 2110).
  Das gilt auch, wenn der neue Besitzer den Job zurückgibt und ein dritter ihn holt.
- **Herunterfahren:** Wird der Worker mitten in einem Dokument beendet, gibt er den Job zurück:
  `claim_id = NULL`, `locked_until = NULL`, `attempt - 1`. Der Job ist sofort wieder fällig und
  der abgebrochene Versuch zählt nicht. Das geht nur einmal je Holen, weil die `claim_id` dabei
  verschwindet. Dafür bleiben höchstens 5 Sekunden.
- Endet der Versuch beim Herunterfahren mit irgendeinem Fehler (z. B. ein abgebrochenes
  Werkzeug mit Exit-Code), gilt das nicht als Fehlschlag: Der Job wird ebenso zurückgegeben.
- Ein Absturz gibt nichts zurück. Der Versuch bleibt gezählt (siehe Bekannte Lücken).

## Arbeitsordner

- Arbeitskopien und temporäre Dateien der Werkzeuge liegen in `/data/tmp` auf dem Daten-Volume,
  nicht in `/tmp`. `/tmp` ist im Container ein tmpfs, also Arbeitsspeicher; ein Scan mit seinen
  Zwischenbildern braucht leicht Hunderte MB.
- Die Werkzeuge bekommen `TMPDIR` auf den Arbeitsordner des Versuchs gesetzt. OCRmyPDF,
  Tesseract und Ghostscript schreiben ihre Zwischendateien so dorthin und sie verschwinden mit
  dem Ordner, auch wenn ein Werkzeug wegen Zeitüberschreitung beendet wird.
- Der Worker selbst behält `/tmp` als `TMPDIR` (nur kleine Dateien der .NET-Laufzeit).
- **Beim Start** legt der Worker `/data/tmp` an und löscht darin alles, was älter als einen Tag
  ist. Das sind Reste von Versuchen, bei denen der Worker hart beendet wurde (Absturz, Speicher).
  Jüngere Einträge bleiben, weil ein zweiter Worker auf demselben Volume sie noch nutzen könnte.
- Der Server ist davon nicht betroffen; er puffert Uploads weiter in seinem `/tmp`.

## Werkzeuge und Pakete

| Schritt | Werkzeug | Hinweis |
|---|---|---|
| OCR und PDF/A | OCRmyPDF 15.2 | Tesseract `deu+eng`, Aufruf `--output-type pdfa --rotate-pages --deskew --skip-text --jobs 2 --invalidate-digital-signatures`, Zeitlimit 10 Minuten je Dokument. Exit-Codes: 2 ungültige Eingabe, 8 verschlüsselt (beide dauerhaft). |
| Bilder zu PDF | img2pdf 0.5.1 | JPG und PNG. PNG mit Alphakanal (geprüft: RGBA und Graustufen mit Alpha, auch mit schwarzen durchsichtigen Pixeln) übernimmt img2pdf als weiche Maske (`/SMask`); OCRmyPDF rendert sie auf Weiß und erkennt den Text. OCRmyPDF selbst lehnt Bilder mit Alphakanal ab, deshalb gehen Bilder immer erst durch img2pdf. |
| HEIC | heif-convert | Paket `libheif-plugin-libde265` nötig, danach img2pdf |
| Text | pdftotext | Textextraktion |
| Basis | `mcr.microsoft.com/dotnet/aspnet:10.0` | Ubuntu 24.04, 691 MB auf der Platte, 189 MB komprimiert |

Python läuft nur als Werkzeug im Container. Die CI installiert dieselben apt-Pakete.

### Signierte PDFs

OCRmyPDF verweigert ein PDF mit digitaler Signatur (erkannt an `/SigFlags` im Formular-Wörterbuch)
mit Exit-Code 2. Mit `--invalidate-digital-signatures` läuft es durch, die Signatur ist danach
nur im Archiv-PDF ungültig. Das Original mit gültiger Signatur bleibt unverändert im Archiv und
ist per Download erreichbar.

## OCR-Tests lokal

Auf Windows fehlen die Werkzeuge, die OCR-Tests werden übersprungen. Im Container laufen sie so:

```powershell
# Einmal: SDK-Image mit denselben apt-Paketen wie in der CI bauen (Dockerfile mit FROM mcr.microsoft.com/dotnet/sdk:10.0 + apt-get install aus ci.yml)
docker run --rm -v "${PWD}:/src:ro" <image> bash -c 'mkdir /work && cd /src && tar --exclude=bin --exclude=obj -cf - . | tar -xf - -C /work && cd /work && dotnet test --project tests/NoMorePaper.Infrastructure.Tests/NoMorePaper.Infrastructure.Tests.csproj -- --filter-namespace NoMorePaper.Infrastructure.Tests.Ocr'
```

Die Datenbanktests brauchen Docker im Container und laufen deshalb besser auf dem Host.

## Limits

- Upload: max. 100 MB.
- Text: wird bei 500 000 Zeichen abgeschnitten. Postgres erlaubt für `tsvector` höchstens 1 MB.
- OCR: 10 Minuten je Dokument.

## Gemessene Zeiten

Gemessen auf dem Windows-Entwicklungs-PC in Docker, nicht auf dem Server.

| Eingang | Dauer |
|---|---|
| Gescannter Brief, 3 Seiten, 300 dpi | 5,9 s |
| JPEG-Foto | 2,1 s |
| Gescanntes PDF, 8 Seiten, 300 dpi (img2pdf), Upload bis Done | 13–14 s |
| PNG mit Alphakanal, 1 Seite, 300 dpi | 3,0 s |

Das Akzeptanzkriterium (Upload bis Done in unter 2 Minuten auf dem Server) ist damit noch
nicht gemessen. Siehe [m1-durchstich.md](../plan/m1-durchstich.md).

## Bekannte Lücken

- Wird der Worker hart beendet (Absturz, `kill -9`), bleibt der Job bis zu 15 Minuten gesperrt
  und zählt einen Versuch. Nach vier solchen Abbrüchen steht das Dokument auf „Failed“.
- Ein Worker, dessen Sperre abgelaufen ist, kann das Archiv-PDF noch überschreiben, bevor sein
  Abschluss abgelehnt wird. Das braucht einen Versuch über 15 Minuten, OCR bricht nach 10 ab.
- Fehler von img2pdf und heif-convert (z. B. ein kaputtes Bild) gelten nicht als dauerhaft und
  werden viermal versucht.
