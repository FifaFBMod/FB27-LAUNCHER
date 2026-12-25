// O que os botões fazem, sem nada de tela: instalar, atualizar, reparar, desinstalar, juntar registros.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using FB27Instalador;

namespace FB27Launcher
{
    /// Etapa em curso, fração feita dela (0 a 1) e o que está acontecendo.
    delegate void Andar(int etapa, double fracao, string texto);

    static class Fluxo
    {
        public static string Eu { get { return Assembly.GetExecutingAssembly().Location; } }
        static string T(string s) { return Textos.T(s); }

        static readonly string[][] Partes_ = {
            new[] { "mods/FB27_KITS/", "uniformes" }, new[] { "mods/FB27_GFX/", "faces, estádios e gráficos" }, new[] { "mods/FB27_AUDIO/", "narração e áudio" },
            new[] { "mods/FB27_PACOTES/", "pacotes do mod" }, new[] { "mods/FB27_COMPETITIONS/", "competições" }, new[] { "mods/FB27_DATABASE/", "banco de dados" } };
        static string Parte(string rel) { var p = Partes_.FirstOrDefault(x => rel.StartsWith(x[0], StringComparison.OrdinalIgnoreCase)); return T(p == null ? "arquivos do mod" : p[1]); }

        const string PastaDownload = "FB27_DOWNLOAD";   // na pasta do jogo, que é o disco com espaço; sai quando a instalação termina

        /// Velocidade e tempo que falta, pela média dos últimos segundos.
        class Ritmo
        {
            readonly Queue<KeyValuePair<long, long>> q = new Queue<KeyValuePair<long, long>>(); readonly Stopwatch w = Stopwatch.StartNew(); long ult = -1000;
            public string Texto(long feito, long total)
            {
                if (Atualizador.Espera > 0) return string.Format(T("O servidor não respondeu. Nova tentativa em {0} s. O que já baixou está guardado."), Atualizador.Espera);
                long t = w.ElapsedMilliseconds, r = Interlocked.Read(ref Atualizador.Recebidos);
                if (t - ult >= 500) { ult = t; q.Enqueue(new KeyValuePair<long, long>(t, r)); while (q.Count > 30) q.Dequeue(); }
                var a = q.Peek(); double s = (t - a.Key) / 1000.0, v = s < 2 ? 0 : (r - a.Value) / s;
                if (v < 1000 || feito >= total) return string.Format(T("Baixando: {0} de {1}"), Tam(feito), Tam(total));
                double min = (total - feito) / v / 60; string f = min < 1 ? T("menos de 1 minuto") : min < 60 ? string.Format(T("{0} min"), (int)Math.Ceiling(min)) : string.Format(T("{0} h {1} min"), (int)(min / 60), (int)(min % 60));
                return string.Format(T("Baixando: {0} de {1}, a {2} por segundo. Tempo restante: {3}"), Tam(feito), Tam(total), Tam((long)v), f);
            }
        }

        /// Há arquivos do mod ao lado do launcher? (quem já tinha baixado as partes)
        public static bool TemArquivos(string pasta) { try { return Directory.Exists(Path.Combine(pasta, "pacote")) || Directory.EnumerateFiles(pasta, "FB27*.bin").Any(); } catch (Exception) { return false; } }

        /// As partes estão todas na pasta? (senão, o launcher baixa)
        static bool Completa(Fonte f) { return f.Info == null || Partes.Problemas(f.Raiz, f.Info).Count == 0; }

        /// O que falta baixar para instalar do zero nesta pasta de jogo.
        public static long FaltaBaixar(PacoteServidor p, string game)
        {
            string d = Path.Combine(game, PastaDownload);
            return p.arquivos.Sum(a => { var f = new FileInfo(Path.Combine(d, a.caminho)); return Math.Max(0, a.bytes - (f.Exists ? f.Length : 0)); });
        }
        public static long Folga { get { return 2L << 30; } }

        /// Baixa os arquivos que descrevem o pacote. As partes só descem depois de o jogo ser conferido.
        static Fonte Preparar(PacoteServidor p, string pasta, CancellationToken parar)
        {
            Atualizador.BaixarPacote(p, pasta, a => Atualizador.Pequenos.Contains(a.caminho), (f, t) => { }, parar);
            var fonte = Fonte.Abrir(pasta);
            if (fonte.Info == null || fonte.Manifesto.versao != p.versao || fonte.Info.versao != p.versao || fonte.Info.partes.Any(x => !p.arquivos.Any(a => a.caminho == x.nome && a.bytes == x.bytes && a.sha256.Equals(x.sha256, StringComparison.OrdinalIgnoreCase))))
                throw Erros.Pacote("o servidor tem arquivos de versões diferentes", p.versao);
            return fonte;
        }

