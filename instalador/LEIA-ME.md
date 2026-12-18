# FB27 Instalador (C#)

Substitui o `instalador\instalar_fb27_1_0.ps1` (descartado no plano de 17/12). Não usa PowerShell, cmd nem `mklink`: as junções são criadas por P/Invoke (`src\Nativo.cs`).

## Pacote que ele instala

```
FB27-v0.1\
  FB27-Instalador.exe
  MANIFESTO-PACOTE.json        lista assinada (formato em src\Pacote.cs)
  MANIFESTO-PACOTE.json.sig    Ed25519 em base64, mesma chave do launcher
  pacote\                      arquivos com o caminho relativo à pasta Game (mods\FB27_*\…, dsound.dll, data0.bh…)
```

- Sem assinatura válida, o instalador não continua.
- Recusa, mesmo com o manifesto assinado:
  - caminhos com `..`, absolutos ou com `:`;
  - `fifa14.exe`, `Launch.exe`, `fifa14.3dm.dll` e qualquer coisa em `Core\`.
- `requer`: um `.bh` só é trocado se o `.big` do jogador tiver o SHA esperado (checagem 7). Se não tiver, vem um aviso.
- `config: true`: se o jogador mudou o arquivo, a atualização mantém a versão dele e grava a nova ao lado como `<nome>.padrao-<versão>`.

## O que ele faz, em ordem

1. **Conferências 1 a 13**, do plano de 11/12 seção 4, mais a de permissão de escrita.
   - Com erro, o botão Avançar fica travado.
   - Sem permissão de escrita (por exemplo, jogo em Program Files), oferece abrir como administrador. O exe é `asInvoker`.
2. **Quarentena:** os plugins antigos da lista vão para o backup.
3. **`fifa14.exe`** (plano de 17/12, seção 5, passo 3):
   - SHA original → guarda `mods\FB27_BACKUP\fifa14.exe.original`, troca o byte 0x146 (0x02 → 0x22), confere `B0B1214F…` no temporário e troca com `File.Replace`;
   - já com LAA → não mexe;
   - outro SHA → recusa;
   - nunca toca no `Core\Activation.dll`.
4. **Arquivos:** copia calculando o SHA. Um arquivo que já existe vai antes para `mods\FB27_BACKUP\<data>\arquivos`.
5. **Junções pelos `mod.ini`**, como o `Instalar pastas do mod.ps1`, das mais rasas para as mais fundas. Quando a pasta do jogo é real (FIFA limpo: `data\ui`, `data\loc`, `plugins`):
   - os originais da EA passam para a fonte do mod, sem trocar os do mod, cada um para a junção mais funda que o contém;
   - a pasta vai inteira para `…\migrado`.
6. `mods\FB27_VERSAO.json` e o recibo `mods\FB27_BACKUP\recibo.json`.

**O recibo** é a lista de ações em ordem. Desfazer = percorrer de trás para frente.
- **Cancelar** desfaz só a instalação em curso.
- **Desinstalar** desfaz tudo:
  - o que o jogador mudou vai para `…-desinstalado\alterados`;
  - o que sobrou nas pastas do mod (carreiras, logs) vai para `…-desinstalado\mods\…`.
- Os saves em `Documentos\FIFA 14` nunca são tocados.

## Compilar

Só com o FIFA fechado. O script baixa a própria prioridade.

```
powershell -NoProfile -File build.ps1                                   # chave OFICIAL → dist\FB27-Instalador.exe
powershell -NoProfile -File build.ps1 -Chave Z:\_TEMP\fbig-piloto\chave-teste\teste-publica.pem -Saida Z:\_TEMP\instalador-teste\dist
```

Gera também `obj\FB27-Instalador-teste.exe` (`/define:TESTE`), com linha de comando para o teste.

## Testar (pasta de jogo falsa)

```
py -I test\testar.py --exe obj\FB27-Instalador-teste.exe     # compilado com a chave de TESTE
```

Monta `Z:\_TEMP\instalador-teste\jogo\FIFA 14\Game` com uma cópia do `fifa14.exe` original da cópia limpa (F:, só lida) e pastas reais como as de um FIFA limpo. Depois testa:
- conferir;
- instalar;
- uso do jogador;
- atualizar;
- desinstalar (a pasta precisa voltar igual, arquivo por arquivo);
- cancelar no meio (idem);
- manifesto adulterado e caminhos perigosos recusados.

## Falta

- Textos em inglês e espanhol: a janela está só em português.
- O `MANIFESTO-PACOTE.json` de verdade vem do exportador, que precisa gerar este formato a partir de versoes (plano 7.7, item 12).
- Extrair originais dos `.big` (passo 7 da seção 5) para os estádios v63.
