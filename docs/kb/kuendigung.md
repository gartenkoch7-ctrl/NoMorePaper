# Kündigung vorbereiten (M6, Spur E)

Kündigungsschreiben entstehen ohne LLM aus festen Vorlagen und liegen als PDF am Vertrag.
NoMorePaper versendet nichts und gibt keine Rechtsberatung (beides steht im Dialog).

## Aufbau (Ordner `Cancellation/` je Projekt)

| Schicht | Inhalt |
|---|---|
| Application | `CancellationKind`, `PostalAddress`, `AccountAddresses`, `IAccountAddressStore`, `TemplateRenderer` (rein), `LetterTemplates`, `CancellationLetter`, `SenderProfile`, `CancellationLetters` (Vorschau, Erzeugen), `AccountAddressSettings` |
| Infrastructure | `EfAccountAddressStore` (Tabelle `account_postal_addresses`, Spalte `secret`) |
| Contracts | `CancellationRequestDto`, `CancellationPreviewDto`, `CancellationCreatedDto`, `LetterFieldDto` (+ vorhandene `AccountAddressesDto`, `PostalAddressDto`) |
| Server | `CancellationEndpoints`, `CancellationMapping` |
| Web.Client | `CancellationPage` (`/vertraege/{id}/kuendigung`), `SenderFields`, `SenderSettings` (Einstellungen), `SenderForm`, `CancellationApi` |

## API

| Aufruf | Antwort |
|---|---|
| `POST /api/contracts/{id}/cancellation/preview` | 200 `CancellationPreviewDto` (Text, fehlende Felder) |
| `POST /api/contracts/{id}/cancellation` | 201 `CancellationCreatedDto(DocumentId)`; 400 bei fehlender Pflichtangabe |
| `GET /api/addresses` | 200 `AccountAddressesDto` (Absender, Lieferstelle; je Konto) |
| `PUT /api/addresses` | 204; 400 bei zu langem oder unvollständigem Wert |

Nur die Besitzerin oder der Besitzer des Vertrags erzeugt ein Schreiben (ADR-0023: fremder privater Vertrag 404,
fremder geteilter 403).

## Vorlagen und Platzhalter

Eingebettete Dateien `src/NoMorePaper.Application/Cancellation/Templates/`: `ordentlich.txt`,
`sonderkuendigung.txt`, `umzug.txt` (nur Deutsch). `{{Key}}` ist Pflicht, `{{Key?}}` optional; eine Zeile nur aus
leeren optionalen Platzhaltern entfällt. Ein Durchlauf, Werte werden nicht erneut ersetzt. Fehlt ein Pflichtwert,
entsteht kein Schreiben, `Missing` nennt ihn (`LetterField`).

Pflicht: `SenderName`, `SenderStreet`, `SenderPostalCode`, `SenderCity`, `Provider`, `LetterDate`, `CommodityName`,
`DateClause`. Optional: `CustomerNumberLine?`, `ContractNumberClause?`, `PriceClause?`.
Ohne bekanntes Datum lautet die Datumsklausel „zum nächstmöglichen Zeitpunkt“ (auch beim Umzug).

## PDF und Ablage

PDF über das vorhandene `IPdfComposer` (PDFsharp, MIT), kein neuer Schreiber. Ablage über `IntakeDocument.AcceptAsync`
(`DuplicateScope.Owned`), Sichtbarkeit (`isPrivate`) vom Vertrag, danach `LinkDocumentAsync` an den Vertrag.

## Absender und Lieferstelle

Je Konto in `account_postal_addresses`, als JSON mit `SecretPurposes.PostalAddress` verschlüsselt (ADR-0015). Nie in
Logs. `AccountAddressSettings.SupplyPostalCodeAsync` liefert die PLZ der Lieferstelle, sonst die des Absenders (für
Spuren F, A, C). Ein nicht lesbares Geheimnis zählt als „nicht gesetzt“. Zwei leere Adressen löschen die Zeile.

## Telemetrie

Application 6400–6406, Server 1770–1772, Web.Client 4870–4877, Zähler `nomorepaper.cancellation.letters`
(siehe [telemetrie.md](telemetrie.md)).

## Abweichungen und offene Punkte

- Quelle des erzeugten Dokuments ist `DocumentSource.Upload` (ein Wert „Generated“ würde Domäne und DB ändern).
- Das PDF läuft wie jeder Upload durch OCR und Erkennung; daraus abgeleitete Vorschläge (z. B. Frist) sind möglich und
  werden wie sonst vom Nutzer bestätigt. Eine eigene Quelle „Generated“ wäre die Alternative.
- Vorschautext nur lesbar; Bearbeiten über die Absenderfelder. Freies Bearbeiten ist offen.
- Der Absender im Dialog wird nicht automatisch gespeichert; Link zu den Einstellungen.
- Nicht in Stitch gezeichnet (Nachtrag offen): Rechtshinweis, Link „Absender dauerhaft in den Einstellungen ändern“,
  Hinweise je Art, Zustand „nicht Besitzer“. Stitch 22h hat kein Feld für die Lieferstelle; API und Speicher
  unterstützen sie, die Einstellungen zeigen nur den Absender (Speichern behält die Lieferstelle).
- Logs im Infrastructure-Speicher fehlen (kein freier ID-Bereich).
