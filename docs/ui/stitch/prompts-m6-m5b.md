# Stitch-Prompts M6 (Verträge, Kosten & Versorger) und M5b (HA-Einbettung)

Stand 2026-12-03. Plan: [M6](../../plan/m6-vertraege-kosten.md), [M5b](../../plan/m5b-ha-einbettung.md).
Ablauf: [KB ui-prozess.md](../../kb/ui-prozess.md). Nummern 22–30 (17–21 gehören M5).
Alle Daten sind **erfunden** (AGENTS.md §3.1). Design-System „Obsidian Slate“ unverändert.

## Gemeinsamer Zusatz (an jeden Prompt anhängen)

```text
Keep the project's design system exactly (colors, fonts, sizes, spacing, radius).
Household app, runs only on a home server. No business, compliance, cloud or AI-score terms
(no GoBD, WORM, DATEV, ZUGFeRD, S3, Office 365, SSO, sign-up, workflows, confidence %).
Never disable zoom. Every status = icon + word, no animation.
Native elements only: a, button, input with label, select, table. Icons aria-hidden.
One H1, H2 sections, "Zum Inhalt springen" link first. No modal dialogs: confirmations are inline boxes, "Abbrechen" first.
German UI labels. Same app shell as the other screens: left sidebar with Start, Dokumente, Zu prüfen, Verträge, Fristen, Einstellungen.
```

## 22 – Verträge (`/vertraege`, Desktop)
```text
Page "Verträge" for NoMorePaper. H1 "Verträge". Section "Kosten": a table with columns Kategorie, Pro Monat, Pro Jahr
and rows Strom 78,00 €, Gas 112,50 €, Wasser 34,20 €, Fernwärme 0,00 €, Sonstige 45,90 €, plus a total row.
Section "Vorgeschlagen": one inline box "Neuer Vertrag erkannt: Stadtwerke Muster, Strom, Vertragsnummer 1234-567" from a
document, with buttons "Bestätigen" and "Ablehnen". Section "Alle Verträge": a select filter "Sparte" (Alle, Strom, Gas,
Wasser, Fernwärme, Sonstige) and a table with columns Anbieter, Sparte, Preis je Einheit, Nächste Kündigung, Status;
three rows; Status shows icon + word ("Preis gestiegen", "Alles in Ordnung", "Zu prüfen"). Button "Vertrag anlegen".
```

## 23 – Vertrag ansehen (`/vertraege/{id}`, Desktop)
```text
Contract detail page. H1 "Stadtwerke Muster – Strom". Section "Angaben" as definition list: Vertragsnummer, Laufzeit bis,
Kündigungsfrist, Zähler, Arbeitspreis 31,2 ct/kWh, Grundpreis 14,50 €/Monat, effektiver Preis 36,9 ct/kWh.
Section "Hinweise": inline box with warning icon and text "Preiserhöhung zum 01.02.2027: von 31,2 auf 35,0 ct/kWh.
Sonderkündigung bis 15.01.2027 möglich." with buttons "Kündigung vorbereiten" and "Tarife vergleichen". Section
"Messungen": table Datum, Zählerstand, Quelle (Rechnung, Hand, Foto, Home Assistant), Status ("Bestätigt", "Zu prüfen")
and links "Messung erfassen", "Verlauf ansehen". Section "Dokumente": table Titel, Datum, Art with links.
```

## 24 – Verlauf (`/vertraege/{id}/verlauf`, Desktop) – wichtigster Screen
```text
Price and consumption history page. H1 "Verlauf: Stadtwerke Muster – Strom". Under it a one-sentence text summary:
"Preis seit Januar 2024 um 12 % gestiegen, Verbrauch 3 150 kWh im letzten Jahr." Section "Diagramm": a simple line chart on
black background with white axes, two lines (Arbeitspreis, effektiver Preis) distinguished by line style and marker shape,
not colour alone, each point labelled on focus; a panel "Ausgewählter Punkt" shows the data of the focused point; hint
text "Mit den Pfeiltasten von Punkt zu Punkt gehen". A select "Zeitraum" (Letzte 12 Monate, 3 Jahre, Alles). Section
"Tabelle": real table with columns Zeitraum, Verbrauch, Arbeitspreis, Grundpreis, Effektiver Preis, Veränderung, Quelle.
Section "Vergleich": input "Wunschpreis (ct/kWh)" and a result sentence "Sie zahlen 2,1 ct/kWh mehr als Ihr Wunschpreis."
```

