# Betrieb

Einrichtung und Pflege des laufenden Stacks. Entscheidungen: [ADR-0002](../adr/0002-lokal-und-tailscale.md),
[ADR-0015](../adr/0015-data-protection-schluessel-verschluesselt.md),
[ADR-0020](../adr/0020-https-ueber-tailscale-serve.md).

## Erstinstallation
1. Repository klonen, `.env.example` nach `.env` kopieren (`.env` ist git-ignoriert).
2. `POSTGRES_PASSWORD` setzen: lang, zufällig, nur Buchstaben und Ziffern.
3. Schlüsselring-Zertifikat erzeugen (nächster Abschnitt) und die zwei ausgegebenen Zeilen in `.env` eintragen.
4. `docker compose up -d --build`; `docker compose ps` zeigt Server und Worker als `healthy`.

## Schlüsselring-Zertifikat
Zugangsdaten (IMAP, CalDAV, …) werden mit ASP.NET Data Protection verschlüsselt. Der Schlüsselring im
Volume `dpkeys` ist selbst mit einem Zertifikat verschlüsselt, damit ein Backup der Volumes nicht
Daten **und** Schlüssel enthält.

```powershell
powershell -NoProfile -File scripts/new-keyring-certificate.ps1 -OutputDirectory C:\Secrets\nomorepaper
```

- Das Skript schreibt `keyring.pfx` (RSA 3072, 10 Jahre, zufälliges Passwort) und gibt
  `NOMOREPAPER_KEYRING_CERT` und `NOMOREPAPER_KEYRING_CERT_PASSWORD` für `.env` aus. Das Passwort wird nur einmal angezeigt.
- Die Datei liegt **außerhalb** des Repositorys und der Docker-Volumes; Compose bindet sie lesend nach
  `/run/secrets/keyring.pfx` ein. Auf Linux-Hosts muss sie für die UID des Containers (`APP_UID`, 1654) lesbar sein.
- Datei **und** Passwort **getrennt** von den Daten-Backups sichern (z. B. Passwortmanager). Ohne sie sind
  wiederhergestellte Schlüssel unlesbar und gespeicherte Zugangsdaten verloren.
- Fehlt das Zertifikat, starten Server und Worker nicht (Ausnahme: `ASPNETCORE_ENVIRONMENT=Development`,
  nur für Entwicklung und Tests). Die Meldung nennt `NoMorePaper__KeyRingCertificatePath`.
- Ein Zertifikatwechsel wird noch nicht unterstützt: schon verschlüsselte Schlüssel bleiben nur mit dem
  alten Zertifikat lesbar (Restore-Anleitung in M7).
- **Umstieg von M1 (Schlüssel ohne Zertifikat):** Beim ersten Start mit Zertifikat widerrufen Server und Worker
  jeden noch gültigen Schlüssel ohne `encryptedSecret` (Grund „unencrypted key from before M2“, Ereignis 3410).
  Danach entsteht ein neuer, verschlüsselter Schlüssel. Damit sind **alle Sitzungen einmal abgemeldet**; alle
  melden sich neu an. Andere Daten sind mit diesen Schlüsseln nicht geschützt.
- Die widerrufenen Schlüsseldateien bleiben im Volume liegen (die Bibliothek löscht nichts). Sie schützen nichts
  mehr, das noch gilt; wer sie loswerden will, löscht nach dem Umstieg die `key-*.xml` ohne `encryptedSecret`.

## Zugriff von unterwegs (Tailscale)
Einmalig auf dem Host, nicht im Container:

```bash
tailscale serve --bg --https=443 http://127.0.0.1:8080
tailscale serve status
```

1. In der Tailscale-Verwaltung MagicDNS und HTTPS-Zertifikate aktivieren.
2. Den MagicDNS-Namen des Hosts (`host.tailnet-name.ts.net`) in `.env` eintragen:
   `NOMOREPAPER_ALLOWED_HOSTS=localhost;127.0.0.1;host.tailnet-name.ts.net`, dann `docker compose up -d`.
3. Kein `tailscale funnel`: der Dienst bleibt außerhalb des Tailnets unerreichbar.

