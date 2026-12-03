# Messungen (M6, Spur C)

Entscheidung: [ADR-0029](../adr/0029-versorger-verbrauch-preise-check24.md) (ein Wert je Tag und Zähler, Rangfolge der
Quellen), HA-Rahmen [ADR-0007](../adr/0007-home-assistant-integration.md), Geheimnisse
[ADR-0015](../adr/0015-data-protection-schluessel-verschluesselt.md), Sichtbarkeit [ADR-0023](../adr/0023-listen-sichtbarkeit-bearbeitungsrecht.md).
Entwürfe: Stitch 22e (Messung erfassen) und 22h (Einstellungen), [notizen.md](../ui/stitch/22-vertraege-m6/notizen.md).
Alles unten steht im Code (Branch `feat/m06-c-messungen`).

## Regeln (Domain `Supply/Readings/`, Application `Supply/Readings/`)
- **Ein Wert je Tag und Zähler.** `RecordReading` speichert einen Wert; gibt es den Tag schon, ersetzt der neue ihn, wenn seine
  Quelle **nicht schwächer** ist. Rangfolge `ReadingPriority`: Hand › Rechnung › Foto › Home Assistant. Ein schwächerer Wert
  ändert nichts und meldet `Kept`. Ein Wettlauf zweier Schreiber (Unique-Index `meter_id, day`, SQLSTATE 23505) wird einmal
  wiederholt (Log 6203).
- **Ausgang** (`RecordOutcome`, im DTO `ReadingSaveOutcomeDto`): `Added`, `Replaced`, `Kept`, `NeedsConfirmation`; Ablehnungen
  (unbekannter oder unsichtbarer Zähler, Wert < 0 oder mehr als 3 Nachkommastellen, Tag vor 2000 oder später als morgen (UTC; das Handformular lässt nur bis heute zu),
  fremdes Foto) sind eigene Ausgänge und werden zu 404 bzw. 400 mit `errors: { value | day | documentId: ["invalid"] }`.
- **Plausibilität** (`ReadingPlausibility.Assess`, nur für Handeingabe und bestätigtes Foto): niedriger als ein früherer Wert,
  höher als ein späterer, oder seit dem letzten Wert mehr als das Zehnfache (`JumpFactor`) dessen, was der übliche Tagesverbrauch für die vergangenen
  Tage ergibt (erst ab zwei früheren Werten). Das
  ist **keine Ablehnung**: die Antwort ist `NeedsConfirmation` mit Art, Vergleichstag und -wert; erst mit
  `ConfirmedUnusual = true` wird gespeichert. Werte aus Home Assistant und `POST /api/v1/readings` werden nie erfragt, nur
  gespeichert und bei Widerspruch markiert.
- **Status** (`ReadingStatusRule.Of`, nie gespeichert, aus den Werten berechnet): `Geprüft`, wenn der Wert nicht „zu prüfen“
  ist (`NeedsReview` aus: nichts weicht ab; das gilt auch für Werte aus Home Assistant und der API, „Geprüft“ heißt hier „ohne
  Widerspruch“, nicht „von einer Person bestätigt“, die Quelle steht daneben). Ist er „zu prüfen“ (aus Rechnung oder
  Quellenabweichung), ist er `Bitte prüfen`, und `Widerspruch`, wenn dazu ein anderer Wert des Zählers der Regel „ein Zähler
  zählt nur aufwärts“ widerspricht; die Seite nennt dann den Tag des Gegenwerts. Immer Symbol **und** Wort.
- **Abweichungs-Markierung zwischen Quellen:** liefern zwei Quellen für denselben Tag Werte, die stark abweichen, setzt die
  Domain den Wert auf „Bitte prüfen“ (`Reading.MarkForReview`, Antwort `Conflict = true`); das stärkere Ergebnis bleibt stehen.
- **Letzte Messungen:** `GetContractReadings` liefert die 10 neuesten Werte (neueste zuerst) mit Quelle und Status.

## Sichtbarkeit
Ein Vertrag ist für seinen Besitzer sichtbar, für alle anderen nur, solange er nicht privat ist (ADR-0023). `IReadingStore`
löst Vertrag und Zähler nur sichtbar auf; ein fremder privater Zähler ist wie ein unbekannter: 404. Ein Vorschlag-Vertrag hat
noch keinen Zähler. **Der Zähler entsteht mit dem Vertrag (Spur A)**; ohne Zähler gibt es hier 404.