## 25 – Messung erfassen (`/vertraege/{id}/messung`, Desktop und Mobil)
```text
Page "Messung erfassen". H1. Two options as radio group: "Zählerstand eingeben" and "Foto vom Zähler". Option 1: date
input and number input "Zählerstand" with unit kWh. Option 2: button "Foto aufnehmen", then an inline result box "Erkannt:
12 345 kWh" with buttons "Vorlesen", "Stimmt" and "Korrigieren" and a note "Das Foto liefert nur einen Vorschlag."
Show source "Quelle: Hand" or "Quelle: Foto". Primary button "Speichern", secondary "Abbrechen". Success message in
a status box with icon + text.
```

## 26 – Kündigung vorbereiten (`/vertraege/{id}/kuendigung`, Desktop)
```text
Page "Kündigung vorbereiten". H1. Select "Vorlage" (Ordentliche Kündigung, Sonderkündigung wegen Preiserhöhung,
Kündigung wegen Umzug). Input "Kündigungstermin". A summary of the sender: "Absender: Max Mustermann, Musterstraße 1,
12345 Musterstadt" with link "Angaben ändern". A large textarea "Text des Schreibens" with an editable letter text with
placeholders already filled. Notice with info icon: "Die Vorlagen sind keine Rechtsberatung. Sie versenden das Schreiben selbst."
Buttons "Abbrechen" then "PDF erstellen". After creation a success box "PDF am Vertrag abgelegt" with link "Schreiben ansehen".
```

## 27 – CHECK24-Weitergabe (Bestätigungsbox in `/vertraege/{id}`, Desktop)
```text
Inline confirmation box (not a dialog) inside the contract page, heading H2 "Tarife bei CHECK24 vergleichen". Text:
"Beim Öffnen werden diese Angaben an CHECK24 übertragen:" followed by a list: Sparte: Strom, Jahresverbrauch: 3 200 kWh,
Postleitzahl: 12345. Then "Die Adresse, die geöffnet wird:" shown in a monospaced block. Then "Nicht übertragen werden:
Anbieter, Tarif, Preis, Vertragsnummer, Name, Dokumente." Buttons "Abbrechen" (first) and "CHECK24 öffnen". Variant for
Wasser: info box "Für Wasser gibt es keinen Anbieterwechsel, daher keinen Vergleich."
```

## 28 – Einstellungen Versorger (`/konto` Abschnitt, Desktop)
```text
Settings section for utilities on the account page. H2 "Absender für Kündigungen": inputs Name, Straße, Postleitzahl, Ort.
H2 "Hinweise": number inputs "Hoher Verbrauch ab (Vielfaches des Üblichen)" value 3 and "Abschlag weicht ab um (Prozent)"
value 25. H2 "Home Assistant": status "Zählerstände aus Home Assistant: aktiv", a table "Zuordnung" with columns Vertrag,
HA-Sensor, Letzter Wert, and a button "Token für Messungen erzeugen". Save button "Speichern".
```

## 29 – Hochladen mobil (`/hochladen`, iPhone in der Companion-App)
```text
Mobile page "Hochladen", width 390 px. H1. Three large full-width buttons stacked with generous touch targets:
"Foto aufnehmen", "Aus Fotos wählen", "Datei wählen". Under them a switch "Privat" with hint text. A status list
"Ergebnis" with rows "Brief.pdf – hochgeladen" (check icon + text) and one error row with icon + text. No bottom
navigation covering the buttons. Same app shell as the other mobile screens.
```

## 30 – Einstellungen Einbettung und Token-Bereiche (`/konto`, Desktop)
```text
Account settings sections. H2 "Home Assistant einbetten": checkbox "Einbetten in Home Assistant erlauben", input "Adresse
von Home Assistant" with hint "Nur diese Adresse darf NoMorePaper anzeigen.". H2 "Zugriffs-Token": a table with columns
Name, Bereich (Lesen, Dokumente hochladen, Messungen schreiben), Erstellt, Aktion "Widerrufen". A form "Neuen Token
erzeugen" with input "Name", radio group "Bereich" with the three options and a note under each, and button "Erzeugen".
After creation an inline box "Token (wird nur einmal angezeigt)" in monospace with button "Kopieren".
```
