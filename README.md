# PuckLabs 🏒

Amo l’hockey e la modalità che mi mancava di più su PC era **Be a Pro**. Volevo creare il mio giocatore, partire dai Mondiali junior e vedere chi mi avrebbe scelto al draft. È da qui che ho iniziato a sviluppare PuckLabs per l’edizione 2027.

PuckLabs è un launcher per Windows che riconosce la scheda video, propone un profilo grafico e prepara i componenti per avviare il gioco. A fine partita puoi rivedere i dati della sessione e confrontare le prestazioni dei diversi profili.

**[Scarica PuckLabs 1.1.3 per Windows x64](https://github.com/PuckLabs/PuckLabs-Launcher/releases/download/v1.1.3/PuckLabs-1.1.3-win-x64.zip)** · [Note della versione](https://github.com/PuckLabs/PuckLabs-Launcher/releases/tag/v1.1.3)

Lo ZIP contiene solo il launcher. Ti serve una copia compatibile del gioco. Al momento PuckLabs riconosce la versione `01.003.001` di `PPSA34063`.

## Prima partita

1. Estrai lo ZIP in una cartella e apri **PuckLabs.exe**.
2. In **Integrità → Scegli cartella**, seleziona la cartella del gioco e premi **Salva**. Puoi anche trascinarla sulla finestra. Se parti da un pacchetto compatibile in chiaro, scegli **Importa PKG**.
3. In **Sistema** premi **Verifica e prepara**. Al primo avvio il launcher scarica e verifica i componenti del profilo scelto.
4. Premi **Gioca**. Per la prima partita ti consiglio di lasciare la grafica in automatico. Se vuoi regolare i singoli parametri, apri **Custom**.

Per iniziare una carriera, scegli **Be a Pro Career → New**. Con **Continue** riprendi quella già salvata. Il nome **PuckLabs** in alto a destra identifica il profilo locale. Il tuo giocatore mantiene il nome che hai scelto.

Il launcher è disponibile in italiano, inglese e tedesco. La lingua del gioco rimane invariata.

## Cosa ho cambiato nella 1.1.3

Quando torno in panchina in **Be a Pro** mi accorgo subito del cambio di ritmo. Per questo ho aggiunto **Grafica → 4K · Replay** sulle Radeon con almeno 15 GiB di memoria video e 22 GiB di RAM di sistema rilevati. Usa FSR 2 Bilanciata, nitidezza al 15% e FIFO. Il gioco parte da circa 2259 × 1271 pixel e ricostruisce l’immagine a 3840 × 2160.

Il profilo punta a 60 FPS anche nei replay. Il motore applica la stessa scelta a panchina e menu. Se preferisci più dettaglio sulle maglie o se il ritmo ti sembra irregolare, torna a **4K · 60 FPS FIFO**. Ripristina FSR 2 Qualità e lascia al gioco la gestione delle scene. Premi **Salva** per ritrovare la tua scelta al prossimo avvio.

In **Diagnosi** trovi il minimo rilevato dopo la prima fase di gioco. Passa il mouse sul valore per vedere quando è successo, quanti campioni sono scesi sotto 30 FPS e la media più bassa sui tratti di circa cinque secondi di panchina, replay e menu. Accanto alla cache trovi gli scatti oltre 50 ms registrati nel primo secondo dopo un cambio di frequenza, quando presenti. **Copia dati** include queste misure. Sono dati del motore. Un singolo scatto può sfuggire alla media di un secondo.

## Tre periodi in Be a Pro

Ho provato **4K · Replay** con la mia RX 7900 XT, direttamente sul PC. Ho giocato USA–Finlandia fino alla sirena su una copia della carriera, usando il comando per passare al turno successivo durante le attese. Ho misurato i fotogrammi mostrati dal PC con PresentMon. L’immagine 3840 × 2160 era centrata su un desktop temporaneo a 7680 × 2160, con un monitor 5120 × 1440.

| Fase | Durata misurata | FPS medi | Secondo peggiore |
| --- | ---: | ---: | ---: |
| Azione sul ghiaccio | 190 s | 60,0 | 59 |
| Prima attesa in panchina | 17 s | 51,6 | 41 |
| Due Instant Replay a telecamera libera | 60 s | 58,5 | 38 |
| Cambi di scena | 176 s | 55,1 | 26 |

I replay hanno sfiorato i 60 FPS. Nei cambi di scena ho visto ancora scatti fino a **171 ms**. Il minimo qui usa un secondo mobile. Il contatore interno di Diagnosi usa intervalli fissi e nello stesso passaggio ha segnato 30 FPS. Il caricamento dell’arena è escluso. I risultati cambiano con l’inquadratura e con il PC.

**Per la carriera consiglio 4K · 60 FPS FIFO.** Nella prova con Replay, dopo **Finish Game** il gioco si è chiuso senza salvare il risultato. Sto ancora cercando la causa. Il profilo Replay è facoltativo e usa gli stessi salvataggi. Se vuoi provarlo, apri prima **Sessioni → Crea copia dei salvataggi**. La copia protegge la carriera fino a quel momento.

In 4K con Replay lascio i fotogrammi su **Appena pronti**. Con **Attendi il ciclo** ho misurato appena 7 FPS all’avvio. Ho quindi disattivato questa combinazione in Custom.

Se hai scatti o il gioco si chiude, prova **Diagnosi → Test 1080p** e ripeti la partita con le stesse squadre nella stessa arena. Il profilo salvato resta invariato. Se il problema si ripete, [apri una segnalazione](https://github.com/PuckLabs/PuckLabs-Launcher/issues) indicando scheda video, modalità, squadre, arena e momento in cui si verifica. Mi aiuta a riprodurlo sul mio PC.

## Aggiornamenti

Quando pubblico una nuova versione stabile su GitHub, PuckLabs la cerca all’avvio, la installa e si riapre. Il gioco, le impostazioni e i salvataggi rimangono al loro posto. Con l’avvio diretto da Apollo il controllo automatico viene saltato.

Se preferisci scegliere quando aggiornare, disattiva **Sistema → Aggiorna automaticamente all’avvio** e usa **Controlla aggiornamenti**. Se usi ancora la RC4 o una versione precedente, scarica l’ultimo ZIP una volta e aprilo in una cartella nuova.

## Requisiti

Windows x64, .NET Framework 4.8, una CPU con AVX2, una scheda video con driver Vulkan e il runtime Visual C++ x64. Le [note tecniche](NOTICE.md) riportano le versioni dei componenti e i limiti delle verifiche.

PuckLabs è un progetto indipendente. Ringrazio gli sviluppatori di [Kyty](https://github.com/KytyPS5/KytyPS5) e [Faceoff](https://github.com/MatusRiedl/nhl27-pc-faceoff) per aver reso possibile il mio lavoro.

## Per chi vuole approfondire

<details>
<summary>Impostazioni grafiche, benchmark e streaming con Moonlight</summary>

## Profili e streaming

| Sezione | Cosa puoi fare |
| --- | --- |
| Grafica | Scegli fra tre profili salvabili e controlla risoluzione interna e uscita. Il 4K ricostruito usa un’immagine di partenza più piccola. |
| Benchmark | Confronta gli FPS medi con il campione peggiore. L’automatico può scegliere il Full HD nativo. Per la ricostruzione usa DLSS sulle RTX riconosciute e FSR 2 sugli altri profili. Puoi tornare alle scelte manuali. |
| Custom | Regola la resa e prova, se compatibili, XeSS, FSR 4 o la generazione di fotogrammi DLSS. Sono opzioni sperimentali. |
| Streaming | Confronta la modalità richiesta da Moonlight con quella acquisita da Apollo. Verifica risoluzione e frequenza anche sul client. |

### 4K su PC e su Moonlight

Scegli **Grafica → 4K UHD**. Su Radeon questo profilo usa FSR 2 Qualità con FIFO a 60 FPS. Prima dell’avvio il launcher chiede conferma per cambiare temporaneamente il desktop. Se il driver offre entrambe le modalità alla stessa frequenza, preferisce 3840 × 2160. Il formato 7680 × 2160 serve per gli schermi 32:9 compatibili. Il pannello mantiene la sua risoluzione fisica.

In **Diagnosi** controlla le dimensioni dell’immagine. Il launcher conta anche il 4K centrato su 32:9 e scarta gli intervalli in cui cambia il formato. Per lo streaming controlla a parte il display virtuale di Apollo e le statistiche del client Moonlight. Puoi usare il 4K sul PC anche se il client è configurato a 1080p.

### Come regolo il 4K su Radeon

Sulle Radeon per cui il launcher propone il 4K Qualità con almeno 15 GiB di memoria video, i nuovi profili locali usano RCAS al 15%. I profili manuali già salvati mantengono le loro impostazioni.

Se il benchmark rileva cali lievi e ripetuti in azione, al prossimo avvio prova una scala del **64%** prima di passare a Bilanciata. L’uscita rimane 3840 × 2160. Un singolo scatto o un replay lento non bastano per ridurre la qualità. Dopo tre sessioni valide di attesa, due misure stabili di almeno 90 secondi ciascuna permettono di risalire.

La prova **FIFO + Replay** è manuale e sospende il benchmark automatico. Se la velocità o il ritmo dei fotogrammi ti sembrano irregolari, scegli **60 FPS · FIFO sincronizzato** e riavvia il gioco. In Diagnosi trovi la media del motore per menu, panchina e replay insieme. I conteggi per frequenza richiesta includono anche i cambi di scena. Una stessa pausa può coinvolgere sia le letture dalla GPU sia le attese in coda.

### XeSS e sincronizzazione

Per confrontare XeSS e FSR 2 nella stessa arena, cambia l’upscaler in **Grafica** e imposta **Obiettivo in partita → 60 FPS · FIFO sincronizzato**. In **Custom** trovi lo stesso comando in **Obiettivo e sincronizzazione**. La scelta rimane attiva quando passi da FSR 2 a XeSS o viceversa. Per disattivarla scegli **60 FPS**. Il pulsante rapido **4K · 60 FPS FIFO** riapplica FSR 2 Qualità.

### Come leggere il grafico

**Azione** mostra fino a 60 intervalli di circa cinque secondi ciascuno, anche se il gioco rallenta. Il tempo su ogni barra ti aiuta a ritrovare quel momento nella sessione. L’arancione segnala una media inferiore a 58 FPS o almeno un intervallo oltre 50 ms nei tempi disponibili. Il blu indica una media fra 58 e 59 FPS. **Tutto** include gli ultimi 60 campioni del motore, compresi menu e replay.

Per evitare di alzare la qualità quando la media nasconde scatti frequenti, il benchmark mantiene il profilo corrente se più di un quarto dei campioni abbinati contiene un intervallo oltre 34 ms. I cali prolungati possono ancora farlo scendere di livello. Se il vecchio profilo automatico si era fermato a 1440p su un ultrawide compatibile e non aveva ancora registrato una partita valida, il launcher rivaluta il 4K. Per ripartire da zero dopo aver già giocato, usa **Benchmark → Ricalibra**.

### Full HD automatico

Su un desktop a 1920 × 1080 e almeno 59 Hz, se il profilo 4K non è disponibile, il launcher può partire con il rendering interno al 100%. Per questa scelta servono almeno 15 GiB di memoria video rilevata e 22 GiB di RAM rilevata, con una Radeon RX serie 7000 o 9000 oppure una GeForce RTX. Il profilo nativo punta a 60 FPS e lascia disattivata l’opzione FIFO del launcher.

Se la misura valida mostra cali ripetuti, al prossimo avvio il launcher mantiene l’uscita Full HD e prova la ricostruzione in modalità Qualità. Con una Radeon questo profilo usa FSR 2 e FIFO. Il ritorno al nativo richiede due prove stabili di almeno 90 secondi ciascuna dopo tre sessioni valide di attesa. I vecchi profili automatici conservano le impostazioni di partenza. **Benchmark → Ricalibra** ricalcola il punto di partenza sul display attuale. I profili manuali restano separati.

Il benchmark può ridurre la qualità anche con una media di 60 FPS se almeno metà delle finestre abbinate contiene rallentamenti ripetuti e si osserva almeno un intervallo oltre 50 ms ogni due finestre. Per questa decisione servono tempi abbinati per almeno l’80% delle finestre di gioco.

Gli FPS misurati dal motore, i fotogrammi generati e le immagini ricevute dal client sono misure diverse. Un buon valore medio può nascondere brevi rallentamenti.

</details>

<details>
<summary>Se la partita si chiude mentre carica l’arena</summary>

## Se la partita si chiude mentre carica l’arena

Se **Gioca** riconosce la variante del CAS 35 con cinque intestazioni vuote, propone una prova separata. Scegli **Sì**, conferma la creazione della copia sullo stesso volume NTFS e attendi la verifica. Lascia almeno 8 GiB liberi per la variante nota. Quando compare la nuova cartella, premi **Salva** e poi **Gioca**. Puoi avviare lo stesso procedimento da **Integrità → Recupera → Crea e seleziona copia corretta**. Per l’avvio diretto Apollo, esegui prima la prova nel launcher.

L’intervento sul CAS 35 riguarda esclusivamente la variante con SHA-256 di partenza noto. Il launcher controlla tre intestazioni vicine, ricostruisce le cinque intestazioni vuote nella copia e confronta l’impronta dell’intero risultato con quella di collaudo. Questa prova sperimentale lascia invariato il conteggio delle risorse certificate. I dati mancanti nell’archivio restano incompleti e il risultato può variare in base all’arena.

- In **Diagnosi** seleziona **Test 1080p** e poi **Gioca**. Riprova la stessa arena e le stesse squadre. Il test imposta 1080p nativo a 60 FPS senza sovrascrivere il profilo salvato.
- Annota se il problema si presenta prima o dopo l’ingresso sul ghiaccio e se si ripete in una seconda arena. La diagnosi distingue gli errori di memoria, perdita del dispositivo Vulkan, dati illeggibili ed errori fatali del motore anche con codice di uscita zero. Nei registri recenti trovi anche il profilo usato per avviare la partita. In **Diagnosi** premi **Copia dati** e controlla il riepilogo prima di condividerlo.
- Conserva l’esito di **Integrità → Copia esito**. Un arresto da solo non identifica il componente responsabile. Evita di condividere file del gioco, credenziali, salvataggi o registri integrali.

</details>

<details>
<summary>Importazione da PKG, verifica e recupero degli archivi</summary>

## Importazione automatica da PKG

1. Premi **Importa PKG** in **Integrità** oppure **Sistema** e indica il pacchetto principale. Sono supportati solo i PKG di debug FIH già in chiaro, completi di dati e patch per la versione riconosciuta. I pacchetti protetti e gli aggiornamenti LIH separati sono esclusi.
2. Il launcher verifica il lettore, controlla l’indice ed estrae un campione temporaneo con i moduli di avvio e il CAS 22 del pacchetto 05. Servono 2 GiB liberi per la prova. Il campione viene rimosso al termine.
3. Controlla la destinazione proposta accanto al PKG. Con **Cambia cartella** puoi scegliere un’altra unità. Lo spazio richiesto include 2 GiB di margine. Un pacchetto di circa 49 GiB può richiedere oltre 206 GiB per l’estrazione.
4. Premi **Estrai e configura**. Puoi annullare durante l’estrazione. Il launcher controlla i file, la versione e le 837 impronte note prima di selezionare la nuova cartella. Solo dopo l’esito positivo salva il percorso e prepara il motore del profilo. Premi **Gioca** per avviare la sessione.

Se il PKG è illeggibile, l’importazione si ferma e la copia attiva resta invariata. **Usa cartella estratta** permette di selezionare un’installazione già disponibile con `eboot.bin`, `Data`, `Patch` e `sce_sys`. Un PKG danneggiato richiede una sorgente integra. Non basta rinominare un file o ignorare gli errori.

Per lavorare offline, prima di importare inserisci lo ZIP originale `pkg-to-anyps5-v0.2.5-windows-x86_64.zip` in `%LOCALAPPDATA%\PuckLabs\Strumenti`. Il launcher verifica lo ZIP e i singoli file prima dell’uso. Se hai disattivato i download in **Sistema**, prepara anche il motore in anticipo.

### Se il CAS 22 non si estrae

Se il lettore segnala un errore nei dati compressi, il launcher riprova il campione senza il CAS 22 della patch 05. Se i file di avvio superano la seconda prova, confronta le installazioni conosciute e cerca risorse compatibili nel gioco già estratto. La verifica riguarda 65 risorse con impronta in due intervalli specifici. Le 14 risorse senza impronta e gli spazi fuori indice restano distinti nel conteggio.

- **Rapporto** apre la cartella locale `%LOCALAPPDATA%\PuckLabs\Recuperi\CAS22`. Ogni TSV elenca posizione, dimensione, byte interessati, stato, tipo, nome, dimensioni grafiche e impronta. Gli stati `installed`, `rebuilt` e `cache` identificano la fonte verificata. Lo stato `donor-only` indica una risorsa intera con impronta esatta ottenuta da un CAS che non può servire da base. Anche un file troncato può contribuire in questo modo. `missing` richiede un’altra sorgente e `unindexed` indica l’assenza di un’impronta.
- **Confronta altra copia** consente di aggiungere una cartella della stessa versione. I frammenti verificati restano sul PC e vengono ricontrollati anche da **Recupera**. Evita di condividere i file `.part`.
- Per proseguire automaticamente servono tutte e 65 le risorse e una copia della lunghezza corretta, compatibile fuori dagli intervalli danneggiati, senza evidenti vuoti nelle zone senza impronta. La copia si compone in una cartella temporanea. Le 837 verifiche finali e il controllo delle lunghe sequenze di zeri possono ancora interrompere l’importazione.

Le verifiche riducono il rischio di usare dati incompleti. Manca un’impronta ufficiale dell’intero CAS. Se i risultati restano parziali, procurati una nuova copia integra della stessa versione dalla tua installazione originale.

## Integrità e recupero

La verifica mirata esamina 62 intervalli in 32 archivi CAS e confronta fino a 837 risorse con impronte note. Il conteggio dei byte da verificare comprende anche zone prive di un riferimento completo. Gli zeri da soli non dimostrano che un file sia corrotto. Una scansione completata non certifica l’intero gioco.

Chiudi il motore e lascia diversi GB liberi. **Recupera** propone tre operazioni.

- **Crea e seleziona copia corretta** richiede una cartella ordinaria su NTFS e una destinazione scrivibile sullo stesso volume. Verifica le modifiche, crea una cartella separata e la seleziona se i controlli migliorano. Premi **Salva** per conservarla. I CAS condivisi tramite collegamenti fisici vanno lasciati invariati in entrambe le cartelle. La copia così creata non è un backup indipendente.
- **Salva i soli archivi corretti** produce gli archivi modificati e un rapporto in `%LOCALAPPDATA%\PuckLabs\Recuperi`.
- **Usa anche una seconda copia** cerca risorse compatibili in un’altra installazione locale. I risultati restano separati.

Il recupero può essere parziale. Le risorse non verificabili restano segnalate. Per tornare alla copia iniziale seleziona di nuovo il suo `eboot.bin` e salva. Il launcher usa `%LOCALAPPDATA%\PuckLabs` e mantiene separati i dati delle installazioni precedenti.

</details>

<details>
<summary>Cartelle, lingua e aggiornamenti</summary>

## Se hai già una cartella di gioco

Avvia `PuckLabs.exe`, apri **Integrità** e controlla la cartella selezionata. Con **Salva** il launcher ricorda la copia locale anche passando da un monitor a un display Apollo o a una nuova cartella del launcher. Un profilo già configurato mantiene la propria cartella valida. Con i vecchi profili, il recupero automatico del percorso richiede una scelta univoca. Le opzioni grafiche restano separate per profilo e display. La scelta della cartella resta sul PC, in `%LOCALAPPDATA%\PuckLabs\ultimo-gioco.txt`.

Premendo **Gioca**, il launcher verifica le intestazioni di quattro moduli e le dimensioni minime dei 252 CAS comuni. Se mancano file o un archivio è troppo corto, indica il primo problema e ferma l’avvio prima di preparare il motore. I pacchetti linguistici e il contenuto interno degli archivi richiedono verifiche separate.

## Lingua del launcher

Apri **IT**, **EN** o **DE** accanto al profilo e scegli Italiano, English o Deutsch. La scelta vale per i tre profili ed è salvata in `%LOCALAPPDATA%\PuckLabs\lingua.txt`. Cambiano i comandi e i messaggi del launcher. Lingua, voci, sottotitoli e salvataggi del gioco restano invariati. Windows gestisce i propri pulsanti di sistema. I log del motore, i percorsi e i rapporti tecnici mantengono il formato originale.

### Aggiornamenti

L’aggiornamento riguarda i sei file del launcher. Gioco, salvataggi, profili, motori e configurazioni locali restano separati. PuckLabs controlla lo ZIP e il suo contenuto, prova ad aprire l’interfaccia fuori schermo e conserva i file precedenti durante la sostituzione. Se la verifica finale riesce rimuove le copie precedenti. In caso di errore tenta il ripristino. Se il launcher non riparte, conserva la sottocartella `old` in `.pucklabs-…` e scarica di nuovo lo ZIP completo in una cartella vuota.

</details>

<details>
<summary>Compilazione, test e comandi da terminale</summary>

## Sviluppo

Installa Visual Studio Build Tools con gli strumenti desktop C++ x64 e Windows SDK. Su Windows x64 apri PowerShell nella cartella dei sorgenti ed esegui

```powershell
.\build.ps1 -Test -Package
```

La build compila il rilevatore nativo, l’interfaccia WPF e lo strumento di verifica. Esegue i test locali su 20 configurazioni WPF in ciascuna delle tre lingue e produce `artifacts\PuckLabs-1.1.3-win-x64.zip` con un file SHA-256 a fianco. I test locali non richiedono il gioco. Per collaudare separatamente il download dei due pacchetti e cinque profili esegui `.\Test-Downloads.ps1`. Questa prova usa la rete e una cartella dedicata sotto `artifacts`. Non avvia il motore.

### Controllo da terminale

```powershell
.\PuckLabs.Audit.exe preflight 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe cas22 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe pkg-check 'D:\Pacchetti\base.pkg' 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe pkg-install 'D:\Pacchetti\base.pkg' 'D:\Giochi'
.\PuckLabs.Audit.exe scan 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe recover 'D:\Giochi\Gioco' 'D:\Recupero-nuovo'
```

`preflight` controlla moduli e dimensioni minime. Restituisce 0 se i controlli rapidi passano, 1 per file mancanti o non validi, 2 se riconosce la variante sperimentale del CAS 35. Non modifica i file.

`cas22` accetta una o più cartelle e produce il rapporto locale. Restituisce 0 se è disponibile una base per il recupero, 2 se i dati restano incompleti o 1 in caso di errore. Per i comandi PKG puoi aggiungere cartelle già estratte dopo gli argomenti obbligatori.

`pkg-check` verifica formato, indice e campione. `pkg-install` esegue anche l’estrazione in una sottocartella nuova senza modificare il profilo grafico. Entrambi possono scaricare il lettore. Con Ctrl+C annulli l’operazione.

Per `scan` il codice 0 indica nessun residuo nelle aree esaminate, 2 indica dati ancora da verificare e 1 indica un errore o una scansione incompleta. Per `recover` puoi aggiungere il percorso di una seconda copia come ultimo argomento. Il comando produce solo archivi separati. Controlla il rapporto anche quando il comando ha esito positivo.

Vedi [Note tecniche e dipendenze](NOTICE.md) per la versione supportata, le fonti e i limiti dei test.

</details>
