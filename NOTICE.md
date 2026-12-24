# Note tecniche e dipendenze

PuckLabs è un launcher indipendente. La numerazione 1.2.1 riguarda esclusivamente il launcher. Il controllo della copia locale riconosce l’identificativo `PPSA34063` con versione `01.003.001`. Altre versioni richiedono indici e verifiche dedicati.

## Pubblicare un aggiornamento

Il titolo della release contiene soltanto PuckLabs e la versione visualizzata dal launcher. Nelle note elenca le correzioni applicate. Un commit da solo non attiva gli aggiornamenti. Compila con `.\build.ps1 -Test -Package`, crea una release nel repository PuckLabs/PuckLabs-Launcher con tag `vX.Y.Z` o `vX.Y.Z-rc.N`, allega lo ZIP `PuckLabs-X.Y.Z-win-x64.zip` o `PuckLabs-X.Y.Z-rc.N-win-x64.zip` e il corrispondente file `.sha256`. Per le RC seleziona *Pre-release*. Una versione stabile riceve solo versioni stabili. Una RC può passare alla versione stabile. Le bozze sono escluse.

Il controllo legge le ultime 30 release pubbliche via HTTPS senza credenziali e comunica la versione corrente nello User-Agent. Non invia percorsi, profili hardware o salvataggi. Confronta dimensione e digest SHA-256 forniti dall’API GitHub con lo ZIP, poi controlla l’elenco dei sei file, le impronte interne e la versione del launcher. Il file `.sha256` è fornito per il controllo manuale. Queste verifiche dipendono dalla sicurezza del repository e di GitHub. Non equivalgono a una firma indipendente dell’autore.

## Componenti esterni

- [pkg-to-anyps5 v0.2.5](https://github.com/awake-devel/pkg-to-anyps5/releases/tag/v0.2.5) è un programma esterno per pacchetti FIH in chiaro. La versione Windows x64 viene scaricata dal progetto originale e verificata in `PkgTool.cs` insieme alla licenza e alla guida. La selezione del PKG e i controlli avvengono localmente. Il lettore ignora le voci cifrate non necessarie e rifiuta i contenuti protetti che non può leggere.
- [Kyty](https://github.com/InoriRus/Kyty), di InoriRus, è il progetto originale da cui deriva KytyPS5.
- [KytyPS5](https://github.com/KytyPS5/KytyPS5) è il progetto di riferimento per i motori di esecuzione. PuckLabs usa processi esterni.
- [Faceoff v0.70.1](https://github.com/MatusRiedl/nhl27-pc-faceoff/releases/tag/v0.70.1) è il pacchetto di riferimento per i profili standard.
- [duy64, build 290](https://github.com/duy64/KytyPS5-nhl/releases/tag/KytyPS5-2026-12-13-main-290) è il pacchetto alternativo selezionato dal profilo FSR 4. La disponibilità effettiva dipende dalla GPU, dalla versione del driver e dal supporto del motore.
- [AMD ADLX](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX) è facoltativo per la lettura delle impostazioni AMD. Per compilare con i relativi header, passa `-AdlxRoot` con il percorso locale del kit. La build standard usa DXGI per individuare la scheda video.
- [Microsoft Visual C++ Redistributable](https://learn.microsoft.com/it-it/cpp/windows/latest-supported-vc-redist) può essere necessario per i componenti esterni.

Le versioni dei motori sono fissate in `Core.cs`. Le liste `hashes.tsv` e `duy.tsv` riportano le impronte dei file attesi. Il primo download richiede l’archivio completo del motore scelto. L’estrazione seleziona i componenti del profilo e riutilizza la cache dopo la verifica. Un aggiornamento del motore richiede una nuova validazione degli indici. Le licenze dei rispettivi progetti si applicano ai loro componenti.

## Ambito delle verifiche

- Il controllo PKG iniziale è un campionamento. Una prova positiva non sostituisce la verifica finale di tutti i file elencati e delle aree CAS note. La procedura è sperimentale e richiede una prova completa con un PKG integro e sufficiente spazio libero.
- Per il CAS 22 sono noti 26.189.505 byte con riferimento nelle aree sospette. Altri 8.053.008 byte appartengono a 14 risorse senza impronta e 98.351 byte restano fuori mappa. Il controllo SHA-256 delle tre aree esterne accerta la compatibilità con il layout di riferimento. Le zone senza impronta restano soggette a controlli euristici.
- Per la prova del CAS 35 le impronte di partenza e arrivo identificano due varianti locali note. Non attestano l’integrità originale del gioco. Le intestazioni sono lette dal CAS locale. Nessuna risorsa del gioco è inclusa nello ZIP.
- Gli indici CAS descrivono percorsi relativi, posizioni, dimensioni e impronte attese. Non contengono le risorse del gioco. Le impronte del catalogo servono a verificare la corrispondenza dei dati locali.
- Il recupero confronta i dati fuori dalle aree da correggere e conserva le risorse già riconosciute. Una ricostruzione può dipendere da frammenti personali disponibili solo su una determinata installazione.
- I test su schede simulate verificano la scelta dei profili e dei file. Per misurare fluidità, stabilità e qualità visiva occorrono sessioni reali sull’hardware di destinazione.
- Il codice sorgente, i test e la documentazione sono separati da giochi, archivi scaricati, log, profili personali e salvataggi.
