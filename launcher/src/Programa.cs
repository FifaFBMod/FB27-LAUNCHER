// FB27 Launcher — ponto de entrada.
using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("FB27 Launcher")]
[assembly: AssemblyDescription("Launcher do FB27 (mod gratuito do FIFA 14). Venda proibida.")]
[assembly: AssemblyCompany("FB27 (FifaFBMod)")]
[assembly: AssemblyProduct("FB27")]
[assembly: AssemblyCopyright("Mod gratuito. Venda proibida. github.com/FifaFBMod/FB27-LAUNCHER")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]
[assembly: AssemblyInformationalVersion("0.1.0")]

namespace FB27Launcher
{
    static class Programa
    {
        public static bool Reabrir;

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
#if TESTE
            if (args.Length == 2 && args[0] == "--verificar-manifesto") return Testes.VerificarManifesto(args[1]);
            if (args.Length == 3 && args[0] == "--capturas") return Testes.Capturas(args[1], args[2]);
            if (args.Length == 4 && args[0] == "--teste-aplicar") return Testes.AplicarLocal(args[1], args[2], args[3]);
            if (args.Length == 1 && args[0] == "--teste") return Testes.Rodar();
            if (args.Length == 2 && args[0] == "--teste-dlls") return Testes.Dlls(args[1]);
#endif

            string id = Config.Ler("Launcher", "Idioma", "");
            Textos.Idioma = id == "pt" || id == "en" || id == "es" ? id : Textos.IdiomaDoSistema();
            if (!Jogo.Achar())
            {
                MessageBox.Show(Textos.Tx("sem_jogo"), Textos.Tx("titulo"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            Dlls2013.Conferir();
            do { Reabrir = false; Application.Run(new JanelaPrincipal()); } while (Reabrir);
            return 0;
        }
    }
}
