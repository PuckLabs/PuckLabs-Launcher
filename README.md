# PuckLabs Launcher

Launcher indipendente per Windows x64 dedicato a «Gioco di hockey conosciuto 2027». Profili grafici automatici, benchmark sul ghiaccio, controllo dei file e diagnostica per lo streaming.

**1.0.0-rc.1** · Versione di prova per Windows · Interfaccia in italiano

PuckLabs rileva l’hardware e propone un profilo per puntare a 60 FPS. Dopo una partita usa le misure raccolte sul ghiaccio per regolare la qualità al successivo avvio. Il risultato dipende dal PC, dai driver, dai file disponibili e dall’arena scelta.

## Prima partita

1. Estrai tutto lo ZIP del launcher in una nuova cartella locale. Lascia i tre eseguibili insieme. Puoi tenere la vecchia installazione.
2. Avvia `PuckLabs.exe`. Se la copia del gioco non viene rilevata, vai in **Integrità → Scegli cartella**. Scegli la cartella estratta che contiene `eboot.bin`, `Data`, `Patch` e `sce_sys`. Puoi anche selezionare **Scegli eboot.bin** oppure trascinare la cartella o il file sulla finestra. Premi **Salva**.
3. Premi **Verifica CAS** per controllare le aree note degli archivi. Se mancano risorse, leggi la sezione sul recupero prima di avviare la partita.
4. In **Sistema** controlla la GPU rilevata e premi **Verifica e prepara**. Al primo utilizzo il launcher può scaricare da GitHub il pacchetto del motore richiesto. Verifica dimensione e SHA-256 prima di usarlo. I driver restano a cura dell’utente.
5. In **Benchmark** verifica che sia attivo l’automatico, quindi premi **Gioca**. Dopo il riscaldamento servono almeno 60 secondi di azione valida. Menu, replay e cambi di scena sono esclusi. Chiudi normalmente la sessione per valutare l’esito.

**Hai solo un file PKG?** Il launcher non installa né apre pacchetti PKG. Serve una copia già estratta. Anche gli archivi ZIP, RAR e 7z vanno estratti prima. Se una cartella contiene più installazioni, scegli direttamente quella desiderata. Per cambiarla in seguito usa **Sistema → Scegli cartella**.

Sono necessari Windows x64 con .NET Framework 4.8, una CPU con AVX2, una GPU con driver Vulkan e il runtime Visual C++ x64. Usa una tua copia legittima già estratta e compatibile. I dati del gioco e gli eseguibili del motore sono esclusi dal pacchetto.

## Profili e streaming

| Sezione | Cosa puoi fare |
| --- | --- |
| Grafica | Scegli fra tre profili salvabili e controlla risoluzione interna e uscita. Il 4K ricostruito usa un’immagine di partenza più piccola. |
| Benchmark | Confronta gli FPS medi con il campione peggiore. L’automatico usa DLSS sulle RTX riconosciute e FSR 2 sugli altri profili. Puoi tornare alle scelte manuali. |
| Custom | Regola la resa e prova, se compatibili, XeSS, FSR 4 o la generazione di fotogrammi DLSS. Sono opzioni sperimentali. |
| Streaming | Confronta la modalità richiesta da Moonlight con quella acquisita da Apollo. Verifica risoluzione e frequenza anche sul client. |

Gli FPS misurati dal motore, i fotogrammi generati e le immagini ricevute dal client sono misure diverse. Un buon valore medio può nascondere brevi rallentamenti.

## Se la partita si chiude mentre carica l’arena

- In **Diagnosi** seleziona **Test 1080p** e poi **Gioca**. Riprova la stessa arena e le stesse squadre. Il test imposta 1080p nativo a 60 FPS senza sovrascrivere il profilo salvato.
- Annota se il problema si presenta prima o dopo l’ingresso sul ghiaccio e se si ripete in una seconda arena. In **Diagnosi** premi **Copia dati** e controlla il riepilogo prima di condividerlo.
- Conserva l’esito di **Integrità → Copia esito**. Un arresto da solo non identifica il componente responsabile. Evita di condividere file del gioco, credenziali, salvataggi o registri integrali.

## Integrità e recupero

La verifica mirata esamina 62 intervalli in 32 archivi CAS e confronta fino a 837 risorse con impronte note. Il conteggio dei byte da verificare comprende anche zone prive di un riferimento completo. Gli zeri da soli non dimostrano che un file sia corrotto. Una scansione completata non certifica l’intero gioco.

Chiudi il motore e lascia diversi GB liberi. **Recupera** propone tre operazioni.

- **Crea e seleziona copia corretta** richiede una cartella ordinaria su NTFS e una destinazione scrivibile sullo stesso volume. Verifica le modifiche, crea una cartella separata e la seleziona se i controlli migliorano. Premi **Salva** per conservarla. I CAS condivisi tramite collegamenti fisici vanno lasciati invariati in entrambe le cartelle. La copia così creata non è un backup indipendente.
- **Salva i soli archivi corretti** produce gli archivi modificati e un rapporto in `%LOCALAPPDATA%\PuckLabs\Recuperi`.
- **Usa anche una seconda copia** cerca risorse compatibili in un’altra installazione locale. I risultati restano separati.

Il recupero può essere parziale. Le risorse non verificabili restano segnalate. Per tornare alla copia iniziale seleziona di nuovo il suo `eboot.bin` e salva. Il launcher usa `%LOCALAPPDATA%\PuckLabs` e mantiene separati i dati delle installazioni precedenti.

## Sviluppo

Installa Visual Studio Build Tools con gli strumenti desktop C++ x64 e Windows SDK. Su Windows x64 apri PowerShell nella cartella dei sorgenti ed esegui

```powershell
.\build.ps1 -Test -Package
```

La build compila il rilevatore nativo, l’interfaccia WPF e lo strumento di verifica. Esegue i test locali e produce `artifacts\PuckLabs-1.0.0-rc.1-win-x64.zip` con un file SHA-256 a fianco. I test locali non richiedono il gioco. Per collaudare separatamente il download dei due pacchetti e cinque profili esegui `.\Test-Downloads.ps1`. Questa prova usa la rete e una cartella dedicata sotto `artifacts`. Non avvia il motore.

### Controllo da terminale

```powershell
.\PuckLabs.Audit.exe scan 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe recover 'D:\Giochi\Gioco' 'D:\Recupero-nuovo'
```

Per `scan` il codice 0 indica nessun residuo nelle aree esaminate, 2 indica dati ancora da verificare e 1 indica un errore o una scansione incompleta. Per `recover` puoi aggiungere il percorso di una seconda copia come ultimo argomento. Il comando produce solo archivi separati. Controlla il rapporto anche quando il comando ha esito positivo.

Vedi [Note tecniche e dipendenze](NOTICE.md) per la versione supportata, le fonti e i limiti dei test.
