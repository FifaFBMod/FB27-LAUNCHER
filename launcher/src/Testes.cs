#if TESTE
// Linha de comando do build de teste (chave de teste, Documentos falsos por FB27_TESTE_DOCS, servidor falso por FB27_TESTE_URL).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FB27Instalador;

namespace FB27Launcher
{
    static class Testes
    {
        static void E(string s) { Console.WriteLine(s); }

        public static int Rodar(string[] a)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                switch (a.Length == 0 ? "" : a[0])
                {
                    case "--juncao":
                        Nativo.CriarJuncao(a[1], a[2]); E("alvo lido: " + Nativo.AlvoJuncao(a[1])); Nativo.RemoverJuncao(a[1]);
                        E("removida: " + !Directory.Exists(a[1]) + ", alvo intacto: " + Directory.Exists(a[2])); return 0;
                    case "--conferir":
                        var r = new Motor(a[1], Fonte.Abrir(a[2])).Conferir(); foreach (var c in r) E(c.ToString()); return r.Any(c => c.Nivel == Nivel.Erro) ? 2 : 0;
                    case "--instalar":
                    case "--instalar-cancelando":
                        var cts = new CancellationTokenSource(); string limite = a.Length > 3 ? a[3] : null; int ult = -1;
                        string av = Fluxo.Instalar(a[1], a[2], (i, f, t) => { if (i != ult) E("etapa " + (ult = i) + " " + t); else if (Environment.GetEnvironmentVariable("FB27_TESTE_TEXTOS") != null) E("  " + t); if (limite == i.ToString() && f >= double.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture)) cts.Cancel(); }, cts.Token);
                        E("INSTALADO " + Atualizador.LerInstalado().versao + (av == null ? "" : " AVISO " + av)); return 0;
                    case "--desinstalar": Fluxo.Desinstalar(a[1], (i, f, t) => { }); E("DESINSTALADO"); return 0;
                    case "--atualizar":
                        Jogo.Pasta = a[1]; var m = Atualizador.Procurar(); Fluxo.Atualizar(m, (i, f, t) => { }, CancellationToken.None); E("ATUALIZADO " + Atualizador.LerInstalado().versao + ", pendentes " + Atualizador.Pendentes(m).Count); return 0;
                    case "--voltar": Jogo.Pasta = a[1]; Atualizador.VoltarAnterior(); E("VOLTOU " + Atualizador.LerInstalado().versao); return 0;
                    case "--verificar":
                    case "--reparar":
                        Jogo.Pasta = a[1]; var v = Reparo.Verificar((f, t) => { }, CancellationToken.None);
                        E("conferidos " + v.Conferidos + ", gerados " + v.Gerados + ", defeitos " + v.Defeitos.Count + ", pendentes " + v.Pendentes.Count); foreach (var d in v.Defeitos.Take(60)) E("  " + d.Rel + ": " + d.Motivo);
                        if (a[0] == "--reparar") { v.Pendentes.Clear(); Reparo.Reparar(v, a.Length > 2 ? a[2] : null, (f, t) => { }, CancellationToken.None); E("reparados " + v.Reparados + ", restam " + v.Defeitos.Count + ", exe " + (v.Exe == null ? "ok" : v.Exe.Motivo) + ", faltam partes " + v.FaltamPartes); }
                        return v.Defeitos.Count == 0 ? 0 : 4;
                    case "--salvar-saves": Jogo.Pasta = a[1]; var s = Saves.Copiar("teste", a.Length > 2, null); E(s == null ? "SEM SAVES" : "COPIA " + s.quando + " itens " + s.itens.Count + ", total " + Saves.Lista().Count); return 0;
                    case "--voltar-saves": Jogo.Pasta = a[1]; Saves.Voltar(Saves.Lista().First(x => x.quando == a[2])); E("SAVES DE VOLTA"); return 0;
                    case "--opcoes":   // aplica cada predefinição e o contrário das chaves do mod; o Python confere os arquivos
                        Jogo.Pasta = a[1]; var g = Opcoes.Graficos(); E("atual " + g.Atual); if (a.Length > 2) { g.Aplicar(a[2]); g.Salvar(); E("salvo " + Opcoes.Graficos().Atual); }
                        var o = Opcoes.Mod(); foreach (var x in o.Todas) E("  " + x.Nome + " = " + (x.Falta ? "falta" : x.Itens != null && x.Valor >= 0 ? x.Itens[x.Valor] : x.Valor.ToString()));
                        if (a.Length > 3) { foreach (var x in o.Todas) if (!x.Falta) x.Valor = x.Itens == null ? 1 - x.Valor : x.Itens.Length - 1; o.Salvar(); foreach (var x in Opcoes.Mod().Todas) E("  > " + x.Nome + " = " + (x.Falta ? "falta" : x.Itens != null ? x.Itens[x.Valor] : x.Valor.ToString())); }
                        return 0;
                    case "--registros":   // <jogo> <pasta do zip> [sem-quedas]
                        { Jogo.Pasta = a[1]; var lz = Fluxo.Registros(); foreach (var i in lz.Itens) E("  " + i.Nome + " " + i.Bytes + (i.Queda ? " queda" : "")); E("fora " + lz.QuedasFora + ", grandes " + lz.Grandes); E(Fluxo.JuntarRegistros(a[2], lz.Itens.Where(i => a.Length < 4 || !i.Queda))); return 0; }
                    case "--exe": foreach (var id in new[] { "pt", "en", "es" }) { Textos.Idioma = id; var ex = ExeJogo.Analisar(a[1]); E(id + " " + ex.Tipo + " serve=" + ex.Serve + " " + ex.Motivo); if (id == "pt") E(ex.ToString()); } return 0;
                    case "--mudou":   // <jogo> [refazer] [atalhos]
                        { Jogo.Pasta = a[1]; var mu = Mudanca.Examinar(a[1]); foreach (var l in mu.Erradas) E("  " + l.Destino + " " + l.Caso); E("erradas " + mu.Erradas.Count + ", antes " + mu.Antes + ", atalhos " + mu.Atalhos.Count);
                          if (a.Contains("refazer")) { mu.Refazer(null, CancellationToken.None); E("refeitas " + mu.Refeitas + ", restam " + mu.Erradas.Count); }
                          if (a.Contains("atalhos")) { mu.CorrigirAtalhos(); E("atalhos restam " + mu.Atalhos.Count); } return 0; }
                    case "--abrir": Jogo.Achar(); E("pasta=" + Jogo.Pasta + "."); return 0;
                    case "--abridor": { Jogo.Pasta = a[1]; string n1 = Abridor.Ligar(), e1 = Jogo.Escolhido(); E("ligou=" + n1 + " de novo=" + Abridor.Ligar() + " abre=" + (e1 == "" ? "fifa14.exe" : e1)); return 0; }
                    case "--abridor-de-fora":   // aberto de outra pasta: sem aviso e sem gravar; ao clicar em Jogar, avisa antes de abrir. Nada é aberto.
                        { var af = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Jogo.Pasta = a[1]; var tf = Nova(); tf.Comecar(a[1], a[1]); tf.Show(); tf.Ligar(); Esperar(2500);
                          E("aviso ao abrir: " + (Achar<TextBlock>(tf, x => x.Text == "Como o jogo abre") != null) + ", no ini: " + Jogo.Escolhido() + "."); Clicar(tf, "Jogar"); Ver(tf, "Como o jogo abre"); E("ao clicar em Jogar: " + Jogo.Escolhido()); tf.Close(); return 0; }
                    case "--tem-mod": E("tem=" + Jogo.TemMod(a[1])); return 0;
                    case "--abas": return Abas(a[1]);
                    case "--cliques-abridor": return CliquesAbridor(a[1], a[2]);
                    case "--explicar": return Explicacoes();
                    case "--atalho": if (a.Length > 2) Atalho.Gravar(a[1], a[2], Path.GetDirectoryName(a[2])); E("alvo=" + Atalho.Alvo(a[1])); return 0;
                    case "--telas-novas": return TelasNovas(a[1], a[2], a[3], a[4]);
                    case "--cliques-novos": return CliquesNovos(a[1], a[2], a[3]);
                    case "--recusas": return Recusas();
                    case "--janela":   // janela real por alguns segundos, com variações de desenho
                        { var ap = new Application(); var tj = new Tela(); string mo = a[3];
                          if (mo.Contains("s")) RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                          if (mo.Contains("g")) TextOptions.SetTextRenderingMode(tj, TextRenderingMode.Grayscale);
                          if (mo.Contains("r")) tj.UseLayoutRounding = false;
                          if (mo.Contains("p")) tj.SnapsToDevicePixels = true;
                          Jogo.Pasta = a[1]; tj.Comecar(a[1], a[2]); if (a.Length > 4) tj.Desenhar(int.Parse(a[4])); var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7) }; tm.Tick += (s2, e2) => tj.Close(); tm.Start(); ap.Run(tj); return 0; }
                    case "--trocar": Jogo.Pasta = a[1]; var ml = Atualizador.Procurar(); E("tem novo: " + Fluxo.TemLauncherNovo(ml)); Fluxo.TrocarLauncher(ml); E("TROCADO"); return 0;
                    case "--baixar":   // <url> <sha256> <bytes> <destino>: continua do que já está em destino
                        { var ab2 = new ArquivoManifesto { caminho = "x", sha256 = a[2], bytes = long.Parse(a[3]), mirrors = new List<string> { a[1] } }; bool bom = Atualizador.BaixarDosMirrors(ab2, a[4], CancellationToken.None, n => { });
                          E("baixou " + bom + ", vieram da internet " + Atualizador.Recebidos + " de " + ab2.bytes); return bom ? 0 : 1; }
                    case "--de-fora":   // <jogo com launcher antigo> <pasta de onde abriu> <foto>: troca o antigo e atualiza sem nenhum clique
                        { var ad = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Jogo.Achar(); E("achou sozinho: " + (Jogo.Pasta != null)); var td = Nova(); td.Comecar(null, a[2]); td.Show(); td.Ligar(); Ver(td, "Escolher a pasta do jogo", true);
                          Jogo.Pasta = a[1]; td.Comecar(a[1], a[2]); td.Ligar(); Ver(td, "Atualização concluída"); Foto(td, a[3]); E("mod " + Atualizador.LerInstalado().versao); td.Close(); return 0; }
                    case "--cliques-baixar":   // <jogo limpo> <pasta vazia> <saída>: a primeira vez sem nenhum .bin
                        { var ab = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Directory.CreateDirectory(a[3]);
                          foreach (var id in new[] { "en", "es", "pt" }) { Textos.Idioma = id; Jogo.Pasta = a[1]; var tb = Nova(); tb.Comecar(a[1], a[2]); tb.Show(); Foto(tb, Path.Combine(a[3], id + "-b1-baixar.png"), 2500); Chamar(tb, "Creditos"); Foto(tb, Path.Combine(a[3], id + "-b2-creditos.png"));
                            if (id == "pt") { Chamar(tb, "SemCaixa"); Clicar(tb, "Baixar e instalar"); Foto(tb, Path.Combine(a[3], "pt-b3-baixando.png"), 6000); Ver(tb, "Instalação concluída"); Foto(tb, Path.Combine(a[3], "pt-b4-pronto.png")); } tb.Close(); }
                          E("sem tradução: " + string.Join(" | ", Textos.Faltando)); E("INSTALADO " + Atualizador.LerInstalado().versao); return 0; }
                    case "--cliques": return Cliques(a[1], a[2], a[3]);
                    case "--capturas": return Capturas(a[1], a[2], a[3], a[4], a[5]);
                }
                E("comando desconhecido"); return 1;
            }
            catch (OperationCanceledException) { E("CANCELADO (desfeito)"); return 3; }
            catch (Exception e) { E("ERRO: " + Diagnostico.Explicar(e)); if (Environment.GetEnvironmentVariable("FB27_TESTE_PILHA") != null) E(e.ToString()); return 1; }
        }

        // cada tipo de erro do Windows e do .NET, nas três línguas: nenhum pode mostrar o texto original
        static int Explicacoes()
        {
            Func<int, IOException> io = c => new IOException("TEXTO DO WINDOWS", unchecked((int)0x80070000) | c);
            var l = new Dictionary<string, Exception> { { "disco cheio", io(0x70) }, { "disco cheio 2", io(0x27) }, { "CRC", io(0x17) }, { "em uso", io(0x20) }, { "antivirus", io(0xE1) }, { "acesso", new UnauthorizedAccessException("TEXTO DO WINDOWS") }, { "win32 5", new System.ComponentModel.Win32Exception(5, "TEXTO DO WINDOWS") },
                { "cancelou UAC", new System.ComponentModel.Win32Exception(0x4C7, "TEXTO DO WINDOWS") }, { "internet", new System.Net.WebException("TEXTO DO WINDOWS") }, { "sumiu", new FileNotFoundException("TEXTO DO WINDOWS") }, { "pasta sumiu", new DirectoryNotFoundException("TEXTO DO WINDOWS") }, { "fim", new EndOfStreamException("TEXTO DO WINDOWS") }, { "outro", new InvalidCastException("TEXTO DO WINDOWS") } };
            int ruim = 0;
            foreach (var kv in l)
            {
                var v = new List<string>(); foreach (var id in new[] { "pt", "en", "es" }) { Textos.Idioma = id; v.Add(Diagnostico.Explicar(kv.Value)); }
                bool ok = v.Distinct().Count() == 3 && (kv.Key == "outro" || !v.Any(s => s.Contains("TEXTO DO WINDOWS"))); if (!ok) ruim++;
                E((ok ? "ok " : "FALHA ") + kv.Key + ": " + string.Join(" | ", v));
            }
            return ruim;
        }

        static Tela Nova() { return new Tela { WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false }; }
        static void Chamar(Tela t, string m, params object[] p) { typeof(Tela).GetMethod(m, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Invoke(t, p); }

        // --telas-novas <jogo com mod> <pasta com um jogo por tipo de exe> <partes> <saída>
        static int TelasNovas(string com, string exes, string partes, string saida)
        {
            Directory.CreateDirectory(saida); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Exception erro = null; app.DispatcherUnhandledException += (s, e) => { erro = e.Exception; e.Handled = true; };
            foreach (var id in new[] { "pt", "en", "es" })
            {
                Textos.Idioma = id; Jogo.Pasta = com; string p = Path.Combine(saida, id + "-"); var t = Nova(); t.Comecar(com, partes); t.Show();
                const string antes = @"C:\Users\Jogador\Downloads\FIFA 14\Game", agora = @"D:\Jogos\FIFA 14\Game";
                Chamar(t, "MudouDePasta", new Mudanca { Antes = antes, Agora = agora, Refeitas = 14 }, null); Foto(t, p + "n1-mudou.png");
                Chamar(t, "MudouDePasta", new Mudanca { Antes = antes, Agora = agora, Refeitas = 14, Atalhos = { @"C:\Users\Jogador\Desktop\FB27.lnk", @"C:\Users\Jogador\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\FB27.lnk" } }, null); Foto(t, p + "n2-mudou-atalhos.png");
                Chamar(t, "MudouDePasta", new Mudanca { Antes = antes, Agora = agora, Erradas = { new Ligacao { Destino = "plugins", Fonte = "mods/FB27_CORE/plugins", Caso = Caso.PastaComArquivos } } }, null); Foto(t, p + "n3-copiado.png");
                Chamar(t, "MudouDePasta", new Mudanca { Antes = antes, Agora = agora }, new UnauthorizedAccessException()); Foto(t, p + "n4-sem-permissao.png");
                Jogo.Pasta = null; { var tn = Nova(); tn.Comecar(null, partes); tn.Show(); tn.Ligar(); Foto(tn, p + "n5-escolher-pasta.png", 1500); tn.Close(); } Jogo.Pasta = com;
                t.Comecar(com, partes);
                t.Relatar(); Foto(t, p + "n7-zip.png", 1200);
                Chamar(t, "MostrarZip", new Fluxo.ListaZip { Itens = Fluxo.Registros().Itens.Where(i => !i.Queda).ToList() }); Foto(t, p + "n8-zip-sem-queda.png");
                Chamar(t, "Resultado", new ResultadoReparo { Exe = ExeJogo.Analisar(Path.Combine(exes, "outra-versao", "fifa14.exe")), Pendentes = { "fifa14.exe" } }); Foto(t, p + "n9-verificar-exe.png");
                t.Tarefa(Textos.T("Instalando"), new[] { "Conferir os arquivos", "Guardar os originais", "Montar o mod", "Atualizar para a mais recente", "Finalizar" }, new[] { .3, .03, .57, .07, .03 }, "", true, (an, tk) => { an(2, .4, ""); throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070)); }, "", null, () => t.Desenhar(0)); Foto(t, p + "n10-disco-cheio.png", 500);
                foreach (var x in new[] { "outra-versao", "codigo-mudado", "sem-assinatura" }) { Jogo.Pasta = Path.Combine(exes, x); t.Comecar(Jogo.Pasta, partes); Foto(t, p + "n11-exe-" + x + ".png", 1500); }
                t.Close();
            }
            E("sem tradução: " + string.Join(" | ", Textos.Faltando)); if (erro != null) { E("ERRO na tela: " + erro); return 1; } E("telas prontas"); return 0;
        }

        // os cliques: --cliques-novos <jogo movido, com atalho> <jogo copiado> <pasta do zip>
        static int CliquesNovos(string movido, string copiado, string zips)
        {
            Exception erro = null; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { erro = e.Exception; e.Handled = true; };
            var t = Nova(); Jogo.Pasta = movido; t.Comecar(movido, movido); t.Show(); t.Ligar(); Ver(t, "O jogo mudou de pasta"); Clicar(t, "Corrigir os atalhos"); Ver(t, "Atalhos corrigidos"); Clicar(t, "Continuar"); E("erradas depois: " + Mudanca.Examinar(movido).Erradas.Count);
            t.Relatar(); Ver(t, "O que vai no arquivo"); Clicar(t, "Criar arquivo"); for (int i = 0; i < 100 && Directory.GetFiles(zips, "*.zip").Length == 0; i++) Esperar(100); Esperar(300); E("zips: " + Directory.GetFiles(zips, "*.zip").Length); t.Close();
            t = Nova(); Jogo.Pasta = copiado; t.Comecar(copiado, copiado); t.Show(); t.Ligar(); Clicar(t, "Arrumar agora"); for (int i = 0; i < 100 && Mudanca.Examinar(copiado).Erradas.Count > 0; i++) Esperar(100); Esperar(800); E("copiado, erradas depois: " + Mudanca.Examinar(copiado).Erradas.Count); t.Close();
            if (erro != null) throw erro; E("cliques prontos"); return 0;
        }

        // o aviso de que o jogo abre por outro programa, nas três línguas, e os dois botões. Nada é aberto.
        /// Tempo de cada troca de aba, do clique até a tela desenhada, e o do botão Jogar depois de o launcher abrir.
        static int Abas(string jogo)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Jogo.Pasta = jogo;
            var w = System.Diagnostics.Stopwatch.StartNew(); Motor.LerRecibo(jogo); E("recibo inteiro " + w.ElapsedMilliseconds + " ms, " + new FileInfo(Path.Combine(jogo, Motor.ArqRecibo)).Length + " bytes");
            var t = Nova(); t.Comecar(jogo, jogo); t.Show(); Esperar(1500);
            for (int v = 1; v <= 3; v++) for (int i = 1; i <= 5; i++) { w.Restart(); t.Desenhar(i % 5); t.UpdateLayout(); t.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.ContextIdle); E("aba " + i % 5 + " volta " + v + ": " + w.ElapsedMilliseconds + " ms"); }
            for (int i = 1; i <= 2; i++) { w.Restart(); int n = Mudanca.Examinar(jogo).Erradas.Count; E("ligacoes " + i + ": " + w.ElapsedMilliseconds + " ms, erradas " + n); }
            t.Close(); return 0;
        }

        static int CliquesAbridor(string jogo, string saida)
        {
            Exception erro = null; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { erro = e.Exception; e.Handled = true; }; Directory.CreateDirectory(saida);
            Jogo.Pasta = jogo; Tela t = null;
            foreach (var id in new[] { "en", "es", "pt" }) { Textos.Idioma = id; Config.Gravar("jogo", "executavel", ""); if (t != null) t.Close(); t = Nova(); t.Comecar(jogo, jogo); t.Show(); t.Ligar(); Ver(t, Textos.T("Como o jogo abre")); Foto(t, Path.Combine(saida, id + "-n12-abre-por-outro.png")); }
            E("no ini: " + Jogo.Escolhido()); Clicar(t, "Continuar"); Esperar(500); E("depois de Continuar: " + Jogo.Escolhido()); t.Close();
            Config.Gravar("jogo", "executavel", ""); t = Nova(); t.Comecar(jogo, jogo); t.Show(); t.Ligar(); Clicar(t, "Usar o fifa14.exe"); Esperar(500); E("depois de recusar: " + Jogo.Escolhido() + ", liga de novo: " + (Abridor.Ligar() ?? "não")); t.Close();
            E("sem tradução: " + string.Join(" | ", Textos.Faltando)); if (erro != null) throw erro; return 0;
        }

        static int Recusas()
        {
            int ruim = 0; Jogo.Pasta = Path.GetTempPath().TrimEnd('\\');
            foreach (var c in new[] { "../x", "mods/../../x", "C:/x", "plugins/x.asi", "data/movies/POW.vp6", "data/movies/../../bootflowoutro.vp6", "\\\\srv\\x", "fifa14.exe" })
            { bool ok = false; try { Atualizador.Local(c); } catch (InvalidOperationException) { ok = true; } E("recusado " + c + ": " + (ok ? "ok" : "FALHA")); if (!ok) ruim++; }
            return ruim;
        }

        static void Esperar(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }

        static void Foto(Tela t, string arq, int ms = 250)
        {
            Esperar(ms); var c = (FrameworkElement)((System.Windows.Controls.Viewbox)t.Content).Child;
            var b = new RenderTargetBitmap(1200, 740, 96, 96, PixelFormats.Pbgra32); var dv = new DrawingVisual(); using (var d = dv.RenderOpen()) d.DrawRectangle(new VisualBrush(c), null, new Rect(0, 0, 1200, 740)); b.Render(dv);
            var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(arq)) p.Save(s);
        }

        static T Achar<T>(DependencyObject o, Func<T, bool> f) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); var x = c as T; if (x != null && f(x)) return x; var r = Achar(c, f); if (r != null) return r; }
            return null;
        }

        static void Clicar(Tela t, string texto)
        {
            for (int i = 0; i < 100; i++)
            {
                var b = Achar<Button>(t, x => x.Content as string == texto && x.IsEnabled && x.IsVisible);
                if (b != null) { b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); E("clicou " + texto); Esperar(150); return; }
                Esperar(100);
            }
            throw new Exception("botão não apareceu: " + texto);
        }

        static void Ver(Tela t, string texto, bool botao = false) { if (botao) { for (int i = 0; i < 100; i++) { if (Achar<Button>(t, x => (x.Content as string) == texto) != null) { E("viu " + texto); return; } Esperar(100); } throw new Exception("botão não apareceu: " + texto); } for (int i = 0; i < 300; i++) { if (Achar<TextBlock>(t, x => x.Text == texto && x.IsVisible) != null) { E("viu " + texto); return; } Esperar(100); } throw new Exception("texto não apareceu: " + texto); }

        // os botões da janela, do começo ao fim: --cliques <jogo limpo> <partes> <saída>
        static int Cliques(string jogo, string partes, string saida)
        {
            Exception erro = null; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.DispatcherUnhandledException += (s, e) => { erro = e.Exception; e.Handled = true; };
            var t = new Tela { WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false }; Jogo.Pasta = jogo; t.Comecar(jogo, partes); t.Show();
            Clicar(t, "Instalar"); Ver(t, "Instalação concluída"); Foto(t, Path.Combine(saida, "c1-instalado.png")); Clicar(t, "Continuar"); Ver(t, "Versão instalada");
            t.Desenhar(4); Clicar(t, "Verificar"); Ver(t, "Tudo certo"); Foto(t, Path.Combine(saida, "c2-verificado.png")); Clicar(t, "Fechar");
            string f = Path.Combine(jogo, "mods/FB27_PACOTES/grande.fbig"); File.WriteAllText(f, "estragado");
            Clicar(t, "Verificar"); Ver(t, "1 arquivo com problema"); Foto(t, Path.Combine(saida, "c3-problema.png")); Clicar(t, "Reparar"); Ver(t, "Tudo certo"); Clicar(t, "Fechar");
            Clicar(t, "Abrir cópias"); Clicar(t, "Fazer cópia agora"); Ver(t, "Cópia feita agora");
            t.Desenhar(4); Clicar(t, "Desinstalar"); Clicar(t, "Confirmar e desinstalar"); Ver(t, "FB27 removido"); Foto(t, Path.Combine(saida, "c4-removido.png")); Clicar(t, "Fechar"); if (t.IsVisible) throw new Exception("a janela não fechou"); if (erro != null) throw erro; E("cliques prontos"); return 0;
        }

        // --capturas <jogo com mod> <jogo sem mod> <partes completas> <partes com falta> <saída>
        static int Capturas(string com, string sem, string partes, string falta, string saida)
        {
            Directory.CreateDirectory(saida); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Exception erro = null; app.DispatcherUnhandledException += (s, e) => { erro = e.Exception; e.Handled = true; };
            foreach (var id in new[] { "pt", "en", "es" })
            {
                Textos.Idioma = id; Jogo.Pasta = com; string p = Path.Combine(saida, id + "-");
                var t = new Tela { WindowStartupLocation = WindowStartupLocation.Manual, Left = -5000, Top = 0, ShowInTaskbar = false, ShowActivated = false }; t.Comecar(com, partes); t.Show();
                string[] n = { "1-inicio", "2-novidades", "3-graficos", "4-mod", "5-ferramentas" }; for (int i = 0; i < 5; i++) { t.Desenhar(i); Foto(t, p + n[i] + ".png"); }
                foreach (var m in new[] { "Copias", "Creditos" }) { typeof(Tela).GetMethod(m, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(t, null); Foto(t, p + "6-" + m.ToLower() + ".png"); }
                t.Desenhar(0);
                if (id == "pt" && Environment.GetEnvironmentVariable("FB27_TESTE_URL") != null) { t.Ligar(); Foto(t, p + "7-atualizacao.png", 2500); }
                Jogo.Pasta = sem; t.Comecar(sem, partes); Foto(t, p + "8-primeira-vez.png", 1500); t.Comecar(sem, falta); Foto(t, p + "9-falta-arquivo.png", 1500);
                var solta = new ManualResetEvent(false);
                t.Tarefa(Textos.T("Instalando"), new[] { "Conferir os arquivos", "Guardar os originais", "Montar o mod", "Atualizar para a mais recente", "Finalizar" }, new[] { .3, .03, .57, .07, .03 }, Textos.T("Se cancelar, tudo volta como estava antes."), true,
                    (an, tk) => { an(2, .4, string.Format(Textos.T("Montando {0}, {1:N0} de {2:N0} arquivos"), Textos.T("uniformes"), 42110, 109070)); solta.WaitOne(); throw new InvalidDataException(Textos.F("Download corrompido: baixe de novo {0}", "FB27-v0.1.0.parte04.bin")); }, "", null, () => t.Desenhar(0));
                Foto(t, p + "10-instalando.png", 500); solta.Set(); Foto(t, p + "11-erro.png", 500); t.Close();
            }
            E("sem tradução: " + string.Join(" | ", Textos.Faltando)); if (erro != null) { E("ERRO na tela: " + erro); return 1; } E("capturas prontas"); return 0;
        }
    }
}
#endif
