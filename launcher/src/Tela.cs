// A janela do launcher (WPF, sem arquivo .xaml por tela). Desenho aprovado em .PROJECT\sessoes\2026-12\launcher-0-2-0.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using FB27Instalador;
using Path = System.IO.Path;

namespace FB27Launcher
{
    class Tela : Window
    {
        const double W = 1200, H = 740;
        const string GitHub = "https://github.com/FifaFBMod/FB27-LAUNCHER", DiscordPadrao = "https://discord.gg/HRBd222F2";
        static readonly Brush T1 = C("#F4F5FB"), T2 = C("#B8BBD6"), T3 = C("#A9ADCC"), Ouro = C("#F2C14E"), Ok = C("#4CC38A"), Erro = C("#EF6A6E"), Linha = C("#29FFFFFF"), Fina = C("#14FFFFFF");
        static readonly BitmapImage Vidro = Img("vidro.png");
        static Brush C(string s) { var b = (Brush)new BrushConverter().ConvertFromString(s); b.Freeze(); return b; }
        static BitmapImage Img(string n) { return new BitmapImage(new Uri("pack://application:,,,/" + n)); }
        static string T(string s) { return Textos.T(s); }

        readonly Grid raiz = new Grid { Width = W, Height = H }, meio = new Grid { Margin = new Thickness(23, 5, 23, -5) }, sobre = new Grid();
        readonly StackPanel abas = new StackPanel { Orientation = Orientation.Horizontal };
        readonly Border abasCaixa; readonly TextBlock rodape; readonly StackPanel links = new StackPanel { Orientation = Orientation.Horizontal };
        readonly ResourceDictionary est;
        int aba; string pasta, arquivos; Manifesto man; List<ArquivoManifesto> pend; string avisoRodape;
        CancellationTokenSource parar; bool ocupado;
        public bool Reparando { get { return ocupado; } }

