// FB27 Launcher — textos em português, inglês e espanhol.
using System.Collections.Generic;
using System.Globalization;

namespace FB27Launcher
{
    static class Textos
    {
        public static string Idioma = "pt";

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // chave                pt                                   en                                     es
            { "titulo",          new[] { "FB27 — v0.1 demo", "FB27 — v0.1 demo", "FB27 — v0.1 demo" } },
            { "aviso",           new[] { "Mod gratuito. Venda proibida. Baixe só pelo link oficial:", "Free mod. Selling it is forbidden. Download only from the official link:", "Mod gratuito. Prohibida la venta. Descárgalo solo desde el enlace oficial:" } },
            { "jogar",           new[] { "Jogar", "Play", "Jugar" } },
            { "sair",            new[] { "Sair", "Exit", "Salir" } },
            { "salvar",          new[] { "Salvar", "Save", "Guardar" } },
            { "aba_video",       new[] { "Vídeo", "Display", "Vídeo" } },
            { "aba_exp",         new[] { "Experimental", "Experimental", "Experimental" } },
            { "aba_atual",       new[] { "Atualização", "Update", "Actualización" } },
            { "aba_bugs",        new[] { "Bugs", "Bugs", "Errores" } },
            { "aba_creditos",    new[] { "Créditos", "Credits", "Créditos" } },
            { "resolucao",       new[] { "Resolução", "Resolution", "Resolución" } },
            { "modo",            new[] { "Modo de tela", "View mode", "Modo de pantalla" } },
            { "tela_cheia",      new[] { "Tela cheia", "Full screen", "Pantalla completa" } },
            { "janela",          new[] { "Janela", "Windowed", "Ventana" } },
            { "sem_borda",       new[] { "Janela sem borda", "Borderless window", "Ventana sin bordes" } },
            { "qualidade",       new[] { "Qualidade", "Rendering quality", "Calidad" } },
            { "q0",              new[] { "Mínima", "Lowest", "Mínima" } },
            { "q1",              new[] { "Baixa", "Low", "Baja" } },
            { "q2",              new[] { "Média", "Medium", "Media" } },
            { "q3",              new[] { "Alta", "High", "Alta" } },
            { "msaa",            new[] { "Antisserrilhado (MSAA)", "Anti-aliasing (MSAA)", "Antialiasing (MSAA)" } },
            { "desligado",       new[] { "Desligado", "Off", "Desactivado" } },
            { "vsync",           new[] { "Sincronia vertical (VSync)", "Wait for VSync", "Sincronización vertical (VSync)" } },
            { "limite",          new[] { "Limite de quadros", "Frame limit", "Límite de fotogramas" } },
            { "sem_limite",      new[] { "Sem limite", "No limit", "Sin límite" } },
            { "controle",        new[] { "Ícones dos botões", "Button icons", "Iconos de botones" } },
            { "ctrl_xbox",       new[] { "Controle Xbox", "Xbox controller", "Mando Xbox" } },
            { "ctrl_outro",      new[] { "Outro controle", "Other controller", "Otro mando" } },
            { "aero",            new[] { "Desligar o Aero do Windows", "Disable Windows Aero", "Desactivar Aero de Windows" } },
            { "voz",             new[] { "Chat de voz", "Voice chat", "Chat de voz" } },
            { "som",             new[] { "Som do Windows (5.1 / estéreo)…", "Windows sound (5.1 / stereo)…", "Sonido de Windows (5.1 / estéreo)…" } },
            { "exp_intro",       new[] { "Opções em teste. Ligue uma de cada vez e avise no Discord se algo der errado.", "Options under test. Turn on one at a time and report problems on Discord.", "Opciones en prueba. Activa una a la vez y avisa en Discord si algo falla." } },
            { "var",             new[] { "VAR", "VAR", "VAR" } },
            { "var_cenas",       new[] { "VAR com cenas (só com o VAR ligado)", "VAR cutscenes (needs VAR on)", "VAR con escenas (solo con VAR activado)" } },
            { "torcida",         new[] { "Torcida FB27", "FB27 crowd", "Afición FB27" } },
            { "narracao",        new[] { "Narração FB27", "FB27 commentary", "Narración FB27" } },
            { "placas",          new[] { "Placas FB27", "FB27 adboards", "Vallas FB27" } },
            { "tecnicos",        new[] { "Técnicos", "Managers", "Entrenadores" } },
            { "vulkan",          new[] { "Vulkan (DXVK)", "Vulkan (DXVK)", "Vulkan (DXVK)" } },
            { "vulkan_falta",    new[] { "Vulkan (DXVK) — arquivo d3d9.dll ausente no pacote", "Vulkan (DXVK) — d3d9.dll missing from the package", "Vulkan (DXVK) — falta d3d9.dll en el paquete" } },
            { "fifa_aberto",     new[] { "Feche o FIFA 14 antes de mudar as opções.", "Close FIFA 14 before changing options.", "Cierra FIFA 14 antes de cambiar las opciones." } },
            { "salvo",           new[] { "Opções salvas.", "Options saved.", "Opciones guardadas." } },
            { "dll_trocada",     new[] { "A Origin trocou arquivos do jogo pela versão de 2014. Com eles a carreira do FB27 não funciona (calendário vazio, travamentos):", "Origin replaced game files with the 2014 version. With them the FB27 career does not work (empty calendar, crashes):", "Origin cambió archivos del juego por la versión de 2014. Con ellos la carrera de FB27 no funciona (calendario vacío, cierres):" } },
            { "dll_pergunta",    new[] { "Restaurar a versão de 2013 que veio no FB27? (a de 2014 fica guardada em mods\\FB27_BACKUP)", "Restore the 2013 version shipped with FB27? (the 2014 one is kept in mods\\FB27_BACKUP)", "¿Restaurar la versión de 2013 que vino con FB27? (la de 2014 queda guardada en mods\\FB27_BACKUP)" } },
            { "dll_ok",          new[] { "Pronto: versão de 2013 restaurada.", "Done: 2013 version restored.", "Listo: versión de 2013 restaurada." } },
            { "dll_erro",        new[] { "Não deu para restaurar.", "Could not restore.", "No se pudo restaurar." } },
            { "dll_admin",       new[] { "Feche o jogo e abra o launcher como administrador.", "Close the game and run the launcher as administrator.", "Cierra el juego y abre el launcher como administrador." } },
            { "exe_ausente",     new[] { "O executável escolhido não existe:", "The chosen executable does not exist:", "El ejecutable elegido no existe:" } },
            { "exe_ini",         new[] { "Corrija [jogo] executavel= no FB27Launcher.ini (pasta Game).", "Fix [jogo] executavel= in FB27Launcher.ini (Game folder).", "Corrige [jogo] executavel= en FB27Launcher.ini (carpeta Game)." } },
            { "sem_jogo",        new[] { "Não achei o fifa14.exe. O launcher precisa ficar na pasta Game do FIFA 14.", "fifa14.exe not found. The launcher must be in the FIFA 14 Game folder.", "No encontré fifa14.exe. El launcher debe estar en la carpeta Game de FIFA 14." } },
            { "versao_inst",     new[] { "Versão instalada:", "Installed version:", "Versión instalada:" } },
            { "procurar",        new[] { "Procurar atualização", "Check for updates", "Buscar actualización" } },
            { "atualizar",       new[] { "Baixar e aplicar", "Download and apply", "Descargar y aplicar" } },
            { "atual_ok",        new[] { "Tudo em dia.", "Up to date.", "Todo al día." } },
            { "atual_tem",       new[] { "Atualização disponível:", "Update available:", "Actualización disponible:" } },
            { "assinatura_ruim", new[] { "O manifesto não tem assinatura válida. Nada foi baixado.", "The manifest signature is invalid. Nothing was downloaded.", "La firma del manifiesto no es válida. No se descargó nada." } },
            { "sha_ruim",        new[] { "Arquivo baixado diferente do esperado. Nada foi aplicado.", "Downloaded file does not match. Nothing was applied.", "El archivo descargado no coincide. No se aplicó nada." } },
            { "sem_mirror",      new[] { "Nenhum mirror respondeu. Tente mais tarde.", "No mirror answered. Try again later.", "Ningún mirror respondió. Inténtalo más tarde." } },
            { "aplicado",        new[] { "Atualização aplicada.", "Update applied.", "Actualización aplicada." } },
            { "launcher_novo",   new[] { "Há um launcher novo no GitHub:", "A new launcher is on GitHub:", "Hay un launcher nuevo en GitHub:" } },
            { "bugs_intro",      new[] { "Achou um bug ou o jogo fechou sozinho? Mande no Discord do FB27 com:\r\n• o ZIP dos logs (botão abaixo)\r\n• o que você estava fazendo\r\n• capturas da tela (F3 tira uma captura dentro do jogo)", "Found a bug or a crash? Send it on the FB27 Discord with:\r\n• the logs ZIP (button below)\r\n• what you were doing\r\n• screenshots (F3 takes one in game)", "¿Encontraste un error o el juego se cerró? Envíalo al Discord de FB27 con:\r\n• el ZIP de los logs (botón abajo)\r\n• lo que estabas haciendo\r\n• capturas (F3 toma una en el juego)" } },
            { "juntar_logs",     new[] { "Juntar logs num ZIP", "Collect logs into a ZIP", "Juntar logs en un ZIP" } },
            { "abrir_discord",   new[] { "Abrir o Discord do FB27", "Open the FB27 Discord", "Abrir el Discord de FB27" } },
            { "zip_pronto",      new[] { "ZIP pronto na Área de Trabalho:", "ZIP saved to the Desktop:", "ZIP guardado en el Escritorio:" } },
            { "sem_discord",     new[] { "O link do Discord vem com a próxima atualização do manifesto.", "The Discord link comes with the next manifest update.", "El enlace de Discord llega con la próxima actualización del manifiesto." } },
            { "idioma",          new[] { "Idioma", "Language", "Idioma" } },
            { "erro",            new[] { "Erro", "Error", "Error" } },
        };

        public static string Tx(string k)
        {
            string[] v;
            if (!T.TryGetValue(k, out v)) return k;
            int i = Idioma == "en" ? 1 : Idioma == "es" ? 2 : 0;
            return v[i];
        }

        public static string IdiomaDoSistema()
        {
            string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return c == "en" || c == "es" ? c : (c == "pt" ? "pt" : "en");
        }
    }
}
