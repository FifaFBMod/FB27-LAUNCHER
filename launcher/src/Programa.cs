// FB27 Launcher: instala, atualiza, repara, configura, abre e desinstala o FB27.
//   sem argumentos            a janela
//   --pasta <game> <arquivos> reaberto como administrador
//   --desinstalar <game> <pid> cópia temporária que desinstala (o exe do jogo não consegue apagar a si mesmo)
//   --apos <pid>              reaberto depois de trocar o próprio launcher
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using FB27Instalador;

[assembly: AssemblyTitle("FB27 Launcher")]
[assembly: AssemblyDescription("Launcher do FB27, mod gratuito do FIFA 14. Venda proibida.")]
[assembly: AssemblyCompany("FB27 (FifaFBMod)")]
[assembly: AssemblyProduct("FB27")]
[assembly: AssemblyCopyright("Mod gratuito. Venda proibida. github.com/FifaFBMod/FB27-LAUNCHER")]
[assembly: AssemblyVersion("0.2.0.2")]
[assembly: AssemblyFileVersion("0.2.0.2")]
[assembly: AssemblyInformationalVersion("0.2.0")]

namespace FB27Launcher
{
    static class Programa
    {
        static void Esperar(string pid) { int n; if (!int.TryParse(pid, out n)) return; try { using (var p = Process.GetProcessById(n)) p.WaitForExit(20000); } catch (ArgumentException) { } }

        [STAThread]
        static int Main(string[] a)
        {
#if TESTE
            return Testes.Rodar(a);
#else
            string cmd = a.Length > 0 ? a[0] : "", game = null, arq = null;
            if (cmd == "--desinstalar" && a.Length == 3) { game = a[1]; Esperar(a[2]); }
            if (cmd == "--pasta" && a.Length == 3) { game = a[1]; arq = a[2]; }
            if (cmd == "--apos" && a.Length == 2) Esperar(a[1]);
            bool primeiro; var mx = new Mutex(true, "FB27Launcher", out primeiro);
            if (!primeiro && cmd == "") { foreach (var p in Process.GetProcessesByName("FB27Launcher")) if (p.MainWindowHandle != IntPtr.Zero) Mostrar(p.MainWindowHandle); return 0; }
            Registro.Iniciar(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FB27"));
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Registro.Linha("ERRO fatal: " + e.ExceptionObject);
            if (game != null) Jogo.Pasta = Motor.NormalizarPastaDoJogo(game); else Jogo.Achar();
            string id = Config.Ler("Launcher", "Idioma", ""); Textos.Idioma = id == "pt" || id == "en" || id == "es" ? id : Textos.IdiomaDoSistema();
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; var t = new Tela();
            app.DispatcherUnhandledException += (s, e) => { Registro.Linha("ERRO inesperado: " + e.Exception); e.Handled = true; MessageBox.Show(Diagnostico.Explicar(e.Exception), "FB27"); };
            t.Comecar(Jogo.Pasta, arq);
            t.Loaded += (s, e) => { if (cmd == "--desinstalar" && Jogo.Pasta != null) t.FazerDesinstalar(); else t.Ligar(); };
            app.Run(t); GC.KeepAlive(mx);
            return 0;
#endif
        }
#if !TESTE
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);
        static void Mostrar(IntPtr h) { ShowWindow(h, 9); SetForegroundWindow(h); }
#endif
    }
}
