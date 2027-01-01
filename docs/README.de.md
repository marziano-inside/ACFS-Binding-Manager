# ACFS Binding Manager — Deutsch

[English](../README.md) · [Italiano](README.it.md) · [Kurzanleitung IT/EN/DE](ACFS-Binding-Manager-0.7.2-Manual-IT-EN-DE.pdf)

Unabhängiger Editor für Elite-Dangerous-Steuerungsprofile unter Windows x64.

- DirectInput-Geräte erkennen; Tasten, Coolie-Hats und Achsen überwachen.
- Belegung per Klick, Totzonen-Vorschau und Konflikthinweise.
- Belegungssuche mit Navigation zur konkreten Steuerung.
- Steuerung auswählen und **Primär / Sekundär tauschen** anklicken: Beide Belegungen samt Modifikatoren werden getauscht, auch wenn ein Platz leer ist. Profil speichern, um die Änderung zu behalten. Nicht für analoge Achsen verfügbar.
- Profile erstellen, speichern, migrieren, ergänzen und sichern.
- Steam/Epic/Frontier erkennen; Live und Legacy getrennt behandeln.
- Manuelle und automatische Aktivierung mit Prüfung der Auswahldatei.
- Italienisch (Standard), Englisch und Deutsch; Steuerungsnamen auf Englisch. Marziano Mode.

## Start

Das Paket aus Releases herunterladen, entpacken und ACFSBindingManager.exe starten. .NET Framework 4.x erforderlich; Programm nicht signiert. Elite vor Speichern oder Aktivieren schließen. Benanntes Profil erstellen, Sicherungen behalten und Nächster Start prüfen. Die Annahme der Belegungen durch das Spiel ist nicht garantiert.

## Entwicklung

` .\Build.ps1 -Test` erstellt das Programm und führt portable Tests mit synthetischen Daten aus. ` .\Build.ps1 -GuiTests` erfordert einen interaktiven Windows-Desktop. Fehler und Vorschläge über Issues melden; keine privaten Dateien hochladen. Software GPL-3.0-only ([Lizenztext](../LICENSE)); ursprünglicher Anleitungstext CC BY-SA 4.0. ACFS-Identität und Drittmaterial ausgenommen, siehe [NOTICE](../NOTICE.md). Der Standard-Build enthält das ACFS-Logo und die Symbole direkt in der EXE. Eigener neutraler Build: ` .\Build.ps1 -NoBranding -Test`. Unabhängiges Projekt, nicht mit Frontier Developments verbunden.

## Über Alto Comando Flotta Stellare

ACFS ist eine italienische Elite-Dangerous-Staffel, die gemeinsam spielt, neue Piloten unterstützt und die Spiel-Fraktion Flotta Stellare fördert.

[Website](https://flottastellare.it/) · [Discord](https://discord.gg/TQcbuT7z8D) · [Facebook](https://facebook.com/Altocomandoflottastellare) · [YouTube](https://www.youtube.com/@altocomandoflottastellare) · [Instagram](https://instagram.com/flottastellare) · [Telegram](https://t.me/flottastellare)
