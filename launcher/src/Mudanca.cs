// A pasta do jogo mudou de lugar (report 002 da comunidade).
// plugins, data\db e outras pastas do jogo são ligações (junções NTFS) para dentro de mods\, e uma ligação guarda o caminho
// completo. Pasta renomeada ou levada para outro lugar do mesmo disco: as ligações apontam para o caminho antigo.
// Pasta copiada pelo Windows: as ligações viram pastas comuns, vazias (Windows 11, conferido) ou com os arquivos dentro.
// O recibo tem cada ligação em caminho relativo, então dá para refazer todas sem baixar nada.
// Dentro da pasta do jogo o launcher conserta sozinho; atalhos da Área de Trabalho e do Menu Iniciar, só com um clique.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using FB27Instalador;

namespace FB27Launcher
{
    enum Caso { CaminhoAntigo, Sumiu, PastaVazia, PastaComArquivos, DeOutroMod, SemFonte }

    class Ligacao { public string Destino, Fonte, Alvo; public Caso Caso; public bool TemConserto { get { return Caso != Caso.DeOutroMod && Caso != Caso.SemFonte; } } }

    class Mudanca
    {
        public string Agora, Antes; public List<Ligacao> Erradas = new List<Ligacao>(); public List<string> Atalhos = new List<string>();
        public int Refeitas; List<Acao> js = new List<Acao>();

        public bool TemCopias { get { return Erradas.Any(x => x.Caso == Caso.PastaComArquivos); } }
        public bool Mudou { get { return Antes != null && !Antes.Equals(Agora, StringComparison.OrdinalIgnoreCase); } }
        public bool TemAlgo { get { return Erradas.Count > 0 || Refeitas > 0 || Atalhos.Count > 0; } }

        string G(string rel) { return Caminhos.Dentro(Agora, rel); }

