<img src="https://raw.githubusercontent.com/PuckLabs/PuckLabs-Launcher/main/PuckLabs.svg" width="84" height="84" alt="PuckLabs">

# PuckLabs 1.2.1

[Versioni pubblicate per Windows x64](https://github.com/PuckLabs/PuckLabs-Launcher/releases)

PuckLabs è un launcher indipendente per l’edizione 2027 del gioco di hockey. Rileva la scheda video, propone un profilo grafico e configura **Faceoff 0.70.1**. Puoi scegliere italiano, inglese o tedesco per il launcher senza cambiare la lingua del gioco.

Serve una copia locale di `PPSA34063`, versione `01.003.001`, con dati e patch. Il gioco è escluso dallo ZIP.

**Requisiti** · Windows x64, .NET Framework 4.8, CPU con AVX2, driver Vulkan e runtime Visual C++ x64.

## Configurazione

1. Estrai lo ZIP in una cartella scrivibile e avvia `PuckLabs.exe`.
2. In **Sistema → Scegli cartella** seleziona la cartella che contiene `eboot.bin`, `Data`, `Patch` e `sce_sys`. Puoi anche trascinare la cartella nella finestra. Per un pacchetto in chiaro usa **Importa PKG**.
3. Premi **Salva**, poi **Sistema → Verifica e prepara**. Con i download attivi, PuckLabs scarica da GitHub il motore richiesto e verifica i file.
4. In **Grafica** scegli il profilo e premi **Gioca**. Hai tre profili per ciascuna combinazione di scheda video e risoluzione del desktop.

## Aggiornamenti

All’avvio PuckLabs cerca le versioni stabili su GitHub, verifica lo ZIP e installa l’aggiornamento. Per cercare e installare un aggiornamento a mano usa il pulsante in basso a sinistra. Puoi disattivare **Sistema → Aggiorna automaticamente all’avvio**. L’avvio diretto da Apollo salta il controllo. Gioco, profili e salvataggi restano invariati.

## Segnalazione di un problema

Se il gioco si chiude con un errore, apri **Diagnosi → Report crash**. Puoi indicare il momento in cui è successo, verificare i dati, copiarli o salvare il file JSON. Il report esclude percorsi, account, salvataggi e registro completo. Una chiusura senza errori espliciti del motore non genera un report.

Per segnalare il problema, apri [GitHub Issues](https://github.com/PuckLabs/PuckLabs-Launcher/issues) da **Diagnosi** o dal report. Il launcher apre solo la pagina del progetto. Accedi a GitHub, cerca eventuali segnalazioni simili e scrivi la tua Issue. Scegli tu se includere il report. Nessun dato viene inviato automaticamente.

## Ringraziamenti

Grazie a [MatusRiedl e al team di Faceoff](https://github.com/MatusRiedl/nhl27-pc-faceoff) per la versione del motore usata da PuckLabs e a [duy64](https://github.com/duy64/KytyPS5-nhl) per gli adattamenti dedicati all’hockey. Il loro lavoro si basa su [KytyPS5](https://github.com/KytyPS5/KytyPS5) e su [Kyty di InoriRus](https://github.com/InoriRus/Kyty).

[Autori e progetti](https://github.com/PuckLabs/PuckLabs-Launcher/blob/main/CONTRIBUTORS.md) · [Componenti e licenze](NOTICE.md)

<details>
<summary>Salvataggi e uscita dalla partita</summary>

Prima di avviare Faceoff, PuckLabs copia i salvataggi del gioco e verifica le impronte SHA-256. Se i dati sono invariati, controlla la copia esistente senza duplicarla.

- **Sessioni → Crea copia** salva manualmente l’intera cartella `_SaveData` del motore selezionato, a gioco chiuso.
- **Sessioni → Apri copie** mostra le copie in `%LOCALAPPDATA%\PuckLabs\Backup`.
- In **Diagnosi** passa il mouse sulla data della sessione per leggere l’esito della copia automatica. Se manca spazio o la verifica fallisce, il gioco può comunque partire.

Ogni cartella di copie automatiche può contenere fino a 256 MiB e 8.192 voci. Al limite, PuckLabs salta la nuova copia e conserva le precedenti. Il ripristino è manuale e recupera i progressi fino al momento della copia.

### Uscita dalla partita

Per le partite rapide su Radeon puoi selezionare **Grafica → 4K · Partita**. Resta possibile una chiusura durante il ritorno al menu da **Quit Game** o **Finish Game**. PuckLabs riconosce l’errore di memoria osservato in questi casi e mostra l’esito della copia di sicurezza in **Diagnosi**. In carriera, verifica il risultato con **Continue**. La copia automatica conserva i dati precedenti alla partita.

Dopo l’errore di lettura 0x27, **Diagnosi → Prova 1080p** prepara una configurazione temporanea in finestra a 60 FPS con **Attendi il ciclo**. Il pulsante apre **Custom** senza avviare il gioco. Con **Ripristina** ricarichi il profilo salvato. Il problema può ripresentarsi in 4K anche con **Attendi il ciclo**.

</details>

<details>
<summary>Grafica, shader e streaming</summary>

La barra laterale mostra la media degli FPS interni sul ghiaccio e il picco di memoria video dell’ultima partita registrata. Le 24 barre mostrano gli ultimi campioni disponibili, di circa cinque secondi ciascuno.

Faceoff ricompila gli shader al primo avvio dopo l’aggiornamento. PuckLabs conserva la cache esistente e mostra le fasi di preparazione comunicate dal motore. Il primo caricamento può durare più del solito.

Il benchmark automatico punta a 60 FPS sul ghiaccio. Esclude il riscaldamento e richiede almeno un minuto di azione. Applica le eventuali modifiche alla partita successiva. In **Custom** puoi regolare scala interna e nitidezza oppure confrontare due configurazioni con **Scambia A / B**.

### Profili 4K su Radeon

I profili dedicati richiedono almeno 15 GiB di memoria video e 22 GiB di RAM rilevati.

- **4K · Partita** usa FSR 2, FIFO a 60 FPS e nitidezza al 15%. Il gioco decide la risoluzione interna durante i cambi di scena. Per conservare il profilo scegli **Salva**. Il benchmark automatico resta disattivato per questo profilo.
- **4K · Carriera** usa FSR 2, FIFO a 60 FPS e nitidezza a zero. Panchina e replay mantengono la cadenza originale.

In **Diagnosi** controlla i secondi di azione con immagine 4K. Il conteggio richiede una sorgente e un’immagine di 3840 × 2160. La risoluzione del monitor e quella del client Moonlight possono essere diverse.

| Profilo Carriera | Risoluzione interna | Uscita |
| --- | ---: | ---: |
| Qualità | 2560 × 1440 | 3840 × 2160 |
| Carico ridotto | 2304 × 1296 | 3840 × 2160 |

Carico ridotto usa il 19% di pixel interni in meno per tutta la partita. **4K · Replay** punta a 60 FPS anche in panchina e nei replay ed è sperimentale.

In **Diagnosi** trovi la risoluzione effettiva, i cali di FPS e i tempi dei cambi di scena. Per i blocchi prima dell’ingaggio, **Cache e pipeline grafiche** riporta le pause di almeno un secondo nelle scene a 30 FPS, inclusi menu e filmati.

Per lo streaming in 4K a 60 FPS, imposta 3840 × 2160 e 60 FPS in Moonlight e usa il display virtuale di Apollo. Per usare **4K · Partita** con Apollo, attiva prima il display 4K dello streaming, poi salva la configurazione nel profilo 3. PuckLabs conserva profili distinti per risoluzione del desktop. **Streaming** confronta la richiesta del client con il desktop. Le statistiche di Moonlight mostrano quanti fotogrammi arrivano al dispositivo.

</details>

<details>
<summary>Profili grafici e misurazioni</summary>

- L’automatico usa DLSS sulle RTX compatibili e FSR 2 sugli altri profili con upscaling. Sono disponibili anche XeSS e, sulle schede supportate, la generazione dei fotogrammi DLSS. FSR 4 usa il motore sperimentale duy64 290 con salvataggi separati.
- Su Radeon in 4K il benchmark può provare una scala intermedia del 64% quando rileva cali ripetuti. Per i cambi di scena servono tre passaggi distinti a 30 FPS con fotogrammi oltre 100 ms, attese di lettura o coda oltre 25 ms e tempi di pipeline entro 25 ms. La sessione deve terminare regolarmente con almeno 90 secondi utili e tempi per almeno l’80% dei campioni.
- In **Sessioni → Azione** ogni barra copre circa cinque secondi sul ghiaccio. **Tutto** include menu, panchina e replay. Gli FPS interni del motore possono differire dagli FPS visualizzati sul PC e da quelli ricevuti da Moonlight.
- **4K temporaneo** usa le modalità offerte dal driver alla frequenza dello schermo. Su alcuni monitor 32:9 il gioco appare al centro di un desktop 7680 × 2160. La risoluzione fisica del pannello rimane invariata.

</details>

<details>
<summary>Importazione PKG e integrità degli archivi</summary>

**Importa PKG** accetta pacchetti di debug FIH in chiaro completi di dati e patch. Sono esclusi i pacchetti protetti e gli aggiornamenti LIH separati. La verifica iniziale richiede 2 GiB liberi. Un PKG da 49 GiB può richiedere oltre 206 GiB per l’estrazione. **Estrai e configura** usa una nuova cartella e controlla i dati prima di selezionarla.

Il controllo rapido verifica quattro moduli e le dimensioni minime di 252 archivi CAS. **Integrità → Verifica CAS** esamina 62 intervalli in 32 archivi e confronta fino a 837 risorse con impronte note. Il controllo è parziale.

- Per il CAS 22 della patch 05, il recupero confronta 65 risorse con impronta in due intervalli. Altre 14 risorse restano senza impronta. I rapporti si trovano in `%LOCALAPPDATA%\PuckLabs\Recuperi\CAS22`.
- Per la variante nota del CAS 35 con cinque intestazioni vuote, **Integrità → Recupera** può creare una copia di prova sullo stesso volume NTFS. Servono almeno 8 GiB liberi. Gli archivi invariati possono condividere i dati tramite collegamenti fisici, quindi la cartella di prova non è un backup indipendente.
- Per confrontare un’altra installazione locale della stessa versione usa **Confronta copia**. Le risorse non verificate restano segnalate.

</details>

<details>
<summary>Compilazione e strumenti da terminale</summary>

La compilazione richiede Visual Studio Build Tools con gli strumenti desktop C++ x64 e Windows SDK. Dalla cartella dei sorgenti in PowerShell esegui

```powershell
.\build.ps1 -Test -Package
```

La build esegue i test locali, verifica 20 configurazioni WPF in tre lingue e produce `artifacts\PuckLabs-1.2.1-win-x64.zip` con il relativo file SHA-256. Il test facoltativo `.\Test-Downloads.ps1` controlla due pacchetti e cinque profili attraverso la rete. I test lasciano il gioco chiuso.

Esempi per `PuckLabs.Audit.exe` dalla cartella del launcher

```powershell
.\PuckLabs.Audit.exe scenes 'D:\Registri\partita.log'
.\PuckLabs.Audit.exe preflight 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe cas22 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe pkg-check 'D:\Pacchetti\base.pkg' 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe pkg-install 'D:\Pacchetti\base.pkg' 'D:\Giochi'
.\PuckLabs.Audit.exe scan 'D:\Giochi\Gioco'
.\PuckLabs.Audit.exe recover 'D:\Giochi\Gioco' 'D:\Recupero-nuovo'
```

`scenes` legge il registro senza avviare il gioco. `preflight`, `cas22` e `scan` restituiscono 0 per esito positivo, 1 per errore e 2 se servono verifiche o dati aggiuntivi. `pkg-check` e `pkg-install` possono scaricare il lettore PKG. `recover` produce gli archivi corretti in una cartella separata e accetta una seconda copia come ultimo argomento.

</details>
