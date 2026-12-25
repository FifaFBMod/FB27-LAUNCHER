// Textos em português (a própria chave), inglês e espanhol. Sem tradução cadastrada, aparece o português.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace FB27Launcher
{
    /// Defeitos que o jogador não tem como entender pelo detalhe: o detalhe vai para o registro e a tela diz o que fazer.
    static class Erros
    {
        public static Exception Pacote(string detalhe, string alvo) { FB27Instalador.Registro.Linha("arquivos do mod com defeito: " + detalhe + ": " + alvo); return new InvalidDataException(Textos.F("Os arquivos do mod estão com defeito: {0}. Baixe de novo pela página oficial.", alvo)); }
        public static Exception Atualizacao(string detalhe, string alvo) { FB27Instalador.Registro.Linha("atualização com defeito: " + detalhe + ": " + alvo); return new InvalidOperationException(Textos.F("A atualização veio com defeito: {0}. Nada foi trocado. Tente mais tarde.", alvo)); }
        public static Exception Big(string detalhe, string alvo) { FB27Instalador.Registro.Linha(".big com defeito: " + detalhe + ": " + alvo); return new InvalidDataException(Textos.F("O arquivo {0} do jogo está incompleto ou com defeito. Confira a sua instalação do FIFA 14.", Path.GetFileName(alvo))); }
        public static Exception Ligacao(string pasta, int codigo) { FB27Instalador.Registro.Linha("ligação de pasta: erro " + codigo + " do Windows em " + pasta); return codigo == 5 ? (Exception)new UnauthorizedAccessException(pasta) : new IOException(Textos.F("O Windows não deixou ligar a pasta {0} (erro {1}). Confira se o disco é NTFS e tente de novo.", pasta, codigo)); }
    }

    static class Textos
    {
        public static string Idioma = "pt";
        static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>();
        public static readonly HashSet<string> Faltando = new HashSet<string>();

        static Textos()   // textos.tsv: português <TAB> inglês <TAB> espanhol
        {
            using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("textos.tsv"), Encoding.UTF8))
                for (string l; (l = r.ReadLine()) != null;) { var p = l.Split('\t'); if (p.Length == 3) D[p[0]] = new[] { p[1], p[2] }; }
        }

        public static string T(string pt)
        {
            string[] v;
            if (!D.TryGetValue(pt, out v)) { lock (Faltando) Faltando.Add(pt); return pt; }
            string s = Idioma == "en" ? v[0] : Idioma == "es" ? v[1] : pt; lock (ditos) ditos.Add(s); return s;
        }

        static readonly HashSet<string> ditos = new HashSet<string>();

        /// Mensagem com valores no meio ({0}, {1}...), já na língua da tela.
        public static string F(string pt, params object[] v) { string s = string.Format(T(pt), v); lock (ditos) ditos.Add(s); return s; }

        /// A mensagem foi escrita pelo launcher (e não pelo Windows ou pelo .NET, que falam a língua do Windows).
        public static bool Nossa(string s) { lock (ditos) return ditos.Contains(s) || s.Contains("\n") && s.Split('\n').Any(l => ditos.Contains(l)); }

        public static string Tx(string k)   // chaves usadas pelas peças que vieram do launcher 0.1.0
        {
            switch (k)
            {
                case "fifa_aberto": return T("Feche o FIFA 14 primeiro");
            }
            return k;
        }

        public static string IdiomaDoSistema()
        {
            // Windows em inglês com a região em Brasil ou Portugal: o jogador fala português
            string geo = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\International\Geo", "Name", null) as string;
            if (geo == "BR" || geo == "PT") return "pt";
            string c = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return c == "en" || c == "es" ? c : (c == "pt" ? "pt" : "en");
        }
    }
}