        /// Onde o caminho fica de verdade, sem passar por ligação nenhuma (elas podem estar quebradas).
        string Fisico(string rel)
        {
            rel = Caminhos.Normal(rel);
            for (int i = 0; i < 10; i++)
            {
                var j = js.Where(x => rel.StartsWith(x.caminho + "/", StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => x.caminho.Length).FirstOrDefault();
                if (j == null) break;
                rel = j.backup + rel.Substring(j.caminho.Length);
            }
            return rel;
        }

        /// Só lê.
        public static Mudanca Examinar(string game)
        {
            var m = new Mudanca { Agora = Path.GetFullPath(game).TrimEnd('\\') };
            var rec = Motor.LerLigacoes(m.Agora); if (rec == null || rec.status != "instalado") return m;
            foreach (var a in rec.acoes.Where(x => x.tipo == "juncao" && x.backup != null))
            { Caminhos.Conferir(a.caminho); Caminhos.Conferir(a.backup); m.js.Add(new Acao { caminho = Caminhos.Normal(a.caminho), backup = Caminhos.Normal(a.backup) }); }
            m.js = m.js.OrderBy(x => x.caminho.Split('/').Length).ToList();
            foreach (var j in m.js) { var l = m.Olhar(j); if (l != null) m.Erradas.Add(l); }
            if (m.Antes == null) { string p = Config.Ler("Instalacao", "Pasta", ""); if (p != "") m.Antes = p.TrimEnd('\\'); }
            foreach (var x in m.Erradas) Registro.Linha("ligação errada: " + x.Destino + " (" + x.Caso + (x.Alvo == null ? "" : ", aponta para " + x.Alvo) + ")");
            m.VerAtalhos(rec);
            return m;
        }

        Ligacao Olhar(Acao j)
        {
            string d = G(Fisico(j.caminho)), f = G(j.backup), alvo = Nativo.AlvoJuncao(d);
            var l = new Ligacao { Destino = j.caminho, Fonte = j.backup, Alvo = alvo };
            bool haFonte = Directory.Exists(f) || j.backup.StartsWith("mods/FB27_RUNTIME/", StringComparison.OrdinalIgnoreCase);   // estado do mod: pode estar vazia e não ter vindo
            if (alvo != null)
            {
                if (Directory.Exists(f) && (alvo.Equals(f, StringComparison.OrdinalIgnoreCase) || Nativo.MesmaPasta(alvo, f))) return null;
                string fim = "\\" + j.backup.Replace('/', '\\');
                if (alvo.Equals(f, StringComparison.OrdinalIgnoreCase)) l.Caso = Caso.CaminhoAntigo;
                else if (alvo.EndsWith(fim, StringComparison.OrdinalIgnoreCase)) { l.Caso = Caso.CaminhoAntigo; Antes = Antes ?? alvo.Substring(0, alvo.Length - fim.Length); }
                else { l.Caso = Caso.DeOutroMod; return l; }
            }
            else if (Nativo.EhJuncao(d) || File.Exists(d)) { l.Caso = Caso.DeOutroMod; return l; }
            else if (!Directory.Exists(d)) l.Caso = Caso.Sumiu;
            else l.Caso = Arquivos(d).Any() ? Caso.PastaComArquivos : Caso.PastaVazia;
            if (!haFonte) l.Caso = Caso.SemFonte;
            return l;
        }

        /// Arquivos da pasta sem entrar em ligações.
        static IEnumerable<string> Arquivos(string pasta)
        {
            foreach (var f in Directory.GetFiles(pasta)) yield return f;
            foreach (var d in Directory.GetDirectories(pasta)) if (!Nativo.EhJuncao(d)) foreach (var f in Arquivos(d)) yield return f;
        }

        static void ApagarPastas(string pasta)
        {
            foreach (var d in Directory.GetDirectories(pasta)) { if (Nativo.EhJuncao(d)) Nativo.RemoverJuncao(d); else ApagarPastas(d); }
            Directory.Delete(pasta);   // só apaga vazia
        }

        /// Refaz as ligações. Pode ser repetido: o que já está certo não é tocado.
        public void Refazer(Action<double, string> andar, CancellationToken parar)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.T("Feche o FIFA 14 primeiro"));
            string bk = Motor.PastaBackup + "/mudanca-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"); int i = 0, n = Erradas.Count;
            foreach (var l in Erradas.ToList())
            {
                parar.ThrowIfCancellationRequested();
                if (andar != null) andar((double)i++ / n, l.Destino);
                if (!l.TemConserto) continue;
                string d = G(Fisico(l.Destino)), f = G(l.Fonte);
                Directory.CreateDirectory(f);
                if (l.Caso == Caso.CaminhoAntigo) Nativo.RemoverJuncao(d);
                else if (l.Caso == Caso.PastaComArquivos) Juntar(l, d, bk, parar);
                else if (l.Caso == Caso.PastaVazia) ApagarPastas(d);
                Directory.CreateDirectory(Path.GetDirectoryName(d));
                Nativo.CriarJuncao(d, f);
                Erradas.Remove(l); Refeitas++; Registro.Linha("ligação refeita: " + l.Destino + " -> " + l.Fonte);
            }
            AcertarConfig();
        }

        /// A ligação virou uma pasta comum com arquivos. O igual sai; o que só existe nela passa para o mod; se os dois mudaram,
        /// vale o mais novo e o outro fica em mods\FB27_BACKUP\mudanca-<data>.
        void Juntar(Ligacao l, string d, string bk, CancellationToken parar)
        {
            foreach (var arq in Arquivos(d).ToList())
            {
                parar.ThrowIfCancellationRequested();
                string rel = l.Destino + arq.Substring(d.Length).Replace('\\', '/'), alvo = G(Fisico(rel));
                File.SetAttributes(arq, FileAttributes.Normal);
                if (!File.Exists(alvo)) { Directory.CreateDirectory(Path.GetDirectoryName(alvo)); File.Move(arq, alvo); Registro.Linha("passou para o mod: " + rel); continue; }
                var a = new FileInfo(arq); var b = new FileInfo(alvo);
                if (a.Length == b.Length && (a.LastWriteTimeUtc == b.LastWriteTimeUtc || Hash.Arquivo(arq) == Hash.Arquivo(alvo))) { File.Delete(arq); continue; }
                bool vale = a.LastWriteTimeUtc > b.LastWriteTimeUtc; string g = G(bk + "/" + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(g));
                if (vale) { File.SetAttributes(alvo, FileAttributes.Normal); File.Move(alvo, g); File.Move(arq, alvo); } else File.Move(arq, g);
                Registro.Linha("diferente nos dois lados: " + rel + ", ficou " + (vale ? "o da pasta" : "o do mod") + ", o outro em " + bk);
            }
            ApagarPastas(d);
        }

        /// O mesmo caminho na pasta nova, se ele estava na antiga e existe na nova. Senão, null.
        string Novo(string c)
        {
            if (string.IsNullOrEmpty(c) || !Mudou || !Path.IsPathRooted(c)) return null;
            foreach (var p in new[] { new[] { Antes, Agora }, new[] { Path.GetDirectoryName(Antes), Path.GetDirectoryName(Agora) } })
            {
                if (string.IsNullOrEmpty(p[0]) || string.IsNullOrEmpty(p[1]) || p[0].EndsWith("\\")) continue;   // jogo na raiz do disco: não adivinhar
                if (!c.Equals(p[0], StringComparison.OrdinalIgnoreCase) && !c.StartsWith(p[0] + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                string n = p[1] + c.Substring(p[0].Length); if (File.Exists(n) || Directory.Exists(n)) return n;
            }
            return null;
        }

        /// FB27Launcher.ini: a pasta dos .bin, o executável escolhido (se estiver com o caminho completo) e a pasta de agora.
        public void AcertarConfig()
        {
            foreach (var k in new[] { new[] { "Instalacao", "Arquivos" }, new[] { "jogo", "executavel" }, new[] { "Launcher", "Executavel" } })
            {
                string v = Config.Ler(k[0], k[1], "").Trim().Trim('"'), n = Novo(v);
                if (n != null) { Config.Gravar(k[0], k[1], n); Registro.Linha("caminho acertado em FB27Launcher.ini: " + k[1] + " = " + n); }
            }
            if (!Erradas.Any(x => x.TemConserto) && !Config.Ler("Instalacao", "Pasta", "").Equals(Agora, StringComparison.OrdinalIgnoreCase)) Config.Gravar("Instalacao", "Pasta", Agora);
        }

        // ───────── atalhos: ficam fora da pasta do jogo, só mudam com o clique do jogador ─────────

        void VerAtalhos(Recibo rec)
        {
            var l = rec.acoes.Where(a => a.tipo == "atalho").Select(a => a.caminho).ToList();
#if !TESTE
            foreach (var p in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }) l.Add(Path.Combine(Environment.GetFolderPath(p), "FB27.lnk"));
#endif
            foreach (var x in l.Distinct(StringComparer.OrdinalIgnoreCase).Where(File.Exists))
                try
                {
                    string a = Atalho.Alvo(x); if (!Path.GetFileName(a).Equals("FB27Launcher.exe", StringComparison.OrdinalIgnoreCase) || a.Equals(G("FB27Launcher.exe"), StringComparison.OrdinalIgnoreCase)) continue;
                    if (!File.Exists(a) || Mudou && a.StartsWith(Antes + "\\", StringComparison.OrdinalIgnoreCase)) Atalhos.Add(x);
                }
                catch (Exception e) { Registro.Linha("atalho ilegível: " + x + ": " + e.Message); }
        }

        public void CorrigirAtalhos() { foreach (var x in Atalhos.ToList()) { Atalho.Gravar(x, G("FB27Launcher.exe"), Agora); Atalhos.Remove(x); Registro.Linha("atalho corrigido: " + x); } }

        // ───────── a pasta que o jogador escolheu serve? ─────────
    }

    static class Atalho
    {
        static object Abrir(string lnk) { var t = Type.GetTypeFromProgID("WScript.Shell"); return t.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, Activator.CreateInstance(t), new object[] { lnk }); }
        public static string Alvo(string lnk) { var a = Abrir(lnk); return (string)a.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, a, null); }
        public static void Gravar(string lnk, string alvo, string pasta)
        {
            var a = Abrir(lnk); var t = a.GetType(); Action<string, string> por = (k, v) => t.InvokeMember(k, System.Reflection.BindingFlags.SetProperty, null, a, new object[] { v });
            por("TargetPath", alvo); por("WorkingDirectory", pasta); t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, a, null);
        }
    }
}