## Weg 1: `POST /api/v1/readings` (Zugriffsschlüssel mit Bereich)
- Schlüssel haben **genau einen Bereich** (`ApiTokenScope`): `Read` (Werk, liest `GET /api/v1/*`) oder `WriteReadings`
  (sendet nur Messungen). Die Spalte `api_tokens.Scope` stammt aus der Migration `Contracts` (Schritt 0); ein unbekannter Wert
  gilt als `Read` (`EfApiTokenStore.ScopeOf`).
- Richtlinien `ApiRead` und `ApiWrite` (Claim `nmp:api-scope`). **Beide Richtungen sind getestet:** ein Lese-Schlüssel bekommt
  bei `POST` 403, ein Schreib-Schlüssel bei `GET /api/v1/summary` und allen anderen Lesewegen 403; Cookie und kein Zugang
  bekommen 401.
- **Header:** wie jeder Schreibaufruf braucht auch `POST /api/v1/readings` den Header `X-NoMorePaper-Request: 1` (Schutz vor
  Aufrufen von fremden Seiten, `CrossSiteRequestGuard`); ohne ihn 403. Die Zähler-Id steht auf der Messungsseite.
- Body `ReadingV1Dto(MeterId, Day, Value)`, Antwort `ReadingResultV1Dto(Outcome)` mit `added`, `replaced`, `kept`. Quelle ist
  immer `HomeAssistant`. Ein Schreib-Schlüssel gilt für das **ganze Konto**, auch für private Zähler des Kontos (der Besitzer
  hat ihn selbst angelegt); `IncludePrivate` ist dort ohne Bedeutung und wird beim Anlegen auf `false` gesetzt.
- Schreib-Schlüssel werden auf der Seite „Zählerquelle“ (und weiter auf der Kontoseite) angelegt: Auswahl **Lesen** oder
  **Schreiben**, die Tabelle zeigt den Bereich als Wort.

## Weg 2: der Worker holt Sensorwerte aus Home Assistant
- Tabellen (Migration `ReadingSources`, additiv): `ha_sources` (je Konto Adresse, **verschlüsselter** Token
  `SecretPurposes.HaToken`, Zeitstempel) und `ha_sensor_mappings` (je Zähler der Sensor, Status der letzten Abfrage, Zeit).
- `IHaClient` / `ReadingHaClient`: `GET {Adresse}/api/states` und `/api/states/{sensor}` mit `Authorization: Bearer`; kein
  Redirect, 15 s Zeitlimit und höchstens 16 MB Antwort (der ganze Body wird gelesen, beides gilt also auch dafür), nur Adresse mit `http` oder `https`. Der Token geht nur an die eingegebene
  Adresse (Adresse ist die Haushalts-HA, bleibt im Heimnetz, ADR-0002). Adresse ohne Userinfo, Query und Fragment; jeder Host ist erlaubt, also kann der Server interne Adressen anfragen (SSRF-Abtasten), bewusst hingenommen für den Haushalt hinter Tailscale.
- **`PollHaReadings`** (Application, vom Worker-Dienst `HaReadingPoller` aufgerufen): je Konto mit Quelle jeder zugeordnete
  Sensor, Wert wird in die Einheit des Zählers umgerechnet (`HaUnitConversion`: kWh, Wh und MWh ineinander, m³ und Liter; andere Einheiten wie °C sind „kein Zahlenwert“), dann als Tageswert aus
  Quelle `HomeAssistant` gespeichert. Ein Sensor ohne Zahl, in unbekannter Einheit, nicht gefunden oder bei nicht erreichbarem
  HA setzt den **Status** des Sensors (`HaSensorStatus`), bricht die anderen aber nicht ab; auch ein Fehler je Sensor oder je Konto (Log 6229) lässt die übrigen weiterlaufen.
- **Ein Sensor je Zähler:** hat ein anderes Mitglied den Zähler schon zugeordnet, wird die Zuordnung abgelehnt (404), statt sie
  stillschweigend zu übernehmen.
- **Takt:** `HaReadingPoller` prüft alle 15 Minuten und holt **einmal je Tag ab 23 Uhr (Ortszeit)**; der späte Zeitpunkt macht
  den Wert zum letzten des Tages, ein Neustart am selben Abend holt nur nochmal und ersetzt. Eine fehlgeschlagene Abholung
  (z. B. Datenbank nicht erreichbar) wird protokolliert und bei der nächsten Prüfung wiederholt (Log 2801).
