# SaarOSS Video Studio Pro 1.0 RC4 Community

**Windows x64 · Deutsch · Vorabversion · GPL-3.0**

Eine lokale Aufnahme auswählen, Spielmomente mit Vor- und Nachlauf zusammenstellen und die fertige Timeline direkt als MP4 exportieren.

![SaarOSS Video Studio Pro für Windows](Bilder/Titel-Video-Studio.png)

[Kurzanleitung als PDF](SaarOSS-Video-Studio-Pro-Kurzanleitung.pdf) · [Hinweise zur Version](VERSION.md) · [Komponenten](Drittanbieter.md)

## Installation

Windows x64, [.NET Desktop Runtime 10 x64](https://dotnet.microsoft.com/de-de/download/dotnet/10.0) und aktuelle Grafiktreiber. Prüfe mit einem kurzen Testclip, welche Encoder auf deinem Rechner verfügbar sind.

1. Sichere Projekte und Originale. Schließe offene SaarOSS-Videoprogramme. Das passende Windows-Paket heißt **SaarOSS-Video-Studio-Pro-1.0.0-RC4-Community-x64.zip**. Vergleiche die SHA-256-Prüfsumme mit der zugehörigen .zip.sha256-Datei. Die Vorabversion ist unsigniert. Bei unklarer Herkunft oder einer Abweichung abbrechen.
2. Entpacke das ZIP vollständig. Richte einmalig die [Videowerkzeuge von Gyan](https://www.gyan.dev/ffmpeg/builds/) über **Videowerkzeuge.exe** im entpackten Hauptordner ein. Wähle das separat bezogene **ffmpeg-9.1-full_build.7z** oder die zugehörige entpackte ffmpeg.exe mit ffprobe.exe im selben Ordner. Ein umbenanntes Archiv mit gleichem Inhalt funktioniert ebenfalls. Andere Versionen können abgewiesen werden. Kein automatischer Download. Beide Anwendungen nutzen dieselbe geprüfte Kopie.
3. Starte **SaarOSS-Video-Studio-Pro-1.0.0-RC4-Community-x64.msi**. Öffne anschließend **SaarOSS Video Studio Pro 1.0 RC4 Community** über Desktop oder Startmenü.

SHA-256 des unterstützten 7z-Archivs

    1a86f2c8b51b4990ae9a0b0f8bd4f345f5c79389d293ac3fda128a58ec507b16

ZIP im Downloadordner kontrollieren

    Get-FileHash .\SaarOSS-Video-Studio-Pro-1.0.0-RC4-Community-x64.zip -Algorithm SHA256

### Ein Schnitt mit Vorgeschichte

1. Im Bereich **Medien** die Testclips ausprobieren oder **Geführter Einstieg** öffnen.
2. Eine Originalaufnahme auswählen. Für Battlefield 6 lassen sich Gefechtshinweise und der Spielton einbeziehen. Die Erkennung liefert Vorschläge.
3. Zehn Minuten als Obergrenze wählen. Mit 15 Sekunden Vorlauf und acht Sekunden Nachlauf beginnen. Für mehr Anlauf 20 oder 30 Sekunden ausprobieren.
4. Über **Als Projekt öffnen** den Entwurf in einen neuen Reiter übernehmen. Mit der Leertaste Bild und Ton prüfen und als eigenes Projekt speichern.
5. Im fertigen Reiter **Smart Encoder** öffnen. Bei **Wie Projekt** Auflösung und Bildrate prüfen. Zuerst drei Sekunden testen. Anschließend die MP4 unter einem neuen Namen speichern.

![Das Schnittfenster mit Testmaterial](Bilder/Schnittfenster.png)

Die Timeline unterstützt mehrere Spuren, Übergänge, Titel und Untertitel. Der integrierte Smart-Export benötigt kein zweites SaarOSS-Programm. Nach einem Export grenzt die Anzeige „Dauer“ den abgeschlossenen Lauf von „Noch ca.“ im neuen Lauf ab. Technische MP4-Kontrolle, Stichprobe und Vollprüfung sind getrennte Optionen.

Der geführte Schnitt arbeitet mit einer Originaldatei und der ersten Tonspur. Zum Export eines vorhandenen Mehrspurprojekts direkt den Smart Encoder des Projekts verwenden. Bei stark verändertem HUD kann die Szenensuche danebenliegen. Teste anspruchsvolle 32:9-Projekte mit den gewünschten Effekten und Treibern.

![Vorlauf und Nachlauf im geführten Schnitt](Bilder/Vorlauf.png)

[Geführter Einstieg](Hier-starten.html) · [Handbuch](Quellcode/Hilfe/Handbuch.html) · [Textfassung](Quellcode/Hilfe/Liesmich.txt)

## Datenschutz und Grenzen

Der normale Schnitt und die Ausgabe laufen lokal. LM Studio ist optional. Bei der separaten Gemma-Bildprüfung können nach ausdrücklicher Bestätigung bis zu sechs verkleinerte Bilder an den lokalen Server gehen. Namen und Chats können sichtbar sein. Die Textberatung zeigt die vorgesehenen Daten vorab. Das lokale Modell kann Eingaben protokollieren.

YouTube Studio, der private Direktupload mit eigener Google-Konfiguration und weitere Online-Hilfen verwenden externe Dienste. Der MP4-Export startet keinen Upload. Keine Zugangsdaten, privaten Bilder, Logs oder Projektdateien in öffentliche Fehlerberichte aufnehmen.

## Zurück zur vorherigen Version

Das Setup hat eigene Installationskennungen. Vorhandene private Ausgaben bleiben erhalten. Die Ausgaben können Einstellungen und Verläufe teilen. Teste mit Projektkopien. Unter **Einstellungen → Apps → Installierte Apps** nur **SaarOSS Video Studio Pro 1.0 RC4 Community** entfernen. Ursprüngliche Projekte, Aufnahmen, Sicherungen und gemeinsam genutzte Videowerkzeuge aufbewahren. Für eine erneute Einrichtung dieselbe geprüfte MSI verwenden.

## Aus den Quellen bauen

PowerShell 7, .NET SDK 10 mit Windows-Desktopkomponenten, .NET Framework 4 mit System.Speech, Rust GNU x64, Python 3.11 oder neuer und WiX 7 mit WixToolset.UI.wixext verwenden.

Die mitgelieferte MSI und die Datei .msi.sha256 gehören neben den Ordner Quellcode. Bei einem Git-Klon beide Dateien aus dem zugehörigen Release ergänzen. Das Skript extrahiert die Beispieldateien und Whisper-Komponenten aus der geprüften MSI und vergleicht Medien.sha256. Es kompiliert das Studio und das Rust-Modul aus den Quellen. Für die Funktionsprüfungen vorher die Videowerkzeuge einrichten.

Im entpackten Hauptordner starten

    pwsh -NoProfile -File .\Quellcode\Bauen.ps1 -Test -MSI

Das Skript legt einen neuen Build-Ordner an. Signaturen und Prüfsummen selbst gebauter Dateien können vom bereitgestellten Paket abweichen.

## Rückmeldung

Version, Windows-Ausgabe, Grafiktreiber, Quellformat, Auflösung und Schritte zum Nachstellen reichen meist aus. Keine persönlichen Daten, Tokens oder Medien in öffentliche Meldungen aufnehmen.

SaarOSS.de – Michael Nicola · Programmiert von ChatGPT (OpenAI) · [Lizenz](LICENSE)
