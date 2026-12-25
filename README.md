# JBL Quantum Audio-Umschalter

Windows-Tool, das die Standard-Audiogeräte wechselt, sobald du ein **JBL-Quantum-Headset mit USB-Dongle** ein- oder ausschaltest.

Die USB-Basisstation bleibt am PC. Windows sieht deshalb oft weiter das Headset-Gerät, auch wenn das Headset aus ist. Dieses Programm fragt den echten Link-Status des Dongles ab und schaltet dann um:

- **Headset ein:** Wiedergabe auf das Game-Gerät, Chat/Kommunikation und Mikrofon auf das Chat-Gerät
- **Headset aus:** zurück auf das Standardgerät, zum Beispiel Lautsprecher

Sind mehrere JBL-Dongles gleichzeitig eingesteckt, überwacht das Tool alle. Es schaltet auf das Headset, das gerade eingeschaltet ist.

## Unterstützte Headsets

Das Tool erkennt die gängigen JBL-Quantum-Funkmodelle mit 2.4-GHz-Dongle:

- HIDV1: Quantum 350, 360, 360P, 360X, 600, 610, 800, 810, 910, 910P, 910X
- HIDV3: Quantum 520, 520X, 650, 650X, 850, 950, 950X
- Quantum One, falls der Dongle denselben Link-Status liefert

Kabelgebundene Modelle ohne Dongle, Quantum TWS und Stream-Mikrofone sind nicht enthalten.

## Voraussetzungen

- Windows 10 oder Windows 11
- JBL-Quantum-Headset mit USB-Dongle
- .NET Framework 4.x (bei Windows 10/11 bereits vorhanden)

## Start

1. `dist\JblQuantumAudioSwitch.exe` starten
2. Beim ersten Start das Standardgerät wählen, zum Beispiel deine Lautsprecher
3. Das Programm bleibt im Infobereich der Taskleiste

Optional:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Das kopiert die EXE nach `%LOCALAPPDATA%\JblQuantumAudioSwitch` und startet sie.

## Bedienung

Rechtsklick auf das Tray-Symbol:

- Status aktualisieren
- Jetzt auf Headset
- Jetzt auf Standardgerät
- Einstellungen
- Beenden

In den Einstellungen kannst du Standardgeräte, Mikrofon-Umschaltung und Autostart setzen.

Diagnose ohne Tray:

```bat
dist\JblQuantumAudioSwitch.exe --diagnose
```

## Selbst bauen

```bat
build.bat
```

Der Build nutzt den Windows-Compiler `csc.exe` und führt die Protokolltests aus.

## Hinweise

- QuantumENGINE kann parallel laufen. Das Tool öffnet die HID-Schnittstelle im Shared-Modus.
- Wenn das Headset schon vor dem PC eingeschaltet war, kann der Status kurz unbekannt bleiben, bis der Dongle antwortet. Ein kurzes Aus- und Einschalten hilft.
- Das Projekt ist inoffiziell und steht in keiner Verbindung zu JBL oder HARMAN.