        public Tela()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("estilos.xaml")) est = (ResourceDictionary)XamlReader.Load(s);
            Resources = est;
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;   // pela placa de vídeo, em 125%, sobram riscos na borda dos recortes
            Title = "FB27 Launcher"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = C("#06071A");
            FontFamily = new FontFamily(new Uri("pack://application:,,,/"), "./#Knul"); FontWeight = FontWeights.Medium; FontSize = 16; Foreground = T1;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); UseLayoutRounding = true;
            try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/fb27.ico")); } catch (Exception) { }
            double e = Math.Min(1, Math.Min((SystemParameters.WorkArea.Width - 16) / W, (SystemParameters.WorkArea.Height - 16) / H));
            Width = W * e; Height = H * e; Content = new Viewbox { Child = raiz, Stretch = Stretch.Uniform };
            raiz.Children.Add(new Image { Source = Img("fundo.jpg"), Stretch = Stretch.Fill });
            var g = new Grid(); foreach (var a in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.RowDefinitions.Add(new RowDefinition { Height = a });
            raiz.Children.Add(g); raiz.Children.Add(sobre);

            // barra: arrastar, logo, minimizar e fechar
            var barra = new Grid { Background = Brushes.Transparent, Height = 90 };
            barra.MouseLeftButtonDown += (s, ev) => { if (ev.ButtonState == MouseButtonState.Pressed) DragMove(); };
            var lg = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 16, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            lg.Children.Add(new Image { Source = Img("logo.png"), Height = 74 });
            RenderOptions.SetBitmapScalingMode(lg.Children[0], BitmapScalingMode.HighQuality);
            lg.Children.Add(new TextBlock { Text = "Launcher", FontWeight = FontWeights.Bold, FontSize = 24, Margin = new Thickness(-7, 14, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            lg.Children.Add(new TextBlock { Text = Atualizador.VersaoLauncher, FontSize = 14, Foreground = T2, Margin = new Thickness(7, 21, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            barra.Children.Add(lg);
            var bj = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 16, 28, 0) };
            bj.Children.Add(Icone("M0,0 L12,0", "Minimizar", () => WindowState = WindowState.Minimized)); bj.Children.Add(Icone("M0,0 L12,12 M12,0 L0,12", "Fechar", Close));
            barra.Children.Add(bj); Lin(barra, 0); g.Children.Add(barra);

            abasCaixa = new Border { BorderBrush = Linha, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12, 12, 0, 0), Margin = new Thickness(28, 12, 28, 0), HorizontalAlignment = HorizontalAlignment.Left, Child = abas };
            abasCaixa.SizeChanged += (s, ev) => abasCaixa.Clip = new RectangleGeometry(new Rect(0, 0, ev.NewSize.Width, ev.NewSize.Height + 12), 12, 12);
            PorVidro(abasCaixa); Lin(abasCaixa, 1); g.Children.Add(abasCaixa);
            Lin(meio, 2); g.Children.Add(meio);
            var pe = new Grid { Margin = new Thickness(28, 10, 20, 10) };
            rodape = Tx("", 14, T2); rodape.VerticalAlignment = VerticalAlignment.Center; pe.Children.Add(rodape);
            links.HorizontalAlignment = HorizontalAlignment.Right; pe.Children.Add(links); Lin(pe, 3); g.Children.Add(pe);

            SourceInitialized += (s, ev) => { int r = 2; try { DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref r, 4); } catch (Exception) { } };
            Closing += Fechando;
            KeyDown += (s, ev) => { if (ev.Key == Key.Escape && sobre.Children.Count > 0 && sobre.Tag == null) sobre.Children.Clear(); };
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);

        void Fechando(object s, CancelEventArgs e)
        {
            if (!ocupado) return;
            e.Cancel = true; Avisar(T("Há uma tarefa em andamento. Cancele ou espere terminar"));
        }

        // ───────────────────────── peças ─────────────────────────

        static void Lin(UIElement e, int l) { Grid.SetRow(e, l); }
        static void Col(UIElement e, int c, int n = 1) { Grid.SetColumn(e, c); Grid.SetColumnSpan(e, n); }
        static TextBlock Tx(string t, double tam = 16, Brush cor = null, bool forte = false) { return new TextBlock { Text = t, FontSize = tam, Foreground = cor ?? T1, FontWeight = forte ? FontWeights.Bold : FontWeights.Medium, TextWrapping = TextWrapping.Wrap }; }
        static TextBlock H2(string t) { return Tx(t, 26, T1, true); }
        static TextBlock H3(string t) { var x = Tx(t, 19, T1, true); x.Padding = new Thickness(0, 0, 0, 8); return x; }
        static TextBlock M(string t) { var x = Tx(t, 15, T2); x.LineHeight = 21; return x; }

        static StackPanel Pilha(double vao, params UIElement[] f)
        {
            var p = new StackPanel(); foreach (var x in f) if (x != null) { if (p.Children.Count > 0) { var fe = (FrameworkElement)x; fe.Margin = new Thickness(fe.Margin.Left, fe.Margin.Top + vao, fe.Margin.Right, fe.Margin.Bottom); } p.Children.Add(x); }
            return p;
        }

        ButtonBase Bt(string t, string estilo, Action a)
        {
            var b = new Button { Content = t, Style = (Style)est[estilo] };
            b.Click += (s, e) => { try { a(); } catch (Exception ex) { Registro.Linha("ERRO: " + ex); Avisar(Diagnostico.Explicar(ex)); } };
            return b;
        }

        UIElement Icone(string d, string nome, Action a)
        {
            var b = Bt(null, "Link", a); b.Width = 40; b.Height = 32; b.Content = new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Stroke = T2, StrokeThickness = 1.6 };
            AutomationProperties.SetName(b, T(nome)); b.ToolTip = T(nome); return b;
        }

        /// O vidro é o fundo já desfocado e escurecido, encaixado na posição do painel.
        void PorVidro(Border b)
        {
            var br = new ImageBrush(Vidro) { ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill, TileMode = TileMode.None };
            b.Background = br;
            b.LayoutUpdated += (s, e) =>
            {
                if (!b.IsVisible || !raiz.IsAncestorOf(b)) return;
                Point p = b.TranslatePoint(new Point(0, 0), raiz); var r = new Rect(-p.X, -p.Y, W, H); if (br.Viewport != r) br.Viewport = r;
            };
        }

        Border V(UIElement corpo, UIElement pe = null, Thickness? respiro = null)
        {
            var g = new Grid(); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = corpo, Focusable = false }; ((FrameworkElement)corpo).Margin = new Thickness(0, 0, 6, 0);
            g.Children.Add(sc); if (pe != null) { Lin(pe, 1); ((FrameworkElement)pe).Margin = new Thickness(0, 12, 6, 0); g.Children.Add(pe); }
            var b = new Border { BorderBrush = Linha, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12), Padding = respiro ?? new Thickness(24, 20, 18, 20), Child = g };
            PorVidro(b); return b;
        }

        static UIElement Ch(string cor, bool cheio) { return new Rectangle { Width = 11, Height = 11, StrokeThickness = 2, Stroke = C(cor), Fill = cheio ? C(cor) : Brushes.Transparent, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new RotateTransform(45), Margin = new Thickness(5, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center }; }

        static Border Item(UIElement marca, string esq, string dir, Brush corDir)
        {
            var g = new Grid(); foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            if (marca != null) g.Children.Add(marca);
            var a = Tx(esq); Col(a, 1); g.Children.Add(a); if (dir != null) { var d = Tx(dir, 15, corDir ?? T2); d.Margin = new Thickness(12, 0, 0, 0); Col(d, 2); g.Children.Add(d); }
            return new Border { BorderBrush = Fina, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 9, 0, 9), Child = g };
        }
        static Border Kv(string a, string b) { var i = Item(null, a, b, T1); ((TextBlock)((Grid)i.Child).Children[0]).Foreground = T2; return i; }

        void Colunas(params double[] w) { meio.Children.Clear(); meio.RowDefinitions.Clear(); meio.ColumnDefinitions.Clear(); foreach (var x in w) meio.ColumnDefinitions.Add(new ColumnDefinition { Width = x < 10 ? new GridLength(x, GridUnitType.Star) : new GridLength(x + 10) }); }
        void Por(Border b, int l, int c, int nl = 1, int nc = 1) { Lin(b, l); Col(b, c, nc); Grid.SetRowSpan(b, nl); b.Margin = new Thickness(5); meio.Children.Add(b); }

        void Avisar(string t) { avisoRodape = t; Rodape(); }

        void Rodape()
        {
            rodape.Text = avisoRodape ?? T("Mod gratuito, venda proibida"); rodape.Foreground = avisoRodape == null ? T2 : T1; avisoRodape = null;
            links.Children.Clear();
            links.Children.Add(Bt(Textos.Idioma == "en" ? "English" : Textos.Idioma == "es" ? "Español" : "Português", "Link", () =>
            {
                if (ocupado) { Avisar(T("Há uma tarefa em andamento. Cancele ou espere terminar")); return; }
                Textos.Idioma = Textos.Idioma == "pt" ? "en" : Textos.Idioma == "en" ? "es" : "pt"; Config.Gravar("Launcher", "Idioma", Textos.Idioma); graf = null; mod = null; Desenhar();
            }));
            links.Children.Add(Bt("Discord", "Link", () => { string d = man != null && !string.IsNullOrEmpty(man.discord) ? man.discord : DiscordPadrao; Abrir(d); }));
            links.Children.Add(Bt(T("Créditos"), "Link", Creditos));
        }

        static void Abrir(string url) { Uri u; if (Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps) Process.Start(u.AbsoluteUri); }
        static void AbrirRegistro() { if (Registro.Arq != null) Process.Start("notepad.exe", "\"" + Registro.Arq + "\""); }

        /// Caixa por cima da janela. Sem resposta = Esc fecha.
        void Caixa(string titulo, UIElement corpo, double larg, double alt, params ButtonBase[] bts)
        {
            sobre.Children.Clear(); sobre.Tag = null;
            sobre.Children.Add(new Rectangle { Fill = C("#A606071A") });
            var pe = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var b in bts) { b.Margin = new Thickness(0, 0, 10, 0); pe.Children.Add(b); }
            var v = V(Pilha(14, H2(titulo), corpo), pe); v.Width = larg; if (alt > 0) v.Height = alt; v.VerticalAlignment = VerticalAlignment.Center; v.HorizontalAlignment = HorizontalAlignment.Center; v.MaxHeight = H - 60;
            KeyboardNavigation.SetTabNavigation(v, KeyboardNavigationMode.Cycle); sobre.Children.Add(v);
            if (bts.Length > 0) Dispatcher.BeginInvoke(new Action(() => bts[0].Focus()), System.Windows.Threading.DispatcherPriority.Loaded);
        }
        void SemCaixa() { sobre.Children.Clear(); }

        void Fundo(Action faz, Action<Exception> fim)
        {
            new Thread(() => { Exception x = null; try { faz(); } catch (Exception e) { x = e; Registro.Linha("ERRO: " + e); } Dispatcher.BeginInvoke(new Action(() => fim(x))); }) { IsBackground = true }.Start();
        }

        // ───────────────────────── entrada ─────────────────────────

        public void Comecar(string game, string arq)
        {
            pasta = game ?? Jogo.Pasta; arquivos = arq ?? AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (pasta != null) Jogo.Pasta = pasta;
            Desenhar();
        }

        /// Depois de aberta: pasta que mudou de lugar, DLLs trocadas pela Origin e atualização.
        public void Ligar()
        {
            if (pasta == null || !Jogo.TemMod(pasta)) return;
            Mudanca m = null; bool aberto = Jogo.Aberto();
            Fundo(() => { m = Mudanca.Examinar(pasta); if (!aberto && !m.TemCopias) m.Refazer(null, CancellationToken.None); }, x => { if (x != null || m.TemAlgo) MudouDePasta(m, x); else Seguir(); });
        }

        bool atualizarJa;   // o jogador baixou este launcher para trocar o antigo: a atualização do mod começa sozinha

        void Seguir()
        {
            SemCaixa(); if (Jogo.LauncherDentro && AbrePorOutro(Seguir)) return;   // aberto de outra pasta: só avisa se clicar em Jogar
            if (Fluxo.PorNoJogo()) atualizarJa = true; Config.Descarregar();
            Fundo(() => { var l = Dlls2013.Trocadas(); if (l.Count > 0) Dispatcher.BeginInvoke(new Action(() => PerguntarDlls(l))); }, x => { });
            if (Config.Ler("Atualizacao", "ProcurarAoAbrir", "1") != "0") Procurar(false);
        }

        // ───────────────────────── o jogo mudou de pasta ─────────────────────────

        ButtonBase ComoAdministrador(string arq) { return Bt(T("Abrir como administrador"), "BP", () => { try { Process.Start(new ProcessStartInfo(Fluxo.Eu, "--pasta \"" + pasta + "\" \"" + arq + "\"") { Verb = "runas", UseShellExecute = true }); Close(); } catch (Win32Exception) { } }); }

        void MudouDePasta(Mudanca m, Exception x)
        {
            if (ocupado) return;
            var p = new StackPanel(); Action<string> diz = t => { var l = M(t); l.Margin = new Thickness(0, p.Children.Count == 0 ? 0 : 12, 0, 0); p.Children.Add(l); };
            if (m != null && m.Mudou) { p.Children.Add(Kv(T("Antes"), m.Antes)); p.Children.Add(Kv(T("Agora"), m.Agora)); }
            var ruins = m == null ? new List<Ligacao>() : m.Erradas.Where(l => !l.TemConserto).ToList(); var bts = new List<ButtonBase>();
            if (x != null)
            {
                diz(T("O jogo mudou de pasta e o launcher não conseguiu refazer as ligações do mod.")); p.Children.Add(Quadro(Diagnostico.Explicar(x), null));
                if (x is UnauthorizedAccessException) bts.Add(ComoAdministrador(arquivos)); else bts.Add(Bt(T("Tentar de novo"), "BP", () => { SemCaixa(); Ligar(); }));
                bts.Add(Bt(T("Agora não"), "B", Seguir));
            }
            else if (m.TemCopias)
            {
                diz(string.Format(T("O jogo foi copiado, e ligações do mod viraram pastas comuns: {0}. O launcher passa para o mod o que mudou nelas e refaz as ligações. O que for trocado fica em mods\\FB27_BACKUP."), m.Erradas.Count(l => l.Caso == Caso.PastaComArquivos)));
                bts.Add(Bt(T("Arrumar agora"), "BP", () => Tarefa(T("Arrumando as pastas"), new[] { "Refazer as ligações" }, new[] { 1.0 }, T("Só muda a pasta do jogo."), true, (andar, t) => { m.Refazer((f, s) => andar(0, f, s), t); return null; }, T("Pastas arrumadas"), null, () => { Desenhar(0); Ligar(); }, null, () => { Desenhar(0); Ligar(); })));
                bts.Add(Bt(T("Agora não"), "B", Seguir));
            }
            else
            {
                if (m.Refeitas > 0) diz(string.Format(T("O mod guardava o caminho antigo nas ligações de pasta. O launcher já refez: {0}."), m.Refeitas));
                else if (m.Erradas.Any(l => l.TemConserto)) diz(T("As ligações do mod apontam para a pasta antiga. Feche o FIFA 14 e tente de novo."));
                foreach (var l in ruins) p.Children.Add(Quadro(l.Caso == Caso.SemFonte ? Textos.F("Falta a pasta {0}. Traga de novo a pasta completa do jogo.", l.Fonte) : Textos.F("A pasta {0} foi ligada por outro mod a {1}. O launcher não mexeu nela.", l.Destino, l.Alvo ?? "?"), null));
                if (m.Atalhos.Count > 0)
                {
                    diz(T("Estes atalhos ainda abrem a pasta antiga. Eles ficam fora da pasta do jogo e só mudam se você quiser."));
                    foreach (var a in m.Atalhos) p.Children.Add(Item(null, a, null, null));
                    bts.Add(Bt(T("Corrigir os atalhos"), "BP", () => { string ruim = null; try { m.CorrigirAtalhos(); } catch (Exception e) { Registro.Linha("ERRO: " + e); ruim = Diagnostico.Explicar(e); }
                        Caixa(ruim == null ? T("Atalhos corrigidos") : T("Corrigir os atalhos"), ruim == null ? (UIElement)M(T("Eles agora abrem o FB27 nesta pasta.")) : Quadro(ruim, null), 640, 0, Bt(T("Continuar"), "BP", Seguir)); })); bts.Add(Bt(T("Deixar como está"), "B", Seguir));
                }
                else if (m.Erradas.Any(l => l.TemConserto)) { bts.Add(Bt(T("Tentar de novo"), "BP", () => { SemCaixa(); Ligar(); })); bts.Add(Bt(T("Agora não"), "B", Seguir)); }
                else bts.Add(Bt(T("Continuar"), "BP", Seguir));
            }
            Caixa(m != null && !m.Mudou && x == null ? T("Pastas do mod") : T("O jogo mudou de pasta"), p, 760, 0, bts.ToArray());
        }

        void PerguntarDlls(List<string[]> l)
        {
            Caixa(T("Arquivos do jogo trocados"), Pilha(8, M(T("A Origin trocou arquivos do jogo pela versão de 2014. Com eles a carreira do FB27 não funciona.")), M(string.Join("\n", l.Select(d => Path.GetFileName(d[0]))))), 620, 0,
                Bt(T("Restaurar"), "BP", () => { Dlls2013.Restaurar(l); SemCaixa(); Avisar(T("Versão certa restaurada")); }), Bt(T("Agora não"), "B", SemCaixa));
        }

        void Procurar(bool avisar)
        {
            Manifesto m = null; List<ArquivoManifesto> p = null;
            Fundo(() => { m = Atualizador.Procurar(); p = Atualizador.CompararVersao(m.versao, Atualizador.LerInstalado().versao) > 0 ? Atualizador.Pendentes(m) : new List<ArquivoManifesto>(); }, x =>
            {
                if (x == null) { man = m; pend = p; graf = null; }
                if (ocupado || sobre.Children.Count > 0) return;
                if (atualizarJa && x == null) { atualizarJa = false; if (TemNova && !Fluxo.TemLauncherNovo(man)) { Atualizar(); return; } }
                if (aba <= 1 || avisar) Desenhar();
                if (x is Atualizador.AssinaturaInvalida) Avisar(T("A atualização não tem assinatura válida. Nada foi baixado"));
                else if (avisar) Avisar(x != null ? T("Sem resposta do servidor. Tente mais tarde") : TemNova ? string.Format(T("A {0} está disponível"), man.versao) : T("Você já está na mais recente"));
            });
        }

        bool TemNova { get { return man != null && pend != null && Atualizador.CompararVersao(man.versao, Atualizador.LerInstalado().versao) > 0; } }

        public void Desenhar(int a = -1)
        {
            if (a >= 0) aba = a;
            sobre.Children.Clear();
            bool tem = pasta != null && Jogo.TemMod(pasta);
            abasCaixa.Visibility = tem ? Visibility.Visible : Visibility.Collapsed;
            abas.Children.Clear();
            if (tem) for (int i = 0; i < 5; i++)
                {
                    int k = i; var r = new RadioButton { Content = T(new[] { "Início", "Novidades", "Gráficos", "Mod", "Ferramentas" }[i]).ToUpper(), Style = (Style)est["Aba"], IsChecked = i == aba, GroupName = "abas" };
                    r.Checked += (s, e) => { if (aba != k) { aba = k; Desenhar(); } }; abas.Children.Add(r);
                }
            Rodape();
            if (!tem) Novo(); else if (aba == 0) Inicio(); else if (aba == 1) Novidades(); else if (aba == 2) Ajustes(true); else if (aba == 3) Ajustes(false); else Ferramentas();
        }

        // ───────────────────────── Início ─────────────────────────

        void Inicio()
        {
            Colunas(1.35, 1, 1); meio.RowDefinitions.Add(new RowDefinition()); meio.RowDefinitions.Add(new RowDefinition());
            string v = Atualizador.LerInstalado().versao; bool nova = TemNova, lnc = Fluxo.TemLauncherNovo(man);
            var est1 = Tx(nova ? string.Format(T("A {0} está disponível"), man.versao) : man != null ? T("Mod na versão mais recente") : T("Atualizações ainda não conferidas"), 16, nova ? Ouro : man != null ? Ok : T2);
            UIElement pe;
            if (lnc) pe = Pilha(12, Bt(T("Atualizar o launcher"), "GO", TrocarLauncher), Bt(T("Jogar"), "B", Jogar));
            else if (nova) pe = Pilha(12, Bt(T("Atualizar e jogar"), "GO", Atualizar), Bt(string.Format(T("Jogar na {0}"), v), "B", Jogar), Tx(string.Format(T("Download de {0}. Os saves não são alterados"), Fluxo.Tam(Atualizador.TamanhoDownload(man, pend))), 14, T3));
            else pe = Pilha(12, Bt(T("Jogar"), "GO", Jogar), Bt(T("Procurar atualização"), "B", () => { Avisar(T("Procurando")); Procurar(true); }));
            Por(V(Pilha(8, M(T("Versão instalada")), Tx(v, 60, T1, true), est1), pe), 0, 0, 2);

            var nov = LerNovidades(); var n0 = nova ? null : nov.FirstOrDefault(x => x.Versao == v) ?? nov.FirstOrDefault();
            string notas = null; if (nova && man.notas != null && !man.notas.TryGetValue(Textos.Idioma, out notas)) man.notas.TryGetValue("pt", out notas);
            var itens = nova ? new List<string> { notas ?? "" } : n0 == null ? new List<string>() : n0.Grupos.SelectMany(g => g.Value).Take(3).ToList();
            var tudo = Bt(T("Ver tudo"), "B", () => Desenhar(1)); tudo.HorizontalAlignment = HorizontalAlignment.Left;
            Por(V(Pilha(10, new UIElement[] { H2(string.Format(T("Novidades da {0}"), nova ? man.versao : n0 != null ? n0.Versao : v)), new Border { Height = 0 } }.Concat(itens.Select(x => (UIElement)M(x))).ToArray()), tudo), 0, 1, 1, 2);
            graf = graf ?? Seguro(Opcoes.Graficos);
            Por(V(Pilha(0, H3(T("Este PC")), Kv(T("Placa"), Pc.Placa), Kv(T("Memória"), Pc.MemoriaTexto), Kv(T("Gráficos"), graf == null ? "?" : T(graf.Atual ?? "Personalizado"))), Bt(T("Ajustar gráficos"), "B", () => Desenhar(2))), 1, 1);
            var cop = Saves.Lista().FirstOrDefault();
            Por(V(Pilha(0, H3(T("Carreiras")), Kv(T("Saves"), Saves.Carreiras().ToString()), Kv(T("Última cópia"), cop == null ? T("Nenhuma") : Quando(Saves.Data(cop)))), Bt(T("Fazer cópia agora"), "B", CopiarAgora)), 1, 2);
        }

        static Opcoes Seguro(Func<Opcoes> f) { try { return f(); } catch (Exception e) { Registro.Linha("opções: " + e); return null; } }

        static string Quando(DateTime d) { string h = d.ToString("HH:mm"); return d.Date == DateTime.Today ? string.Format(T("Hoje, {0}"), h) : d.Date == DateTime.Today.AddDays(-1) ? string.Format(T("Ontem, {0}"), h) : d.ToString(Textos.Idioma == "en" ? "MMM d, HH:mm" : "dd/MM, HH:mm"); }

        void Jogar()
        {
            if (Jogo.Aberto()) { Avisar(T("O FIFA 14 já está aberto")); return; }
            if (Mudanca.Examinar(pasta).Erradas.Any(l => l.TemConserto)) { Ligar(); return; }   // sem as ligações o jogo fecha sozinho ao abrir
            if (AbrePorOutro(Jogar)) return;
            Jogo.Jogar(); Close();
        }

        /// O jogo desta pasta abre por outro programa: o launcher já ligou o botão Jogar a ele e avisa, uma vez só.
        bool AbrePorOutro(Action depois)
        {
            string n = Abridor.Ligar(); if (n == null) return false;
            Caixa(T("Como o jogo abre"), Pilha(12, M(string.Format(T("Esta cópia do FIFA 14 não é da Origin, e a pasta do jogo tem o {0}. O botão Jogar vai abrir o jogo por ele."), n)), M(T("Para mudar depois, edite a linha executavel= no FB27Launcher.ini, na pasta Game."))), 680, 0,
                Bt(T("Continuar"), "BP", () => { SemCaixa(); depois(); }), Bt(T("Usar o fifa14.exe"), "B", () => { Config.Gravar("jogo", "executavel", "fifa14.exe"); SemCaixa(); depois(); }));
            return true;
        }

        void CopiarAgora()
        {
            CopiaSave c = null; ocupado = true; Avisar(T("Copiando os saves"));
            Fundo(() => c = Saves.Copiar(T("Feita por você"), false, null), x => { ocupado = false; Desenhar(); Avisar(x != null ? Diagnostico.Explicar(x) : c == null ? T("Nenhum save encontrado") : T("Cópia feita agora")); });
        }

        void TrocarLauncher()
        {
            ocupado = true; Avisar(T("Baixando o launcher"));
            Fundo(() => Fluxo.TrocarLauncher(man), x => { ocupado = false; if (x != null) { Avisar(Diagnostico.Explicar(x)); return; } Process.Start(Fluxo.Eu, "--apos " + Process.GetCurrentProcess().Id); Close(); });
        }

        void Atualizar()
        {
            if (Jogo.Aberto()) { Avisar(T("Feche o FIFA 14 primeiro")); return; }
            var m = man;
            Tarefa(string.Format(T("Atualizando para a {0}"), m.versao), new[] { "Copiar os saves", "Baixar", "Conferir" }, new[] { .1, .8, .1 }, T("Se cancelar, fica a versão que você já tem."), true,
                (andar, p) => { Fluxo.Atualizar(m, andar, p); return null; }, T("Atualização concluída"), T("Se algo der errado, use Versão anterior em Ferramentas."), () => { pend = null; Procurar(false); Desenhar(0); }, Bt(T("Jogar"), "BP", Jogar));
        }

        // ───────────────────────── Novidades ─────────────────────────

        class Nov { public string Versao, Data; public List<KeyValuePair<string, List<string>>> Grupos = new List<KeyValuePair<string, List<string>>>(); }

        List<Nov> LerNovidades()
        {
            List<Dictionary<string, object>> l;
            var js = new JavaScriptSerializer();
            using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("novidades.json"), Encoding.UTF8)) l = js.Deserialize<List<Dictionary<string, object>>>(r.ReadToEnd());
            var m = man ?? Atualizador.Guardado("visto");
            if (m != null && m.novidades != null) { var tem = new HashSet<string>(m.novidades.Select(x => (string)x["versao"])); l = m.novidades.Concat(l.Where(x => !tem.Contains((string)x["versao"]))).ToList(); }
            var s = new List<Nov>();
            foreach (var d in l)
                try
                {
                    var n = new Nov { Versao = (string)d["versao"], Data = (string)d["data"] }; object g; if (!d.TryGetValue(Textos.Idioma, out g)) g = d["pt"];
                    foreach (var kv in (Dictionary<string, object>)g) n.Grupos.Add(new KeyValuePair<string, List<string>>(kv.Key, ((System.Collections.IEnumerable)kv.Value).Cast<object>().Select(x => x.ToString()).ToList()));
                    s.Add(n);
                }
                catch (Exception e) { Registro.Linha("novidade ilegível: " + e.Message); }
            s.Sort((a, b) => Atualizador.CompararVersao(b.Versao, a.Versao)); return s;
        }

        string novSel;
        void Novidades()
        {
            Colunas(230, 1); var l = LerNovidades(); string v = Atualizador.LerInstalado().versao; var sel = l.FirstOrDefault(x => x.Versao == novSel) ?? l.FirstOrDefault(); if (sel == null) return;
            var lista = new StackPanel();
            foreach (var n in l)
            {
                var k = n; var r = new RadioButton { Style = (Style)est["Ver"], IsChecked = n == sel, GroupName = "ver", Content = Pilha(2, Tx(n.Versao, 22, T1, true), Tx(DataTexto(n.Data) + (n.Versao == v ? ", " + T("instalada") : ""), 14, T3)) };
                r.Checked += (s, e) => { novSel = k.Versao; Novidades(); }; lista.Children.Add(r);
            }
            Por(V(lista, null, new Thickness(12)), 0, 0);
            var c = Pilha(4, H2("FB27 " + sel.Versao), Tx(DataTexto(sel.Data), 14, T3));
            foreach (var g in sel.Grupos) { var h = H3(g.Key); h.Margin = new Thickness(0, 20, 0, 2); c.Children.Add(h); foreach (var i in g.Value) c.Children.Add(Item(null, i, null, null)); }
            Por(V(c, null, new Thickness(30, 24, 24, 24)), 0, 1);
        }
        static string DataTexto(string iso) { DateTime d; return DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d) ? d.ToString(Textos.Idioma == "en" ? "MMM d, yyyy" : "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) : iso; }

        // ───────────────────────── Gráficos e Mod ─────────────────────────

        Opcoes graf, mod;
        void Ajustes(bool g)
        {
            Colunas(1, 300);
            if (g) graf = graf ?? Opcoes.Graficos(); else mod = mod ?? Opcoes.Mod();
            var o = g ? graf : mod; var ajuda = new StackPanel(); Action<Op> mostra = x => { ajuda.Children.Clear(); ajuda.Children.Add(H3(T(x.Nome))); var m = M(T(x.Ajuda)); m.Margin = new Thickness(0, 8, 0, 0); ajuda.Children.Add(m); if (x.Falta) { var f = Tx(T("O arquivo desta opção não está no jogo. Use Verificar e reparar."), 14, Ouro); f.Margin = new Thickness(0, 8, 0, 0); ajuda.Children.Add(f); } };
            StackPanel pre = null; Action marcar = () => { };
            if (g)
            {
                var gr = new UniformGrid { Columns = 2 }; var bs = new List<RadioButton>();
                foreach (var p in Opcoes.Predefinicoes) { string k = p; var r = new RadioButton { Content = T(p), Style = (Style)est["Seg"], GroupName = "pre", Margin = new Thickness(2) }; r.Click += (s, e) => { o.Aplicar(k); Ajustes(true); }; bs.Add(r); gr.Children.Add(r); }
                marcar = () => { string a = o.Atual; for (int i = 0; i < bs.Count; i++) bs[i].IsChecked = Opcoes.Predefinicoes[i] == a; };
                pre = Pilha(10, H3(T("Predefinição")), gr, Bt(T("Escolher pelo meu PC"), "B", () => { o.Aplicar(Pc.Indicado); Ajustes(true); Avisar(string.Format(T("{0} é o indicado para este PC"), T(Pc.Indicado))); }), new Border { Height = 1, Background = Linha, Margin = new Thickness(0, 6, 0, 0) });
            }
            var esq = new StackPanel(); Op prim = null; var linhas = new Dictionary<Op, FrameworkElement>();
            foreach (var gp in o.Grupos)
            {
                var h = H3(T(gp.Nome)); h.Margin = new Thickness(0, esq.Children.Count == 0 ? 0 : 14, 0, 4); esq.Children.Add(h);
                foreach (var x in gp.Ops) { prim = prim ?? x; var l = LinhaOp(x, mostra, () => { marcar(); if (!g) DependeVar(linhas, o); }); linhas[x] = l; esq.Children.Add(l); }
            }
            marcar(); mostra(prim); if (!g) DependeVar(linhas, o);
            Por(V(esq), 0, 0);
            var dir = new StackPanel(); if (pre != null) dir.Children.Add(pre); ajuda.Margin = new Thickness(0, pre == null ? 0 : 16, 0, 0); dir.Children.Add(ajuda);
            Por(V(dir, Pilha(8, Bt(T("Salvar"), "BP", () => { o.Salvar(); Avisar(T("Salvo")); }), Bt(T("Voltar ao padrão"), "B", () => { o.Padroes(); Ajustes(g); Avisar(T("Padrão marcado. Falta salvar")); }))), 0, 1);
        }

        static void DependeVar(Dictionary<Op, FrameworkElement> l, Opcoes o)
        {
            var v = o.Todas.First(x => x.Nome == "VAR"); var c = o.Todas.First(x => x.Nome == "Cenas do VAR"); bool pode = v.Valor == 1 && !c.Falta;
            l[c].IsEnabled = pode; l[c].Opacity = pode ? 1 : .55;
        }

        FrameworkElement LinhaOp(Op x, Action<Op> mostra, Action mudou)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            var n = Pilha(0, Tx(T(x.Nome)), x.EmTeste ? Tx(T("Em teste"), 14, Ouro) : null); n.VerticalAlignment = VerticalAlignment.Center; g.Children.Add(n);
            FrameworkElement c; bool pode = !x.EmTeste && !x.Falta;
            if (x.Tipo == Tipo.Lista) { var cb = new ComboBox { ItemsSource = x.Itens.Select(T).ToArray(), SelectedIndex = x.Valor }; cb.SelectionChanged += (s, e) => { x.Valor = cb.SelectedIndex; mudou(); }; c = cb; }
            else if (x.Tipo == Tipo.Botoes)
            {
                var ug = new UniformGrid { Rows = 1, Margin = new Thickness(-2, 0, -2, 0) };
                for (int i = 0; i < x.Itens.Length; i++) { int k = i; var r = new RadioButton { Content = T(x.Itens[i]), Style = (Style)est["Seg"], IsChecked = i == x.Valor, GroupName = x.Nome }; r.Checked += (s, e) => { x.Valor = k; mudou(); }; ug.Children.Add(r); }
                c = ug;
            }
            else if (x.Tipo == Tipo.Chave) { var ck = new CheckBox { Style = (Style)est["Sw"], IsChecked = x.Valor == 1 }; ck.Click += (s, e) => { x.Valor = ck.IsChecked == true ? 1 : 0; mudou(); }; c = ck; }
            else c = new Slider { Minimum = 0, Maximum = 100, Value = x.Valor };
            c.IsEnabled = pode; AutomationProperties.SetName(c, T(x.Nome)); c.VerticalAlignment = VerticalAlignment.Center; Col(c, 1); g.Children.Add(c);
            var b = new Border { Child = g, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(-10, 0, 0, 0), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, MinHeight = 46, Opacity = pode ? 1 : .55 };
            Action<bool> sobreEla = s => { b.Background = s ? C("#802E3278") : Brushes.Transparent; b.BorderBrush = s ? Linha : Brushes.Transparent; if (s) mostra(x); };
            b.MouseEnter += (s, e) => sobreEla(true); b.MouseLeave += (s, e) => { if (!b.IsKeyboardFocusWithin) sobreEla(false); }; b.IsKeyboardFocusWithinChanged += (s, e) => sobreEla((bool)e.NewValue || b.IsMouseOver);
            return b;
        }

        // ───────────────────────── Ferramentas ─────────────────────────

        void Ferramentas()
        {
            Colunas(1, 1, 1); meio.RowDefinitions.Add(new RowDefinition()); meio.RowDefinitions.Add(new RowDefinition());
            string ant = Atualizador.TemAnterior() ? Atualizador.VersaoAnterior() : null;
            Action<int, string, string, ButtonBase> f = (i, t, d, b) => { b.HorizontalAlignment = HorizontalAlignment.Left; Por(V(Pilha(10, H2(t), M(d)), b), i / 3, i % 3); };
            f(0, T("Verificar e reparar"), T("Confere todos os arquivos do mod e baixa ou remonta só os que estiverem errados"), Bt(T("Verificar"), "B", Verificar));
            f(1, T("Saves"), T("Cópia automática antes de cada atualização. Dá para voltar a qualquer uma"), Bt(T("Abrir cópias"), "B", Copias));
            f(2, T("Relatar um problema"), T("Junta registros, capturas e configurações em um arquivo para mandar no Discord"), Bt(T("Criar arquivo"), "B", Relatar));
            var bv = Bt(ant == null ? T("Voltar") : string.Format(T("Voltar para a {0}"), ant), "B", () => Caixa(string.Format(T("Voltar para a {0}?"), ant), M(T("Os arquivos da versão atual saem e os anteriores voltam. Os saves não são alterados.")), 560, 0,
                Bt(T("Voltar"), "BP", () => { Atualizador.VoltarAnterior(); graf = null; mod = null; Desenhar(0); Avisar(string.Format(T("O mod voltou para a {0}"), Atualizador.LerInstalado().versao)); }), Bt(T("Cancelar"), "B", SemCaixa))); bv.IsEnabled = ant != null;
            f(3, T("Versão anterior"), ant == null ? T("Aparece aqui depois da primeira atualização") : string.Format(T("Volta para a {0} sem baixar de novo"), ant), bv);
            f(4, T("Pasta do jogo"), pasta, Bt(T("Abrir pasta"), "B", () => Process.Start("explorer.exe", "\"" + pasta + "\"")));
            ButtonBase bd = null; bool certeza = false; bd = Bt(T("Desinstalar"), "B", () => { if (!certeza) { certeza = true; bd.Content = T("Confirmar e desinstalar"); return; } Desinstalar(); });
            f(5, T("Desinstalar"), T("Devolve o FIFA 14 original. Os saves ficam"), bd);
        }

        /// Mostra o que vai no ZIP antes de criar. Nada é enviado pelo launcher.
        public void Relatar()
        {
            Fluxo.ListaZip l = null; Avisar(T("Juntando os registros"));
            Fundo(() => l = Fluxo.Registros(), x => { if (ocupado) return; if (x != null) { Avisar(Diagnostico.Explicar(x)); return; } Rodape(); MostrarZip(l); });
        }

        void MostrarZip(Fluxo.ListaZip l)
        {
            var quedas = l.Itens.Where(i => i.Queda).ToList(); bool com = quedas.Count > 0; var linhas = new StackPanel(); ButtonBase criar = null;
            Func<List<Fluxo.ItemZip>> vai = () => l.Itens.Where(i => com || !i.Queda).ToList();
            Action pintar = () => { linhas.Children.Clear(); linhas.Children.Add(Item(null, "info.txt", null, null)); foreach (var i in vai()) linhas.Children.Add(Item(null, i.Nome, Fluxo.Tam(i.Bytes), null)); };
            var p = new StackPanel(); p.Children.Add(M(T("Pode ter dados deste computador, como o nome de usuário do Windows, nomes de pastas e partes da memória do jogo. Nada é enviado sozinho: o arquivo fica na Área de Trabalho e você decide se manda.")));
            if (quedas.Count > 0)
            {
                var g = new Grid { Margin = new Thickness(0, 14, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var ck = new CheckBox { Style = (Style)est["Sw"], IsChecked = true, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(ck, T("Incluir os registros de queda do jogo")); ck.Click += (s, e) => { com = ck.IsChecked == true; pintar(); };
                g.Children.Add(Pilha(2, Tx(T("Incluir os registros de queda do jogo")), Tx(l.QuedasFora > 0 ? string.Format(T("Os mais novos: {0}. Ficam de fora: {1}"), quedas.Count, l.QuedasFora) : T("Mostram onde o jogo parou quando fechou sozinho"), 14, T3))); Col(ck, 1); g.Children.Add(ck); p.Children.Add(g);
            }
            else { var t = Tx(l.Grandes > 0 ? T("O registro de queda do jogo é grande demais e ficou de fora") : T("Nenhum registro de queda do jogo encontrado"), 14, T3); t.Margin = new Thickness(0, 14, 0, 0); p.Children.Add(t); }
            var h = H3(T("O que vai no arquivo")); h.Margin = new Thickness(0, 16, 0, 0); p.Children.Add(h); pintar(); p.Children.Add(linhas);
            criar = Bt(T("Criar arquivo"), "BP", () =>
            {
                string z = null; var itens = vai(); SemCaixa(); ocupado = true; Avisar(T("Juntando os registros"));
                Fundo(() => z = Fluxo.JuntarRegistros(PastaDoZip, itens), x =>
                {
                    ocupado = false; if (x != null) { Avisar(Diagnostico.Explicar(x)); return; }
                    Avisar(string.Format(T("Arquivo criado na Área de Trabalho, com {0}"), Fluxo.Tam(new FileInfo(z).Length)));
#if !TESTE
                    Process.Start("explorer.exe", "/select,\"" + z + "\"");
#endif
                });
            });
            Caixa(T("Relatar um problema"), p, 720, 600, criar, Bt(T("Cancelar"), "B", SemCaixa));
        }

        static string PastaDoZip
        {
            get
            {
#if TESTE
                return Environment.GetEnvironmentVariable("FB27_TESTE_LOCAL");
#else
                return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
#endif
            }
        }

        void Verificar()
        {
            ResultadoReparo r = null;
            Tarefa(T("Verificando"), new[] { "Conferir os arquivos" }, new[] { 1.0 }, T("Só lê. Nada é mudado nesta etapa."), true, (andar, p) =>
            { r = Reparo.Verificar((f, t) => andar(0, f, t), p); return null; }, T("Verificação concluída"), null, () => Desenhar(4), null, () => Resultado(r));
        }

        void Resultado(ResultadoReparo r)
        {
            bool bom = r.Defeitos.Count == 0 && r.Pendentes.Count == 0;
            if (bom) { Caixa(T("Tudo certo"), M(string.Format(T("{0:N0} arquivos certos, nada a reparar"), r.Conferidos)), 560, 0, Bt(T("Fechar"), "BP", () => Desenhar(4))); return; }
            var l = new StackPanel(); foreach (var d in r.Defeitos.Select(x => x.Rel).Concat(r.Pendentes).Distinct().Take(40)) l.Children.Add(Item(Ch("#EF6A6E", true), d, null, null));
            var texto = r.FaltamPartes ? T("Sem resposta do servidor. Confira a internet e tente de novo.") : r.Defeitos.Count == 0 ? "" : r.Reparados > 0 ? T("Estes não puderam ser refeitos. O registro mostra o motivo.") : T("Estes arquivos estão faltando ou diferentes.");
            var bts = new List<ButtonBase>(); var exe = r.Exe == null ? null : Quadro(r.Exe.Motivo, ExeJogo.OQueFazer);
            if (r.Defeitos.Count > 0) bts.Add(Bt(r.FaltamPartes || r.Reparados > 0 ? T("Tentar de novo") : T("Reparar"), "BP", () =>
            {
                string p = Config.Ler("Instalacao", "Arquivos", "");
                r.FaltamPartes = false; r.Pendentes.Clear();
                Tarefa(T("Reparando"), new[] { "Refazer os arquivos" }, new[] { 1.0 }, T("O que estava errado fica guardado em mods\\FB27_BACKUP."), true, (andar, t) => { Reparo.Reparar(r, p, (f, x) => andar(0, f, x), t); return null; }, T("Reparo concluído"), null, () => Desenhar(4), null, () => Resultado(r));
            }));
            bts.Add(Bt(T("Abrir registro"), "B", AbrirRegistro)); bts.Add(Bt(T("Fechar"), "B", () => Desenhar(4)));
            int nProb = r.Defeitos.Select(x => x.Rel).Concat(r.Pendentes).Distinct().Count(); Caixa(string.Format(T(nProb == 1 ? "1 arquivo com problema" : "{0:N0} arquivos com problema"), r.Defeitos.Select(x => x.Rel).Concat(r.Pendentes).Distinct().Count()), Pilha(10, texto == "" ? null : M(texto), l, exe), 720, 480, bts.ToArray());
        }

        void Copias()
        {
            var l = Saves.Lista(); var p = new StackPanel();
            if (l.Count == 0) p.Children.Add(M(T("Nenhuma cópia ainda")));
            foreach (var c in l)
            {
                var k = c; var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                int n = c.itens.Count(i => i.nome.StartsWith("Career ")); g.Children.Add(Pilha(2, Tx(Quando(Saves.Data(c)), 17, T1, true), Tx(c.motivo + ", " + string.Format(T(n == 1 ? "{0} carreira" : "{0} carreiras"), n), 14, T3)));
                var b = Bt(T("Voltar para esta"), "B", () => Caixa(T("Voltar para esta cópia?"), M(string.Format(T("Os saves ficam como estavam em {0}. Os de agora são copiados antes."), Quando(Saves.Data(k)))), 560, 0,
                    Bt(T("Voltar"), "BP", () => { SemCaixa(); ocupado = true; Avisar(T("Voltando os saves")); Fundo(() => Saves.Voltar(k), x => { ocupado = false; Avisar(x != null ? Diagnostico.Explicar(x) : T("Saves de volta")); }); }), Bt(T("Cancelar"), "B", Copias)));
                b.Margin = new Thickness(12, 0, 0, 0); Col(b, 1); g.Children.Add(b); p.Children.Add(new Border { BorderBrush = Fina, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 10, 0, 10), Child = g });
            }
            Caixa(T("Cópias dos saves"), p, 640, 520, Bt(T("Fechar"), "BP", SemCaixa), Bt(T("Fazer cópia agora"), "B", () => { SemCaixa(); CopiarAgora(); }));
        }

        void Desinstalar()
        {
            if (Jogo.Aberto()) { Avisar(T("Feche o FIFA 14 primeiro")); return; }
            // o launcher está na pasta que vai ser limpa: uma cópia dele, na pasta temporária, faz o serviço
            if (Fluxo.Eu.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase))
            {
                string t = Path.Combine(Path.GetTempPath(), "FB27"); Directory.CreateDirectory(t); string c = Path.Combine(t, "FB27Launcher.exe"); File.Copy(Fluxo.Eu, c, true);
                Process.Start(new ProcessStartInfo(c, "--desinstalar \"" + pasta + "\" " + Process.GetCurrentProcess().Id) { WorkingDirectory = t }); Close(); return;
            }
            FazerDesinstalar();
        }

        public void FazerDesinstalar()
        {
            abasCaixa.Visibility = Visibility.Collapsed; Rodape();
            Tarefa(T("Desinstalando"), new[] { "Guardar os saves", "Remover o mod", "Devolver os originais", "Conferir" }, new[] { .1, .75, .1, .05 }, T("Os saves da carreira ficam guardados."), false,
                (andar, p) => Fluxo.Desinstalar(pasta, andar), T("FB27 removido"), T("O FIFA 14 voltou como era antes do mod."), () => { if (!Jogo.TemMod(pasta)) Close(); else Desenhar(0); }, null, null, "Fechar");
        }

        // ───────────────────────── tarefa com andamento ─────────────────────────

        public void Tarefa(string titulo, string[] etapas, double[] peso, string obs, bool podeParar, Func<Andar, CancellationToken, string> faz, string fim, string obsFim, Action sair, ButtonBase extra = null, Action depois = null, string botao = "Continuar")
        {
            ocupado = true; parar = new CancellationTokenSource(); var tk = parar.Token;
            sobre.Children.Clear(); abasCaixa.Visibility = Visibility.Collapsed; Colunas(1, 330);
            var h = H2(titulo); var pc = Tx("0%", 64, T1); pc.FontWeight = FontWeights.ExtraBold; pc.MinWidth = 170; pc.LineHeight = 64; pc.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            var agora = M(""); agora.VerticalAlignment = VerticalAlignment.Bottom; agora.Margin = new Thickness(0, 0, 0, 10); agora.TextTrimming = TextTrimming.CharacterEllipsis; agora.TextWrapping = TextWrapping.NoWrap;
            var l1 = new Grid(); l1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); l1.ColumnDefinitions.Add(new ColumnDefinition()); l1.Children.Add(pc); Col(agora, 1); l1.Children.Add(agora);
            var cheia = new Border { Background = T1, CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; var trilho = new Border { Height = 10, CornerRadius = new CornerRadius(5), Background = C("#24FFFFFF"), Child = cheia };
            var lista = new StackPanel(); var erro = new Border { BorderBrush = Erro, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Background = C("#22E5484D"), Padding = new Thickness(16, 12, 16, 12), Visibility = Visibility.Collapsed };
            int et = 0; double tot = 0; bool falhou = false;
            Action<bool> pintar = ok => { lista.Children.Clear(); for (int i = 0; i < etapas.Length; i++) lista.Children.Add(Item(ok || i < et ? Ch("#4CC38A", true) : i == et ? Ch(falhou ? "#EF6A6E" : "#FFFFFF", true) : Ch("#A9ADCC", false), T(etapas[i]), ok || i < et ? T("Pronto") : i == et ? T(falhou ? "Parou" : "Agora") : null, falhou && i == et ? Erro : null)); };
            pintar(false);
            var st = H3(T("Em andamento")); var so = M(obs); var bs = new StackPanel(); Action<ButtonBase> bot = b => { if (bs.Children.Count > 0) b.Margin = new Thickness(0, 8, 0, 0); bs.Children.Add(b); };
            bot(Bt(T("Ver registro"), "B", AbrirRegistro)); ButtonBase canc = null; if (podeParar) { canc = Bt(T("Cancelar"), "B", () => { canc.IsEnabled = false; canc.Content = T("Cancelando"); parar.Cancel(); }); bot(canc); }
            Por(V(Pilha(14, h, l1, trilho, lista, erro)), 0, 0); Por(V(Pilha(10, st, so), bs), 0, 1);
            int lado = 0; string aviso = null;
            Andar andar = (i, f, t) =>
            {
                int k = Environment.TickCount; if (i == et && f < 1 && k - lado < 60 && lado != 0) return; lado = k;
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!ocupado) return; if (i != et) { et = i; pintar(false); }
                    tot = Math.Max(tot, peso.Take(i).Sum() + peso[i] * Math.Max(0, Math.Min(1, f))); pc.Text = (int)(Math.Min(.99, tot) * 100) + "%"; cheia.Width = trilho.ActualWidth * tot; if (!string.IsNullOrEmpty(t)) agora.Text = t;
                }));
            };
            Fundo(() => aviso = faz(andar, tk), x =>
            {
                ocupado = false; bs.Children.Clear(); bool cancelou = x is OperationCanceledException;
                if (x == null) { pc.Text = "100%"; cheia.Width = trilho.ActualWidth; agora.Text = ""; pintar(true); h.Text = fim; st.Text = T("Tudo certo"); so.Text = aviso ?? obsFim ?? ""; if (depois != null) { depois(); return; } if (extra != null) bot(extra); bot(Bt(T("Ver registro"), "B", AbrirRegistro)); bot(Bt(T(botao), extra == null ? "BP" : "B", sair)); return; }
                h.Text = cancelou ? T("Cancelado") : T("Não deu certo"); st.Text = cancelou ? T("Cancelado") : T("Parou"); so.Text = cancelou ? T("Nada ficou pela metade.") : T("O registro mostra cada passo e o motivo."); agora.Text = "";
                falhou = true; pintar(false); if (!cancelou) { erro.Visibility = Visibility.Visible; erro.Child = Tx(Diagnostico.Explicar(x)); }
                bot(Bt(T("Abrir registro"), "B", AbrirRegistro)); bot(Bt(T("Voltar"), "BP", sair));
            });
        }

        // ───────────────────────── primeira vez ─────────────────────────

        string EscolherPasta(string titulo, string ini)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = titulo, SelectedPath = ini ?? "", ShowNewFolderButton = false }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
        }

        UIElement Caminho(string c, Action troca)
        {
            var g = new Grid { Margin = new Thickness(0, 8, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new Border { Background = C("#66000000"), BorderBrush = Linha, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Child = Tx(c) });
            var b = Bt(T("Trocar"), "B", troca); b.Margin = new Thickness(10, 0, 0, 0); Col(b, 1); g.Children.Add(b); return g;
        }

        /// O que está errado (e o que fazer), no quadro vermelho que as telas já usam.
        static Border Quadro(string a, string b) { return new Border { BorderBrush = Erro, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Background = C("#22E5484D"), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 14, 0, 0), Child = b == null ? (UIElement)Tx(a) : Pilha(4, Tx(a, 16, T1, true), M(b)) }; }

        class Exame { public ExeJogo Jogo; public bool Exe, Grava, Interrompido; public long Livre, Precisa; public Relatorio Rel; public bool Pronto; public PartesInfo Info; public string Erro; public long Baixar; public bool Servidor; }

        void Novo()
        {
            Colunas(1, 330); Por(V(Pilha(14, H2(T("Instalar o FB27")), M(T("Conferindo a pasta")))), 0, 0); Por(V(H3(T("Conferência"))), 0, 1);
            string g = pasta, a = arquivos; var x = new Exame();
            Fundo(() =>
            {
                if (Fluxo.TemArquivos(a))
                {
                var f = Fonte.Abrir(a); x.Info = f.Info; x.Pronto = f.Info == null; if (f.Info != null) x.Rel = Diagnostico.Rodar(a, f.Info);
                x.Precisa = f.Manifesto.arquivos.Where(k => !k.marcador).Sum(k => k.bytes) + f.Manifesto.extrair.Sum(k => k.bytes) + Fluxo.Folga;
                }
                if (!x.Pronto && (x.Rel == null || !x.Rel.Ok && !x.Rel.Itens.All(i => i.Ok || i.Achado != null)))   // sem as partes ao lado: o launcher baixa
                    try { var pk = Atualizador.PacoteDe(null); x.Servidor = true; x.Baixar = g == null ? pk.arquivos.Sum(k => k.bytes) : Fluxo.FaltaBaixar(pk, g); x.Precisa = pk.instalado + x.Baixar + Fluxo.Folga; }
                    catch (Exception e) { Registro.Linha("servidor: " + e.Message); x.Erro = Diagnostico.Explicar(e); }
                if (g == null || !File.Exists(Path.Combine(g, "fifa14.exe"))) return;
                x.Jogo = ExeJogo.Analisar(Path.Combine(g, "fifa14.exe")); x.Exe = x.Jogo.Serve; Registro.Linha(x.Jogo.ToString()); x.Livre = Nativo.EspacoLivre(g);
                try { string t = Path.Combine(g, "fb27-teste-escrita.tmp"); File.WriteAllText(t, "x"); File.Delete(t); x.Grava = true; } catch (Exception) { }
                x.Interrompido = Motor.Situacao(g) == "em-andamento";
            }, e => { if (ocupado || g != pasta || a != arquivos) return; if (e != null) x.Erro = Diagnostico.Explicar(e); NovoPronto(x); });
        }

        void NovoPronto(Exame x)
        {
            Colunas(1, 330);
            Action escolher = () =>
            {
                string p = EscolherPasta(T("Pasta do FIFA 14"), pasta); if (p == null) return; string n = Motor.NormalizarPastaDoJogo(p); if (n == null) { Avisar(T("Não há fifa14.exe nesta pasta")); return; }
                pasta = Jogo.Pasta = n; Desenhar(0); if (Jogo.TemMod(n)) Ligar();
            };
            var esq = Pilha(14, H2(T("Instalar o FB27")), Pilha(0, H3(T("Pasta do jogo")), (FrameworkElement)Caminho(pasta ?? T("Nenhuma pasta escolhida"), escolher)));
            int bons = 0, tot = 0; ItemDiag mau = null; bool temParte = x.Rel != null && x.Rel.Itens.Any(i => i.Ok || i.Achado != null || !i.Falta);
            var pl = Pilha(0, H3(T("Arquivos do mod")));
            if (x.Servidor) pl.Children.Add(Kv(T("Download"), Fluxo.Tam(x.Baixar)));
            else if (x.Rel != null && (x.Rel.Ok || temParte))
            {
                tot = x.Rel.Itens.Count; for (int i = 0; i < tot; i++) { var it = x.Rel.Itens[i]; if (it.Ok) bons++; else mau = mau ?? it; pl.Children.Add(Item(Ch(it.Ok ? "#4CC38A" : "#EF6A6E", true), it.Nome, it.Ok ? Fluxo.Tam(x.Info.partes[i].bytes) : it.Achado != null ? T("Em outro lugar") : it.Falta ? T("Não encontrado") : T("Com problema"), it.Ok ? T2 : Erro)); }
            }
            else if (x.Pronto) pl.Children.Add(Item(Ch("#4CC38A", true), arquivos, T("Pronto"), null));
            if (x.Servidor) { var ex = M(T("O launcher baixa, confere e instala tudo. Se a internet cair, ele continua de onde parou.")); ex.Margin = new Thickness(0, 10, 0, 0); pl.Children.Add(ex); }
            if (pl.Children.Count > 1) esq.Children.Add(pl); pl.Margin = new Thickness(0, 14, 0, 0);
            string av1 = null, av2 = null; bool arrumavel = x.Rel != null && !x.Rel.Ok && x.Rel.Itens.All(i => i.Ok || i.Achado != null);
            if (x.Servidor) { }
            else if (x.Erro != null && !temParte) { av1 = T("O download não pode começar agora"); av2 = x.Erro; }
            else if (arrumavel) { av1 = T("Os arquivos estão em pastas ou com nomes diferentes"); av2 = string.Format(T("O launcher pode juntar todos em {0}"), arquivos); }
            else if (mau != null) { av1 = string.Format(T(mau.Falta ? "Falta o arquivo {0}" : "O arquivo {0} está com problema"), mau.Nome); av2 = mau.Falta ? string.Format(T("Coloque na mesma pasta dos outros: {0}"), arquivos) : mau.Motivo; if (x.Rel.Avisos.Count > 0) av2 += "\n" + string.Join("\n", x.Rel.Avisos); }
            if (x.Jogo != null && !x.Exe) esq.Children.Add(Quadro(x.Jogo.Motivo, ExeJogo.OQueFazer));
            if (av1 != null) esq.Children.Add(Quadro(av1, av2));
            Por(V(esq), 0, 0);

            Func<bool, string, UIElement> ck = (ok, t) => Item(Ch(ok ? "#4CC38A" : "#EF6A6E", true), t, null, null); bool partesOk = x.Pronto || x.Servidor || x.Rel != null && x.Rel.Ok, cabe = x.Livre >= x.Precisa;
            var dir = Pilha(0, H3(T("Conferência")), ck(x.Exe, T(x.Exe ? "FIFA 14 compatível" : pasta == null ? "Falta escolher a pasta do jogo" : "fifa14.exe não serve")), pasta == null ? null : ck(x.Grava, T(x.Grava ? "Permissão para gravar" : "Sem permissão para gravar")),
                pasta == null ? null : ck(cabe, string.Format(T(cabe ? "Espaço livre: {0}" : "Espaço livre: {0}, precisa de {1}"), Fluxo.Tam(x.Livre), Fluxo.Tam(x.Precisa))), ck(partesOk, T(x.Servidor ? "Servidor respondeu" : partesOk ? "Arquivos prontos" : temParte ? "Faltam arquivos do mod" : "Servidor sem resposta")));
            var oc = M(string.Format(T("Ocupa {0} e já instala a versão mais recente"), Fluxo.Tam(x.Precisa - x.Baixar - Fluxo.Folga))); oc.Margin = new Thickness(0, 14, 0, 0); if (x.Precisa > 0) dir.Children.Add(oc);
            var bts = new List<UIElement>();
            if (x.Interrompido) { dir.Children.Add(Tx(T("Uma instalação anterior parou no meio."), 15, Ouro)); bts.Add(Bt(T("Desfazer e recomeçar"), "BP", FazerDesinstalar)); }
            else if (pasta == null) bts.Add(Bt(T("Escolher a pasta do jogo"), "BP", escolher));
            else if (arrumavel) { bts.Add(Bt(T("Juntar os arquivos"), "BP", () => { Diagnostico.Arrumar(arquivos, x.Rel); Novo(); })); }
            else if (!partesOk) { bts.Add(Bt(T("Conferir de novo"), "BP", Novo)); bts.Add(Bt(T("Abrir registro"), "B", () => { if (x.Rel != null) Registro.Linha(x.Rel.Texto); Diagnostico.RegistrarPasta(arquivos); AbrirRegistro(); })); }
            else if (!x.Grava) bts.Add(ComoAdministrador(arquivos));
            else { var b = Bt(T(x.Servidor ? "Baixar e instalar" : "Instalar"), "GO", () => Instalar(x.Servidor)); if (x.Servidor) b.FontSize = 25; b.IsEnabled = x.Exe && x.Grava && cabe; bts.Add(b); if (!b.IsEnabled) bts.Add(Bt(T("Conferir de novo"), "B", Novo)); }
            Por(V(dir, Pilha(8, bts.ToArray())), 0, 1);
        }

        void Instalar(bool baixa)
        {
            string g = pasta, a = arquivos;
            Tarefa(T("Instalando"), new[] { baixa ? "Baixar e conferir" : "Conferir os arquivos", "Guardar os originais", "Montar o mod", "Atualizar para a mais recente", "Finalizar" }, baixa ? new[] { .7, .02, .23, .03, .02 } : new[] { .3, .03, .57, .07, .03 }, T(baixa ? "Se cancelar, o jogo volta como estava. O que já baixou fica guardado para continuar depois." : "Se cancelar, tudo volta como estava antes."), true,
                (andar, p) => Fluxo.Instalar(g, a, andar, p), T("Instalação concluída"), T("O atalho FB27 está na Área de Trabalho."), () => { aba = 0; graf = null; mod = null; Desenhar(); Procurar(false); }, Bt(T("Jogar"), "BP", Jogar));
        }

        void Creditos()
        {
            string md; using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("CREDITOS.md"), Encoding.UTF8)) md = r.ReadToEnd();
            var p = new StackPanel(); bool corpo = false;
            foreach (var l0 in md.Replace("\r", "").Split('\n'))
            {
                string l = l0.Trim(); if (l.StartsWith("## ")) { corpo = true; var h = H3(T(l.Substring(3))); h.Margin = new Thickness(0, p.Children.Count == 0 ? 0 : 16, 0, 4); p.Children.Add(h); continue; }
                if (!corpo || l.Length == 0) continue;   // o topo do arquivo é nota interna
                int u = l.IndexOf("https://"); string t = (u < 0 ? l : l.Substring(0, u)).Replace("**", "").Replace(" — ", ": ").TrimStart('-', ' ').Trim();
                int dp = t.IndexOf(": "); if (dp > 0) { string de = t.Substring(dp + 2); t = t.Substring(0, dp + 2) + T(de); }
                var i = Item(null, t, null, null); if (u >= 0) { string url = l.Substring(u).Trim(); var b = Bt(T("Abrir"), "Link", () => Abrir(url)); Col(b, 2); ((Grid)i.Child).Children.Add(b); } p.Children.Add(i);
            }
            Caixa(T("Créditos"), p, 720, 560, Bt(T("Fechar"), "BP", SemCaixa), Bt("GitHub", "B", () => Abrir(GitHub)));
        }
    }
}
