// Onde está o jogo, se está aberto, e as opções do fifasetup.ini (mesmas chaves e valores do fifaconfig da EA).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace FB27Launcher
{
    static class Jogo
    {
        public static string Pasta; // pasta Game (onde está o fifa14.exe)

        public static bool Achar()
        {
            string aqui = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            foreach (var p in new[] { aqui, Path.Combine(aqui, "Game"), Path.GetDirectoryName(aqui) ?? aqui })
                if (File.Exists(Path.Combine(p, "fifa14.exe"))) { Pasta = p; return true; }
            // aberto de outra pasta: o jogador escolhe. O launcher não procura no registro nem nos discos, para nunca mexer em outro FIFA 14.
            return false;
        }

        public static bool TemMod(string game)
        {
            try { string s = FB27Instalador.Motor.Situacao(game); if (s != null) return s == "instalado"; } catch (Exception) { }
            return Directory.Exists(Path.Combine(game, @"mods\FB27_CORE"));
        }

        /// Documentos\FIFA 14 (saves e fifasetup.ini).
        public static string Documentos
        {
            get
            {
#if TESTE
                string t = Environment.GetEnvironmentVariable("FB27_TESTE_DOCS"); if (!string.IsNullOrEmpty(t)) return t;
                throw new InvalidOperationException("teste sem FB27_TESTE_DOCS: nunca usar os Documentos de verdade");
#else
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "FIFA 14");
#endif
            }
        }

        public static string Em(string rel) { return Path.Combine(Pasta, rel.Replace('/', '\\')); }

        public static bool Aberto()
        {
#if TESTE
            // So no executavel de teste: conta so um fifa14 aberto DESTA pasta (o jogo falso), para provar a
            // atualizacao com o FIFA de verdade aberto em outra pasta. O launcher normal recusa com qualquer fifa14.
            return Process.GetProcessesByName("fifa14").Any(p => { try { return p.MainModule.FileName.StartsWith(Pasta + "\\", StringComparison.OrdinalIgnoreCase); } catch { return true; } });
#else
            return Process.GetProcessesByName("fifa14").Length > 0;
#endif
        }

        /// O launcher está na pasta do jogo (na Game ou ao lado dela)? Aberto de outra pasta, ele só achou o jogo.
        public static bool LauncherDentro
        {
            get
            {
                string aqui = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
                return Pasta != null && (aqui.Equals(Pasta, StringComparison.OrdinalIgnoreCase) || aqui.Equals(Path.GetDirectoryName(Pasta), StringComparison.OrdinalIgnoreCase));
            }
        }

        public static string Escolhido() { string e = Config.Ler("jogo", "executavel", "").Trim().Trim('"'); return e != "" ? e : Config.Ler("Launcher", "Executavel", "").Trim().Trim('"'); }
        public static string Caminho(string exe) { return Path.IsPathRooted(exe) ? exe : Em(exe); }

        public static void Jogar()
        {
            // Abre o jogo que o jogador já tem (como a Origin faz): o fifa14.exe da pasta Game.
            // Quem usa outro executável escolhe em FB27Launcher.ini: [jogo] executavel= (relativo à pasta Game ou absoluto)
            // e argumentos=. Vazio ou sem o .ini: fifa14.exe. Também vale o antigo [Launcher] Executavel=.
            string exe = Escolhido(), cam = Caminho(exe == "" ? "fifa14.exe" : exe);
            if (!File.Exists(cam)) throw new FileNotFoundException(Textos.F("O executável escolhido não existe: {0}. Corrija [jogo] executavel= no FB27Launcher.ini, na pasta Game.", cam));
            var psi = new ProcessStartInfo(cam) { WorkingDirectory = Pasta, UseShellExecute = true, Arguments = Config.Ler("jogo", "argumentos", "").Trim() };
            Process.Start(psi);
        }
    }

    // FB27Launcher.ini, ao lado do launcher. Só preferências do launcher.
    static class Config
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetPrivateProfileString(string s, string k, string d, StringBuilder r, int n, string f);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool WritePrivateProfileString(string s, string k, string v, string f);
        static string Arquivo { get { return Path.Combine(Jogo.Pasta, "FB27Launcher.ini"); } }
        public static string Ler(string s, string k, string d) { string m; if (memoria.TryGetValue(s + "|" + k, out m)) return m; if (Jogo.Pasta == null) return d; var b = new StringBuilder(512); GetPrivateProfileString(s, k, d, b, 512, Arquivo); return b.ToString(); }
        static readonly Dictionary<string, string> memoria = new Dictionary<string, string>();   // antes de instalar nada é gravado na pasta do jogo
        public static void Gravar(string s, string k, string v) { memoria[s + "|" + k] = v; Descarregar(); }
        public static void Descarregar()
        {
            if (Jogo.Pasta == null || !Jogo.TemMod(Jogo.Pasta)) return;
            try { if (!File.Exists(Arquivo)) File.WriteAllText(Arquivo, "", Encoding.Unicode); } catch (Exception) { return; }
            foreach (var kv in memoria.ToList()) { var p = kv.Key.Split('|'); if (WritePrivateProfileString(p[0], p[1], kv.Value, Arquivo)) memoria.Remove(kv.Key); }
        }
    }

    // Documentos\FIFA 14\fifasetup.ini: linhas "CHAVE = valor", sem seção, gravadas em ordem alfabética (igual ao fifaconfig).
    class FifaSetup
    {
        public readonly SortedDictionary<string, string> V = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public static string Arquivo { get { return Path.Combine(Jogo.Documentos, "fifasetup.ini"); } }

        public static FifaSetup Ler()
        {
            var f = new FifaSetup();
            // padrões do fifasetup_default.ini da EA
            f.V["RESOLUTIONWIDTH"] = "1280"; f.V["RESOLUTIONHEIGHT"] = "720"; f.V["ASPECTRATIO"] = "1.77778";
            f.V["RENDERINGQUALITY"] = "1"; f.V["WAITFORVSYNC"] = "1"; f.V["VOICECHAT"] = "1";
            if (File.Exists(Arquivo))
                foreach (var l in File.ReadAllLines(Arquivo))
                {
                    int i = l.IndexOf('=');
                    if (i > 0) f.V[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
                }
            return f;
        }

        public int Int(string k, int d) { string s; int v; return V.TryGetValue(k, out s) && int.TryParse(s, out v) ? v : d; }
        public void Set(string k, object v) { V[k] = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture); }

        public void Gravar()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Arquivo));
            if (File.Exists(Arquivo)) File.Copy(Arquivo, Arquivo + ".antes-fb27launcher", true);
            File.WriteAllLines(Arquivo, V.Select(kv => kv.Key + " = " + kv.Value).ToArray());
        }

        public static List<Tuple<int, int>> Resolucoes()
        {
            var r = new List<Tuple<int, int>>();
            var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++)
                if (dm.dmBitsPerPel >= 32 && dm.dmPelsWidth >= 800)
                {
                    var t = Tuple.Create(dm.dmPelsWidth, dm.dmPelsHeight);
                    if (!r.Contains(t)) r.Add(t);
                }
            r.Sort((a, b) => a.Item1 != b.Item1 ? a.Item1.CompareTo(b.Item1) : a.Item2.CompareTo(b.Item2));
            return r;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }
    }
}
