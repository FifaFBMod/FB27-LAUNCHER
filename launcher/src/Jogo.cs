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
            return false;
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

        public static void Jogar()
        {
            // Abre o jogo que o jogador já tem (como a Origin faz): o fifa14.exe da pasta Game.
            // Quem usa outro executável escolhe em FB27Launcher.ini: [jogo] executavel= (relativo à pasta Game ou absoluto)
            // e argumentos=. Vazio ou sem o .ini: fifa14.exe. Também vale o antigo [Launcher] Executavel=.
            string exe = Config.Ler("jogo", "executavel", "").Trim().Trim('"');
            if (exe == "") exe = Config.Ler("Launcher", "Executavel", "").Trim().Trim('"');
            if (exe == "") exe = "fifa14.exe";
            string cam = Path.IsPathRooted(exe) ? exe : Em(exe);
            if (!File.Exists(cam)) throw new FileNotFoundException(Textos.Tx("exe_ausente") + "\n" + cam + "\n\n" + Textos.Tx("exe_ini"));
            var psi = new ProcessStartInfo(cam) { WorkingDirectory = Pasta, UseShellExecute = true, Arguments = Config.Ler("jogo", "argumentos", "").Trim() };
            Process.Start(psi);
        }
    }

    // FB27Launcher.ini, ao lado do launcher. Só preferências do launcher.
    static class Config
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetPrivateProfileString(string s, string k, string d, StringBuilder r, int n, string f);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool WritePrivateProfileString(string s, string k, string v, string f);
        static string Arquivo { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FB27Launcher.ini"); } }
        public static string Ler(string s, string k, string d) { var b = new StringBuilder(512); GetPrivateProfileString(s, k, d, b, 512, Arquivo); return b.ToString(); }
        public static void Gravar(string s, string k, string v) { WritePrivateProfileString(s, k, v, Arquivo); }

        // .ini dos plugins (formato [secao] chave=valor)
        public static string LerIni(string arq, string s, string k, string d) { var b = new StringBuilder(512); GetPrivateProfileString(s, k, d, b, 512, arq); return b.ToString(); }
        public static bool GravarIni(string arq, string s, string k, string v) { return WritePrivateProfileString(s, k, v, arq); }
    }

    // Documentos\FIFA 14\fifasetup.ini: linhas "CHAVE = valor", sem seção, gravadas em ordem alfabética (igual ao fifaconfig).
    class FifaSetup
    {
        public readonly SortedDictionary<string, string> V = new SortedDictionary<string, string>(StringComparer.Ordinal);
        public static string Arquivo { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "FIFA 14", "fifasetup.ini"); } }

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
