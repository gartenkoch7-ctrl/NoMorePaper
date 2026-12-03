# Verlauf eines Vertrags (M6 Spur D)

Seite `/vertraege/{id}/verlauf` (Stitch 22d, Nachtrag 22d v2): Zusammenfassung mit Vergleich, Diagramm, Tabelle.
API `GET /api/history/contracts/{id}?range=&view=`; Anwendungsfall `GetContractHistory`.

## Zeiträume und Punkte

- **Zeitraum** (`range`): `TwelveMonths`, `ThreeYears` (Standard), `All`. Nur Namen, Groß-/Kleinschreibung egal;
  Zahlen wie `7` oder `1,2` lehnt der Server ab (400 auf dem Feld), obwohl `Enum.TryParse` sie nähme.
- **Ansicht** (`view`): `WorkingPrice` (Standard), `EffectivePrice`, `Consumption`. Sie bestimmt Diagramm,
  Zusammenfassung und die Spalte „Änderung“; die Tabelle zeigt immer alle Zahlen.
- Ein Punkt ist ein **Kalendermonat**; 12 bzw. 36 Monate bis heute, der laufende Monat bis heute. Der Verlauf beginnt
  frühestens beim ersten bekannten Tarif oder Zählerstand und endet am letzten Tag eines beendeten Vertrags.
- „Alles“ über mehr als 36 Monate zeigt **Kalenderjahre** (`HistoryStep.Year`), damit Diagramm und Tabelle lesbar bleiben.
- Monate ohne Preis **und** ohne Verbrauch fallen weg; Monate mit nur einem davon bleiben (Zelle „–“, vorgelesen
  „keine Angabe“).
- **Verkürzter Monat/Jahr** (`Partial`: endet vor seinem natürlichen Ende, weil heute oder das Vertragsende ihn abschneidet): Zeile „Dezember 2026
  (bis 14.12.2026)“ mit allen Zahlen, aber Verbrauch und effektiver Preis zählen dort **nicht** für Diagramm, Änderung,
  Zusammenfassung und Wunschpreis-Vergleich – 14 Tage gegen volle Monate läsen sich sonst als „−55 %“ (HA schreibt
  täglich einen Stand). Der Arbeitspreis ist ein echter Preis und bleibt Punkt.

## Zahlen je Punkt (`HistorySource`)

- **Preise brutto je Preiseinheit** der Sparte (`CommodityUnits.PriceUnit`: kWh für Energie, m³ für Wasser). Ein Tarif in
  MWh wird umgerechnet (120 €/MWh → 0,12 €/kWh), netto mal `GrossFactor`.
- **Arbeits- und Grundpreis**: vom Tarif, der am **letzten** Tag des Monats galt, bei Überschneidung der zuletzt
  begonnene (wie auf der Vertragsseite). Eine Erhöhung zum 15. zeigt sich also schon in diesem Monat.
- **Grundpreis je Monat**: je Tag × 365 / 12, je Jahr / 12; nur Anzeige, nie berechnet.
- **Verbrauch**: nur, wenn die Tageswerte (`DailyUsageSeries`, aus Zählerständen gleichmäßig verteilt) **jeden** Tag
  des Monats abdecken; sonst leer. Ein Monat mit nur einem Zählerstand am Monatsende hat also noch keinen Verbrauch.
- **Kosten und effektiver Preis**: wie die Jahreskosten (`YearCostCalculator`) in Abschnitten je Tarif, jeder mit
  seinen Tagen und seinem Grundpreis; braucht Verbrauch **und** für jeden Tag einen Tarif. Effektiv = Kosten /
  Verbrauch in der Preiseinheit (Gas: m³ × kWh/m³ des Zählers).
- **Währung**: die des neuesten Tarifs; Tarife in anderer Währung werden weggelassen (sonst ergäbe die Summe Unsinn).
- **„zu prüfen“**: ein Tarif aus einem Dokument, der den Monat berührt, oder ein Zählerstand von einer Rechnung, der
  den Monat beeinflusst – auch der Stand direkt davor und danach, weil der Tagesverbrauch aus ihnen entsteht.

## Änderung, Zusammenfassung, Vergleich

- **Änderung je Zeile**: gegen den letzten früheren Punkt, der die Zahl der Ansicht hat (Lücken werden übersprungen).
  Erster Punkt: „Erster Wert“; ohne die Zahl „–“ (vorgelesen „keine Angabe“). Prozent mit einer Nachkommastelle; das Wort (Gestiegen/Gleich/Gesunken) folgt der
  **gerundeten** Prozentzahl, damit nie „Gleich“ neben „+0,1 %“ steht. Von 0 aus gibt es kein Prozent, nur das Wort.
