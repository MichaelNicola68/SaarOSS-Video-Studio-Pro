# Technischer Prüfstand der Build-Dateien

Der Build aus dem entpackten Quellstand hat 3 Rust-Tests, die Prüfung der Encoderwahl und 126 erfolgreiche Prüfpunkte in sechs integrierten Testläufen durchlaufen. Darunter sind ein 32:9-Testexport mit Ton, Projektwiederherstellung und Abbruch ohne Ausgabe. Die fünf Zeitprüfungen decken den Übergang von einer abgeschlossenen Dauer zum Folgelauf, dessen Restzeit, Abbruch und Zeitprobe ab. Die Testdienste für YouTube und LM Studio sind simuliert. Die MSI wurde extrahiert und alle 243 Dateien wurden per SHA-256 mit dem Build verglichen.

Die gemeinsame Einrichtung akzeptierte das passende Archiv, wies ein fremdes Archiv ab und ließ eine bestehende passende Einrichtung beim zweiten Lauf unverändert. Die Installationskennungen wurden mit denen der bisherigen privaten Ausgabe verglichen. Die Prüfung des Build-Inhalts ersetzt keinen Installationstest auf einem separaten PC. Diese Vorabversion ist nicht digital signiert.
