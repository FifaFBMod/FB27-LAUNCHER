using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("FB27 Instalador")]
[assembly: AssemblyProduct("FB27")]
[assembly: AssemblyDescription("Instalador do mod FB27 para o FIFA 14")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

namespace FB27Instalador
{
    static class Programa
    {
        [STAThread]
        static int Main(string[] args)
        {
#if TESTE
            // Linha de comando só no build de teste: conferir / instalar / desinstalar numa pasta de jogo FALSA.
            if (args.Length > 0) { Console.OutputEncoding = new System.Text.UTF8Encoding(false); return Teste(args); }
#endif
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string raiz = Path.GetDirectoryName(Application.ExecutablePath);
            Application.Run(new Janela(raiz));
            return 0;
        }

#if TESTE
        static int Teste(string[] a)
        {
            try
            {
                if (a[0] == "--capturas")   // --capturas <pacote> <game> <saida>
                {
                    Application.EnableVisualStyles();
                    new Janela(a[1]).Capturar(a[2], a[3]);
                    return 0;
                }
                if (a[0] == "--juncao")   // teste isolado do P/Invoke: --juncao <juncao> <alvo>
                {
                    Nativo.CriarJuncao(a[1], a[2]);
                    Console.WriteLine("alvo lido: " + Nativo.AlvoJuncao(a[1]));
                    Nativo.RemoverJuncao(a[1]);
                    Console.WriteLine("removida: " + !Directory.Exists(a[1]) + ", alvo intacto: " + Directory.Exists(a[2]));
                    return 0;
                }
                if (a[0] == "--juntar")   // --juntar <pasta com partes.json e as partes>
                {
                    var pj = Partes.Ler(a[1]);
                    if (pj == null) { Console.WriteLine("sem partes.json"); return 1; }
                    var prob = Partes.Problemas(a[1], pj);
                    foreach (var x in prob) Console.WriteLine("FALTA: " + x);
                    if (prob.Count > 0) return 4;
                    long ult = -1;
                    Partes.Juntar(a[1], (x, t) => { long pc = t == 0 ? 100 : x * 100 / t; if (pc != ult) { ult = pc; Console.Write("\r  juntando " + pc + "%   "); } }, s => Console.WriteLine("\n  " + s));
                    Console.WriteLine("JUNTADO");
                    return 0;
                }
                string cmd = a[0], game = a.Length > 1 ? a[1] : null, pacote = a.Length > 2 ? a[2] : null;
                if (pacote != null && Partes.PrecisaJuntar(pacote)) { Console.WriteLine("ERRO: há partes ainda não juntadas: rode --juntar " + pacote); return 4; }
                var m = new Motor(game, pacote) { Log = s => Console.WriteLine("  " + s) };
                if (pacote != null) m.Manifesto = Pacote.Carregar(pacote);
                switch (cmd)
                {
                    case "--conferir":
                        var r = m.Conferir();
                        foreach (var c in r) Console.WriteLine(c);
                        return r.Any(c => c.Nivel == Nivel.Erro) ? 2 : 0;
                    case "--instalar":
                    case "--instalar-cancelando":
                        var cts = new CancellationTokenSource();
                        if (cmd == "--instalar-cancelando")
                        {
                            int limite = int.Parse(a[3]);
                            m.Progresso = (x, t) => { if (x >= limite) cts.Cancel(); };
                        }
                        m.Instalar(new Motor.Opcoes { Atalho = cmd == "--instalar" }, cts.Token);
                        Console.WriteLine("INSTALADO " + m.Manifesto.versao);
                        return 0;
                    case "--desinstalar":
                        m.Desinstalar();
                        Console.WriteLine("DESINSTALADO");
                        return 0;
                }
                Console.WriteLine("comando desconhecido");
                return 1;
            }
            catch (OperationCanceledException) { Console.WriteLine("CANCELADO (desfeito)"); return 3; }
            catch (Exception e) { Console.WriteLine("ERRO: " + e.Message); return 1; }
        }
#endif
    }
}
