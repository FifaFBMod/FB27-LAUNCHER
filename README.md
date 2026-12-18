<div align="center">

# FB27 · Futebol Brasileiro 27

**Mod de futebol brasileiro para o FIFA 14 (PC)**

`v0.1 demo` · [Discord](https://discord.gg/HRBd222F2) · [Releases](https://github.com/FifaFBMod/FB27-LAUNCHER/releases)

**Português** · [English](#english) · [Español](#español)

<img src="imagens/fb27-logo.png" width="220" alt="FB27">

</div>

> [!IMPORTANT]
> **Mod gratuito. Venda proibida.** Se você pagou por isto, foi enganado. Baixe só pelos links desta página.

> [!NOTE]
> Esta é a **v0.1 demo**, a primeira versão pública. Ainda tem bugs. Encontrou um? Conte no [Discord](https://discord.gg/HRBd222F2): as correções chegam pelo próprio launcher.

## O que vem no FB27

- **Futebol brasileiro completo:** Séries A, B, C e D, estaduais, Copa do Brasil, Libertadores, Sul-Americana, Recopa e mais, com calendário próprio.
- **Carreira refeita:** telas novas da carreira e da partida desenhadas por cima do jogo.
- **Transmissão:** placar de TV, narração em português, placas de publicidade, técnicos à beira do campo e torcida.
- **Uniformes da temporada:** os uniformes são gerados de novo a cada temporada da carreira.
- **Visual atualizado:** faces, escudos e uniformes.
- **Launcher próprio:** opções de vídeo, modo sem bordas, opções experimentais (VAR, narração, torcida, placas…) e atualizações automáticas.

## Requisitos

| | |
|---|---|
| Jogo | **FIFA 14 para PC original** (Origin / EA App) |
| Sistema | Windows 10 ou 11, 64 bits |
| Espaço livre | **26 GB** no disco do FIFA 14 |
| Download | cerca de **19 GB** (5 partes) |

## Baixar

1. **Pacote do mod (Google Drive):** https://drive.google.com/drive/folders/1uwmJVhuJf7wk8MKnzu9zAmOwWUcAdsFc. Baixe **todas** as partes `FB27-v0.1.0.parteNN.bin` e os arquivos que estão junto.
2. **Instalador:** [Releases](https://github.com/FifaFBMod/FB27-LAUNCHER/releases) → `FB27-Instalador.exe`.
3. **Análise no VirusTotal:** [instalador](https://www.virustotal.com/gui/file/db3be16404bf5d3b9bd2c1d250ee663c199684e82d49da7024c70bafc8095250/detection) · [launcher](https://www.virustotal.com/gui/file/820a7a509f6f610ccb06fc70367cdf50868d3f293a2656511316346f9882f742/detection).

## Instalar

1. Ponha as partes do Drive e o `FB27-Instalador.exe` na **mesma pasta**.
2. **Desbloqueie no Windows:** botão direito no `FB27-Instalador.exe` → **Propriedades** → marque **Desbloquear** → **OK**.
   Se aparecer *"O Windows protegeu o computador"*: **Mais informações** → **Executar assim mesmo**.
3. Abra o instalador. Ele acha o FIFA 14, confere as partes (diz qual falta ou veio corrompida) e instala.
4. Jogue pelo atalho **FB27** na Área de Trabalho ou no Menu Iniciar.

<img src="instalador/capturas/3-conferencia.png" width="420" alt="Instalador conferindo o jogo">

**Desinstalar:** abra o instalador e clique em **Desinstalar**. O jogo volta exatamente como era antes.

## Atualizações

O FB27 recebe **atualizações periódicas**, com correções e conteúdo novo. O launcher procura atualizações ao abrir. Ele baixa os arquivos novos e confere a assinatura digital de cada atualização antes de instalar. A versão anterior fica guardada para poder voltar.

<img src="launcher/capturas/pt-5-atualizacao.png" width="420" alt="Atualização no launcher">

## Perguntas frequentes

**O antivírus ou o Windows reclamou do instalador. É vírus?**
Não. O instalador e o launcher não têm certificado pago, por isso o Windows desconfia. O código dos dois está neste repositório, e o link do VirusTotal está acima.

**Preciso começar uma carreira nova?**
Sim. Carreiras de outros mods ou do jogo original não funcionam com o FB27.

**Meus saves e o meu jogo original correm risco?**
Não. O instalador guarda tudo o que troca, devolve no desinstalar e nunca mexe nos saves. Ele também não distribui nem altera arquivos de ativação do jogo.

**O Origin/EA App atualizou o jogo e o mod começou a dar problema.**
Abra o FB27 pelo launcher. Ele confere os arquivos do jogo que o mod precisa e restaura o que o Origin trocou.

## Comunidade

Dúvidas, bugs e sugestões: **[Discord do FB27](https://discord.gg/HRBd222F2)**.

## Créditos

**Ferramentas**
- **Dmitri**: FIFA 14 Plugin Loader, sem o qual o FB27 não existiria. [soccergaming.com](https://soccergaming.com/forums/threads/fifa-14-plugin-loader.6475285/)

**Hinos**
- **vklhinos**: ripou e limpou alguns dos hinos oficiais da Globo. [YouTube](https://www.youtube.com/@vklhinos)
- **machadofc**: criou, no estilo da Globo, alguns dos hinos que ainda não existiam. [YouTube](https://www.youtube.com/@machadofc)
- **Willian Santos TV**: hino do Anápolis. [YouTube](https://www.youtube.com/@williansantostvoficial)
- **Kaique Santana**: hino do Botafogo-PB.
- **kasan**: hinos do Brusque e do Novorizontino.

**Testers**

## Código

| Pasta | O que é |
|---|---|
| `launcher/` | FB27 Launcher (.NET Framework 4.8, WinForms). Compilar: `launcher/build.ps1` |
| `instalador/` | FB27 Instalador (.NET Framework 4.8, WinForms). Compilar: `instalador/build.ps1` |
| `manifesto.json` + `.sig` | Atualização atual, assinada (Ed25519) |
| `fb27-assinatura-PUBLICA.pem` | Chave pública que confere as assinaturas |

---

<a id="english"></a>

## English

> [!IMPORTANT]
> **Free mod. Selling is forbidden.** If you paid for this, you were scammed. Only download from the links on this page.

> [!NOTE]
> This is **v0.1 demo**, the first public release, and it still has bugs. Found one? Report it on [Discord](https://discord.gg/HRBd222F2); fixes arrive through the launcher.

### What FB27 brings
- **Full Brazilian football:** Série A, B, C and D, state leagues, Copa do Brasil, Libertadores, Sul-Americana, Recopa and more, with its own calendar.
- **Rebuilt career:** new career and match screens drawn over the game.
- **Broadcast:** TV scoreboard, Portuguese commentary, adboards, coaches on the touchline and crowd.
- **Season kits:** kits are generated again every career season.
- **Updated visuals:** faces, crests and kits.
- **Own launcher:** video options, borderless mode, experimental options (VAR, commentary, crowd, adboards…) and automatic updates.

### Requirements
| | |
|---|---|
| Game | **Original FIFA 14 for PC** (Origin / EA App) |
| System | Windows 10 or 11, 64-bit |
| Free space | **26 GB** on the FIFA 14 drive |
| Download | about **19 GB** (5 parts) |

### Download
1. **Mod package (Google Drive):** https://drive.google.com/drive/folders/1uwmJVhuJf7wk8MKnzu9zAmOwWUcAdsFc. Download **all** `FB27-v0.1.0.parteNN.bin` parts and the files next to them.
2. **Installer:** [Releases](https://github.com/FifaFBMod/FB27-LAUNCHER/releases) → `FB27-Instalador.exe`.
3. **VirusTotal scan:** [installer](https://www.virustotal.com/gui/file/db3be16404bf5d3b9bd2c1d250ee663c199684e82d49da7024c70bafc8095250/detection) · [launcher](https://www.virustotal.com/gui/file/820a7a509f6f610ccb06fc70367cdf50868d3f293a2656511316346f9882f742/detection).

### Install
1. Put the Drive parts and `FB27-Instalador.exe` in the **same folder**.
2. **Unblock in Windows:** right click `FB27-Instalador.exe` → **Properties** → tick **Unblock** → **OK**. If you see *"Windows protected your PC"*: **More info** → **Run anyway**.
3. Open the installer. It finds FIFA 14, checks the parts (it tells which one is missing or corrupted) and installs.
4. Play from the **FB27** shortcut on the Desktop or in the Start Menu.

**Uninstall:** open the installer and click **Uninstall**. The game goes back exactly as it was.

### Updates
FB27 gets **regular updates** with fixes and new content. The launcher checks for updates when it opens. It downloads the new files and checks each update's digital signature before installing. The previous version is kept so it can go back.

### FAQ
**My antivirus or Windows complained about the installer. Is it a virus?**
No. The installer and the launcher have no paid certificate, so Windows is suspicious. Their source code is in this repository, and the VirusTotal link is above.

**Do I need a new career?**
Yes. Careers from other mods or from the original game do not work with FB27.

**Are my saves and original game safe?**
Yes. The installer backs up everything it replaces, restores it on uninstall and never touches your saves. It does not ship or change game activation files.

**Origin/EA App updated the game and the mod broke.**
Open FB27 from the launcher. It checks the game files the mod needs and restores what Origin replaced.

### Community and credits
Questions, bugs and suggestions: **[FB27 Discord](https://discord.gg/HRBd222F2)**. Credits: see the [list above](#créditos).

---

<a id="español"></a>

## Español

> [!IMPORTANT]
> **Mod gratuito. Prohibida la venta.** Si pagaste por esto, te estafaron. Descarga solo desde los enlaces de esta página.

> [!NOTE]
> Esta es la **v0.1 demo**, la primera versión pública, y todavía tiene errores. ¿Encontraste uno? Cuéntalo en [Discord](https://discord.gg/HRBd222F2); las correcciones llegan por el launcher.

### Qué trae FB27
- **Fútbol brasileño completo:** Série A, B, C y D, estaduales, Copa do Brasil, Libertadores, Sudamericana, Recopa y más, con calendario propio.
- **Carrera rehecha:** pantallas nuevas de carrera y de partido dibujadas sobre el juego.
- **Transmisión:** marcador de TV, narración en portugués, vallas publicitarias, técnicos en la banda y afición.
- **Uniformes de temporada:** los uniformes se generan de nuevo en cada temporada de la carrera.
- **Visual actualizado:** caras, escudos y uniformes.
- **Launcher propio:** opciones de video, modo sin bordes, opciones experimentales (VAR, narración, afición, vallas…) y actualizaciones automáticas.

### Requisitos
| | |
|---|---|
| Juego | **FIFA 14 para PC original** (Origin / EA App) |
| Sistema | Windows 10 u 11, 64 bits |
| Espacio libre | **26 GB** en el disco de FIFA 14 |
| Descarga | unos **19 GB** (5 partes) |

### Descargar
1. **Paquete del mod (Google Drive):** https://drive.google.com/drive/folders/1uwmJVhuJf7wk8MKnzu9zAmOwWUcAdsFc. Descarga **todas** las partes `FB27-v0.1.0.parteNN.bin` y los archivos que las acompañan.
2. **Instalador:** [Releases](https://github.com/FifaFBMod/FB27-LAUNCHER/releases) → `FB27-Instalador.exe`.
3. **Análisis en VirusTotal:** [instalador](https://www.virustotal.com/gui/file/db3be16404bf5d3b9bd2c1d250ee663c199684e82d49da7024c70bafc8095250/detection) · [launcher](https://www.virustotal.com/gui/file/820a7a509f6f610ccb06fc70367cdf50868d3f293a2656511316346f9882f742/detection).

### Instalar
1. Pon las partes del Drive y `FB27-Instalador.exe` en la **misma carpeta**.
2. **Desbloquear en Windows:** clic derecho en `FB27-Instalador.exe` → **Propiedades** → marca **Desbloquear** → **Aceptar**. Si aparece *"Windows protegió tu PC"*: **Más información** → **Ejecutar de todas formas**.
3. Abre el instalador. Encuentra FIFA 14, revisa las partes (dice cuál falta o está dañada) e instala.
4. Juega con el acceso directo **FB27** en el Escritorio o en el menú Inicio.

**Desinstalar:** abre el instalador y haz clic en **Desinstalar**. El juego vuelve exactamente a como estaba.

### Actualizaciones
FB27 recibe **actualizaciones periódicas** con correcciones y contenido nuevo. El launcher busca actualizaciones al abrirse. Descarga los archivos nuevos y revisa la firma digital de cada actualización antes de instalarla. La versión anterior queda guardada para poder volver.

### Preguntas frecuentes
**El antivirus o Windows se quejó del instalador. ¿Es un virus?**
No. El instalador y el launcher no tienen certificado de pago, por eso Windows desconfía. Su código está en este repositorio, y el enlace de VirusTotal está arriba.

**¿Necesito una carrera nueva?**
Sí. Las carreras de otros mods o del juego original no funcionan con FB27.

**¿Mis partidas guardadas y el juego original están seguros?**
Sí. El instalador guarda todo lo que reemplaza, lo devuelve al desinstalar y nunca toca tus partidas guardadas. No distribuye ni cambia archivos de activación del juego.

**Origin/EA App actualizó el juego y el mod empezó a fallar.**
Abre FB27 desde el launcher. Revisa los archivos del juego que el mod necesita y restaura lo que Origin cambió.

### Comunidad y créditos
Dudas, errores y sugerencias: **[Discord de FB27](https://discord.gg/HRBd222F2)**. Créditos: mira la [lista de arriba](#créditos).
