# FB27 Launcher (C#, .NET Framework 4.8)

Fica na pasta `Game` do FIFA 14, ao lado do `fifa14.exe`. Não publicar no GitHub sem o OK do usuário.

## O que faz
- **Jogar:** abre o `fifa14.exe` da pasta Game. Outro executável pode ser configurado em `FB27Launcher.ini`, `[Launcher] Executavel=`.
- **Vídeo / Experimental:** as mesmas chaves e valores do `fifaconfig` da EA, em `Documentos\FIFA 14\fifasetup.ini`. Antes de gravar, faz o backup `fifasetup.ini.antes-fb27launcher`.
  - Abas: Vídeo, Ícones dos botões (`CONTROLLER_DEFAULT`), Áudio (chat de voz; o 5.1 se escolhe no som do Windows) e Experimental.
  - **Experimental:** VAR, VAR com cenas, Torcida, Narração, Placas, Técnicos (os `.ini` dos plugins) e Vulkan/DXVK. O DXVK copia `mods\f14_dvk\dxvk-3.1.1\x32\d3d9.dll`; essa pasta hoje está vazia, então a opção aparece como ausente.
  - **Janela sem borda:** `plugins\BorderlessMode.asi` ↔ `.asi.off`, mais `FULLSCREEN=0`.
  - Só grava com o FIFA fechado.
- **Atualização:** manifesto assinado (formato no topo de `src/Atualizador.cs`).
  - Chave pública **oficial** embutida, verificação Ed25519 própria (o .NET 4.8 não tem uma).
  - Só HTTPS, e só grava dentro de `mods\`.
  - Baixa tudo e confere o SHA-256 e o tamanho de cada arquivo antes de trocar qualquer coisa.
  - Guarda a versão anterior em `mods\FB27_ATUALIZACAO\anterior`, e o botão "Voltar à anterior" a restaura.
  - A janela não fecha no meio da troca.
- **Bugs:** cria na Área de Trabalho um ZIP com logs, capturas F3, os 2 últimos dumps, os `.ini` dos plugins e o `fifasetup.ini`, e abre o Discord. O link do Discord vem do manifesto.
- **Créditos:** o `CREDITOS.md` vai embutido no exe na compilação, junto com o aviso de mod gratuito, venda proibida, e o link do GitHub.
- **Idioma:** PT, EN e ES, pelo idioma do Windows ou escolhido na tela inicial.

## Compilar
Com o FIFA **fechado** (o script recusa se estiver aberto); o csc roda em prioridade baixa:

    powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1

- Saída: `dist\FB27Launcher.exe`.
- Também gera `obj\FB27Launcher-teste.exe`, só para testes: tem `/define:TESTE`, que inclui comandos de teste.
- `-Chave <PUBLICA.pem>` troca a chave embutida, por exemplo pela de teste. O script recusa uma chave PRIVADA.

## Testes (exe de teste)
- `--teste`: vetores da RFC 8032 (válida e adulterada) e caminhos proibidos no manifesto.
- `--verificar-manifesto <manifesto.json>`: confere o `.sig` com a chave embutida.
- `--teste-aplicar <jogo falso> <manifesto.json> <pasta com os arquivos>`: confere a assinatura, aplica e volta.
- `--capturas <pasta do Game> <saída>`: PNG de todas as janelas nos 3 idiomas. Só lê o jogo.
