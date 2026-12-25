# FB27 Launcher (C#, .NET Framework 4.8, WPF)

Instala, atualiza, conserta e desinstala o FB27 e abre o FIFA 14.

## Compilar
Com o FIFA 14 fechado, PowerShell 7 e Visual Studio 2022:

    pwsh -NoProfile -File build.ps1

O executável sai em `dist\FB27Launcher.exe`.

## Atualizações
- O launcher lê `manifesto-0.2.json` e confere a assinatura Ed25519 com a chave pública embutida.
- Só aceita HTTPS e só grava na pasta do jogo.
- Baixa tudo e confere o SHA-256 de cada arquivo antes de trocar qualquer coisa. A versão anterior fica guardada.