- Ein Token, den der Schlüsselring nicht mehr öffnet (`SecretUnreadableException`), setzt alle Sensoren des Kontos auf
  `TokenUnreadable`; die Seite sagt, dass er neu eingegeben werden muss (Log 6226).
- HTTP (Cookie): `GET/PUT/DELETE /api/readings/home-assistant`, `PUT .../mappings/{contractId}`, `POST .../test`; alle mit
  `Cache-Control: no-store`. **Der Token kommt nie zurück** (`HaSourceDto.HasToken`), `HaSourceSaveDto.ToString()` druckt ihn nicht.
  Ein leerer Token beim Speichern behält den alten, **aber nicht bei einer anderen Adresse** (Schema, Host oder Port anders):
  dann `TokenRequired`, damit der Token nie an einen Host geht, dem ihn die Person nicht gegeben hat. `test` fragt HA mit dem **gespeicherten** Zugang und liefert Verbindung,
  Sensoren mit Zahlenwert und den Status je zugeordnetem Sensor.

## Zählerfoto
- Das Foto ist ein **Dokument**: Upload über den vorhandenen Weg (`POST /api/documents`, PWA-Kamera oder Dateiauswahl,
  `InputFile accept="image/*"`; Handys bieten Kamera oder Datei an), lokale OCR der Pipeline, **kein** zweiter OCR-Weg, keine Cloud.
- `GET /api/readings/contracts/{id}/photo-proposal?documentId=` liefert `Pending` (OCR läuft), `Found(Wert)` oder `NotFound`.
  Die Seite fragt alle 2 s, höchstens 45 Mal (etwa 90 s), und gibt dann auf (Meldung, Handeingabe bleibt).
- **`MeterPhotoReader.Propose(text, letzterWert)`** (Domain, rein): Kandidaten sind Ziffernfolgen mit 3 bis 9 Ziffern (mit
  bis zu drei Nachkommastellen); ganzzahlige Jahreszahlen 1990–2100 werden verworfen, solange es andere Kandidaten gibt. Gewinner
  ist der Kandidat, der nicht unter dem letzten bekannten Wert liegt und diesem am nächsten kommt, sonst die längste
  Ziffernfolge. **Bewusst eng:** ein Ziffernfeld-Vorschlag, den die Person prüft; kein Versuch, Zähler
  zu klassifizieren oder Zählwerke zu unterscheiden.
- **Vorlesen:** das Ergebnis geht in eine `aria-live`-Region („Gelesen: 12.874 kWh. Bitte prüfen.“); Fokus auf die
  Überschrift „Vorschlag“. Gespeichert wird erst mit **„Stimmt, speichern“** (`FromPhoto = true`, `DocumentId`, Quelle `Photo`);
  **„Korrigieren“** trägt den Wert ins Handformular ein. Das Foto-Datum ist heute (Ortszeit des Browsers).
- Prüfung des Dokuments auf dem Server: es muss der Person gehören bzw. sichtbar sein (`IDocumentTextReader`, ADR-0023).
- ⚠️ unverifiziert: die Trefferquote auf **echten** Zählerdisplays. Die Domain-Tests laufen mit erfundenen OCR-Texten; die
  OCR (Tesseract, siehe [verarbeitung.md](verarbeitung.md)) liest Sieben-Segment- und Rollenzählwerke bekannt schlecht. Der
  Vorschlag ist deshalb nie ein gespeicherter Wert.

## Oberfläche
- **`/vertraege/{id}/messung`** (Seite `Measurement`): „Manuelle Eingabe“ (Zählerstand mit Einheit, Datum im Format der
  Seitensprache `type="date"`, Quelle als Text „Von Hand“, Speichern/Abbrechen), „Zählerfoto“ mit „Vorschlag“, „Letzte
  Messungen“ (Datum, Zählerstand, Quelle mit Symbol, Status als Pill mit Symbol und Wort; „Widerspruch zum Wert vom …“).
  Zahlen werden im Format der Seitensprache gelesen und geschrieben (`ReadingInput`: „12.874,5“ de, „12,874.5“ en).
- **Plausibilität in der Oberfläche:** `NeedsConfirmation` zeigt eine Frage im Seitenfluss (`ConfirmBox`, kein Modal) mit dem
  Vergleichswert; „Wert ändern“ ist die sichere Wahl und steht zuerst, „Trotzdem speichern“ sendet `ConfirmedUnusual`.
