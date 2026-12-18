// Motor do instalador: conferências, instalação, atualização, cancelamento e desinstalação.
// Tudo o que muda no jogo entra no RECIBO (mods\FB27_BACKUP\recibo.json) como uma lista de ações em ordem.
// Desfazer = percorrer as ações de trás para frente. O mesmo código serve para Cancelar e para Desinstalar.
// Nunca baixa nada, nunca mexe fora da pasta Game escolhida (só lê Documentos\FIFA 14 para avisar dos saves).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace FB27Instalador
{
    public enum Nivel { Ok, Info, Aviso, Erro }

    public class Checagem
    {
        public int Numero; public Nivel Nivel; public string Texto;
        public override string ToString() { return string.Format("{0,2} {1,-5} {2}", Numero, Nivel, Texto); }
    }

    public class Acao
    {
        public string tipo;     // quarentena | exe | arquivo | mesclado | migrado | juncao | atalho (caminho absoluto)
        public string caminho;  // relativo à pasta Game
        public string backup;   // relativo à pasta Game (ou null)
        public string sha;      // sha instalado (arquivo) ou sha original (exe)
        public string lote;     // carimbo da instalação/atualização que fez a ação
    }

    public class Recibo
    {
        public int formato = 1;
        public string status;   // em-andamento | instalado | desinstalado
        public string versao;
        public string instalado_em;
        public string atualizado_em;
        public List<Acao> acoes = new List<Acao>();
        public List<string> pulados = new List<string>();
    }

    public class Juncao { public string Destino; public string Fonte; public bool Criar; public int Profundidade; }

    public class Motor
    {
        public const string ShaOriginal = "034991BCE371BB2D4E802184DC43E423B0FD7B6D06BF0E41EF12CA0DBC623916";
        public const string ShaLaa = "B0B1214FF788D5035E0274C1DD4B44DAADCFDB768B60AF9705AC6120B5D13FEF";
        const int OffsetPeLfanew = 0x130, OffsetCaracteristicas = 0x146;
        static readonly string[] Processos = { "fifa14", "Launch", "fifaconfig", "FB27Launcher" };
        public const string PastaBackup = "mods/FB27_BACKUP";
        public const string ArqRecibo = "mods/FB27_BACKUP/recibo.json";
        public const string ArqVersao = "mods/FB27_VERSAO.json";
        public const string ArqIniLauncher = "FB27Launcher.ini";
        const string IniLauncherPadrao =
            "; FB27Launcher.ini - preferencias do launcher do FB27\r\n" +
            ";\r\n" +
            "; [jogo] escolhe o arquivo que o botao Jogar abre.\r\n" +
            ";   executavel = caminho relativo a esta pasta (Game) ou absoluto. Vazio = fifa14.exe.\r\n" +
            ";   argumentos = parametros passados ao executavel (opcional).\r\n" +
            "; Para usar, tire o ';' do comeco da linha. Exemplo:\r\n" +
            ";   executavel=fifa14.exe\r\n" +
            ";\r\n" +
            "; O instalador do FB27 cria este arquivo so se ele nao existir e o remove ao desinstalar.\r\n" +
            "\r\n" +
            "[jogo]\r\n" +
            ";executavel=\r\n" +
            ";argumentos=\r\n";

        public readonly string Game, PacoteRaiz;
        public ManifestoPacote Manifesto;
        public Recibo ReciboAtual;           // o do jogo antes de começar (null = nunca instalado)
        public Action<string> Log = s => { };
        public Action<int, int> Progresso = (a, b) => { };
        public Action<string> Etapa = s => { };

        public Motor(string game, string pacoteRaiz)
        {
            Game = Path.GetFullPath(game).TrimEnd('\\');
            PacoteRaiz = pacoteRaiz == null ? null : Path.GetFullPath(pacoteRaiz).TrimEnd('\\');
            ReciboAtual = LerRecibo(Game);
        }

        string G(string rel) { return Caminhos.Dentro(Game, rel); }
        string P(string rel) { return Caminhos.Dentro(Path.Combine(PacoteRaiz, "pacote"), rel); }

        // ───────────────────────── achar o jogo ─────────────────────────

        /// Aceita a pasta "FIFA 14" ou a própria "Game". Devolve a pasta Game ou null.
        public static string NormalizarPastaDoJogo(string pasta)
        {
            if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta)) return null;
            if (File.Exists(Path.Combine(pasta, "fifa14.exe"))) return Path.GetFullPath(pasta).TrimEnd('\\');
            string g = Path.Combine(pasta, "Game");
            if (File.Exists(Path.Combine(g, "fifa14.exe"))) return Path.GetFullPath(g).TrimEnd('\\');
            return null;
        }

        public static List<string> ProcurarJogo()
        {
            var cand = new List<string>();
            foreach (var chave in new[] { @"SOFTWARE\WOW6432Node\EA Sports\FIFA 14", @"SOFTWARE\EA Sports\FIFA 14" })
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(chave))
                    if (k != null) cand.Add(k.GetValue("Install Dir") as string);
            foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
                foreach (var sub in new[] { @"Program Files (x86)\Origin Games\FIFA 14", @"Program Files (x86)\EA Sports\FIFA 14",
                                            @"Program Files\Origin Games\FIFA 14", @"Origin Games\FIFA 14", @"Games\FIFA 14", "FIFA 14" })
                    cand.Add(Path.Combine(d.RootDirectory.FullName, sub));
            return cand.Select(NormalizarPastaDoJogo).Where(x => x != null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // ───────────────────────── recibo ─────────────────────────

        public static Recibo LerRecibo(string game)
        {
            string f = Path.Combine(game, ArqRecibo.Replace('/', '\\'));
            if (!File.Exists(f)) return null;
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Recibo>(File.ReadAllText(f, Encoding.UTF8));
        }

        void GravarRecibo(Recibo r)
        {
            string f = G(ArqRecibo), tmp = f + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllText(tmp, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(r), new UTF8Encoding(false));
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
        }

        // ───────────────────────── junções (mod.ini) ─────────────────────────

        /// Lê as junções dos mod.ini do pacote, como o "Instalar pastas do mod.ps1".
        public List<Juncao> Juncoes()
        {
            var r = new List<Juncao>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var ini in Manifesto.arquivos.Where(a => System.Text.RegularExpressions.Regex.IsMatch(Caminhos.Normal(a.caminho), "^mods/[^/]+/mod\\.ini$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
            {
                string pacoteRel = Path.GetDirectoryName(Caminhos.Normal(ini.caminho).Replace('/', '\\')).Replace('\\', '/');
                var cfg = LerIni(P(ini.caminho));
                Dictionary<string, string> m;
                if (!cfg.TryGetValue("Mounts", out m)) continue;
                int n = int.Parse(m.ContainsKey("Count") ? m["Count"] : "0");
                if (n < 0 || n > 50) throw new InvalidDataException("Count invalido: " + ini.caminho);
                for (int i = 1; i <= n; i++)
                {
                    string dest = Caminhos.Normal(m["Game" + i]), src = Caminhos.Normal(m["Source" + i]);
                    Caminhos.Conferir(dest);
                    string fonte = src == "." ? pacoteRel : pacoteRel + "/" + src;
                    if (src != ".") Caminhos.Conferir(fonte);
                    if (!vistos.Add(dest)) throw new InvalidDataException("juncao duplicada: " + dest);
                    string criar;
                    r.Add(new Juncao { Destino = dest, Fonte = fonte, Criar = m.TryGetValue("Create" + i, out criar) && criar == "1", Profundidade = dest.Split('/').Length });
                }
            }
            return r.OrderBy(j => j.Profundidade).ThenBy(j => j.Destino, StringComparer.OrdinalIgnoreCase).ToList();
        }

        static Dictionary<string, Dictionary<string, string>> LerIni(string arq)
        {
            var r = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> sec = null;
            foreach (var l0 in File.ReadAllLines(arq))
            {
                string l = l0.Trim();
                if (l.Length == 0 || l[0] == ';' || l[0] == '#') continue;
                if (l.StartsWith("[") && l.EndsWith("]")) { sec = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); r[l.Substring(1, l.Length - 2)] = sec; continue; }
                int eq = l.IndexOf('=');
                if (eq > 0 && sec != null) sec[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
            }
            return r;
        }

        // ───────────────────────── conferências ─────────────────────────

        /// Jogo, launcher ou fifaconfig abertos A PARTIR desta instalação (a pasta "FIFA 14" que contém a Game).
        /// Processo de outra pasta não bloqueia; processo cujo caminho não dá para ler bloqueia (por segurança).
        public static string ProcessoAberto(string game)
        {
            string raiz = (Path.GetDirectoryName(Path.GetFullPath(game).TrimEnd('\\')) ?? game).TrimEnd('\\') + "\\";
            foreach (var n in Processos)
                foreach (var p in Process.GetProcessesByName(n))
                {
                    string exe = Nativo.CaminhoDoProcesso(p.Id);
                    if (exe == null || exe.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) return n;
                }
            return null;
        }

        public string ProcessoAberto() { return ProcessoAberto(Game); }

        public bool EhAtualizacao { get { return ReciboAtual != null && ReciboAtual.status == "instalado"; } }

        public List<Checagem> Conferir()
        {
            var r = new List<Checagem>();
            Action<int, Nivel, string> add = (n, nv, t) => r.Add(new Checagem { Numero = n, Nivel = nv, Texto = t });

            add(1, Environment.Is64BitOperatingSystem ? Nivel.Ok : Nivel.Erro, Environment.Is64BitOperatingSystem ? "Windows 64 bits" : "o FB27 precisa de Windows 64 bits");

            string exe = Path.Combine(Game, "fifa14.exe");
            if (!File.Exists(exe)) { add(2, Nivel.Erro, "fifa14.exe não encontrado em " + Game); return r; }
            add(2, Nivel.Ok, "pasta do jogo: " + Game);

            string sha = Hash.Arquivo(exe);
            if (sha == ShaOriginal) add(3, Nivel.Ok, "fifa14.exe original (o instalador liga o LAA)");
            else if (sha == ShaLaa) add(3, Nivel.Ok, "fifa14.exe já com LAA");
            else add(3, Nivel.Erro, "este fifa14.exe não é o que o FB27 conhece (edição diferente). Nada foi alterado.");

            string aberto = ProcessoAberto();
            add(4, aberto == null ? Nivel.Ok : Nivel.Erro, aberto == null ? "jogo e launcher fechados" : "feche o " + aberto + " antes de continuar");

            string fs = Nativo.NomeDoSistemaDeArquivos(Game);
            add(5, fs == "NTFS" ? Nivel.Ok : Nivel.Erro, fs == "NTFS" ? "disco NTFS" : "o disco do jogo é " + fs + "; o FB27 precisa de NTFS (junções)");

            long precisa = Manifesto.arquivos.Where(a => !a.marcador).Sum(a => a.bytes) + Manifesto.extrair.Sum(x => x.bytes) + Manifesto.remontar.Sum(x => x.bytes) + (64L << 20) + (2L << 30);
            if (EhAtualizacao) precisa = Manifesto.arquivos.Where(a => !a.marcador && MudouNoJogo(a)).Sum(a => a.bytes) * 2 + (2L << 30);
            long livre = Nativo.EspacoLivre(Game);
            add(6, livre >= precisa ? Nivel.Ok : Nivel.Erro, livre >= precisa
                ? string.Format("espaço livre: {0:N1} GB (precisa de {1:N1} GB)", livre / 1073741824.0, precisa / 1073741824.0)
                : string.Format("faltam {0:N1} GB no disco do jogo", (precisa - livre) / 1073741824.0));

            var pulados = Pulados();
            if (pulados.Count == 0) add(7, Nivel.Ok, "arquivos .big conferidos");
            else foreach (var a in pulados) add(7, Nivel.Aviso, a.requer.caminho + " é diferente do esperado: " + a.caminho + " não será trocado");

            int faltam = 0;
            var noPacote = new HashSet<string>(Manifesto.arquivos.Select(a => Caminhos.Normal(a.caminho)), StringComparer.OrdinalIgnoreCase);
            foreach (var lista in Manifesto.exigidos)
                if (!lista.Any(c => File.Exists(G(c)) || noPacote.Contains(Caminhos.Normal(c))))
                { faltam++; add(8, Nivel.Erro, "falta o arquivo original do jogo: " + lista[0]); }
            if (faltam == 0) add(8, Nivel.Ok, "arquivos originais do jogo presentes");

            var juncoes = Juncoes();
            foreach (var a in Manifesto.arquivos)
                foreach (var j in juncoes)
                    if (Caminhos.Normal(a.caminho).StartsWith(j.Destino + "/", StringComparison.OrdinalIgnoreCase))
                        add(9, Nivel.Erro, "pacote com defeito: " + a.caminho + " está dentro da junção " + j.Destino);
            int estranhas = 0, migrar = 0;
            foreach (var j in juncoes)
            {
                string d = G(j.Destino), alvo = Nativo.AlvoJuncao(d);
                if (alvo != null)
                {
                    if (!alvo.Equals(G(j.Fonte), StringComparison.OrdinalIgnoreCase)) { estranhas++; add(9, Nivel.Erro, j.Destino + " é uma junção de outro mod (aponta para " + alvo + ")"); }
                }
                else if (File.Exists(d)) { estranhas++; add(9, Nivel.Erro, j.Destino + " é um arquivo; esperava uma pasta"); }
                else if (Directory.Exists(d)) migrar++;
            }
            if (estranhas == 0) add(9, Nivel.Ok, migrar == 0 ? "pastas do jogo prontas" : migrar + " pasta(s) do jogo vão para o backup e os originais passam para o mod");

            if (ReciboAtual != null && ReciboAtual.status == "em-andamento")
                add(10, Nivel.Erro, "uma instalação anterior foi interrompida. Use Desinstalar para desfazê-la primeiro.");
            else if (EhAtualizacao) add(10, Nivel.Info, "FB27 " + ReciboAtual.versao + " instalado: será atualizado para " + Manifesto.versao);
            else add(10, Nivel.Ok, "instalação nova");
            int q = Manifesto.quarentena.Count(c => File.Exists(G(c)) && !noPacote.Contains(Caminhos.Normal(c)));
            if (q > 0) add(10, Nivel.Aviso, q + " plugin(s) antigo(s) vão para o backup (carregariam duas vezes)");

            int ausentes = 0;
            foreach (var a in Manifesto.arquivos.Where(x => !x.marcador))
            {
                var fi = new FileInfo(P(a.caminho));
                if (!fi.Exists || fi.Length != a.bytes) { ausentes++; if (ausentes <= 5) add(11, Nivel.Erro, "pacote incompleto: " + a.caminho); }
            }
            if (ausentes == 0) add(11, Nivel.Ok, string.Format("pacote {0}: {1:N0} arquivos ({2:N1} GB), {3:N0} servidos pelos pacotes .fbig", Manifesto.versao,
                Manifesto.arquivos.Count(a => !a.marcador), Manifesto.arquivos.Where(a => !a.marcador).Sum(a => a.bytes) / 1073741824.0, Manifesto.arquivos.Count(a => a.marcador)));
            else if (ausentes > 5) add(11, Nivel.Erro, "… e mais " + (ausentes - 5) + ". Baixe o pacote de novo.");

            string saves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FIFA 14");
            add(12, Nivel.Info, Directory.Exists(saves) ? "saves em " + saves + ": o instalador não mexe neles" : "nenhum save encontrado em Documentos");

            if (Manifesto.extrair.Count > 0)
            {
                int achados = 0, faltam14 = 0;
                foreach (var g in Manifesto.extrair.GroupBy(x => x.big, StringComparer.OrdinalIgnoreCase))
                {
                    Dictionary<string, KeyValuePair<long, long>> idx = null;
                    try { if (File.Exists(G(g.Key))) idx = Big.Indice(G(g.Key)); } catch (Exception) { idx = null; }
                    foreach (var x in g)
                    {
                        KeyValuePair<long, long> e;
                        if (idx != null && idx.TryGetValue(Caminhos.Normal(x.nome), out e) && e.Value == x.bytes) achados++; else faltam14++;
                    }
                }
                add(14, faltam14 == 0 ? Nivel.Ok : Nivel.Aviso, faltam14 == 0 ? achados + " originais dos estádios encontrados nos .big do jogo"
                    : faltam14 + " originais dos estádios não estão nos .big deste jogo (edição diferente): ficam de fora");
            if (Manifesto.remontar.Count > 0)
            {
                int certos = 0;
                foreach (var rmt in Manifesto.remontar)
                {
                    string fb = G(rmt.big), shb = File.Exists(fb) ? Hash.Arquivo(fb) : "";
                    if (shb.Equals(rmt.origem_sha, StringComparison.OrdinalIgnoreCase) || shb.Equals(rmt.sha256, StringComparison.OrdinalIgnoreCase)) certos++;
                    else add(15, Nivel.Aviso, rmt.big + " é diferente do esperado: não será refeito pelo FB27");
                }
                if (certos == Manifesto.remontar.Count) add(15, Nivel.Ok, certos + " arquivos .big do jogo serão refeitos pelo FB27 (o original vai para o backup)");
            }
            }

            try { string t = Path.Combine(Game, "fb27-teste-escrita.tmp"); File.WriteAllText(t, "x"); File.Delete(t); }
            catch (UnauthorizedAccessException) { add(13, Nivel.Erro, "sem permissão de escrita na pasta do jogo: abra o instalador como administrador"); }
            return r;
        }

        /// Arquivos que dependem de um .big que, no jogo do jogador, é diferente do esperado.
        public List<ArqPacote> Pulados()
        {
            var cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var r = new List<ArqPacote>();
            foreach (var a in Manifesto.arquivos.Where(x => x.requer != null))
            {
                string f = G(a.requer.caminho), sha;
                if (!cache.TryGetValue(f, out sha)) cache[f] = sha = File.Exists(f) ? Hash.Arquivo(f) : "";
                if (sha.Equals(a.requer.sha256, StringComparison.OrdinalIgnoreCase)) continue;
                var rm = Manifesto.remontar.FirstOrDefault(x => Caminhos.Normal(x.big).Equals(Caminhos.Normal(a.requer.caminho), StringComparison.OrdinalIgnoreCase));
                if (rm != null && rm.sha256.Equals(a.requer.sha256, StringComparison.OrdinalIgnoreCase) && sha.Equals(rm.origem_sha, StringComparison.OrdinalIgnoreCase)) continue;  // será refeito no passo 2b
                r.Add(a);
            }
            return r;
        }

        bool MudouNoJogo(ArqPacote a)
        {
            var fi = new FileInfo(G(a.caminho));
            if (a.marcador) return !fi.Exists || fi.Length != a.bytes || Nativo.Ocupacao(fi.FullName) != 0;
            return !fi.Exists || fi.Length != a.bytes || !Hash.Arquivo(fi.FullName).Equals(a.sha256, StringComparison.OrdinalIgnoreCase);
        }

        // ───────────────────────── instalar / atualizar ─────────────────────────

        public class Opcoes { public bool Atalho; }

        public void Instalar(Opcoes op, CancellationToken cancelar)
        {
            if (ProcessoAberto() != null) throw new InvalidOperationException("feche o " + ProcessoAberto() + " antes de instalar");
            if (ReciboAtual != null && ReciboAtual.status == "em-andamento") throw new InvalidOperationException("instalação anterior interrompida: desinstale primeiro");
            string lote = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string bk = PastaBackup + "/" + lote;
            var rec = EhAtualizacao ? ReciboAtual : new Recibo { instalado_em = lote };
            string statusAntes = rec.status;
            rec.status = "em-andamento";
            GravarRecibo(rec);
            Func<Acao, Acao> reg = a => { a.lote = lote; rec.acoes.Add(a); return a; };
            var nossos = new Dictionary<string, Acao>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in rec.acoes.Where(x => x.tipo == "arquivo")) nossos[Caminhos.Normal(a.caminho)] = a;
            var anteriores = new HashSet<string>(nossos.Keys, StringComparer.OrdinalIgnoreCase);
            try
            {
                // 1. quarentena
                foreach (var q in Manifesto.quarentena)
                {
                    string f = G(q);
                    if (!File.Exists(f) || nossos.ContainsKey(Caminhos.Normal(q))) continue;
                    string b = bk + "/quarentena/" + Caminhos.Normal(q);
                    Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
                    File.Move(f, G(b));
                    reg(new Acao { tipo = "quarentena", caminho = Caminhos.Normal(q), backup = b });
                    Log("quarentena: " + q);
                }

                // 2. exe
                var exe = AplicarLaa();
                if (exe != null) reg(exe);

                // 3b. originais da EA que o mod precisa soltos: copiados do .big do próprio jogador (plano, seção 5, passo 7)
                foreach (var g in Manifesto.extrair.GroupBy(x => x.big, StringComparer.OrdinalIgnoreCase))
                {
                    string arqBig = G(g.Key);
                    Dictionary<string, KeyValuePair<long, long>> idx = null;
                    try { if (File.Exists(arqBig)) idx = Big.Indice(arqBig); } catch (Exception e) { Log("AVISO " + g.Key + " ilegivel: " + e.Message); }
                    int feitos = 0;
                    foreach (var x in g)
                    {
                        cancelar.ThrowIfCancellationRequested();
                        string rel = Caminhos.Normal(x.caminho);
                        KeyValuePair<long, long> e;
                        Acao nosso;
                        if (nossos.TryGetValue(rel, out nosso) && File.Exists(G(rel)) && Hash.Arquivo(G(rel)).Equals(x.sha256, StringComparison.OrdinalIgnoreCase)) continue;
                        if (idx == null || !idx.TryGetValue(Caminhos.Normal(x.nome), out e) || e.Value != x.bytes)
                        { rec.pulados.Add(rel); Log("AVISO original ausente em " + g.Key + ": " + x.nome); continue; }
                        string tmp = G(rel) + ".fb27big";
                        Big.Copiar(arqBig, e.Key, e.Value, tmp);
                        if (!Hash.Arquivo(tmp).Equals(x.sha256, StringComparison.OrdinalIgnoreCase))
                        { File.Delete(tmp); ApagarPaisVazios(tmp); rec.pulados.Add(rel); Log("AVISO original diferente em " + g.Key + ": " + x.nome); continue; }
                        try { CopiarComBackup(tmp, rel, x.sha256, x.bytes, bk, reg, nossos); }
                        finally { if (File.Exists(tmp)) File.Delete(tmp); }
                        feitos++;
                    }
                    Log("originais copiados de " + g.Key + ": " + feitos);
                }

                // 2b. .big refeitos pelo mod: entradas do .big da Origin do jogador + pedaços do pacote; o original vai para o backup
                int nb = 0, totb = Manifesto.remontar.Count;
                if (totb > 0) Log("Refazendo " + totb + " arquivos .big do jogo. Esta etapa leva alguns minutos.");
                foreach (var r in Manifesto.remontar)
                {
                    cancelar.ThrowIfCancellationRequested();
                    nb++;
                    string rel = Caminhos.Normal(r.big), dest = G(rel);
                    string qual = rel + " (" + nb + " de " + totb + ")";
                    Etapa("conferindo " + qual + "…"); Log("conferindo " + qual + "…");
                    string atual = File.Exists(dest) ? Hash.Arquivo(dest) : "";
                    if (atual.Equals(r.sha256, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!atual.Equals(r.origem_sha, StringComparison.OrdinalIgnoreCase)) { Log("AVISO " + rel + " diferente do esperado: não refeito"); continue; }
                    Etapa("montando " + qual + "…"); Log("montando " + qual + "…");
                    string plano = P(r.plano);
                    if (!Hash.Arquivo(plano).Equals(r.plano_sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("plano do .big adulterado: " + r.plano);
                    var pl = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<PlanoBig>(File.ReadAllText(plano, Encoding.UTF8));
                    var idx = Big.Indice(dest);
                    string tmp = dest + ".fb27novo";
                    using (var o = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    using (var src = new FileStream(dest, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                    {
                        using (var h = File.OpenRead(P(pl.cabecalho))) h.CopyTo(o);
                        var buf = new byte[1 << 20];
                        foreach (var pt in pl.partes)
                        {
                            long off = Convert.ToInt64(pt[0]), tam = Convert.ToInt64(pt[1]);
                            string tipo = (string)pt[2], nome = (string)pt[3];
                            if (o.Position < off) o.Write(new byte[off - o.Position], 0, (int)(off - o.Position));
                            Stream s;
                            if (tipo == "o") { KeyValuePair<long, long> e; if (!idx.TryGetValue(Caminhos.Normal(nome), out e) || e.Value != tam) throw new InvalidDataException("entrada ausente em " + rel + ": " + nome); src.Position = e.Key; s = src; }
                            else s = File.OpenRead(P(nome));
                            try { long falta = tam; while (falta > 0) { int n = s.Read(buf, 0, (int)Math.Min(buf.Length, falta)); if (n <= 0) throw new EndOfStreamException(nome); o.Write(buf, 0, n); falta -= n; } }
                            finally { if (s != src) s.Dispose(); }
                        }
                        if (o.Position < r.bytes) o.SetLength(r.bytes);
                    }
                    if (!Hash.Arquivo(tmp).Equals(r.sha256, StringComparison.OrdinalIgnoreCase)) { File.Delete(tmp); throw new InvalidDataException("o .big refeito não confere: " + rel); }
                    string b = bk + "/arquivos/" + rel;
                    Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
                    File.SetAttributes(dest, FileAttributes.Normal);
                    File.Move(dest, G(b));
                    File.Move(tmp, dest);
                    nossos[rel] = reg(new Acao { tipo = "arquivo", caminho = rel, sha = r.sha256.ToUpperInvariant(), backup = b });
                    GravarRecibo(rec);
                    Log("refeito: " + rel);
                }

                // 3. arquivos
                var pulados = new HashSet<ArqPacote>(Pulados());
                rec.pulados = pulados.Select(a => Caminhos.Normal(a.caminho)).ToList();
                int i = 0, total = Manifesto.arquivos.Count;
                foreach (var a in Manifesto.arquivos)
                {
                    cancelar.ThrowIfCancellationRequested();
                    Progresso(++i, total);
                    if (pulados.Contains(a)) continue;
                    string rel = Caminhos.Normal(a.caminho), dest = G(rel);
                    Acao nosso;
                    bool ehNosso = nossos.TryGetValue(rel, out nosso);
                    if (a.marcador)
                    {
                        if (ehNosso && !MudouNoJogo(a)) continue;   // marcador nosso já certo
                        CriarMarcadorComBackup(rel, a.bytes, a.sha256, bk, reg, nossos);
                        if (i % 500 == 0) GravarRecibo(rec);
                        continue;
                    }
                    if (File.Exists(dest))
                    {
                        string atual = Hash.Arquivo(dest);
                        if (ehNosso && atual.Equals(a.sha256, StringComparison.OrdinalIgnoreCase)) continue;  // igual: nada a fazer
                        if (ehNosso && a.config && !atual.Equals(nosso.sha, StringComparison.OrdinalIgnoreCase))
                        {
                            // configuração que o jogador mudou: fica a dele, a nova vai ao lado
                            string padrao = rel + ".padrao-" + Manifesto.versao;
                            CopiarComBackup(P(rel), padrao, a.sha256, a.bytes, bk, reg, nossos);
                            Log("mantida a configuração do jogador: " + rel);
                            continue;
                        }
                    }
                    CopiarComBackup(P(rel), rel, a.sha256, a.bytes, bk, reg, nossos);
                    if (i % 500 == 0) GravarRecibo(rec);
                }

                // 4. junções
                foreach (var j in Juncoes())
                {
                    cancelar.ThrowIfCancellationRequested();
                    string d = G(j.Destino), f = G(j.Fonte), alvo = Nativo.AlvoJuncao(d);
                    if (!Directory.Exists(f))
                    {
                        if (!j.Criar) throw new InvalidDataException("fonte da junção ausente: " + j.Fonte);
                        Directory.CreateDirectory(f);
                    }
                    if (alvo != null)
                    {
                        if (alvo.Equals(f, StringComparison.OrdinalIgnoreCase)) continue;
                        throw new InvalidOperationException(j.Destino + " é junção de outro mod");
                    }
                    if (Directory.Exists(d)) Migrar(j, bk, reg);
                    Directory.CreateDirectory(Path.GetDirectoryName(d));
                    Nativo.CriarJuncao(d, f);
                    reg(new Acao { tipo = "juncao", caminho = j.Destino, backup = j.Fonte });
                    Log("junção: " + j.Destino + " -> " + j.Fonte);
                }

                // 5. versão
                string ver = new JavaScriptSerializer().Serialize(new Dictionary<string, object> {
                    { "nome", Manifesto.nome }, { "versao", Manifesto.versao }, { "instalado_em", lote } });
                string vtmp = G(ArqVersao) + ".novo";
                File.WriteAllText(vtmp, ver, new UTF8Encoding(false));
                CopiarComBackup(vtmp, ArqVersao, Hash.Arquivo(vtmp), new FileInfo(vtmp).Length, bk, reg, nossos);
                File.Delete(vtmp);

                // 5b. FB27Launcher.ini comentado: só se não existir (nunca sobrescreve o do jogador); entra no recibo e sai no desinstalar
                if (File.Exists(G("FB27Launcher.exe")) && !File.Exists(G(ArqIniLauncher)))
                {
                    File.WriteAllText(G(ArqIniLauncher), IniLauncherPadrao, Encoding.Unicode);
                    reg(new Acao { tipo = "arquivo", caminho = ArqIniLauncher, sha = Hash.Arquivo(G(ArqIniLauncher)) });
                    Log("criado: " + ArqIniLauncher);
                }
            }
            catch (Exception)
            {
                Log("desfazendo o que esta instalação mudou…");
                DesfazerLote(rec, lote);
                rec.status = statusAntes;
                if (rec.acoes.Count == 0 && statusAntes == null) { try { File.Delete(G(ArqRecibo)); } catch { } }
                else GravarRecibo(rec);
                throw;
            }

            // 6. atualização: o que saiu do pacote volta ao estado de antes (sem cancelar a partir daqui)
            var agora = new HashSet<string>(Manifesto.arquivos.Select(a => Caminhos.Normal(a.caminho)), StringComparer.OrdinalIgnoreCase);
            foreach (var x in Manifesto.extrair) agora.Add(Caminhos.Normal(x.caminho));
            foreach (var x in Manifesto.remontar) agora.Add(Caminhos.Normal(x.big));
            agora.Add(ArqVersao);
            agora.Add(ArqIniLauncher);
            foreach (var rel in anteriores.Where(c => !agora.Contains(c) && !c.Contains(".padrao-")).ToList())
            {
                foreach (var a in rec.acoes.Where(x => x.tipo == "arquivo" && Caminhos.Normal(x.caminho).Equals(rel, StringComparison.OrdinalIgnoreCase)).Reverse().ToList())
                {
                    Desfazer(a, bk + "-sobras");
                    rec.acoes.Remove(a);
                }
                Log("saiu do pacote: " + rel);
            }
            Compactar(rec);
            rec.versao = Manifesto.versao;
            rec.atualizado_em = lote;
            rec.status = "instalado";
            GravarRecibo(rec);

            if (op != null && op.Atalho) { CriarAtalhos(rec, lote, bk); GravarRecibo(rec); }
        }

        /// Copia do pacote para o jogo. Se já houver arquivo, ele vai antes para o backup (do jogador ou nosso de versão anterior).
        void CopiarComBackup(string origem, string rel, string sha, long bytes, string bk, Func<Acao, Acao> reg, Dictionary<string, Acao> nossos)
        {
            string dest = G(rel), b = null;
            if (File.Exists(dest))
            {
                b = bk + "/arquivos/" + rel;
                Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
                File.SetAttributes(dest, FileAttributes.Normal);
                File.Move(dest, G(b));
            }
            try { Hash.CopiarConferindo(origem, dest, sha, bytes); }
            catch { if (b != null && !File.Exists(dest)) File.Move(G(b), dest); throw; }
            nossos[rel] = reg(new Acao { tipo = "arquivo", caminho = rel, sha = sha.ToUpperInvariant(), backup = b });
        }

        /// Marcador esparso no lugar do arquivo (o conteúdo vem do .fbig). Arquivo que já existe vai antes para o backup.
        void CriarMarcadorComBackup(string rel, long bytes, string sha, string bk, Func<Acao, Acao> reg, Dictionary<string, Acao> nossos)
        {
            string dest = G(rel), b = null;
            if (File.Exists(dest))
            {
                b = bk + "/arquivos/" + rel;
                Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
                File.SetAttributes(dest, FileAttributes.Normal);
                File.Move(dest, G(b));
            }
            try { Nativo.CriarMarcador(dest, bytes); }
            catch { if (File.Exists(dest)) File.Delete(dest); if (b != null) File.Move(G(b), dest); throw; }
            nossos[rel] = reg(new Acao { tipo = "arquivo", caminho = rel, sha = sha.ToUpperInvariant(), backup = b });
        }

        /// Pasta real do jogo no lugar de uma junção: os originais passam para a fonte do mod (sem trocar os do mod) e a pasta vai para o backup.
        void Migrar(Juncao j, string bk, Func<Acao, Acao> reg)
        {
            var todas = Juncoes();
            string d = G(j.Destino);
            foreach (var arq in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            {
                string relJogo = Caminhos.Relativo(Game, arq);
                // a junção mais funda que contém o arquivo decide para qual fonte ele vai
                var dona = todas.Where(x => relJogo.StartsWith(x.Destino + "/", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.Profundidade).First();
                string alvoRel = dona.Fonte + "/" + relJogo.Substring(dona.Destino.Length + 1);
                string alvo = G(alvoRel);
                if (File.Exists(alvo)) continue;   // o do mod vale; o original fica no backup
                Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                File.Copy(arq, alvo);
                reg(new Acao { tipo = "mesclado", caminho = alvoRel });
            }
            string b = bk + "/migrado/" + j.Destino;
            Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
            Directory.Move(d, G(b));
            reg(new Acao { tipo = "migrado", caminho = j.Destino, backup = b });
            Log("pasta do jogo guardada: " + j.Destino);
        }

        /// LAA no exe do jogador (plano, seção 5, passo 3). Devolve a ação para o recibo, ou null se já estava com LAA.
        Acao AplicarLaa()
        {
            string exe = Path.Combine(Game, "fifa14.exe");
            string sha = Hash.Arquivo(exe);
            if (sha == ShaLaa) { Log("fifa14.exe já com LAA"); return null; }
            if (sha != ShaOriginal) throw new InvalidOperationException("fifa14.exe desconhecido: " + sha);
            byte[] b = File.ReadAllBytes(exe);
            if (BitConverter.ToInt32(b, 0x3C) != OffsetPeLfanew || BitConverter.ToUInt32(b, OffsetPeLfanew) != 0x00004550)
                throw new InvalidDataException("cabeçalho PE inesperado");
            if (b[OffsetCaracteristicas] != 0x02) throw new InvalidDataException(string.Format("byte 0x146 = 0x{0:X2}, esperava 0x02", b[OffsetCaracteristicas]));
            string bkRel = PastaBackup + "/fifa14.exe.original", bkArq = G(bkRel);
            Directory.CreateDirectory(Path.GetDirectoryName(bkArq));
            if (File.Exists(bkArq) && Hash.Arquivo(bkArq) != ShaOriginal) throw new InvalidOperationException("já existe um " + bkRel + " diferente; nada foi alterado");
            if (!File.Exists(bkArq)) { File.Copy(exe, bkArq + ".tmp", true); File.Move(bkArq + ".tmp", bkArq); }
            if (Hash.Arquivo(bkArq) != ShaOriginal) throw new IOException("backup do exe não confere");
            b[OffsetCaracteristicas] = 0x22;
            string tmp = exe + ".fb27tmp";
            File.WriteAllBytes(tmp, b);
            if (Hash.Arquivo(tmp) != ShaLaa) { File.Delete(tmp); throw new InvalidDataException("o exe com LAA não deu o SHA esperado; nada foi trocado"); }
            File.SetAttributes(exe, FileAttributes.Normal);
            File.Replace(tmp, exe, null);
            if (Hash.Arquivo(exe) != ShaLaa) { File.Copy(bkArq, exe, true); throw new IOException("troca do exe falhou; o original foi devolvido"); }
            Log("fifa14.exe: LAA ligado (original em " + bkRel + ")");
            return new Acao { tipo = "exe", caminho = "fifa14.exe", backup = bkRel, sha = ShaOriginal };
        }

        /// Depois de uma atualização boa: um arquivo com várias entradas fica com uma só (o backup mais antigo, o sha mais novo).
        void Compactar(Recibo rec)
        {
            foreach (var grupo in rec.acoes.Where(a => a.tipo == "arquivo").GroupBy(a => Caminhos.Normal(a.caminho), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToList())
            {
                var lista = grupo.ToList();
                var primeiro = lista[0]; var ultimo = lista[lista.Count - 1];
                foreach (var meio in lista.Skip(1))
                {
                    if (meio.backup != null && File.Exists(G(meio.backup))) File.Delete(G(meio.backup));   // versão nossa anterior: não serve mais
                    rec.acoes.Remove(meio);
                }
                primeiro.sha = ultimo.sha;
            }
        }

        // ───────────────────────── desfazer ─────────────────────────

        void DesfazerLote(Recibo rec, string lote)
        {
            foreach (var a in rec.acoes.Where(x => x.lote == lote).Reverse().ToList())
            {
                try { Desfazer(a, PastaBackup + "/" + lote + "-cancelado"); rec.acoes.Remove(a); }
                catch (Exception e) { Log("NÃO desfeito: " + a.tipo + " " + a.caminho + ": " + e.Message); }
            }
        }

        public void Desinstalar()
        {
            if (ProcessoAberto() != null) throw new InvalidOperationException("feche o " + ProcessoAberto() + " antes de desinstalar");
            var rec = ReciboAtual;
            if (rec == null) throw new InvalidOperationException("o FB27 não está instalado nesta pasta (sem recibo)");
            string lote = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string sobras = PastaBackup + "/" + lote + "-desinstalado";
            var pastas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int falhas = 0, i = 0;
            var lista = rec.acoes.AsEnumerable().Reverse().ToList();
            foreach (var a in lista)
            {
                Progresso(++i, lista.Count);
                try
                {
                    Desfazer(a, sobras);
                    rec.acoes.Remove(a);
                    var partes = Caminhos.Normal(a.caminho).Split('/');
                    if (partes.Length >= 2 && partes[0].Equals("mods", StringComparison.OrdinalIgnoreCase) && !partes[1].Equals("FB27_BACKUP", StringComparison.OrdinalIgnoreCase))
                        pastas.Add("mods/" + partes[1]);
                }
                catch (Exception e) { falhas++; Log("NÃO desfeito: " + a.tipo + " " + a.caminho + ": " + e.Message); }
            }
            // o que sobrou nas pastas do mod é do jogador (carreiras, logs): vai inteiro para o backup
            foreach (var p in pastas.Where(x => x.Split('/').Length == 2))
            {
                string d = G(p);
                if (!Directory.Exists(d) || Nativo.EhJuncao(d)) continue;
                ApagarVazias(d);
                if (!Directory.Exists(d)) continue;
                string b = G(sobras + "/" + p);
                Directory.CreateDirectory(Path.GetDirectoryName(b));
                Directory.Move(d, b);
                Log("guardado (dados do jogador): " + p + " -> " + sobras + "/" + p);
            }
            rec.status = falhas == 0 ? "desinstalado" : "em-andamento";
            GravarRecibo(rec);
            if (falhas > 0) throw new IOException(falhas + " item(ns) não puderam ser desfeitos; veja os detalhes");
        }

        void Desfazer(Acao a, string sobras)
        {
            if (a.tipo == "atalho")   // caminho absoluto (Área de Trabalho / Menu Iniciar), fora da pasta do jogo
            {
                if (File.Exists(a.caminho)) File.Delete(a.caminho);
                if (a.backup != null && File.Exists(G(a.backup))) { File.Move(G(a.backup), a.caminho); ApagarPaisVazios(G(a.backup)); }
                return;
            }
            string f = G(a.caminho);
            switch (a.tipo)
            {
                case "juncao":
                    if (Nativo.EhJuncao(f)) Nativo.RemoverJuncao(f);
                    break;
                case "migrado":
                    if (Nativo.EhJuncao(f)) throw new IOException("a junção ainda existe: " + a.caminho);
                    if (Directory.Exists(f))
                    {
                        ApagarVazias(f);
                        if (Directory.Exists(f)) throw new IOException("pasta ocupada: " + a.caminho);
                    }
                    Directory.Move(G(a.backup), f);
                    break;
                case "mesclado":
                    if (File.Exists(f)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); ApagarPaisVazios(f); }
                    break;
                case "arquivo":
                    if (a.backup != null && !File.Exists(G(a.backup)) && File.Exists(f) && (a.sha == null || !Hash.Arquivo(f).Equals(a.sha, StringComparison.OrdinalIgnoreCase)))
                    {
                        // sem backup e o arquivo no jogo não é o nosso: já é o original (devolvido antes); fica onde está
                        Log("mantido (já é o original): " + a.caminho);
                        break;
                    }
                    if (File.Exists(f))
                    {
                        if (a.sha != null && Hash.Arquivo(f).Equals(a.sha, StringComparison.OrdinalIgnoreCase)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }
                        else
                        {
                            string s = G(sobras + "/alterados/" + Caminhos.Normal(a.caminho));
                            Directory.CreateDirectory(Path.GetDirectoryName(s));
                            File.Move(f, s);
                            Log("alterado pelo jogador, guardado: " + a.caminho);
                        }
                    }
                    if (a.backup != null) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.Move(G(a.backup), f); ApagarPaisVazios(G(a.backup)); }
                    else ApagarPaisVazios(f);
                    break;
                case "quarentena":
                    if (!File.Exists(f)) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.Move(G(a.backup), f); ApagarPaisVazios(G(a.backup)); }
                    break;
                case "exe":
                    string atual = Hash.Arquivo(f), bkArq = G(a.backup);
                    if (atual == a.sha) break;
                    if (atual != ShaLaa) throw new IOException("fifa14.exe foi trocado por outro; não mexo");
                    if (Hash.Arquivo(bkArq) != a.sha) throw new IOException("backup do exe não confere");
                    File.Copy(bkArq, f + ".fb27tmp", true);
                    File.SetAttributes(f, FileAttributes.Normal);
                    File.Replace(f + ".fb27tmp", f, null);
                    if (Hash.Arquivo(f) != a.sha) throw new IOException("devolução do exe não conferiu");
                    break;
                default:
                    throw new InvalidDataException("ação desconhecida no recibo: " + a.tipo);
            }
        }

        void ApagarPaisVazios(string arq)
        {
            var d = Path.GetDirectoryName(arq);
            while (d != null && d.Length > Game.Length && d.StartsWith(Game + "\\", StringComparison.OrdinalIgnoreCase))
            {
                if (Nativo.EhJuncao(d) || !Directory.Exists(d) || Directory.EnumerateFileSystemEntries(d).Any()) break;
                Directory.Delete(d);
                d = Path.GetDirectoryName(d);
            }
        }

        static void ApagarVazias(string pasta)
        {
            foreach (var sub in Directory.GetDirectories(pasta))
            {
                if (Nativo.EhJuncao(sub)) continue;
                ApagarVazias(sub);
            }
            if (!Directory.EnumerateFileSystemEntries(pasta).Any()) Directory.Delete(pasta);
        }

        // ───────────────────────── atalho ─────────────────────────

        // Área de Trabalho e Menu Iniciar: cada atalho entra no recibo; um FB27.lnk que já existia vai para o backup e volta no desinstalar.
        void CriarAtalhos(Recibo rec, string lote, string bk)
        {
            string alvo = Path.Combine(Game, "FB27Launcher.exe");
            if (!File.Exists(alvo)) return;
            var pastas = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs) };
            for (int k = 0; k < pastas.Length; k++)
            {
                string lnk = Path.Combine(pastas[k], "FB27.lnk");
                if (rec.acoes.Any(x => x.tipo == "atalho" && string.Equals(x.caminho, lnk, StringComparison.OrdinalIgnoreCase))) continue;
                string b = null;
                if (File.Exists(lnk))
                {
                    b = bk + "/atalhos/" + k + "-FB27.lnk";
                    Directory.CreateDirectory(Path.GetDirectoryName(G(b)));
                    File.Move(lnk, G(b));
                }
                Directory.CreateDirectory(pastas[k]);
                var tipo = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(tipo);
                object atalho = tipo.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                var t = atalho.GetType();
                t.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, atalho, new object[] { alvo });
                t.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, atalho, new object[] { Game });
                t.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, atalho, new object[] { "FB27" });
                t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, atalho, null);
                rec.acoes.Add(new Acao { tipo = "atalho", caminho = lnk, backup = b, lote = lote });
                Log("atalho criado: " + lnk);
            }
        }
    }
}