- **Zusammenfassung**: vom ersten zum letzten Punkt mit der Zahl; ab zwei Punkten, sonst Leerzustand mit Link
  „Messung erfassen“. Beim Verbrauch kommt die Summe dazu.
- **Lokaler Vergleich** (ADR-0029, nichts von außen):
  - Wunschpreis = `TargetPrice` am Vertrag. Die Vertragsseite zeigt ihn **je Zählereinheit** („1,20 €/m³“ beim
    Gaszähler in m³, „€/MWh“ bei Wärme in MWh; Formular: „je Einheit“). Der Verlauf rechnet ihn darum in die
    Preiseinheit um (`HistorySource.TargetPerPriceUnit`: 1,20 €/m³ bei 10 kWh/m³ → 12 ct/kWh). Gas in m³ ohne Faktor:
    nicht umrechenbar (`TargetNotComparable`); der Verlauf sagt dann, dass der Wunschpreis je m³ ohne Faktor nicht mit
    dem Preis je kWh vergleichbar ist.
  - Verglichen wird der aktuelle Arbeitspreis, in der Ansicht „Effektiver Preis“ der effektive Preis des letzten
    **vollen** Monats.
  - Aktueller Tarif = der heute gültige (`ValidFrom`/`ValidTo`, bei Überschneidung der zuletzt begonnene), sonst der
    neueste schon begonnene (beendeter Vertrag), sonst der neueste; dazu der vorige und – wenn es ein anderer ist – der
    erste bekannte. Ohne vorigen: „Aktueller Tarif: … ; ein früherer Tarif ist nicht bekannt.“

## Darstellung und Barrierefreiheit

- Euro je kWh wird in **Cent** geschrieben (31,2 ct/kWh, ein bis zwei Nachkommastellen), sonst Euro mit zwei bis vier.
  Tabelle, Diagramm, Punktnamen und Sätze formatieren alle über `HistoryFormat`; `HistoryModel` baut Zeilen und Punkte
  aus denselben Daten, ein Test prüft „Wert am Punkt = Zelle in der Tabelle“.
- Diagramm: eigenes SVG (`HistoryChart`), kein Paket. `role="group"` mit Namen („Diagramm Arbeitspreis in ct/kWh:
  3 Punkte von … bis …“) und der Hinweiszeile als Beschreibung. Gitter, Achsen, Linie und Werte sind `aria-hidden`; jeder
  Punkt ist `role="img"` mit `aria-roledescription="Datenpunkt"` und Namen „Januar 2025, 31,2 ct/kWh, Arbeitspreis“.
- Tastatur: **ein** Tabstopp (Rovingtabindex), Pfeiltasten (links/rechts, auch hoch/runter) gehen von Punkt zu Punkt
  ohne Umlauf, Pos1/Ende springen; Tasten mit Alt/Strg/Meta bleiben dem Browser. Der zuletzt besuchte Punkt bleibt
  Tabstopp. `wwwroot/js/history/history-chart.js` verhindert das Scrollen der Seite bei diesen Tasten, weil Blazor
  einzelne Tasten nicht abbrechen kann; SVG-Elemente sind `Element`, nicht `HTMLElement`.
- Kein eigener Fokusrahmen (ADR-0026): der Browser zeichnet den Fokus am Punkt. Die Zeile unter dem Diagramm zeigt den
  Punkt im Fokus oder unter der Maus mit Änderung (für Lupe und Maus, `aria-hidden`).
- Das Diagramm ist so breit, wie die Punkte brauchen (mind. 72 px je Punkt), und scrollt in seiner Karte waagrecht.
  Perioden ohne Wert der Ansicht sind eine **Lücke** auf der x-Achse (Position nach Monat bzw. Jahr, `ChartPoint.Slot`), die
  Linie wird dort unterbrochen; die Punkte behalten ihren Namen, die Tabelle bleibt unverändert.
  Browser-Zoom vergrößert es wie Text.
- Razor-Eigenheit: ein SVG-`<text>` direkt in einem `@foreach`/`@for` hält Razor für sein eigenes `<text>`-Tag
  (RZ1023). Schleifenrumpf in `<g>` einpacken.

## Telemetrie

Application 6300, Server 1780–1781, Web.Client 4550–4553 (Katalog: [telemetrie.md](telemetrie.md)). Nur Ids,
Einstellungen und Anzahlen – nie Preise, Verbrauch, Daten oder Anbieter.

## Offen

- Tarife von Hand eingeben gibt es noch nicht (Spur B liest sie aus Rechnungen). Ohne Tarif zeigt der Verlauf nur den
  Verbrauch.