## Vertrauenswürdige Proxys und Hostnamen
- `X-Forwarded-*`-Header werden nur von `127.0.0.1`/`::1` und von Netzen aus `NoMorePaper__TrustedProxies` übernommen. Andere Absender werden ignoriert.
- `compose` setzt `172.16.0.0/12` für den Server, weil Docker-NAT die Bridge-Adresse liefert. Der Port ist nur an `127.0.0.1` gebunden.
- Der weitergeleitete Host muss in `AllowedHosts` stehen (`NOMOREPAPER_ALLOWED_HOSTS`, z. B. `localhost;127.0.0.1;nomorepaper.<tailnet>.ts.net`).
- ⚠️ unverifiziert: Rancher Desktop unter Windows liefert Verbindungen von `192.168.127.1`. Proxmox/Linux mit echtem `tailscale serve` ist noch nicht getestet.
- Siehe ADR-0020 (Grundsatz) und [konten.md](konten.md) (Cookies hängen an HTTPS).

## Scanner-Ordner (Samba)
Netzwerk-Scanner legen ihre Scans per SMB in die Freigabe `scan`; der Worker liest sie ein
([eingaenge.md](eingaenge.md), ADR-0024). Samba läuft nur mit dem Compose-Profil `scanner`.

1. In `.env`: `NOMOREPAPER_SMB_PASSWORD` (lang, zufällig) und `NOMOREPAPER_SMB_BIND` = LAN- oder
   Tailscale-Adresse des Servers (z. B. `192.168.1.20`). **Nie `0.0.0.0`**, nie ins Internet freigeben;
   Port 445 nur im LAN bzw. Tailnet. Ohne Passwort startet der Container nicht (Meldung im Log, Neustart-Schleife).
2. `docker compose --profile scanner up -d` (auch bei jedem späteren `up`, sonst bleibt Samba aus).
3. Am Scanner als Ziel `\\<host>\scan\<anmeldename>` eintragen (z. B. `\\nomorepaper\scan\anna`),
   Benutzer `scanner`, das Passwort aus `.env`. Die Unterordner legt der Worker je Konto an (Anmeldename
   klein; bei Sonderzeichen die Konto-Id). Direkt in `\\<host>\scan` abgelegte Dateien gehören dem
   Verwalter und stehen bei ihm in „Zu prüfen“.
   Jeder Kontoordner enthält die versteckte Datei `.nomorepaper-owner` (Konto-Id) – nicht löschen. Wird ein
   Konto entfernt und später ein neues mit demselben Anmeldenamen angelegt, liest der Worker den alten Ordner
   nicht (Seite „Eingänge“: „Ein Unterordner im Scanner-Ordner gehört zu keinem Konto …“, Log 3610): alte Scans von Hand prüfen, den Ordner leeren
   und löschen; danach legt der Worker den Ordner für das neue Konto an.
4. Nicht lesbare Dateien (kein PDF, JPEG, PNG, HEIC) liegen danach in `\\<host>\scan\Fehler`.

- **Nur SMB2/3**, kein SMB1, kein Gastzugang. Scanner, die nur SMB1 können, werden nicht unterstützt
  (Sicherheitsrisiko) – dann per App hochladen.
- Image `crazymax/samba` (MIT, Samba selbst GPL-3.0) mit fester Version und Digest, Wahl im Nachtrag von
  ADR-0024. Samba erlaubt zusätzlich nur Adressen aus `127/8`, `10/8`, `172.16/12`, `192.168/16` und dem
  Tailscale-Netz `100.64/10`.
- Benutzer `scanner` hat uid/gid **1654** (= `APP_UID` des Worker-Images), damit der Worker die Dateien
  löschen darf. Volume `scaninbox` (Samba `/scan`, Worker `/scan`).
- Unter **Windows** ist Port 445 vom System belegt; dort Samba nur ohne veröffentlichten Port testen
  (siehe Probelauf in [eingaenge.md](eingaenge.md)).
- Braucht Docker Compose ≥ 2.23 (`configs` mit `content`, Secrets aus Umgebungsvariablen).

## Fristen, Kalender und Home Assistant (M5)
Fachliches: [fristen.md](fristen.md), Entscheidung [ADR-0028](../adr/0028-fristen-kalender-integrations-api.md).

- **`NoMorePaper:PublicUrl`** (`.env`: `NOMOREPAPER_PUBLIC_URL`, Compose reicht es an Server **und** Worker): Adresse der App im
  Tailnet, nur https, z. B. `https://nomorepaper.<tailnet>.ts.net`. Daraus bauen Termine und `/api/v1` den Link
  `…/dokumente/{id}`. Leer oder ungültig heißt: kein Link (Warnung 3051 einmal je Prozessstart), alles andere läuft.
