# ADR-0029: Versorger-Verträge, Verbrauch, Preisverlauf und bestätigte CHECK24-Weitergabe

- **Status:** Angenommen
- **Datum:** 2026-12-03

Ergänzt [ADR-0014](0014-vertraege-und-kosten.md) (Verträge und Kosten) und nimmt eine **eng begrenzte Ausnahme**
von [ADR-0002](0002-lokal-und-tailscale.md) auf. Entschieden vom Nutzer am 2026-12-03 (Fragen Q1–Q23 im
[Meilensteinplan M6](../plan/m6-vertraege-kosten.md)).

## Kontext
Strom, Gas, Wasser und Fernwärme sind die wichtigsten laufenden Verträge im Haushalt. Der Nutzer will Rechnungen
einscannen, Verbrauch und Preise als Verlauf sehen, bei Preiserhöhungen rechtzeitig kündigen und Tarife vergleichen.
Ein Preisvergleich bei CHECK24 braucht Angaben, die das eigene Netz verlassen. ADR-0002 verbietet das grundsätzlich.

## Entscheidung

**Einordnung**
- Das Feature ist **Teil von M6** („Verträge & Kosten“): Strom/Gas/Wasser/Fernwärme sind die ersten Vertragstypen.
- Ein Vertrag hat **eine Verbrauchsstelle und einen Zähler** (keine Mehrfachzähler, keine mehreren Immobilien im
  ersten Wurf; das Modell bleibt additiv erweiterbar).

**Messwerte**
- Eine **Messung** (Zählerstand oder Verbrauch zu einem Datum) speichert immer ihre **Quelle**: Rechnung (OCR/LLM),
  Hand, Zählerfoto oder Home Assistant. Nichts wird still überschrieben. Für denselben Tag gilt die Reihenfolge
  Hand vor Rechnung vor Foto vor HA; bei großer Abweichung erscheint ein Hinweis „zu prüfen“.
- **Home Assistant** liefert **einen Wert pro Tag und Zähler** (der letzte des Tages). Der Weg geht in **beide**
  Richtungen: HA sendet per API-Token (neuer Schreib-Bereich nur für Messungen) **oder** NoMorePaper holt die Werte
  selbst mit einem in HA erzeugten Token (verschlüsselt gespeichert, ADR-0015).
- Rechnungen und Preisbriefe werden vom LLM zugeordnet (Vertragsnummer, Absender). Die gelesenen Werte erscheinen
  sofort im Verlauf und sind als **„zu prüfen“** markiert, bis der Nutzer sie bestätigt. **Neue Verträge** werden nur
  vorgeschlagen.

**Preis**
- Gespeichert werden **Arbeitspreis** und **Grundpreis** getrennt. Daraus wird der **effektive Bruttopreis je
  Einheit** inkl. Grundpreis berechnet. Boni und Abschläge werden nur vermerkt, nicht eingerechnet.

**Preiserhöhung**
- Erkennt das LLM eine angekündigte Preiserhöhung, legt NoMorePaper eine **Sonderkündigungs-Frist** an (Fristart
  „Kündigung“, M5), zeigt alten und neuen Preis und **bietet** Kündigungsschreiben und CHECK24-Weitergabe **an**. Es
  passiert nichts ohne Bestätigung des Nutzers.

**Kündigungsschreiben**
- Aus **festen, bearbeitbaren Vorlagen** (ordentliche Kündigung, Sonderkündigung wegen Preiserhöhung, Umzug) mit
  Platzhaltern. **Kein LLM-Freitext.** Absender- und Verbrauchsstellen-Anschrift stehen **je Konto** verschlüsselt in
  den Einstellungen. Ergebnis ist ein PDF; der Nutzer verschickt selbst. Die Vorlagen sind keine Rechtsberatung.

**CHECK24 – Ausnahme von ADR-0002**
- NoMorePaper öffnet CHECK24 nur per **Link mit vorausgefüllten Angaben**, und nur **nach ausdrücklicher Bestätigung
  im Einzelfall**. Der Bestätigungsdialog zeigt vorher **wörtlich**, was in der Adresse steht.
- Übertragen werden höchstens **Sparte, Jahresverbrauch und Postleitzahl**. Anbieter, Tarif, Preis, Vertragsnummer,
  Name und Dokumentinhalte werden **nie** übertragen. Der Link wird im Browser des Nutzers geöffnet; **NoMorePaper
  selbst sendet nichts** und holt keine Ergebnisse ab.
- **Wasser** hat keinen Vergleich (örtlicher Versorger, kein Anbieterwechsel).
- Telemetrie protokolliert nur „Weitergabe bestätigt: Sparte“, nie Werte (AGENTS.md §2.3).

**Verlauf und Lokaler Vergleich**
- Der Verlauf zeigt Verbrauch, Arbeits-, Grund- und Gesamtpreis je Zeitraum und markiert Anstiege gegenüber früheren
  Tarifen. Ein **lokaler Vergleich** nutzt nur die eigene Historie plus einen vom Nutzer eingetragenen Wunschpreis.
- Darstellung als **Diagramm mit Datenüberlagerung und Tastatursteuerung**; jedes Diagramm hat dieselben Daten
  zusätzlich als Tabelle und Textzusammenfassung (Barrierefreiheit, ADR-0010; nie Information nur grafisch).

**Hinweise** (als Fristen bzw. Hinweise): Kündigungsfrist und Vertragsende, Ablesetermin/Jahreswechsel, Abschlag zu
hoch/niedrig, ungewöhnlich hoher Verbrauch (nur mit HA-Tageswerten).

**Home Assistant (Ausgabe)**: Sensoren für aktuellen Preis, Jahreskosten und Tage bis Kündigungsfrist, in der
bestehenden M5-Integration.

## Verworfen
CHECK24-Partner-API (Partnervertrag unklar), Browser-Automatisierung des Formulars (fragil, Nutzungsbedingungen),
automatische Weitergabe ohne Bestätigung, LLM-formulierte Kündigung, Versand der Kündigung durch NoMorePaper,
stündliche HA-Werte, Mehrfachzähler und mehrere Verbrauchsstellen im ersten Wurf.

## Folgen
- Neue Domain-Typen `UtilityContract`, `Meter`, `Reading` (mit Quelle), `Tariff`/`PriceComponent`. Berechnungen
  (effektiver Preis, Abweichung, Abschlag-Prüfung, Anstieg) sind reine Domain-Logik mit Unit-Tests.
- Die API-Token (M5) brauchen einen **zweiten Bereich** „Messungen schreiben“; die Lese-Token bleiben unverändert.
- Datenschutz: die CHECK24-Ausnahme ist die **einzige** Weitergabe von Vertragsdaten außer dem Kalender (ADR-0012).
- Die genaue CHECK24-Adressform ist nicht zugesichert und wird im Spike geprüft (Plan M6, Paket F0).
