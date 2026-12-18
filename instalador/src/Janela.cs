// Janela do instalador: Boas-vindas → Pasta → Conferência → O que vai mudar → Instalando → Concluído.
// Desinstalar usa o mesmo motor (recibo). Texto só útil (UI-UNSLOP).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace FB27Instalador
{
    class Janela : Form
    {
        static readonly Color Verde = Color.FromArgb(0, 94, 52), Amarelo = Color.FromArgb(255, 204, 0);
        readonly string pacoteRaiz;
        ManifestoPacote manifesto;
        Motor motor;
        CancellationTokenSource cancelar;
        bool trabalhando;

        readonly Panel corpo = new Panel { Left = 0, Top = 64, Width = 640, Height = 360 };
        readonly Button voltar = new Button { Text = "Voltar", Left = 330, Top = 432, Width = 90, Height = 30 };
        readonly Button avancar = new Button { Text = "Avançar", Left = 426, Top = 432, Width = 100, Height = 30 };
        readonly Button sair = new Button { Text = "Sair", Left = 532, Top = 432, Width = 90, Height = 30 };
        Action aoAvancar, aoVoltar;

        public Janela(string pacoteRaiz)
        {
            this.pacoteRaiz = pacoteRaiz;
            Text = "FB27 — Instalador";
            ClientSize = new Size(640, 474);
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White; ForeColor = Color.Black;
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            var topo = new Panel { Left = 0, Top = 0, Width = 640, Height = 56, BackColor = Verde };
            topo.Controls.Add(new Label { Text = "FB27", Left = 16, Top = 8, AutoSize = true, ForeColor = Amarelo, Font = new Font("Segoe UI", 20f, FontStyle.Bold) });
            titulo = new Label { Left = 110, Top = 18, Width = 510, Height = 24, ForeColor = Color.White, Font = new Font("Segoe UI", 11f) };
            topo.Controls.Add(titulo);
            Controls.AddRange(new Control[] { topo, corpo, voltar, avancar, sair });
            voltar.Click += (s, e) => { if (aoVoltar != null) aoVoltar(); };
            avancar.Click += (s, e) => { if (aoAvancar != null) aoAvancar(); };
            sair.Click += (s, e) => Close();
            FormClosing += (s, e) =>
            {
                if (!trabalhando) return;
                e.Cancel = true;
                if (cancelar == null) { MessageBox.Show(this, "Desinstalando o FB27. Aguarde terminar antes de fechar, para o jogo não ficar pela metade.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                if (MessageBox.Show(this, "Cancelar e desfazer o que já foi feito?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    cancelar.Cancel();
            };
            Load += (s, e) => TelaBoasVindas();
        }

        readonly Label titulo;

        /// textoAvancar null = sem botão de avançar nesta tela.
        void Pagina(string t, Action avancarAcao, string textoAvancar = null, Action voltarAcao = null)
        {
            corpo.Controls.Clear();
            titulo.Text = t;
            aoAvancar = avancarAcao; aoVoltar = voltarAcao;
            avancar.Width = 100; avancar.Left = 426; voltar.Left = 330;
            avancar.Text = textoAvancar ?? ""; avancar.Visible = textoAvancar != null; avancar.Enabled = true;
            voltar.Visible = voltarAcao != null;
            sair.Enabled = true;
        }

        Label Texto(string t, int y, int h = 20, bool negrito = false)
        {
            var l = new Label { Text = t, Left = 20, Top = y, Width = 600, Height = h, Font = negrito ? new Font(Font, FontStyle.Bold) : Font };
            corpo.Controls.Add(l);
            return l;
        }

        void Erro(string msg) { MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        // 1
        void TelaBoasVindas()
        {
            try { if (Partes.PrecisaJuntar(pacoteRaiz)) { TelaPartes(); return; } }
            catch (Exception ex) { Pagina("Pacote inválido", null); Texto("partes.json: " + ex.Message, 20, 60); return; }
            try { manifesto = Pacote.Carregar(pacoteRaiz); }
            catch (AssinaturaInvalida) { Pagina("Pacote inválido", null); Texto("A assinatura do pacote não confere: ele foi alterado ou baixado com defeito.", 20, 40); Texto("Baixe de novo pela página oficial do FB27. Nada foi alterado no seu jogo.", 64, 40); return; }
            catch (FileNotFoundException) { manifesto = null; }
            catch (Exception ex) { Pagina("Pacote inválido", null); Texto(ex.Message, 20, 60); return; }

            Pagina(manifesto != null ? "FB27 " + manifesto.versao : "FB27", null);
            if (manifesto != null)
            {
                Texto("Mod de futebol brasileiro para o FIFA 14.", 20);
                Texto(string.Format("Pacote: {0:N0} arquivos, {1:N1} GB.", manifesto.arquivos.Count, manifesto.arquivos.Sum(a => a.bytes) / 1073741824.0), 44);
            }
            else Texto("Sem pacote nesta pasta: só é possível desinstalar.", 20);
            Texto("O FIFA 14 precisa estar instalado e fechado.", 68);
            int y = 120;
            if (manifesto != null)
            {
                var b = new Button { Text = "Instalar ou atualizar", Left = 20, Top = y, Width = 220, Height = 36 };
                b.Click += (s, e) => TelaPasta(false);
                corpo.Controls.Add(b); y += 44;
            }
            var d = new Button { Text = "Desinstalar", Left = 20, Top = y, Width = 220, Height = 36 };
            d.Click += (s, e) => TelaPasta(true);
            corpo.Controls.Add(d);
        }

        // 0: partes do Google Drive ao lado do instalador
        void TelaPartes()
        {
            var p = Partes.Ler(pacoteRaiz);
            var prob = Partes.Problemas(pacoteRaiz, p);
            Pagina("FB27 " + p.versao + ": juntar as partes", null);
            if (prob.Count > 0)
            {
                Texto("Coloque TODAS as partes baixadas do Google Drive nesta pasta, ao lado do instalador:", 20);
                Texto(pacoteRaiz, 44);
                var l = new TextBox { Left = 20, Top = 74, Width = 600, Height = 200, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Color.Black, Text = string.Join(Environment.NewLine, prob) };
                corpo.Controls.Add(l);
                var de = new Button { Text = "Conferir de novo", Left = 20, Top = 290, Width = 220, Height = 36 };
                de.Click += (s, e) => TelaBoasVindas();
                corpo.Controls.Add(de);
                return;
            }
            Texto(string.Format("As {0} partes estão nesta pasta. O instalador vai juntá-las ({1:N1} GB) e conferir cada uma.", p.partes.Count, p.partes.Sum(x => x.bytes) / 1073741824.0), 20, 40);
            Texto("Precisa de espaço livre igual ao das partes neste disco. O jogo ainda não é alterado.", 64);
            var b = new Button { Text = "Juntar e conferir", Left = 20, Top = 100, Width = 220, Height = 36 };
            corpo.Controls.Add(b);
            b.Click += (s, e) =>
            {
                b.Enabled = false;
                var barra = new ProgressBar { Left = 20, Top = 150, Width = 600, Height = 22 };
                var linha = Texto("", 180, 60);
                corpo.Controls.Add(barra);
                trabalhando = true;
                var t = new Thread(() =>
                {
                    Exception erro = null; int ult = -1;
                    try { Partes.Juntar(pacoteRaiz, (x, tt) => { int pc = tt == 0 ? 100 : (int)(x * 100 / tt); if (pc != ult) { ult = pc; Depois(() => { barra.Value = Math.Min(100, pc); linha.Text = string.Format("{0:N1} de {1:N1} GB", x / 1024.0, tt / 1024.0); }); } }, null); }
                    catch (Exception ex) { erro = ex; }
                    Depois(() =>
                    {
                        trabalhando = false;
                        if (erro == null) TelaBoasVindas();
                        else { linha.Text = "Não deu para juntar: " + erro.Message; b.Enabled = true; b.Text = "Tentar de novo"; }
                    });
                });
                t.IsBackground = false;
                t.Start();
            };
        }

        // 2
        void TelaPasta(bool desinstalar)
        {
            Pagina(desinstalar ? "Desinstalar: pasta do jogo" : "Pasta do jogo", null, "Avançar", TelaBoasVindas);
            Texto("Pasta do FIFA 14 (a pasta \"FIFA 14\" ou a \"Game\" dentro dela):", 20);
            var caixa = new ComboBox { Left = 20, Top = 46, Width = 480, DropDownStyle = ComboBoxStyle.DropDown };
            foreach (var p in Motor.ProcurarJogo()) caixa.Items.Add(p);
            string ultima = Ini.Ler("UltimaPasta");
            if (!string.IsNullOrEmpty(ultima)) caixa.Text = ultima; else if (caixa.Items.Count > 0) caixa.SelectedIndex = 0;
            var procurar = new Button { Text = "Procurar…", Left = 508, Top = 45, Width = 100, Height = 26 };
            procurar.Click += (s, e) =>
            {
                using (var f = new FolderBrowserDialog { Description = "Escolha a pasta do FIFA 14" })
                    if (f.ShowDialog(this) == DialogResult.OK) caixa.Text = f.SelectedPath;
            };
            var estado = Texto("", 84, 40);
            corpo.Controls.AddRange(new Control[] { caixa, procurar });
            aoAvancar = () =>
            {
                string game = Motor.NormalizarPastaDoJogo(caixa.Text.Trim());
                if (game == null) { estado.Text = "fifa14.exe não encontrado nessa pasta."; return; }
                Ini.Gravar("UltimaPasta", game);
                motor = new Motor(game, manifesto != null ? pacoteRaiz : null) { Manifesto = manifesto };
                if (desinstalar) TelaDesinstalar(); else TelaConferencia();
            };
        }

        // 3
        void TelaConferencia()
        {
            Pagina("Conferência", null, "Avançar", () => TelaPasta(false));
            var lista = new Panel { Left = 20, Top = 16, Width = 600, Height = 330, AutoScroll = true, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            corpo.Controls.Add(lista);
            avancar.Enabled = false;
            lista.Controls.Add(new Label { Text = "conferindo o jogo e o pacote (pode levar alguns segundos)…", Left = 6, Top = 6, Width = 560, ForeColor = Color.Black });
            new Thread(() =>
            {
                List<Checagem> r;
                try { r = motor.Conferir(); }
                catch (Exception ex) { r = new List<Checagem> { new Checagem { Numero = 0, Nivel = Nivel.Erro, Texto = ex.Message } }; }
                Depois(() =>
                {
                    lista.Controls.Clear();
                    int y = 4;
                    var dica = new ToolTip();
                    foreach (var c in r)
                    {
                        var cor = c.Nivel == Nivel.Erro ? Color.FromArgb(255, 220, 220) : c.Nivel == Nivel.Aviso ? Color.FromArgb(255, 240, 190) : Color.White;
                        var marca = new Label { Text = c.Nivel == Nivel.Ok ? "ok" : c.Nivel == Nivel.Info ? "info" : c.Nivel == Nivel.Aviso ? "aviso" : "ERRO",
                                                Left = 4, Top = y, Width = 50, Height = 22, BackColor = cor, ForeColor = c.Nivel == Nivel.Ok ? Verde : Color.Black,
                                                TextAlign = ContentAlignment.MiddleLeft, Font = new Font(Font, FontStyle.Bold) };
                        var txt = new Label { Text = c.Texto, Left = 54, Top = y, Width = 520, Height = 22, BackColor = cor, ForeColor = Color.Black,
                                              TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
                        dica.SetToolTip(txt, c.Texto);
                        lista.Controls.Add(marca); lista.Controls.Add(txt);
                        y += 24;
                    }
                    bool erro = r.Any(c => c.Nivel == Nivel.Erro);
                    if (erro && r.Any(c => c.Numero == 13) && !EhAdmin())
                    {
                        avancar.Text = "Abrir como administrador"; avancar.Enabled = true;
                        avancar.Width = 190; avancar.Left = 336; voltar.Left = 240;
                        aoAvancar = ReabrirComoAdmin;
                    }
                    else { avancar.Enabled = !erro; aoAvancar = TelaResumo; }
                });
            }) { IsBackground = true }.Start();
        }

        // 4
        void TelaResumo()
        {
            Pagina("O que vai mudar", null, motor.EhAtualizacao ? "Atualizar" : "Instalar", TelaConferencia);
            int y = 16;
            Texto(motor.EhAtualizacao ? "Atualiza o FB27 " + motor.ReciboAtual.versao + " para " + manifesto.versao + ": só copia o que mudou e mantém as suas configurações."
                                      : "Instala o FB27 " + manifesto.versao + " em " + motor.Game + ".", y, 40); y += 48;
            Texto("Antes de mudar qualquer arquivo do jogo, ele vai para mods\\FB27_BACKUP. O fifa14.exe recebe a opção de memória (LAA); o original fica guardado.", y, 40); y += 48;
            Texto("Os saves (Documentos\\FIFA 14) não são tocados.", y); y += 28;
            var atalho = new CheckBox { Text = "Criar atalho na área de trabalho", Left = 20, Top = y, Width = 400, Checked = !motor.EhAtualizacao };
            corpo.Controls.Add(atalho);
            aoAvancar = () => TelaInstalando(new Motor.Opcoes { Atalho = atalho.Checked });
        }

        // 5
        void TelaInstalando(Motor.Opcoes op)
        {
            Pagina("Instalando", null);
            var barra = new ProgressBar { Left = 20, Top = 20, Width = 600, Height = 22 };
            var linha = Texto("", 50);
            var detalhes = new TextBox { Left = 20, Top = 80, Width = 600, Height = 260, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Color.Black };
            corpo.Controls.AddRange(new Control[] { barra, detalhes });
            var cancelarBtn = new Button { Text = "Cancelar", Left = 532, Top = 432, Width = 90, Height = 30 };
            sair.Visible = false; Controls.Add(cancelarBtn);
            cancelar = new CancellationTokenSource();
            cancelarBtn.Click += (s, e) => { cancelarBtn.Enabled = false; linha.Text = "cancelando: desfazendo o que já foi feito…"; cancelar.Cancel(); };
            motor.Log = s => Depois(() => detalhes.AppendText(s + Environment.NewLine));
            motor.Etapa = s => Depois(() => linha.Text = s);
            int ultimoPct = -1;
            motor.Progresso = (a, b) =>
            {
                int pct = b == 0 ? 100 : (int)(a * 100L / b);
                if (pct == ultimoPct) return;
                ultimoPct = pct;
                Depois(() => { barra.Value = Math.Min(100, pct); linha.Text = string.Format("{0:N0} de {1:N0} arquivos", a, b); });
            };
            trabalhando = true;
            var t = new Thread(() =>
            {
                Exception erro = null;
                try { motor.Instalar(op, cancelar.Token); }
                catch (Exception ex) { erro = ex; }
                Depois(() =>
                {
                    trabalhando = false;
                    Controls.Remove(cancelarBtn); sair.Visible = true;
                    if (erro == null) TelaConcluido();
                    else
                    {
                        titulo.Text = erro is OperationCanceledException ? "Cancelado" : "Não instalado";
                        linha.Text = erro is OperationCanceledException ? "Cancelado. O que foi feito foi desfeito." : "Erro: " + erro.Message + ". O que foi feito foi desfeito.";
                        detalhes.AppendText(erro.ToString() + Environment.NewLine);
                    }
                });
            });
            t.IsBackground = false;   // fechar a janela não interrompe a cópia no meio
            t.Start();
        }

        // 6
        void TelaConcluido()
        {
            Pagina("FB27 " + manifesto.versao + " instalado", null);
            Texto("Backup do que mudou: " + Path.Combine(motor.Game, "mods", "FB27_BACKUP"), 20, 40);
            Texto("Para jogar, abra o FB27 Launcher (FB27Launcher.exe na pasta do jogo).", 64);
            var abrir = new Button { Text = "Abrir pasta do jogo", Left = 20, Top = 100, Width = 180, Height = 32 };
            abrir.Click += (s, e) => Process.Start("explorer.exe", "\"" + motor.Game + "\"");
            corpo.Controls.Add(abrir);
            sair.Text = "Fechar";
        }

        // 7
        void TelaDesinstalar()
        {
            Pagina("Desinstalar", null, "Desinstalar", () => TelaPasta(true));
            if (motor.ReciboAtual == null) { Texto("O FB27 não foi instalado nesta pasta pelo instalador (não há recibo).", 20, 40); avancar.Visible = false; return; }
            Texto("Volta o fifa14.exe original, os arquivos guardados no backup e as pastas originais do jogo.", 20, 40);
            Texto("Os saves (Documentos\\FIFA 14) não são apagados. Carreiras e logs do FB27 vão para mods\\FB27_BACKUP.", 64, 40);
            var barra = new ProgressBar { Left = 20, Top = 104, Width = 600, Height = 22, Visible = false };
            var linha = Texto("", 130);
            var detalhes = new TextBox { Left = 20, Top = 156, Width = 600, Height = 190, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.White, ForeColor = Color.Black };
            corpo.Controls.AddRange(new Control[] { barra, detalhes });
            aoAvancar = () =>
            {
                if (motor.ProcessoAberto() != null) { Erro("Feche o " + motor.ProcessoAberto() + " antes."); return; }
                avancar.Enabled = false; voltar.Visible = false; sair.Enabled = false; trabalhando = true; cancelar = null;
                titulo.Text = "Desinstalando…"; barra.Visible = true; linha.Text = "Desinstalando: aguarde, não feche esta janela.";
                motor.Log = s => Depois(() => detalhes.AppendText(s + Environment.NewLine));
                int ultimoPct = -1;
                motor.Progresso = (a, b) =>
                {
                    int pct = b == 0 ? 100 : (int)(a * 100L / b);
                    if (pct == ultimoPct) return;
                    ultimoPct = pct;
                    Depois(() => { barra.Value = Math.Min(100, pct); linha.Text = string.Format("Desinstalando: {0:N0} de {1:N0} itens. Não feche esta janela.", a, b); });
                };
                new Thread(() =>
                {
                    Exception erro = null;
                    try { motor.Desinstalar(); } catch (Exception ex) { erro = ex; }
                    Depois(() =>
                    {
                        trabalhando = false; sair.Enabled = true; barra.Value = 100;
                        linha.Text = erro == null ? "Pronto: o FB27 foi removido. Pode fechar." : "Parou com erro: veja abaixo.";
                        titulo.Text = erro == null ? "FB27 desinstalado" : "Desinstalação incompleta";
                        detalhes.AppendText((erro == null ? "Pronto." : "Erro: " + erro.Message) + Environment.NewLine);
                        avancar.Visible = false; sair.Text = "Fechar";
                    });
                }) { IsBackground = false }.Start();
            };
        }

#if TESTE
        /// Capturas das telas para conferir o visual (build de teste).
        public void Capturar(string game, string saida)
        {
            Directory.CreateDirectory(saida);
            Show();
            Action<string> foto = nome =>
            {
                for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(20); }
                using (var bmp = new Bitmap(Width, Height)) { DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save(Path.Combine(saida, nome + ".png")); }
            };
            foto("1-boas-vindas");
            TelaPasta(false);
            ((ComboBox)corpo.Controls.OfType<ComboBox>().First()).Text = game;
            foto("2-pasta");
            aoAvancar();
            var fim = DateTime.Now.AddSeconds(20);
            while (!avancar.Enabled && DateTime.Now < fim) { Application.DoEvents(); Thread.Sleep(50); }
            foto("3-conferencia");
            if (aoAvancar == TelaResumo) { TelaResumo(); foto("4-resumo"); }
            TelaPasta(true);
            ((ComboBox)corpo.Controls.OfType<ComboBox>().First()).Text = game;
            aoAvancar();
            foto("7-desinstalar");
            Close();
        }
#endif

        void Depois(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); }
            catch (InvalidOperationException) { }
        }

        static bool EhAdmin() { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }

        void ReabrirComoAdmin()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true, WorkingDirectory = pacoteRaiz });
                Close();
            }
            catch (System.ComponentModel.Win32Exception) { Erro("O Windows não deu a autorização."); }
        }
    }

    /// Só a última pasta usada, ao lado do instalador.
    static class Ini
    {
        static string Arq { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "FB27-Instalador.ini"); } }
        public static string Ler(string chave)
        {
            try { foreach (var l in File.ReadAllLines(Arq)) if (l.StartsWith(chave + "=")) return l.Substring(chave.Length + 1); } catch { }
            return null;
        }
        public static void Gravar(string chave, string valor)
        {
            try { File.WriteAllText(Arq, chave + "=" + valor + Environment.NewLine); } catch { }
        }
    }
}
