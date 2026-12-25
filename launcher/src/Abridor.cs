// Por qual programa o jogo abre. Quem tem o FIFA 14 da Origin abre pelo fifa14.exe. Quem tem uma cópia que só abre por outro
// programa já o tem na pasta Game: o launcher liga o botão Jogar a ele no FB27Launcher.ini e avisa.
// O FB27 não fornece, não baixa e não muda esses programas: só usa o que já está na pasta do jogador.
using System;
using System.IO;
using System.Linq;

namespace FB27Launcher
{
    static class Abridor
    {
        static readonly string[] Nomes = { "Launch.exe", "fifa14-3dm.exe", "fifa-3dm.exe" };

        /// Se o .ini ainda não diz por onde abrir (ou aponta para um arquivo que não existe) e a pasta tem um dos programas acima,
        /// grava no .ini e devolve o nome. Senão, null. O que o jogador escolheu nunca é trocado.
        public static string Ligar()
        {
            if (Jogo.Pasta == null) return null;
            string e = Jogo.Escolhido(); if (e != "" && File.Exists(Jogo.Caminho(e))) return null;
            string n = Nomes.FirstOrDefault(x => EhPrograma(Jogo.Em(x))); if (n == null) return null;
            if (DaOrigin(Jogo.Pasta)) { if (!dito) FB27Instalador.Registro.Linha("jogo da Origin: " + n + " ignorado"); dito = true; return null; }
            Config.Gravar("jogo", "executavel", n);
            FB27Instalador.Registro.Linha("o jogo passa a abrir por " + n + (e == "" ? "" : ", porque " + e + " não existe"));
            return n;
        }
        static bool dito;

        static bool EhPrograma(string f)
        {
            try { using (var s = File.OpenRead(f)) return s.ReadByte() == 'M' && s.ReadByte() == 'Z'; } catch (Exception) { return false; }
        }

        /// O cliente da EA (Origin ou EA app) guarda um registro de cada jogo que ele instalou. O registro do Windows não serve
        /// para isso: instaladores de fora também escrevem lá.
        public static bool DaOrigin(string game)
        {
#if TESTE
            string raiz = Environment.GetEnvironmentVariable("FB27_TESTE_CLIENTE"); if (string.IsNullOrEmpty(raiz)) return false;
#else
            string raiz = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
#endif
            string jogo = (Path.GetFileName(game).Equals("Game", StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(game) : game).TrimEnd('\\');
            try
            {
                if (Directory.Exists(Path.Combine(raiz, @"EA Desktop\InstallData\FIFA 14"))) return true;
                string o = Path.Combine(raiz, @"Origin\LocalContent\FIFA 14"); if (!Directory.Exists(o)) return false;
                // o .mfst da Origin diz a pasta instalada (dipinstallpath): se for outra, este não é o jogo da Origin
                var pastas = Directory.GetFiles(o, "*.mfst").SelectMany(f => File.ReadAllText(f).TrimStart('?').Split('&')).Where(p => p.StartsWith("dipinstallpath=", StringComparison.OrdinalIgnoreCase))
                    .Select(p => Uri.UnescapeDataString(p.Substring(15)).Replace('/', '\\').TrimEnd('\\')).Where(p => p != "").ToList();
                return pastas.Count == 0 || pastas.Any(p => p.Equals(jogo, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception x) { FB27Instalador.Registro.Linha("registro da Origin ilegível: " + x.Message); return false; }
        }
    }
}