- **`NoMorePaper:TimeZone`** (Umgebungsvariable `NoMorePaper__TimeZone`, IANA-Name, Werk `Europe/Berlin`): Uhrzeit von Terminen und
  Alarm 9:00 der in iCloud geschriebenen Termine. Sie wird erst beim Schreiben gesucht; ist sie unbekannt, meldet der Worker
  5905 (Error), der Abgleich steht auf `Failing` (Problem `host`), Löschen geht weiter. Compose reicht die Variable **noch nicht**
  durch: für eine andere Zone als Werk `NoMorePaper__TimeZone` unter `environment` des Workers eintragen. Sie wirkt **nicht** auf
  die Tage „heute“ der Seiten und von `/api/v1` (siehe „Offene Punkte“ in [fristen.md](fristen.md)).
- ⚠️ **Zeitzonendaten:** `Dockerfile.server` baut auf `aspnet:10.0-alpine`, das keine Zeitzonendaten (`tzdata`) mitbringt. Der
  Server schreibt keine Termine und braucht die Zone nicht; den Worker (`aspnet:10.0`, Ubuntu) betrifft es nicht, wenn das Image
  `tzdata` hat ⚠️ unverifiziert. Wer die Zone auch im Server brauchen sollte, installiert `tzdata` im Image.
- **Home Assistant im Tailnet:** Home Assistant erreicht den Server **nur über Tailscale** (Tailscale-Add-on in HA, Adresse
  `https://nomorepaper.<tailnet>.ts.net`); es gibt keinen Zugang über das Heimnetz. Der Hostname muss in
  `NOMOREPAPER_ALLOWED_HOSTS` stehen (siehe oben). Einrichtung der Integration: [ha-integration/README.md](../../ha-integration/README.md).
  Ein Token öffnet nur `/api/v1` (lesend); es wird in der App unter „Konto“ angelegt und kann dort widerrufen werden.
- **iCloud-Kalender:** Jedes Konto verbindet seinen Kalender selbst unter „Fristen → Einstellungen“ mit Apple-ID und einem
  **app-spezifischen Passwort** (appleid.apple.com, „App-spezifische Passwörter“). Beide sind mit dem Schlüsselring
  verschlüsselt; ohne Zertifikat und Schlüsselring-Backup sind sie nach einem Restore verloren (siehe oben, ADR-0015).
  Server (Verbinden, Trennen) und Worker (Abgleich) müssen `https://caldav.icloud.com/` und die `*.icloud.com`-Server erreichen; sie sind der einzige Weg, auf dem Titel und
  Link einer Frist das Netz verlassen (ADR-0012).

## Prüfliste nach Änderungen
- [ ] `docker compose ps`: `db`, `server`, `worker` healthy.
- [ ] Server-Log enthält „Key ring is encrypted with the certificate …“ (Ereignis 3400), keine Warnung 3401.
- [ ] Schlüsseldateien im Volume enthalten `encryptedSecret`, kein `<masterKey>` im Klartext:
      `docker run --rm -v nomorepaper_dpkeys:/k alpine sh -c "grep -L encryptedSecret /k/key-*.xml"` gibt nichts aus.
      Nach dem Umstieg von M1 stehen dort nur die widerrufenen alten Schlüssel (je eine `revocation-*.xml` mit
      ihrer Id; Ereignis 3410 im Log).
- [ ] `http://127.0.0.1:8080/health` antwortet; der MagicDNS-Name über HTTPS antwortet.
- [ ] Ein fremder Hostname wird mit 400 abgelehnt (`AllowedHosts`).
- [ ] Zertifikat und Passwort liegen getrennt von den Backups.
- [ ] Mit Scanner: `docker compose --profile scanner ps` zeigt `samba` healthy; `smbclient //<host>/scan -N -c ls`
      (ohne Anmeldung) endet mit `NT_STATUS_ACCESS_DENIED`; eine Testdatei in `\\<host>\scan\<anmeldename>` ist nach etwa einer Minute weg
      und als Dokument da.
- [ ] Mit Fristen: `NOMOREPAPER_PUBLIC_URL` gesetzt (kein Log 3051); Kalender verbunden zeigt „Ok“; in HA zeigt „NoMorePaper“
      Sensoren und den Kalender „NoMorePaper Fristen“.