- **`/einstellungen/zaehlerquelle`** (Seite `MeterSource`): Adresse, Token-Feld **nie vorbelegt** (Hinweis, ob einer gespeichert
  ist), „Speichern“, „Verbindung testen“ (speichert vorher, wenn sich etwas geändert hat), „Verbindung entfernen“ (mit Frage),
  Zuordnungstabelle (Vertrag, Sensor als native `select`, Status Symbol + Wort), darunter die Liste der Zugriffsschlüssel
  (`ApiTokensCard`) mit Bereichswahl. Eine Kachel auf `/einstellungen` führt dorthin.
- **Abweichung vom Entwurf 22h:** die HA-Karte steht auf einer **eigenen Unterseite** der Einstellungen statt als Abschnitt
  derselben Seite, damit die Spuren C, E und G jede ihre Datei haben (Hotspot `Settings.razor` nur um eine Kachel ergänzt).
  Inhalt und Beschriftungen folgen dem Entwurf. Die Quelle „Hand“ ist im Handformular **Text statt Auswahl**: es gibt keine
  andere Wahl (Foto und HA haben eigene Wege).
- **Navigation:** Punkt „Verträge“ (`NavItem.Contracts`, `NavSection` „vertraege“) mit `aria-current="page"` auf allen
  Unterseiten (Entwurf 22b–22d zeigte das nicht).
- Barrierefrei: native Elemente, Symbol + Wort für Status und Quelle, Ergebnisse und Fehler in `LiveRegion`s, kein eigener
  Fokusrahmen, Datumsformat der Sprache, Texte DE und EN.

## Telemetrie
Server 1950–1957, Worker 2800–2801, Infrastructure 3490–3492, Web.Client 4450–4475, Application 6200–6203, 6210 und
6220–6229. Keine Werte, Adressen, Tokens oder Dateinamen in Logs. Siehe [telemetrie.md](telemetrie.md).

## Tests
Domain (`ReadingPlausibilityTests`, `ReadingStatusRuleTests`, `MeterPhotoReaderTests`), Application (`RecordReadingTests`,
`GetContractReadingsTests`, `ProposeReadingFromPhotoTests`, `HaRulesTests`, `HaSourceTests`, `ApiTokenScopeTests`), Server
(`ReadingsV1Tests` mit beiden Richtungen des Bereichs, `ReadingsApiTests`, `HomeAssistantApiTests` mit falschem HA), Infrastructure
(`ReadingHaClientTests`, `EfReadingStoreTests` mit Wettlauf, `EfHaSourceStoreTests` mit verschlüsseltem Token), Worker
(`HaReadingPollerTests`), Web.Client (`ReadingInputTests`, `ReadingLabelsTests`, `NavSectionTests`).

## Offene Punkte
- Zuordnung je Zähler gehört dem Mitglied, das sie zuerst anlegt; ein anderes Mitglied bekommt 404 und sieht die fremde
  Zuordnung nicht (auch nicht, wenn sie nach einem Wechsel auf „privat“ nie mehr abgeholt wird). Besser anzeigen oder
  übernehmbar machen, wenn es im Haushalt vorkommt.
- Kein Nebenläufigkeits-Token auf `readings`: schreiben Foto/Hand und Poller im selben Augenblick auf einen **bestehenden** Tag,
  kann der schwächere Wert den stärkeren überschreiben (der Unique-Index fängt nur das gleichzeitige Anlegen). Nachrüsten mit
  `xmin` als Concurrency-Token, wenn es in der Praxis vorkommt.
- **Spur A** legt den Zähler mit dem Vertrag an (`Meter.Create`); bis dahin hat kein Vertrag einen Zähler.
- Migration `ReadingSources` ist neu und **additiv**; beim Zusammenführen kann der Modell-Snapshot mit denen der Spuren
  B, E und F kollidieren: Snapshot aus dem Stand nach dem Merge neu erzeugen, nicht von Hand mischen.
- Trefferquote des Zählerfotos auf echten Bildern (⚠️ unverifiziert, siehe oben); NVDA/VoiceOver-Abnahme durch den Nutzer.
- Der Seitenpunkt „Verträge“ führt auf `/vertraege` (Spur A); bis zu deren Merge ist die Seite nicht da.
