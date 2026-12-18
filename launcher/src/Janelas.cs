// Janelas do launcher. Layout no molde do fifaconfig da EA (Jogar / Opções do jogo / Sair e abas de opções),
// escrito do zero, sem binário nem imagens da EA.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FB27Launcher
{
    static class Ui
    {
        public static readonly Color Verde = Color.FromArgb(0, 94, 52);
        public static readonly Color Amarelo = Color.FromArgb(255, 204, 0);
        public const string GitHub = "https://github.com/FifaFBMod/FB27-LAUNCHER";

        public static Button Botao(string texto, int x, int y, int w, int h, EventHandler click)
        {
            var b = new Button { Text = texto, Left = x, Top = y, Width = w, Height = h, FlatStyle = FlatStyle.System };
            b.Click += click;
            return b;
        }

        public static Label Rotulo(string texto, int x, int y, int w, int h = 20)
        {
            return new Label { Text = texto, Left = x, Top = y, Width = w, Height = h, AutoEllipsis = true };
        }

        public static void AbrirLink(string url)
        {
            Uri u;
            if (Uri.TryCreate(url, UriKind.Absolute, out u) && u.Scheme == Uri.UriSchemeHttps) Process.Start(u.AbsoluteUri);
        }

        public static void Erro(IWin32Window dono, string msg) { MessageBox.Show(dono, msg, Textos.Tx("erro"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        // Volta para a thread da tela; se a janela já fechou, ignora (a busca em segundo plano pode terminar depois).
        public static void Depois(Control c, Action a)
        {
            if (c.IsDisposed || !c.IsHandleCreated) return;
            try { c.BeginInvoke(a); } catch (InvalidOperationException) { } // inclui ObjectDisposedException
        }

        public static string Discord { get { return Config.Ler("Atualizacao", "Discord", ""); } }
    }

    // ------------------------------------------------------------------ principal
    class JanelaPrincipal : Form
    {
        readonly Label status;
        readonly LinkLabel linkStatus;
        Manifesto manifesto;

        public JanelaPrincipal()
        {
            Text = Textos.Tx("titulo");
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 360);
            Font = new Font("Segoe UI", 9f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var topo = new Panel { Left = 0, Top = 0, Width = 520, Height = 88, BackColor = Ui.Verde };
            topo.Controls.Add(new Label { Text = "FB27", ForeColor = Ui.Amarelo, Font = new Font("Segoe UI", 26f, FontStyle.Bold), Left = 18, Top = 12, Width = 112, Height = 50 });
            topo.Controls.Add(new Label { Text = "v0.1 demo", ForeColor = Color.White, Font = new Font("Segoe UI", 11f), Left = 134, Top = 30, Width = 140, Height = 24 });
            var inst = Atualizador.LerInstalado();
            topo.Controls.Add(new Label { Text = Textos.Tx("versao_inst") + " " + (inst.versao ?? "0.1.0"), ForeColor = Color.White, Left = 20, Top = 62, Width = 300, Height = 20 });
            Controls.Add(topo);

            int x = 30, w = 200;
            Controls.Add(Ui.Botao(Textos.Tx("jogar"), x, 110, w, 48, (s, e) => Jogar()));
            Controls.Add(Ui.Botao(Textos.Tx("aba_video") + " / " + Textos.Tx("aba_exp"), x, 168, w, 34, (s, e) => new JanelaOpcoes().ShowDialog(this)));
            Controls.Add(Ui.Botao(Textos.Tx("aba_atual"), x, 208, w, 34, (s, e) => new JanelaAtualizacao(manifesto).ShowDialog(this)));
            Controls.Add(Ui.Botao(Textos.Tx("sair"), x, 248, w, 34, (s, e) => Close()));

            int x2 = 270, w2 = 220;
            Controls.Add(Ui.Botao(Textos.Tx("aba_bugs"), x2, 110, w2, 34, (s, e) => new JanelaBugs().ShowDialog(this)));
            Controls.Add(Ui.Botao(Textos.Tx("aba_creditos"), x2, 150, w2, 34, (s, e) => new JanelaCreditos().ShowDialog(this)));
            Controls.Add(Ui.Rotulo(Textos.Tx("idioma"), x2, 198, 70));
            var idioma = new ComboBox { Left = x2 + 72, Top = 195, Width = 148, DropDownStyle = ComboBoxStyle.DropDownList };
            idioma.Items.AddRange(new object[] { "Português", "English", "Español" });
            idioma.SelectedIndex = Textos.Idioma == "en" ? 1 : Textos.Idioma == "es" ? 2 : 0;
            idioma.SelectedIndexChanged += (s, e) =>
            {
                string novo = idioma.SelectedIndex == 1 ? "en" : idioma.SelectedIndex == 2 ? "es" : "pt";
                if (novo == Textos.Idioma) return;
                Config.Gravar("Launcher", "Idioma", novo);
                Textos.Idioma = novo;
                Programa.Reabrir = true; Close();
            };
            Controls.Add(idioma);

            status = Ui.Rotulo("", x2, 232, w2, 36);
            linkStatus = new LinkLabel { Left = x2, Top = 266, Width = w2, Height = 20, Visible = false };
            linkStatus.LinkClicked += (s, e) => { if (linkStatus.Tag is string) Ui.AbrirLink((string)linkStatus.Tag); else new JanelaAtualizacao(manifesto).ShowDialog(this); };
            Controls.Add(status); Controls.Add(linkStatus);

            var rodape = new Panel { Left = 0, Top = 300, Width = 520, Height = 60, BackColor = Ui.Verde };
            var aviso = Ui.Rotulo(Textos.Tx("aviso"), 20, 10, 490, 20); aviso.ForeColor = Color.White; rodape.Controls.Add(aviso);
            var gh = new LinkLabel { Text = Ui.GitHub, Left = 20, Top = 32, Width = 400, Height = 20, LinkColor = Ui.Amarelo, ActiveLinkColor = Color.White, VisitedLinkColor = Ui.Amarelo };
            gh.LinkClicked += (s, e) => Ui.AbrirLink(Ui.GitHub);
            rodape.Controls.Add(gh);
            Controls.Add(rodape);

            Shown += (s, e) => ProcurarEmSegundoPlano();
        }

        void Jogar()
        {
            if (Jogo.Aberto()) { Close(); return; }
            try { Jogo.Jogar(); Close(); }
            catch (Exception ex) { Ui.Erro(this, ex.Message); }
        }

        void ProcurarEmSegundoPlano()
        {
            if (Config.Ler("Atualizacao", "ProcurarAoAbrir", "1") == "0") return;
            new Thread(() =>
            {
                try
                {
                    var m = Atualizador.Procurar();
                    Ui.Depois(this, () => MostrarManifesto(m));
                }
                catch (Atualizador.AssinaturaInvalida) { Ui.Depois(this, () => status.Text = Textos.Tx("assinatura_ruim")); }
                catch { /* sem internet ou repositório fora do ar: segue sem avisar */ }
            }) { IsBackground = true }.Start();
        }

        void MostrarManifesto(Manifesto m)
        {
            manifesto = m;
            if (!string.IsNullOrEmpty(m.discord)) Config.Gravar("Atualizacao", "Discord", m.discord);
            string lv; string pag;
            if (m.launcher != null && m.launcher.TryGetValue("versao", out lv) && Atualizador.CompararVersao(lv, Atualizador.VersaoLauncher) > 0
                && m.launcher.TryGetValue("pagina", out pag) && pag.StartsWith(Ui.GitHub, StringComparison.OrdinalIgnoreCase))
            {
                status.Text = Textos.Tx("launcher_novo"); linkStatus.Text = lv; linkStatus.Tag = pag; linkStatus.Visible = true;
                return;
            }
            if (Atualizador.CompararVersao(m.versao, Atualizador.LerInstalado().versao) > 0)
            {
                status.Text = Textos.Tx("atual_tem"); linkStatus.Text = m.versao; linkStatus.Tag = null; linkStatus.Visible = true;
            }
            else status.Text = Textos.Tx("atual_ok");
        }
    }

    // ------------------------------------------------------------------ opções
    class JanelaOpcoes : Form
    {
        readonly FifaSetup cfg = FifaSetup.Ler();
        readonly ComboBox resolucao = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        readonly RadioButton telaCheia = new RadioButton(), janela = new RadioButton(), semBorda = new RadioButton();
        readonly RadioButton[] qualidade = new RadioButton[4];
        readonly RadioButton[] msaa = new RadioButton[3];
        readonly RadioButton[] limite = new RadioButton[3];
        readonly CheckBox vsync = new CheckBox(), aero = new CheckBox(), voz = new CheckBox(), dxvk = new CheckBox();
        readonly RadioButton ctrlXbox = new RadioButton(), ctrlOutro = new RadioButton();
        readonly Dictionary<OpcaoIni, CheckBox> exp = new Dictionary<OpcaoIni, CheckBox>();
        List<Tuple<int, int>> listaRes;

        public JanelaOpcoes()
        {
            Text = Textos.Tx("aba_video") + " / " + Textos.Tx("aba_exp");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(500, 470); Font = new Font("Segoe UI", 9f);

            var abas = new TabControl { Left = 8, Top = 8, Width = 484, Height = 410 };
            abas.TabPages.Add(AbaVideo());
            abas.TabPages.Add(AbaBotoes());
            abas.TabPages.Add(AbaAudio());
            abas.TabPages.Add(AbaExperimental());
            Controls.Add(abas);
            Controls.Add(Ui.Botao(Textos.Tx("salvar"), 300, 428, 92, 30, (s, e) => Salvar()));
            Controls.Add(Ui.Botao(Textos.Tx("sair"), 400, 428, 92, 30, (s, e) => Close()));
        }

        static GroupBox Grupo(string t, int y, int h) { return new GroupBox { Text = t, Left = 10, Top = y, Width = 450, Height = h }; }

        static void Radios(GroupBox g, RadioButton[] r, string[] textos, int largura)
        {
            for (int i = 0; i < r.Length; i++)
            {
                r[i] = new RadioButton { Text = textos[i], Left = 12 + i * largura, Top = 20, Width = largura - 4 };
                g.Controls.Add(r[i]);
            }
        }

        TabPage AbaVideo()
        {
            var p = new TabPage(Textos.Tx("aba_video"));
            p.Controls.Add(Ui.Rotulo(Textos.Tx("resolucao"), 12, 14, 110));
            resolucao.Left = 130; resolucao.Top = 10;
            listaRes = FifaSetup.Resolucoes();
            int w = cfg.Int("RESOLUTIONWIDTH", 1280), h = cfg.Int("RESOLUTIONHEIGHT", 720);
            if (!listaRes.Contains(Tuple.Create(w, h))) listaRes.Add(Tuple.Create(w, h));
            foreach (var r in listaRes) resolucao.Items.Add(r.Item1 + " x " + r.Item2);
            resolucao.SelectedIndex = listaRes.IndexOf(Tuple.Create(w, h));
            p.Controls.Add(resolucao);

            var gm = Grupo(Textos.Tx("modo"), 42, 48);
            telaCheia.Text = Textos.Tx("tela_cheia"); janela.Text = Textos.Tx("janela"); semBorda.Text = Textos.Tx("sem_borda");
            var modos = new[] { telaCheia, janela, semBorda };
            for (int i = 0; i < 3; i++) { modos[i].Left = 12 + i * 145; modos[i].Top = 20; modos[i].Width = 140; gm.Controls.Add(modos[i]); }
            semBorda.Enabled = Experimental.BorderlessExiste;
            if (cfg.Int("FULLSCREEN", 1) == 1) telaCheia.Checked = true;
            else if (Experimental.BorderlessLigado) semBorda.Checked = true;
            else janela.Checked = true;
            p.Controls.Add(gm);

            var gq = Grupo(Textos.Tx("qualidade"), 96, 48);
            Radios(gq, qualidade, new[] { Textos.Tx("q0"), Textos.Tx("q1"), Textos.Tx("q2"), Textos.Tx("q3") }, 108);
            qualidade[Math.Max(0, Math.Min(3, cfg.Int("RENDERINGQUALITY", 1)))].Checked = true;
            p.Controls.Add(gq);

            var ga = Grupo(Textos.Tx("msaa"), 150, 48);
            Radios(ga, msaa, new[] { Textos.Tx("desligado"), "2x", "4x" }, 145);
            int m = cfg.Int("MSAA_LEVEL", 0); msaa[m >= 4 ? 2 : m >= 2 ? 1 : 0].Checked = true;
            p.Controls.Add(ga);

            var gl = Grupo(Textos.Tx("limite"), 204, 48);
            Radios(gl, limite, new[] { Textos.Tx("sem_limite"), "30 fps", "60 fps" }, 145);
            int sl = cfg.Int("SCREEN_SLEEP", 0); limite[sl == 33 ? 1 : sl == 16 ? 2 : 0].Checked = true;
            p.Controls.Add(gl);

            vsync.Text = Textos.Tx("vsync"); vsync.Left = 14; vsync.Top = 262; vsync.Width = 440; vsync.Checked = cfg.Int("WAITFORVSYNC", 1) != 0;
            aero.Text = Textos.Tx("aero"); aero.Left = 14; aero.Top = 288; aero.Width = 440; aero.Checked = cfg.Int("DISABLE_WINDAERO", 0) != 0;
            p.Controls.Add(vsync); p.Controls.Add(aero);
            return p;
        }

        TabPage AbaBotoes()
        {
            var p = new TabPage(Textos.Tx("controle"));
            var g = Grupo(Textos.Tx("controle"), 12, 80);
            ctrlXbox.Text = Textos.Tx("ctrl_xbox"); ctrlXbox.Left = 12; ctrlXbox.Top = 22; ctrlXbox.Width = 400;
            ctrlOutro.Text = Textos.Tx("ctrl_outro"); ctrlOutro.Left = 12; ctrlOutro.Top = 48; ctrlOutro.Width = 400;
            (cfg.Int("CONTROLLER_DEFAULT", 0) == 1 ? ctrlOutro : ctrlXbox).Checked = true;
            g.Controls.Add(ctrlXbox); g.Controls.Add(ctrlOutro);
            p.Controls.Add(g);
            return p;
        }

        TabPage AbaAudio()
        {
            var p = new TabPage("Áudio");
            if (Textos.Idioma == "en") p.Text = "Audio";
            voz.Text = Textos.Tx("voz"); voz.Left = 14; voz.Top = 16; voz.Width = 440; voz.Checked = cfg.Int("VOICECHAT", 1) != 0;
            p.Controls.Add(voz);
            // Como no fifaconfig: 5.1 ou estéreo é escolhido no som do Windows.
            p.Controls.Add(Ui.Botao(Textos.Tx("som"), 14, 48, 280, 30, (s, e) => Process.Start("control.exe", "mmsys.cpl,,0")));
            return p;
        }

        TabPage AbaExperimental()
        {
            var p = new TabPage(Textos.Tx("aba_exp"));
            p.Controls.Add(Ui.Rotulo(Textos.Tx("exp_intro"), 12, 10, 450, 36));
            int y = 52;
            foreach (var o in Experimental.Opcoes)
            {
                var c = new CheckBox { Text = Textos.Tx(o.Texto), Left = 14, Top = y, Width = 440, Enabled = o.Existe, Checked = o.Existe && o.Ligada };
                exp[o] = c; p.Controls.Add(c); y += 28;
            }
            var var_ = exp.Keys.First(o => o.Texto == "var");
            var cenas = exp.Keys.First(o => o.Texto == "var_cenas");
            Action dep = () => { exp[cenas].Enabled = cenas.Existe && exp[var_].Checked; if (!exp[var_].Checked) exp[cenas].Checked = false; };
            exp[var_].CheckedChanged += (s, e) => dep(); dep();

            dxvk.Left = 14; dxvk.Top = y + 6; dxvk.Width = 440;
            dxvk.Text = Textos.Tx("vulkan");
            dxvk.Checked = Experimental.DxvkDisponivel && Experimental.DxvkLigado;
            if (Experimental.DxvkDisponivel) p.Controls.Add(dxvk);
            else p.Controls.Add(Ui.Rotulo(Textos.Tx("vulkan_falta"), 14, y + 8, 440)); // checkbox desabilitada some no tema escuro
            return p;
        }

        void Salvar()
        {
            if (Jogo.Aberto()) { Ui.Erro(this, Textos.Tx("fifa_aberto")); return; }
            try
            {
                var r = listaRes[resolucao.SelectedIndex];
                cfg.Set("RESOLUTIONWIDTH", r.Item1); cfg.Set("RESOLUTIONHEIGHT", r.Item2);
                cfg.Set("ASPECTRATIO", Math.Round((double)r.Item1 / r.Item2, 5));
                cfg.Set("FULLSCREEN", telaCheia.Checked ? 1 : 0);
                cfg.Set("RENDERINGQUALITY", Array.FindIndex(qualidade, x => x.Checked));
                cfg.Set("MSAA_LEVEL", new[] { 0, 2, 4 }[Array.FindIndex(msaa, x => x.Checked)]);
                cfg.Set("SCREEN_SLEEP", new[] { 0, 33, 16 }[Array.FindIndex(limite, x => x.Checked)]);
                cfg.Set("WAITFORVSYNC", vsync.Checked ? 1 : 0);
                cfg.Set("DISABLE_WINDAERO", aero.Checked ? 1 : 0);
                cfg.Set("CONTROLLER_DEFAULT", ctrlOutro.Checked ? 1 : 0);
                cfg.Set("VOICECHAT", voz.Checked ? 1 : 0);
                cfg.Gravar();

                if (Experimental.BorderlessExiste) Experimental.GravarBorderless(semBorda.Checked);
                foreach (var kv in exp) if (kv.Key.Existe && kv.Key.Ligada != kv.Value.Checked) kv.Key.Gravar(kv.Value.Checked);
                if (Experimental.DxvkDisponivel) Experimental.GravarDxvk(dxvk.Checked);
                MessageBox.Show(this, Textos.Tx("salvo"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex) { Ui.Erro(this, ex.Message); }
        }
    }

    // ------------------------------------------------------------------ atualização
    class JanelaAtualizacao : Form
    {
        Manifesto m;
        readonly Label info, prog;
        readonly TextBox notas;
        readonly Button procurar, aplicar, voltar;

        public JanelaAtualizacao(Manifesto ja)
        {
            m = ja;
            Text = Textos.Tx("aba_atual");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 300); Font = new Font("Segoe UI", 9f);
            Controls.Add(Ui.Rotulo(Textos.Tx("versao_inst") + " " + Atualizador.LerInstalado().versao, 14, 12, 430));
            info = Ui.Rotulo("", 14, 36, 430, 20);
            notas = new TextBox { Left = 14, Top = 60, Width = 430, Height = 120, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
            prog = Ui.Rotulo("", 14, 188, 430, 20);
            procurar = Ui.Botao(Textos.Tx("procurar"), 14, 220, 140, 32, (s, e) => Procurar());
            aplicar = Ui.Botao(Textos.Tx("atualizar"), 160, 220, 140, 32, (s, e) => Aplicar());
            voltar = Ui.Botao("↶", 306, 220, 140, 32, (s, e) => Voltar());
            voltar.Text = Textos.Idioma == "en" ? "Roll back" : Textos.Idioma == "es" ? "Volver atrás" : "Voltar à anterior";
            aplicar.Enabled = false; voltar.Enabled = Atualizador.TemAnterior();
            Controls.AddRange(new Control[] { info, notas, prog, procurar, aplicar, voltar });
            Controls.Add(Ui.Botao(Textos.Tx("sair"), 352, 262, 94, 30, (s, e) => Close()));
            if (m != null) Mostrar(); else Shown += (s, e) => Procurar();
        }

        bool aplicando;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (aplicando) { e.Cancel = true; return; } // não interromper a troca de arquivos
            base.OnFormClosing(e);
        }

        void Ocupado(bool v) { procurar.Enabled = !v; aplicar.Enabled = !v && m != null && Atualizador.Pendentes(m).Count > 0; voltar.Enabled = !v && Atualizador.TemAnterior(); UseWaitCursor = v; }

        void Procurar()
        {
            Ocupado(true); info.Text = "…";
            new Thread(() =>
            {
                string erro = null;
                try { m = Atualizador.Procurar(); }
                catch (Atualizador.AssinaturaInvalida) { erro = Textos.Tx("assinatura_ruim"); }
                catch (Exception ex) { erro = Textos.Tx("sem_mirror") + " (" + ex.Message + ")"; }
                Ui.Depois(this, () => { if (erro != null) { info.Text = erro; m = null; } else Mostrar(); Ocupado(false); });
            }) { IsBackground = true }.Start();
        }

        void Mostrar()
        {
            string n;
            notas.Text = m.notas != null && (m.notas.TryGetValue(Textos.Idioma, out n) || m.notas.TryGetValue("pt", out n)) ? n.Replace("\n", "\r\n") : "";
            var pend = Atualizador.Pendentes(m);
            info.Text = pend.Count == 0 ? Textos.Tx("atual_ok") : Textos.Tx("atual_tem") + " " + m.versao + "  (" + pend.Count + ", " + (pend.Sum(a => a.bytes) / 1048576) + " MB)";
            aplicar.Enabled = pend.Count > 0;
        }

        void Aplicar()
        {
            if (Jogo.Aberto()) { Ui.Erro(this, Textos.Tx("fifa_aberto")); return; }
            Ocupado(true); aplicando = true;
            new Thread(() =>
            {
                string fim;
                try { Atualizador.BaixarEAplicar(m, t => Ui.Depois(this, () => prog.Text = t)); fim = Textos.Tx("aplicado"); }
                catch (Atualizador.SemMirror) { fim = Textos.Tx("sem_mirror"); }
                catch (Exception ex) { fim = Textos.Tx("erro") + ": " + ex.Message; }
                Ui.Depois(this, () => { aplicando = false; prog.Text = fim; Mostrar(); Ocupado(false); });
            }) { IsBackground = false }.Start(); // em primeiro plano: o processo não termina no meio da troca
        }

        void Voltar()
        {
            try { Atualizador.VoltarAnterior(); prog.Text = "OK"; if (m != null) Mostrar(); Ocupado(false); }
            catch (Exception ex) { Ui.Erro(this, ex.Message); }
        }
    }

    // ------------------------------------------------------------------ bugs
    class JanelaBugs : Form
    {
        public JanelaBugs()
        {
            Text = Textos.Tx("aba_bugs");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(460, 230); Font = new Font("Segoe UI", 9f);
            Controls.Add(Ui.Rotulo(Textos.Tx("bugs_intro"), 14, 12, 430, 100));
            Controls.Add(Ui.Botao(Textos.Tx("juntar_logs"), 14, 124, 210, 34, (s, e) => JuntarLogs()));
            Controls.Add(Ui.Botao(Textos.Tx("abrir_discord"), 234, 124, 210, 34, (s, e) =>
            {
                if (Ui.Discord.StartsWith("https://")) Ui.AbrirLink(Ui.Discord);
                else MessageBox.Show(this, Textos.Tx("sem_discord"), Text);
            }));
            Controls.Add(Ui.Botao(Textos.Tx("sair"), 352, 188, 94, 30, (s, e) => Close()));
        }

        void JuntarLogs()
        {
            try
            {
                string zip = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "FB27-logs-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip");
                var itens = new List<Tuple<string, string>>(); // arquivo, nome no zip
                Action<string, string, string, int> pasta = (dir, filtro, prefixo, maxRecentes) =>
                {
                    if (!Directory.Exists(dir)) return;
                    var fs = new DirectoryInfo(dir).GetFiles(filtro, SearchOption.TopDirectoryOnly).OrderByDescending(f => f.LastWriteTimeUtc).Take(maxRecentes);
                    foreach (var f in fs) if (f.Length < (100L << 20)) itens.Add(Tuple.Create(f.FullName, prefixo + f.Name));
                };
                pasta(Jogo.Em(@"mods\FB27_RUNTIME\logs"), "*.log*", @"logs\", 200);
                pasta(Jogo.Em(@"mods\FB27_RUNTIME\logs\ui_overlay"), "*.png", @"capturas\", 20);
                pasta(Jogo.Em(@"mods\FB27_RUNTIME\dumps"), "*", @"dumps\", 2);
                pasta(Jogo.Em("plugins"), "*.log", @"plugins\", 200);
                pasta(Jogo.Em("plugins"), "*.ini", @"plugins\", 200);
                string setup = FifaSetup.Arquivo; if (File.Exists(setup)) itens.Add(Tuple.Create(setup, "fifasetup.ini"));
                string inst = Jogo.Em(@"mods\FB27_ATUALIZACAO\instalado.json"); if (File.Exists(inst)) itens.Add(Tuple.Create(inst, "instalado.json"));

                using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
                {
                    var info = new StringBuilder();
                    info.AppendLine("FB27Launcher " + Atualizador.VersaoLauncher);
                    info.AppendLine("Windows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? " 64-bit" : ""));
                    info.AppendLine("Instalada " + Atualizador.LerInstalado().versao);
                    var e0 = z.CreateEntry("info.txt"); using (var w = new StreamWriter(e0.Open(), new UTF8Encoding(false))) w.Write(info.ToString());
                    foreach (var it in itens)
                    {
                        try
                        {
                            using (var src = new FileStream(it.Item1, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            using (var dst = z.CreateEntry(it.Item2, CompressionLevel.Optimal).Open())
                                src.CopyTo(dst);
                        }
                        catch { }
                    }
                }
                MessageBox.Show(this, Textos.Tx("zip_pronto") + "\r\n" + zip, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Process.Start("explorer.exe", "/select,\"" + zip + "\"");
            }
            catch (Exception ex) { Ui.Erro(this, ex.Message); }
        }
    }

    // ------------------------------------------------------------------ créditos
    class JanelaCreditos : Form
    {
        public JanelaCreditos()
        {
            Text = Textos.Tx("aba_creditos");
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(560, 400); Font = new Font("Segoe UI", 9f);
            // Rótulos e links simples: o RichEdit não desenha bem no tema escuro do Windows.
            var caixa = new Panel { Left = 10, Top = 10, Width = 540, Height = 340, AutoScroll = true, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            int y = 8;
            foreach (var linha in Montar().Replace("\r", "").Split('\n'))
            {
                if (linha.Length == 0) { y += 8; continue; }
                int u = linha.IndexOf("https://", StringComparison.Ordinal);
                string texto = u < 0 ? linha : linha.Substring(0, u).TrimEnd(' ', '.');
                bool titulo = linha == linha.ToUpperInvariant() && !linha.StartsWith("•") && u < 0;
                if (texto.Length > 0)
                {
                    var l = new Label { Text = texto, Left = 10, Top = y, Width = 500, AutoSize = false, ForeColor = titulo ? Ui.Verde : Color.Black, BackColor = Color.White,
                                        Font = new Font("Segoe UI", titulo ? 9.5f : 9f, titulo ? FontStyle.Bold : FontStyle.Regular) };
                    l.Height = TextRenderer.MeasureText(texto, l.Font, new Size(500, 0), TextFormatFlags.WordBreak).Height + 2;
                    caixa.Controls.Add(l); y += l.Height;
                }
                if (u >= 0)
                {
                    string url = linha.Substring(u).Trim();
                    var k = new LinkLabel { Text = url, Left = 22, Top = y, Width = 490, Height = 18, AutoEllipsis = true, BackColor = Color.White, LinkColor = Color.FromArgb(0, 90, 180) };
                    k.LinkClicked += (s2, e2) => Ui.AbrirLink(url);
                    caixa.Controls.Add(k); y += 20;
                }
            }
            Controls.Add(caixa);
            Controls.Add(Ui.Botao(Textos.Tx("sair"), 456, 360, 94, 30, (s, e) => Close()));
        }

        // CREDITOS.md vai embutido no exe (o mesmo arquivo do GitHub e do card do jogo).
        static string Montar()
        {
            var sb = new StringBuilder();
            sb.AppendLine("FB27 — v0.1 demo");
            sb.AppendLine(Textos.Tx("aviso"));
            sb.AppendLine(Ui.GitHub);
            sb.AppendLine();
            string md;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("CREDITOS.md"))
            using (var r = new StreamReader(s, Encoding.UTF8)) md = r.ReadToEnd();
            bool corpo = false;
            var titulos = new Dictionary<string, string[]> { { "Ferramentas", new[] { "Ferramentas", "Tools", "Herramientas" } }, { "Hinos", new[] { "Hinos", "Anthems", "Himnos" } } };
            int i = Textos.Idioma == "en" ? 1 : Textos.Idioma == "es" ? 2 : 0;
            foreach (var l0 in md.Replace("\r", "").Split('\n'))
            {
                string l = l0.TrimEnd();
                if (l.StartsWith("## ")) { corpo = true; string t = l.Substring(3).Trim(); string[] tr; sb.AppendLine(); sb.AppendLine((titulos.TryGetValue(t, out tr) ? tr[i] : t).ToUpperInvariant()); continue; }
                if (!corpo || l.Length == 0) continue; // o topo do arquivo é nota interna
                sb.AppendLine(l.Replace("**", "").Replace("- ", "• "));
            }
            return sb.ToString();
        }
    }
}
