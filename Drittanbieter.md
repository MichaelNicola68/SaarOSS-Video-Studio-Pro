# Bestandteile und externe Werkzeuge

SaarOSS.de – Michael Nicola · Programmiert von ChatGPT (OpenAI). Die SaarOSS-Quellen stehen unter der [GNU GPL Version 3](LICENSE). Für Drittkomponenten gelten ihre eigenen Hinweise.

- NAudio.Core, NAudio.Wasapi und NAudio.WinMM 2.2.1 sind als DLLs enthalten. [Projekt](https://github.com/naudio/NAudio) und [MIT-Hinweise](Quellcode/Hilfe/NAudio-Lizenz.txt).
- Die MSI enthält das mehrsprachige Whisper-Base-Modell von OpenAI und die CPU-Ausgabe von whisper.cpp b5907 mit ggml. [OpenAI Whisper](https://github.com/openai/whisper), [whisper.cpp](https://github.com/ggml-org/whisper.cpp/releases/tag/b5907) und [Lizenztexte und Modellprüfsumme](Quellcode/Hilfe/Whisper-Lizenz.txt).
- [Hinweise zur Rust-Standardbibliothek](Quellcode/Rust/COPYRIGHT-library.html).
- Die Beispieldateien dienen der lokalen Demonstration. Die Bilder im Schnellstart zeigen Testdaten. Die Bildprüfung mit Gemma benötigt ein eigenes, separat bezogenes Modell.

## Separat einzurichten

FFmpeg und FFprobe werden als externe Programme aufgerufen und sind weder im Community-Installer noch im ZIP enthalten. [FFmpeg](https://ffmpeg.org/) · [Hinweise des Projekts](https://ffmpeg.org/legal.html) · [Windows-Builds von Gyan](https://www.gyan.dev/ffmpeg/builds/). Für die gemeinsame Einrichtung wurde FFmpeg 9.1 Full von Gyan geprüft. Der jeweils aktuelle Download kann eine andere Fassung sein. Ein lokales, identisches Dateipaar lässt sich auch aus dem entpackten bin-Ordner auswählen.

Die Einrichtung prüft die SHA-256-Werte und legt die Programme unter %LOCALAPPDATA%\SaarOSS\VideoTools\Gyan-9.1 ab. Sie verändert den globalen Suchpfad nicht. Diese Programme bleiben bei der Deinstallation erhalten.

    1a86f2c8b51b4990ae9a0b0f8bd4f345f5c79389d293ac3fda128a58ec507b16  ffmpeg-9.1-full_build.7z
    3ab4a9c404504ebff6662d6a48661db952f88ee7fb7d5949a711cad7a763b2cf  ffmpeg.exe
    ff181a5b52664aae7a9f673c3a718440706b33511e8a3e38064ff4f21f1a7bed  ffprobe.exe

LM Studio und die Modelle sind optional und separat erhältlich. Die genannten Produkt- und Spielnamen dienen zur Beschreibung der Kompatibilität.
