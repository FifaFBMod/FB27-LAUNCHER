// As opções das abas Gráficos e Mod, com o arquivo e a chave de verdade de cada uma, e as peças do PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace FB27Launcher
{
    enum Tipo { Lista, Botoes, Chave, Barra }

    class Op
    {
        public string Nome, Ajuda; public Tipo Tipo; public string[] Itens; public int Valor, Padrao; public bool EmTeste, Falta;
        public Action<int> Gravar;   // null = em teste
    }

    class Grupo { public string Nome; public List<Op> Ops = new List<Op>(); }

    static class Pc
    {
        public static readonly string Placa = "?"; public static readonly long Video, Memoria;

        static Pc()
        {
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    foreach (var n in k.GetSubKeyNames().Where(x => x.Length == 4))
                        try
                        {
                            using (var s = k.OpenSubKey(n))
                            {
                                object q = s.GetValue("HardwareInformation.qwMemorySize"), d = s.GetValue("DriverDesc"); long v = q is long ? (long)q : 0;
                                if (d != null && (Placa == "?" || v > Video)) { Placa = d.ToString().Replace("NVIDIA GeForce ", "").Replace("AMD Radeon ", "Radeon ").Replace("(R)", "").Replace("(TM)", ""); Video = v; }
                            }
                        }
                        catch (System.Security.SecurityException) { }
            }
            catch (Exception) { }
            var m = new MEMORYSTATUSEX { dwLength = 64 }; if (GlobalMemoryStatusEx(ref m)) Memoria = (long)m.ullTotalPhys;
        }

        public static string MemoriaTexto { get { return Math.Round(Memoria / 1073741824.0) + " GB"; } }

        /// Máximo nunca é indicado sozinho: o FIFA 14 é um programa de 32 bits e a torcida em 16K usa muita memória dele.
        public static string Indicado { get { double g = Video / 1073741824.0, r = Memoria / 1073741824.0; return g >= 3.5 && r >= 7 ? "Alto" : g >= 1.8 && r >= 5 ? "Médio" : "Leve"; } }

        [StructLayout(LayoutKind.Sequential)] struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, a, b, c, d, e, f; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    }

    class Opcoes
    {
        public readonly List<Grupo> Grupos = new List<Grupo>();
        readonly Dictionary<string, Ini> inis = new Dictionary<string, Ini>(StringComparer.OrdinalIgnoreCase);
        FifaSetup cfg; bool? semBorda;
        public IEnumerable<Op> Todas { get { return Grupos.SelectMany(g => g.Ops); } }

        Ini I(string nome) { Ini i; string p = Jogo.Em(@"plugins\" + nome); if (!inis.TryGetValue(p, out i)) inis[p] = i = new Ini(p); return i; }
        static bool Ha(string nome) { return File.Exists(Jogo.Em(@"plugins\" + nome)); }

        static Op Por(Grupo g, string nome, Tipo t, string[] itens, int valor, int padrao, string ajuda, Action<int> gravar)
        { var o = new Op { Nome = nome, Tipo = t, Itens = itens, Valor = valor, Padrao = padrao, Ajuda = ajuda, Gravar = gravar, EmTeste = gravar == null }; g.Ops.Add(o); return o; }

        static readonly string[] Pre = { "Leve", "Médio", "Alto", "Máximo" };
        static readonly int[][] PreValores = { new[] { 1, 0, 0, 0 }, new[] { 2, 1, 0, 1 }, new[] { 3, 2, 1, 1 }, new[] { 3, 2, 2, 1 } };
        static readonly string[] PreOps = { "Qualidade do jogo", "Antisserrilhado", "Detalhe da torcida", "Movimento da torcida" };
        public static string[] Predefinicoes { get { return Pre; } }

        public void Aplicar(string pre) { var v = PreValores[Array.IndexOf(Pre, pre)]; for (int i = 0; i < 4; i++) { var o = Todas.First(x => x.Nome == PreOps[i]); if (!o.Falta) o.Valor = v[i]; } }

        /// A predefinição igual ao que está marcado, ou null (personalizado).
        public string Atual { get { return Pre.LastOrDefault(p => PreOps.Select((n, i) => { var o = Todas.First(x => x.Nome == n); return o.Falta || o.Valor == PreValores[Array.IndexOf(Pre, p)][i]; }).All(x => x)); } }

        public static Opcoes Graficos()
        {
            var r = new Opcoes(); var c = r.cfg = FifaSetup.Ler();
            var tela = new Grupo { Nome = "Tela" }; var qual = new Grupo { Nome = "Qualidade" }; var img = new Grupo { Nome = "Imagem" };
            r.Grupos.AddRange(new[] { tela, qual, img });
            var lista = FifaSetup.Resolucoes(); var atual = Tuple.Create(c.Int("RESOLUTIONWIDTH", 1280), c.Int("RESOLUTIONHEIGHT", 720));
            if (!lista.Contains(atual)) lista.Add(atual);
            lista = lista.OrderBy(x => x.Item1).ThenBy(x => x.Item2).ToList();
            var nativa = Tuple.Create((int)System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width, (int)System.Windows.Forms.Screen.PrimaryScreen.Bounds.Height);
            Por(tela, "Resolução", Tipo.Lista, lista.Select(x => x.Item1 + " x " + x.Item2).ToArray(), lista.IndexOf(atual), Math.Max(0, lista.IndexOf(nativa)), "Tamanho da imagem. É o que mais pesa na placa de vídeo.",
                v => { c.Set("RESOLUTIONWIDTH", lista[v].Item1); c.Set("RESOLUTIONHEIGHT", lista[v].Item2); c.Set("ASPECTRATIO", Math.Round((double)lista[v].Item1 / lista[v].Item2, 5)); });
            bool sb = Experimental.BorderlessExiste;
            Por(tela, "Modo de tela", Tipo.Botoes, sb ? new[] { "Tela cheia", "Janela", "Sem borda" } : new[] { "Tela cheia", "Janela" }, c.Int("FULLSCREEN", 1) == 1 ? 0 : sb && Experimental.BorderlessLigado ? 2 : 1, sb ? 2 : 0,
                "Sem borda ocupa a tela inteira e deixa trocar de programa sem minimizar o jogo.", v => { c.Set("FULLSCREEN", v == 0 ? 1 : 0); if (sb) r.semBorda = v == 2; });
            int sl = c.Int("SCREEN_SLEEP", 0);
            Por(tela, "Limite de quadros", Tipo.Botoes, new[] { "30 fps", "60 fps", "Sem limite" }, sl == 33 ? 0 : sl == 16 ? 1 : 2, 2, "Limitar deixa o ritmo mais constante e esquenta menos o PC.", v => c.Set("SCREEN_SLEEP", new[] { 33, 16, 0 }[v]));
            Por(tela, "Sincronia vertical", Tipo.Chave, null, c.Int("WAITFORVSYNC", 1) != 0 ? 1 : 0, 0, "Evita o corte horizontal na imagem. Pode atrasar um pouco o comando.", v => c.Set("WAITFORVSYNC", v));

            Por(qual, "Qualidade do jogo", Tipo.Botoes, new[] { "Mínima", "Baixa", "Média", "Alta" }, Math.Max(0, Math.Min(3, c.Int("RENDERINGQUALITY", 1))), 3, "Ajuste geral do FIFA 14.", v => c.Set("RENDERINGQUALITY", v));
            int aa = c.Int("MSAA_LEVEL", 0);
            Por(qual, "Antisserrilhado", Tipo.Botoes, new[] { "Desligado", "2x", "4x" }, aa >= 4 ? 2 : aa >= 2 ? 1 : 0, 2, "Suaviza as bordas de jogadores, linhas e traves.", v => c.Set("MSAA_LEVEL", v * 2));
            const string TC = "FB27Crowd.ini"; bool ht = Ha(TC); int[] pag = { 1024, 2048, 4096 };
            Func<string, int, int> tc = (k, d) => { int x; return ht && int.TryParse(r.I(TC).Ler("FB27Crowd", k, d.ToString()), out x) ? x : d; };
            int pg = tc("AtlasPageSize", 2048);
            Por(qual, "Detalhe da torcida", Tipo.Botoes, new[] { "Normal", "Alto", "Máximo" }, pg >= 4096 ? 2 : pg >= 2048 ? 1 : 0, 1, "Nitidez dos torcedores. Usa mais memória.", v => r.I(TC).Por("FB27Crowd", "AtlasPageSize", pag[v].ToString())).Falta = !ht;
            Por(qual, "Movimento da torcida", Tipo.Botoes, new[] { "Original", "Suave" }, tc("Interpolate60Fps", 1) != 0 ? 1 : 0, 1, "Suave dobra os quadros da animação dos torcedores.",
                v => { r.I(TC).Por("FB27Crowd", "Interpolate60Fps", v.ToString()); r.I(TC).Por("FB27Crowd", "Unlock30HzAnim", v.ToString()); }).Falta = !ht;
            Por(qual, "Vulkan", Tipo.Chave, null, 0, 0, "Troca o motor de vídeo e pode ajudar em algumas placas. Só entra depois de testado no FB27.", null);

            Por(img, "Nitidez", Tipo.Barra, null, 20, 20, "Realça o contorno da imagem. Depende de liberar o filtro nos estádios originais.", null);
            Por(img, "Cor", Tipo.Barra, null, 55, 55, "Deixa as cores mais fortes ou mais apagadas. Depende de liberar o filtro nos estádios originais.", null);
            Por(img, "Brilho das luzes", Tipo.Barra, null, 0, 0, "Halo em volta dos refletores. Depende de liberar o filtro nos estádios originais.", null);
            Por(img, "Listras do gramado", Tipo.Barra, null, 60, 60, "Contraste do corte da grama. Depende de liberar o filtro nos estádios originais.", null);
            return r;
        }

        public static Opcoes Mod()
        {
            var r = new Opcoes(); r.cfg = FifaSetup.Ler();
            var part = new Grupo { Nome = "Partida" }; var tr = new Grupo { Nome = "Transmissão" }; r.Grupos.Add(part); r.Grupos.Add(tr);
            Action<Grupo, string, string, string> liga = (g, nome, chave, ajuda) =>
            {
                var o = Experimental.Opcoes.First(x => x.Texto == chave);
                Por(g, nome, Tipo.Chave, null, o.Existe && o.Ligada ? 1 : 0, o.Padrao ? 1 : 0, ajuda, v => r.I(Path.GetFileName(o.Arquivo)).Por(o.Secao, o.Chave, v.ToString())).Falta = !o.Existe;
            };
            liga(part, "VAR", "var", "Revisão de lances durante a partida."); liga(part, "Cenas do VAR", "var_cenas", "Mostra o árbitro e a revisão. Precisa do VAR ligado.");
            liga(part, "Torcida FB27", "torcida", "Torcida nova nos estádios."); liga(part, "Placas FB27", "placas", "Placas de cada competição e dos patrocinadores."); liga(part, "Técnicos", "tecnicos", "Técnicos do FB27 no banco.");
            liga(tr, "Narração", "narracao", "Narração do FB27.");
            const string NA = "FB27Commentary.ini"; bool hn = Ha(NA); var pastas = new List<string>(); var nomes = new List<string>();
            if (hn) for (int i = 1; i <= 32; i++)
                {
                    string p = r.I(NA).Ler("Package" + i, "Folder", null); if (string.IsNullOrEmpty(p)) continue;
                    if (!Directory.Exists(Jogo.Em(@"mods\FB27_AUDIO\audiodata\speechdata\" + p))) continue;
                    pastas.Add(p); nomes.Add(r.I(NA).Ler("Package" + i, "Label", p));
                }
            int na = hn ? pastas.IndexOf(r.I(NA).Ler("Commentary", "DefaultFolder", "")) : -1;
            Por(tr, "Narrador padrão", Tipo.Lista, nomes.ToArray(), na, Math.Max(0, pastas.IndexOf("por_br_2")), "Vale quando a competição não tem narrador próprio.", v => { if (v >= 0) r.I(NA).Por("Commentary", "DefaultFolder", pastas[v]); }).Falta = pastas.Count == 0;
            const string CA = "FB27 STADIUM CAMERA.ini"; bool hc = Ha(CA); var perfis = new List<string> { "Globo" }; int n = 0;
            if (hc) int.TryParse(r.I(CA).Ler("General", "CustomCount", "0"), out n);
            for (int i = 0; i < Math.Min(16, n); i++) { string p = r.I(CA).Ler("Profile." + i, "Name", ""); if (p != "") perfis.Add(p); }
            string ap = hc ? r.I(CA).Ler("General", "ActiveProfile", "Globo") : "Globo"; if (!perfis.Contains(ap)) perfis.Insert(0, ap);
            Por(tr, "Câmera", Tipo.Lista, perfis.ToArray(), perfis.IndexOf(ap), perfis.IndexOf("Globo"), "Perfil da câmera de estádio.", v => r.I(CA).Por("General", "ActiveProfile", perfis[v])).Falta = !hc;
            Por(tr, "Botões na tela", Tipo.Lista, new[] { "Controle Xbox", "Outro controle" }, r.cfg.Int("CONTROLLER_DEFAULT", 0) == 1 ? 1 : 0, 0, "Desenho dos botões mostrado nos menus.", v => r.cfg.Set("CONTROLLER_DEFAULT", v));
            return r;
        }

        public void Padroes() { foreach (var o in Todas) if (!o.Falta && !o.EmTeste) o.Valor = o.Padrao; }

        public void Salvar()
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.T("Feche o FIFA 14 para salvar"));
            // relê os arquivos agora: a outra aba (ou o jogo) pode ter mudado outras chaves
            foreach (var kv in FifaSetup.Ler().V) cfg.V[kv.Key] = kv.Value;
            inis.Clear();
            foreach (var o in Todas) if (!o.EmTeste && !o.Falta && o.Valor >= 0) o.Gravar(o.Valor);
            cfg.Gravar();
            foreach (var i in inis.Values) i.Gravar();
            if (semBorda.HasValue) Experimental.GravarBorderless(semBorda.Value);
        }
    }
}