        /// Para o reparo: lê do servidor só os trechos pedidos.
        public static Fonte DoServidor(Manifesto m, string pasta, CancellationToken parar) { var p = Atualizador.PacoteDe(m); var f = Preparar(p, pasta, parar); f.Remoto = p; return f; }

        /// Instala o pacote e já atualiza. Devolve um aviso (sem internet, por exemplo) ou null.
        public static string Instalar(string game, string arquivos, Andar andar, CancellationToken parar)
        {
            Registro.Linha("INSTALAR em " + game + " a partir de " + arquivos);
            Diagnostico.RegistrarPasta(arquivos);
            var fonte = TemArquivos(arquivos) ? Fonte.Abrir(arquivos) : null; PacoteServidor serv = null; string baixados = Path.Combine(game, PastaDownload);
            if (fonte == null || !Completa(fonte))
            {
                andar(0, 0, T("Procurando a versão mais recente"));
                try { serv = Atualizador.PacoteDe(null); }
                catch (Exception e) when (!(e is OperationCanceledException) && fonte != null && fonte.Info.partes.Any(x => File.Exists(Path.Combine(arquivos, x.nome)))) { Registro.Linha("sem o servidor: " + e.Message); }   // há partes ao lado: diz o que elas têm
                if (serv != null)
                {
                    if (Directory.Exists(baixados)) foreach (var f in Directory.GetFiles(baixados)) if (!serv.arquivos.Any(x => x.caminho.Equals(Path.GetFileName(f), StringComparison.OrdinalIgnoreCase))) File.Delete(f);   // de outra versão
                    fonte = Preparar(serv, baixados, parar);
                }
            }
            if (serv == null && fonte.Info != null)
            {
                var d = Diagnostico.Rodar(arquivos, fonte.Info);
                if (!d.Ok) throw new InvalidDataException(d.Itens.First(x => !x.Ok).ToString().Substring(8));
            }
            var m = new Motor(game, fonte) { LauncherNovo = Eu, Log = Registro.Linha };
            andar(0, 0, T("Conferindo o jogo"));
            Action conferir = () =>
            {
            var ruins = m.Conferir(); foreach (var c in ruins) Registro.Linha(c.ToString());
            var erro = ruins.Where(c => c.Nivel == Nivel.Erro).ToList();
            if (erro.Count > 0) throw new InvalidOperationException(string.Join("\n", erro.Take(5).Select(c => c.Texto)));
            };
            if (serv == null) conferir();
            else   // antes de baixar 10 GB: o jogo serve? As listas do pacote são lidas direto do servidor
                try { fonte.Remoto = serv; conferir(); }
                catch (Atualizador.SemMirror e) { Registro.Linha("conferência só depois do download: " + e.Message); }
                finally { fonte.Remoto = null; }
            if (serv != null)
            {
                long precisa = fonte.Manifesto.arquivos.Where(a => !a.marcador).Sum(a => a.bytes) + FaltaBaixar(serv, game) + Folga, livre = Nativo.EspacoLivre(game);
                if (livre < precisa) throw new IOException(Textos.F("Faltam {0:N1} GB no disco do jogo. Libere espaço e tente de novo.", (precisa - livre) / 1073741824.0));
                var rit = new Ritmo();
                Atualizador.BaixarPacote(serv, baixados, a => !Atualizador.Pequenos.Contains(a.caminho), (f, t) => andar(0, (double)f / t, rit.Texto(f, t)), parar);   // cada parte já sai conferida
                conferir();   // o download demora: o jogo pode ter sido aberto ou mudado
            }
            else fonte.ConferirPartes((i, f, t) => andar(0, (double)f / t, string.Format(T("Conferindo a parte {0} de {1}"), i + 1, fonte.Info.partes.Count)), parar);

            andar(1, 0, T("Guardando os arquivos do FIFA 14"));
            int feitos = 0, total = 1; string ult = null; int lado = 0;
            m.Progresso = (a, b) => { feitos = a; total = b; };
            m.Bytes = (rel, f, t) =>
            {
                int agora = Environment.TickCount;
                if (rel != "" && ult == Parte(rel) && agora - lado < 100) return;
                lado = agora; if (rel != "") ult = Parte(rel);
                andar(2, t == 0 ? 1 : Math.Min(1, 0.85 * f / t + 0.15 * feitos / total), string.Format(T("Montando {0}, {1:N0} de {2:N0} arquivos"), ult, feitos, total));
            };
            m.Instalar(new Motor.Opcoes { Atalho =
#if TESTE
                false
#else
                true
#endif
            }, parar);
            File.WriteAllBytes(Path.Combine(game, @"mods\FB27_BACKUP\" + Pacote.NomeManifesto), fonte.Json);
            File.WriteAllText(Path.Combine(game, @"mods\FB27_BACKUP\" + Pacote.NomeManifesto + ".sig"), fonte.Sig);
            Jogo.Pasta = game;
            Config.Gravar("Instalacao", "Arquivos", serv != null ? "" : arquivos); Config.Gravar("Instalacao", "Pasta", m.Game);

            string aviso = null;
            try
            {
                andar(3, 0, T("Procurando a versão mais recente"));
                try
                {
                    var man = Atualizador.Procurar();
                    if (Atualizador.CompararVersao(man.versao, Atualizador.LerInstalado().versao) > 0) Baixar(man, 3, andar, parar);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { Registro.Linha("sem atualização agora: " + e); aviso = string.Format(T("O FB27 {0} foi instalado, mas a atualização não baixou. Use Procurar atualização"), Atualizador.LerInstalado().versao); }
                andar(4, 0, T("Conferindo o resultado"));
                parar.ThrowIfCancellationRequested();
                if (Saves.DevolverEstado()) Registro.Linha("estado das carreiras devolvido da última cópia");
                if (Hash.Arquivo(Path.Combine(game, "fifa14.exe")) != Motor.ShaLaa) throw new IOException(T("O fifa14.exe não ficou como o FB27 precisa. Nada foi trocado. Confira o antivírus e tente de novo."));
                if (Dlls2013.Trocadas().Count > 0) Dlls2013.Restaurar(Dlls2013.Trocadas());
            }
            catch (Exception)
            {
                andar(4, 0, T("Devolvendo o jogo como estava"));
                new Motor(game, null) { Log = Registro.Linha }.Desinstalar();
                throw;
            }
            ApagarDownload(game);
            andar(4, 1, "");
            Registro.Linha("INSTALADO " + Atualizador.LerInstalado().versao);
            return aviso;
        }

        static void ApagarDownload(string game) { string d = Path.Combine(game, PastaDownload); try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception e) { Registro.Linha("sobra do download: " + e.Message); } }

        static void Baixar(Manifesto m, int etapa, Andar andar, CancellationToken parar)
        {
            var rit = new Ritmo();
            Atualizador.BaixarEAplicar(m, (rel, f, t) => andar(etapa, t == 0 ? 1 : (double)f / t, rel == null ? string.Format(T("Montando {0}, {1:N0} de {2:N0} arquivos"), T("arquivos do mod"), f, t) : rit.Texto(f, t)), parar);
        }

        public static string Tam(long b) { return b >= 1000000000 ? string.Format("{0:N1} GB", b / 1e9) : b >= 1000000 ? string.Format("{0:N0} MB", b / 1e6) : string.Format("{0:N0} KB", Math.Ceiling(b / 1e3)); }

        public static void Atualizar(Manifesto m, Andar andar, CancellationToken parar)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(T("Feche o FIFA 14 primeiro"));
            Registro.Linha("ATUALIZAR para " + m.versao);
            andar(0, 0, T("Copiando os saves"));
            Saves.Copiar(string.Format(T("Antes da {0}"), m.versao), true, (nome, f, t) => { parar.ThrowIfCancellationRequested(); andar(0, t == 0 ? 1 : (double)f / t, T("Copiando os saves")); });
            Baixar(m, 1, andar, parar);
            andar(2, 0, T("Conferindo o resultado"));
            if (Atualizador.Pendentes(m).Count > 0) throw new IOException(T("A atualização não ficou completa. Tente de novo"));
            andar(2, 1, "");
        }

        /// Troca o próprio launcher, quando o manifesto assinado traz um mais novo. true = já dá para reabrir.
        public static bool TemLauncherNovo(Manifesto m)
        {
            string v, u; return m != null && m.launcher != null && m.launcher.TryGetValue("versao", out v) && m.launcher.TryGetValue("url", out u) && m.launcher.ContainsKey("sha256") && m.launcher.ContainsKey("bytes")
                && Atualizador.CompararVersao(v, Atualizador.VersaoLauncher) > 0;
        }

        public static void TrocarLauncher(Manifesto m)
        {
            string novo = Eu + ".novo", velho = Eu + ".antigo";
            var a = new ArquivoManifesto { caminho = "FB27Launcher.exe", sha256 = m.launcher["sha256"], bytes = long.Parse(m.launcher["bytes"]) };
            if (!Atualizador.BaixarArquivo(m.launcher["url"], novo, a, n => { })) { File.Delete(novo); throw new InvalidDataException(T("O launcher baixado não confere. Nada foi trocado")); }
            if (File.Exists(velho)) File.Delete(velho);
            File.Move(Eu, velho);
            try { File.Move(novo, Eu); } catch { File.Move(velho, Eu); throw; }
        }

        /// O launcher anterior, que a troca não consegue apagar enquanto está aberto.
        static void LimparTroca(string game)
        {
            foreach (var x in new[] { ".antigo", ".novo" }) try { File.Delete(Path.Combine(game, "FB27Launcher.exe" + x)); } catch (Exception e) { Registro.Linha("sobra da troca: " + e.Message); }
        }

        /// Aberto de outra pasta com o FB27 já instalado: põe esta versão no lugar do launcher antigo do jogo.
        /// true = trocou agora.
        public static bool PorNoJogo()
        {
            string dest = Jogo.Em("FB27Launcher.exe");
            LimparTroca(Jogo.Pasta);
            if (Eu.Equals(dest, StringComparison.OrdinalIgnoreCase) || !File.Exists(dest)) return false;
            Version la; if (!Version.TryParse(FileVersionInfo.GetVersionInfo(dest).FileVersion, out la) || la >= Assembly.GetExecutingAssembly().GetName().Version) return false;
            string tmp = dest + ".novo";
            try   // o launcher antigo pode estar aberto (foi ele que abriu a página): aberto, dá para mudar o nome, não para apagar
            {
                File.Copy(Eu, tmp, true); File.Move(dest, dest + ".antigo");
                try { File.Move(tmp, dest); } catch (Exception) { File.Move(dest + ".antigo", dest); throw; }
                LimparTroca(Jogo.Pasta); Registro.Linha("launcher do jogo trocado pela " + Atualizador.VersaoLauncher); return true;
            }
            catch (Exception e) { Registro.Linha("launcher do jogo não trocado: " + e.Message); try { File.Delete(tmp); } catch (Exception) { } return false; }
        }

        /// Devolve um aviso para a tela, ou null.
        public static string Desinstalar(string game, Andar andar)
        {
            Registro.Linha("DESINSTALAR " + game); ApagarDownload(game);
            LimparTroca(game);
            Jogo.Pasta = game;
            if (Jogo.Aberto()) throw new InvalidOperationException(T("Feche o FIFA 14 primeiro"));
            andar(0, 0, T("Copiando os saves"));
            Saves.Copiar(T("Antes de desinstalar"), false, (n, f, t) => andar(0, t == 0 ? 1 : (double)f / t, T("Copiando os saves")));
            // pastas do jogo que deixaram de ser ligação (jogo copiado para outro lugar) impediriam a volta dos originais
            var mud = Mudanca.Examinar(game); if (mud.Erradas.Any(x => x.TemConserto)) mud.Refazer(null, CancellationToken.None);
            var m = new Motor(game, null) { Log = Registro.Linha };
            var exe = m.ReciboAtual == null ? null : m.ReciboAtual.acoes.FirstOrDefault(x => x.tipo == "exe");
            int lado = 0;
            m.Progresso = (a, b) =>
            {
                int agora = Environment.TickCount; if (a < b && agora - lado < 100) return; lado = agora;
                // as ações são desfeitas de trás para a frente: primeiro os arquivos do mod, no fim os originais guardados
                double f = (double)a / b; andar(f < 0.95 ? 1 : 2, f < 0.95 ? f / 0.95 : (f - 0.95) / 0.05, string.Format(T("{0:N0} de {1:N0} arquivos"), a, b));
            };
            m.Desinstalar();
            andar(3, 0, T("Conferindo o jogo original"));
            string sha = Hash.Arquivo(Path.Combine(game, "fifa14.exe"));
            if (exe != null && !m.ExeAlheio && sha != exe.sha) throw new IOException(T("O fifa14.exe original não voltou. Veja o registro"));
            andar(3, 1, "");
            return m.ExeAlheio ? T("O fifa14.exe foi trocado depois da instalação e ficou como estava. O resto voltou ao original.") : null;
        }

        // ───────── relatar um problema: o ZIP que o jogador manda no Discord, se quiser ─────────

        public const int MaxQuedas = 2; const long MaxQueda = 150L << 20, MaxRegistro = 100L << 20;

        public class ItemZip { public string Arq, Nome; public long Bytes; public bool Queda; }
        public class ListaZip { public List<ItemZip> Itens = new List<ItemZip>(); public int QuedasFora, Grandes; }

        /// O que vai no ZIP. Só lê. Quedas do jogo (Game\FIFACrashDump*, cerca de 50 MB cada, 5 MB depois de compactada): só as mais novas.
        public static ListaZip Registros()
        {
            var l = new ListaZip();
            Func<string, string, IEnumerable<FileInfo>> novos = (dir, filtro) => Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles(filtro).OrderByDescending(f => f.LastWriteTimeUtc) : Enumerable.Empty<FileInfo>();
            var quedas = novos(Jogo.Pasta, "FIFACrashDump*").Select(f => new { f, nome = @"quedas\" + f.Name }).Concat(novos(Jogo.Em(@"mods\FB27_RUNTIME\dumps"), "*").Select(f => new { f, nome = @"dumps\" + f.Name })).OrderByDescending(x => x.f.LastWriteTimeUtc).ToList();
            l.Grandes = quedas.Count(x => x.f.Length > MaxQueda);
            foreach (var x in quedas.Where(x => x.f.Length <= MaxQueda).Take(MaxQuedas)) l.Itens.Add(new ItemZip { Arq = x.f.FullName, Nome = x.nome, Bytes = x.f.Length, Queda = true });
            l.QuedasFora = quedas.Count - l.Itens.Count;
            Action<string, string, string, int> por = (dir, filtro, prefixo, max) =>
            { foreach (var f in novos(dir, filtro).Take(max)) if (f.Length < MaxRegistro) l.Itens.Add(new ItemZip { Arq = f.FullName, Nome = prefixo + f.Name, Bytes = f.Length }); };
            por(Jogo.Em(@"mods\FB27_RUNTIME\logs"), "*.log*", @"logs\", 200);
            por(Jogo.Em(@"mods\FB27_RUNTIME\logs\ui_overlay"), "*.png", @"capturas\", 20);
            por(Jogo.Em("plugins"), "*.log", @"plugins\", 200);
            por(Jogo.Em("plugins"), "*.ini", @"plugins\", 200);
            foreach (var f in new[] { FifaSetup.Arquivo, Jogo.Em(@"mods\FB27_ATUALIZACAO\instalado.json"), Registro.Arq }) if (f != null && File.Exists(f)) l.Itens.Add(new ItemZip { Arq = f, Nome = Path.GetFileName(f), Bytes = new FileInfo(f).Length });
            return l;
        }

        /// O primeiro arquivo do ZIP: versões, peças do PC, a pasta do jogo e o estado do que mais dá problema.
        static string InfoTexto()
        {
            var s = new StringBuilder(); s.AppendLine("FB27 Launcher " + Atualizador.VersaoLauncher).AppendLine("FB27 " + Atualizador.LerInstalado().versao);
            s.AppendLine("Windows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? " 64 bits" : "")).AppendLine(Pc.Placa + ", " + Tam(Pc.Video) + "; RAM " + Tam(Pc.Memoria));
            s.AppendLine("pasta: " + Jogo.Pasta);
            try { s.AppendLine(ExeJogo.Analisar(Jogo.Em("fifa14.exe")).ToString()); } catch (Exception e) { s.AppendLine("fifa14.exe: " + e.Message); }
            try { var m = Mudanca.Examinar(Jogo.Pasta); s.AppendLine("ligações erradas: " + (m.Erradas.Count == 0 ? "nenhuma" : string.Join("; ", m.Erradas.Select(x => x.Destino + " " + x.Caso + " " + x.Alvo)))); } catch (Exception e) { s.AppendLine("ligações: " + e.Message); }
            return s.ToString();
        }

        /// Cria o ZIP na pasta pedida. Se faltar espaço ou algo falhar, não sobra arquivo pela metade.
        public static string JuntarRegistros(string pasta, IEnumerable<ItemZip> itens)
        {
            string zip = Path.Combine(pasta, "FB27-registros-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip"), tmp = zip + ".tmp";
            try
            {
                using (var saida = Nativo.Gravar(tmp)) using (var z = new ZipArchive(saida, ZipArchiveMode.Create))
                {
                    using (var d = z.CreateEntry("info.txt").Open()) { var b = new UTF8Encoding(false).GetBytes(InfoTexto()); d.Write(b, 0, b.Length); }
                    var buf = new byte[1 << 20];
                    foreach (var it in itens)
                    {
                        FileStream s; try { s = new FileStream(it.Arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch (Exception e) { Registro.Linha("fora do ZIP: " + it.Arq + ": " + e.Message); continue; }
                        using (s) using (var d = z.CreateEntry(it.Nome, CompressionLevel.Optimal).Open())
                            for (int n; ;) { try { n = s.Read(buf, 0, buf.Length); } catch (IOException e) { Registro.Linha("cortado no ZIP: " + it.Arq + ": " + e.Message); break; } if (n <= 0) break; d.Write(buf, 0, n); }
                    }
                }
                File.Move(tmp, zip); return zip;
            }
            catch (Exception) { try { File.Delete(tmp); } catch (Exception) { } throw; }
        }
    }

    // ───────────────────────── verificar e reparar ─────────────────────────

    class Defeito { public string Rel, Motivo, Sha; public long Bytes; public bool Marcador; public ArquivoManifesto Baixar; public Extrair DoBig; public bool Ligacao, Exe, DaBase; }

    class ResultadoReparo { public int Conferidos, Gerados; public List<Defeito> Defeitos = new List<Defeito>(); public List<string> Pendentes = new List<string>(); public int Reparados; public bool FaltamPartes; public ExeJogo Exe; public Manifesto Manifesto; }

    static class Reparo
    {
        static string T(string s) { return Textos.T(s); }

        /// Estádio só vem do pacote cifrado: arquivo solto no lugar do marcador é resto ou troca, e não uma coisa gerada pelo jogo.
        static bool SoDoPacote(string rel) { return rel.StartsWith("mods/FB27_GFX/fb27_stadiums/", StringComparison.OrdinalIgnoreCase); }

        static bool MudaSozinho(string rel)   // o próprio jogo reescreve: gerador de uniformes, estado e registros
        {
            return rel.StartsWith("mods/FB27_KITS/runtime/", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("mods/FB27_RUNTIME/", StringComparison.OrdinalIgnoreCase);
        }

        public static ManifestoPacote Base(Recibo rec)
        {
            string f = Jogo.Em(@"mods\FB27_BACKUP");
            try { if (File.Exists(Path.Combine(f, Pacote.NomeManifesto))) return Pacote.Carregar(f); } catch (Exception e) { Registro.Linha("manifesto guardado recusado: " + e.Message); }
            return Pacote.Conferir(Diagnostico.Embutido(Pacote.NomeManifesto), Encoding.ASCII.GetString(Diagnostico.Embutido(Pacote.NomeManifesto + ".sig")));
        }

        /// Só lê. Cada arquivo do mod contra o SHA-256 da versão instalada.
        public static ResultadoReparo Verificar(Action<double, string> andar, CancellationToken parar)
        {
            var rec = Motor.LerRecibo(Jogo.Pasta);
            if (rec == null || rec.status != "instalado") throw new InvalidOperationException(Textos.T("Esta instalação não tem recibo, então não dá para verificar"));
            var bas = Base(rec); var inst = Atualizador.LerInstalado();
            var man = Atualizador.Guardado("aplicado") ?? Atualizador.Guardado("visto");
            if (man != null && man.versao != inst.versao) man = null;
            var r = new ResultadoReparo { Manifesto = man };
            var pulados = new HashSet<string>(rec.pulados.Select(Caminhos.Normal), StringComparer.OrdinalIgnoreCase);
            var esperado = new Dictionary<string, Defeito>(StringComparer.OrdinalIgnoreCase);
            var config = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in bas.arquivos)
            {
                string rel = Caminhos.Normal(a.caminho);
                if (pulados.Contains(rel) || rel.Equals("FB27Launcher.exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (a.config) config.Add(rel);
                esperado[rel] = new Defeito { Rel = rel, Sha = a.sha256, Bytes = a.bytes, Marcador = a.marcador, DaBase = true };
            }
            var doMan = new Dictionary<string, ArquivoManifesto>(StringComparer.OrdinalIgnoreCase);
            if (man != null) foreach (var a in man.TodosArquivos()) doMan[Caminhos.Normal(a.caminho)] = a;
            foreach (var x in bas.extrair) { string rel = Caminhos.Normal(x.caminho); if (!pulados.Contains(rel)) esperado[rel] = new Defeito { Rel = rel, Sha = x.sha256, Bytes = x.bytes, DoBig = x }; }
            foreach (var kv in inst.arquivos)
            {
                string rel = Caminhos.Normal(kv.Key); ArquivoManifesto a; if (doMan.TryGetValue(rel, out a) && a.config) config.Add(rel);
                esperado[rel] = new Defeito { Rel = rel, Sha = kv.Value, Bytes = a != null ? a.bytes : -1, Baixar = a };
            }
            // instalação feita pelos .bin: o que também está no download da atualização, igual, pode ser consertado por ele
            foreach (var d in esperado.Values) { ArquivoManifesto a; if (d.Baixar == null && d.DaBase && !d.Marcador && doMan.TryGetValue(d.Rel, out a) && a.sha256.Equals(d.Sha, StringComparison.OrdinalIgnoreCase)) d.Baixar = a; }
            if (man != null && inst.arquivos.Count > 0)
            {
                foreach (var p in man.patches) { foreach (var k in p.marcadores) { string rel = Caminhos.Normal(k.caminho); esperado[rel] = new Defeito { Rel = rel, Bytes = k.bytes, Marcador = true }; } foreach (var c in p.apagados) esperado.Remove(Caminhos.Normal(c)); }
                foreach (var c in man.remover) esperado.Remove(Caminhos.Normal(c));
            }
            foreach (var l in Mudanca.Examinar(Jogo.Pasta).Erradas) r.Defeitos.Add(new Defeito { Rel = l.Destino, Ligacao = true, Motivo = "ligação de pasta: " + l.Caso });

            long total = Math.Max(1, esperado.Values.Where(x => !x.Marcador).Sum(x => Math.Max(0, x.Bytes))), feito = 0; int lado = 0;
            foreach (var d in esperado.Values)
            {
                parar.ThrowIfCancellationRequested();
                int agora = Environment.TickCount;
                if (agora - lado > 100) { lado = agora; andar((double)feito / total, string.Format(Textos.T("{0:N0} de {1:N0} arquivos"), r.Conferidos, esperado.Count)); }
                r.Conferidos++;
                var fi = new FileInfo(Jogo.Em(d.Rel));
                if (!fi.Exists) d.Motivo = "não existe";
                else if (d.Marcador) { if (fi.Length != d.Bytes) { if (!SoDoPacote(d.Rel) && Nativo.Ocupacao(fi.FullName) > 0) r.Gerados++; else d.Motivo = "marcador com tamanho errado"; } }
                else if (!config.Contains(d.Rel) && (d.Bytes >= 0 && fi.Length != d.Bytes || !Hash.Arquivo(fi.FullName).Equals(d.Sha, StringComparison.OrdinalIgnoreCase)))
                { if (MudaSozinho(d.Rel) && fi.Length > 0) r.Gerados++; else d.Motivo = "conteúdo diferente"; }
                if (!d.Marcador) feito += Math.Max(0, d.Bytes);
                if (d.Motivo != null) { r.Defeitos.Add(d); Registro.Linha("com defeito: " + d.Rel + " (" + d.Motivo + ")"); }
            }
            var exe = ExeJogo.Analisar(Jogo.Em("fifa14.exe")); Registro.Linha(exe.ToString());
            if (exe.Serve && exe.Tipo != TipoExe.Laa) r.Defeitos.Add(new Defeito { Rel = "fifa14.exe", Exe = true, Motivo = "sem o LAA" });
            else if (!exe.Serve) { r.Pendentes.Add("fifa14.exe"); r.Exe = exe; }
            andar(1, "");
            Registro.Linha(string.Format("verificação: {0} conferidos, {1} mudados pelo jogo, {2} com defeito", r.Conferidos, r.Gerados, r.Defeitos.Count));
            return r;
        }

        /// Refaz só o que Verificar achou. O arquivo errado vai para mods\FB27_BACKUP\reparo-<data>.
        public static void Reparar(ResultadoReparo r, string pastaDasPartes, Action<double, string> andar, CancellationToken parar)
        {
            string guarda = Jogo.Em(@"mods\FB27_BACKUP\reparo-download");   // cada .zip da atualização desce uma vez só
            try { Reparar(r, pastaDasPartes, guarda, andar, parar); }
            finally { try { if (Directory.Exists(guarda)) Directory.Delete(guarda, true); } catch (IOException e) { Registro.Linha("sobra do reparo: " + e.Message); } }
        }

        static Dictionary<string, string> Lista(Fonte f) { var l = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var a in f.Manifesto.arquivos) if (!a.marcador) l[Caminhos.Normal(a.caminho)] = a.sha256; return l; }
        static bool DaFonte(Dictionary<string, string> l, Defeito d) { string s; return l != null && d.Bytes >= 0 && l.TryGetValue(d.Rel, out s) && s.Equals(d.Sha, StringComparison.OrdinalIgnoreCase); }

        static void Reparar(ResultadoReparo r, string pastaDasPartes, string guarda, Action<double, string> andar, CancellationToken parar)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.T("Feche o FIFA 14 primeiro"));
            string bk = Jogo.Em(@"mods\FB27_BACKUP\reparo-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")), tmp = Jogo.Em(@"mods\FB27_BACKUP\reparo.tmp");
            Fonte fonte = null; bool tentou = false; int i = 0;
            if (r.Defeitos.Any(x => x.Ligacao))   // primeiro as pastas: os arquivos passam por elas
            {
                var m = Mudanca.Examinar(Jogo.Pasta); m.Refazer(null, parar); r.Reparados += m.Refeitas;
                var ficou = new HashSet<string>(m.Erradas.Select(x => x.Destino)); r.Pendentes.AddRange(ficou); r.Defeitos.RemoveAll(x => x.Ligacao && !ficou.Contains(x.Rel));
            }
            Fonte serv = null; bool tentouServ = false; Dictionary<string, string> tem = null, temServ = null;   // caminho -> SHA-256 do que cada fonte tem
            foreach (var d in r.Defeitos.Where(x => !x.Ligacao).ToList())
            {
                parar.ThrowIfCancellationRequested();
                andar((double)i++ / r.Defeitos.Count, d.Rel);
                string dest = Jogo.Em(d.Rel);
                try
                {
                    if (d.Exe) { new Motor(Jogo.Pasta, null) { Log = Registro.Linha }.RefazerLaa(); r.Defeitos.Remove(d); r.Reparados++; continue; }
                    if (File.Exists(tmp)) File.Delete(tmp);
                    Directory.CreateDirectory(Path.GetDirectoryName(tmp));
                    if (d.Marcador) Nativo.CriarMarcador(tmp, d.Bytes);
                    else if (d.DoBig != null)
                    {
                        KeyValuePair<long, long> e; if (!Big.Indice(Jogo.Em(d.DoBig.big)).TryGetValue(Caminhos.Normal(d.DoBig.nome), out e)) throw Erros.Big("falta " + d.DoBig.nome, d.DoBig.big);
                        Big.Copiar(Jogo.Em(d.DoBig.big), e.Key, e.Value, tmp); if (!Hash.Arquivo(tmp).Equals(d.Sha, StringComparison.OrdinalIgnoreCase)) throw Erros.Big("diferente: " + d.DoBig.nome, d.DoBig.big);
                    }
                    else if (d.Bytes < 0 && d.Baixar == null) throw new IOException(Textos.T("Use Procurar atualização para baixar de novo"));
                    else
                    {
                        if (!tentou && d.DaBase) { tentou = true; if (!string.IsNullOrEmpty(pastaDasPartes) && Directory.Exists(pastaDasPartes)) try { var fl = Fonte.Abrir(pastaDasPartes); if (fl.Info == null || Partes.Problemas(pastaDasPartes, fl.Info).Count == 0) { fonte = fl; tem = Lista(fl); } }
                            catch (Exception e) { Registro.Linha("a pasta dos .bin não serve: " + e.Message); } }
                        if (d.Baixar == null && !DaFonte(tem, d) && !tentouServ) { tentouServ = true; try { serv = Fluxo.DoServidor(r.Manifesto, guarda, parar); temServ = Lista(serv); }
                            catch (Exception e) when (!(e is OperationCanceledException) && !Diagnostico.DiscoCheio(e)) { Registro.Linha("reparo sem o servidor: " + e.Message); } }
                        var de = DaFonte(tem, d) ? fonte : d.Baixar == null && DaFonte(temServ, d) ? serv : null;
                        if (de != null) using (var s = de.Ver(d.Rel)) Hash.CopiarConferindo(s, d.Rel, tmp, d.Sha, d.Bytes, n => parar.ThrowIfCancellationRequested());
                        else if (d.Baixar == null) { if (serv == null) { r.FaltamPartes = true; continue; } throw new IOException(Textos.T("Use Procurar atualização para baixar de novo")); }
                        else if (!Atualizador.Rebaixar(d.Baixar, r.Manifesto, tmp, guarda, parar)) throw new IOException(T("Sem resposta do servidor. Confira a internet e tente de novo."));
                    }
                    if (File.Exists(dest)) { string b = Path.Combine(bk, d.Rel.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(b)); File.SetAttributes(dest, FileAttributes.Normal); File.Move(dest, b); }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Move(tmp, dest);
                    r.Defeitos.Remove(d); r.Reparados++; Registro.Linha("reparado: " + d.Rel);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) when (Diagnostico.DiscoCheio(e)) { throw; }
                catch (Exception e) { Registro.Linha("não reparado: " + d.Rel + ": " + e.Message); r.Pendentes.Add(d.Rel); }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
            }
        }
    }
}
