// Diagnóstico dos arquivos do download: diz na tela (e no FB27-Instalador-log.txt) o motivo exato de cada arquivo não servir,
// acha partes com nome trocado ou em outra pasta e repõe os arquivos pequenos que já vêm dentro do próprio instalador.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using FB27Launcher;

namespace FB27Instalador
{
    /// Log em arquivo, ao lado do instalador (ou na pasta temporária, se ali não dá para gravar).
    static class Registro
    {
        static readonly object trava = new object();
        public static string Arq;

        public static void Iniciar(string raiz)
        {
            Directory.CreateDirectory(raiz);
            string f = Path.Combine(raiz, "FB27Launcher.log");
            try { if (File.Exists(f) && new FileInfo(f).Length > (2 << 20)) File.Delete(f); File.AppendAllText(f, Environment.NewLine, new UTF8Encoding(true)); Arq = f; }
            catch (Exception) { }
            Linha("======== FB27 Launcher " + Assembly.GetExecutingAssembly().GetName().Version + " ========");
            Linha("programa: " + Assembly.GetExecutingAssembly().Location);
            Linha("Windows: " + Environment.OSVersion.VersionString + (Environment.Is64BitOperatingSystem ? " 64 bits" : " 32 bits"));
        }

        public static void Linha(string s)
        {
            if (Arq == null) return;
            lock (trava) { try { File.AppendAllText(Arq, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss  ") + s + Environment.NewLine, Encoding.UTF8); } catch (Exception) { } }
        }

        public static string Texto() { try { return Arq == null ? "" : File.ReadAllText(Arq, Encoding.UTF8); } catch (Exception) { return ""; } }
    }

    public class ItemDiag
    {
        public string Nome, Motivo, Achado;   // Achado: caminho do arquivo certo, quando está com outro nome ou em outra pasta
        public bool Ok, Falta;   // Falta: não está na pasta (diferente de estar com defeito)
        public override string ToString() { return (Ok ? "OK      " : "ERRO    ") + Nome + (Motivo == null ? "" : ": " + Motivo); }
    }

    public class Relatorio
    {
        public List<ItemDiag> Itens = new List<ItemDiag>();
        public List<string> Avisos = new List<string>();
        public bool Ok { get { return Itens.All(x => x.Ok); } }
        public string Texto { get { return string.Join(Environment.NewLine, Itens.Where(x => !x.Ok).Concat(Itens.Where(x => x.Ok)).Select(x => x.ToString()).Concat(Avisos.Select(a => "AVISO   " + a))); } }
    }

    static class Diagnostico
    {
        // ───────── arquivos pequenos embutidos no instalador ─────────

        public static byte[] Embutido(string nome)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome + ".gz"))
            {
                if (s == null) return null;
                using (var g = new GZipStream(s, CompressionMode.Decompress)) using (var m = new MemoryStream()) { g.CopyTo(m); return m.ToArray(); }
            }
        }

        // ───────── conferência das partes ─────────

        public static string Gb(long b) { return string.Format("{0:N2} GB", b / 1e9); }

        static IEnumerable<FileInfo> Arquivos(string pasta, int fundo)
        {
            FileInfo[] fs; DirectoryInfo[] ds;
            try { var d = new DirectoryInfo(pasta); fs = d.GetFiles(); ds = fundo > 0 ? d.GetDirectories() : new DirectoryInfo[0]; }
            catch (Exception) { yield break; }
            foreach (var f in fs) yield return f;
            foreach (var d in ds)
                if (!d.Name.Equals("pacote", StringComparison.OrdinalIgnoreCase) && (d.Attributes & FileAttributes.ReparsePoint) == 0)
                    foreach (var f in Arquivos(d.FullName, fundo - 1)) yield return f;
        }

        public static Relatorio Rodar(string raiz, PartesInfo p)
        {
            var r = new Relatorio();
            string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var lugares = new List<FileInfo>();
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string, int> olhar = (pasta, fundo) => { if (!string.IsNullOrEmpty(pasta)) foreach (var f in Arquivos(pasta, fundo)) if (vistos.Add(f.FullName)) lugares.Add(f); };
            olhar(raiz, 2);
            var naPasta = lugares.Where(f => f.DirectoryName.TrimEnd('\\').Equals(raiz.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();

            bool olhouFora = false;
            for (int i = 0; i < p.partes.Count; i++)
            {
                var x = p.partes[i];
                var it = new ItemDiag { Nome = x.nome };
                r.Itens.Add(it);
                var fi = new FileInfo(Path.Combine(raiz, x.nome));
                if (fi.Exists && fi.Length == x.bytes)
                {
                    try { using (fi.Open(FileMode.Open, FileAccess.Read, FileShare.Read)) { } it.Ok = true; it.Motivo = Gb(x.bytes); }
                    catch (UnauthorizedAccessException) { it.Motivo = Textos.F("Está na pasta, mas o Windows não deixa ler. Confira a permissão da pasta e o antivírus"); }
                    catch (IOException) { it.Motivo = Textos.F("Está na pasta, mas outro programa está usando. Espere o download, o antivírus ou a sincronização terminar"); }
                    continue;
                }
                if (!olhouFora) { olhouFora = true; olhar(Path.GetDirectoryName(raiz.TrimEnd('\\')), 0); olhar(Path.Combine(perfil, "Downloads"), 2); olhar(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), 1); }
                string ini = Path.GetFileNameWithoutExtension(x.nome);
                var num = new Regex("parte" + (i + 1).ToString("00") + @"(?!\d)", RegexOptions.IgnoreCase);
                var parecidos = lugares.Where(f => !f.FullName.Equals(fi.FullName, StringComparison.OrdinalIgnoreCase) && (f.Name.StartsWith(ini, StringComparison.OrdinalIgnoreCase) || num.IsMatch(f.Name))).ToList();
                var certo = parecidos.FirstOrDefault(f => f.Length == x.bytes);
                if (certo != null)
                {
                    it.Achado = certo.FullName;
                    bool mesma = naPasta.Contains(certo);
                    it.Falta = !mesma; it.Motivo = mesma ? Textos.F("Está na pasta com outro nome: {0}", certo.Name) : Textos.F("Está em outra pasta: {0}", certo.FullName);
                }
                else if (fi.Exists && fi.Length < x.bytes) it.Motivo = Textos.F("Download incompleto: tem {0} de {1}. Baixe de novo só este arquivo", Gb(fi.Length), Gb(x.bytes));
                else if (fi.Exists) it.Motivo = Textos.F("Tamanho errado: tem {0:N0} bytes, o certo é {1:N0}. Baixe de novo só este arquivo", fi.Length, x.bytes);
                else if (Directory.Exists(fi.FullName)) it.Motivo = Textos.F("É uma pasta com esse nome, não o arquivo. Baixe o arquivo");
                else if (parecidos.Count > 0) { it.Falta = true; it.Motivo = Textos.F("Não está na pasta. Só achei um arquivo incompleto: {0} ({1} de {2}). Baixe de novo", parecidos[0].FullName, Gb(parecidos[0].Length), Gb(x.bytes)); }
                else { it.Falta = true; it.Motivo = Textos.F("Não está na pasta. Baixe este arquivo"); }
            }

            if (r.Ok) return r;
            string temp = Path.GetTempPath().TrimEnd('\\');
            if (raiz.StartsWith(temp, StringComparison.OrdinalIgnoreCase) || raiz.IndexOf(".zip", StringComparison.OrdinalIgnoreCase) >= 0)
                r.Avisos.Add(Textos.F("O launcher foi aberto de dentro de um ZIP ou de uma pasta temporária. Extraia e abra o launcher que está junto dos .bin."));
            var zips = naPasta.Where(f => f.Extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".rar", StringComparison.OrdinalIgnoreCase)).Select(f => f.Name).ToList();
            if (zips.Count > 0) r.Avisos.Add(Textos.F("Há arquivo compactado na pasta: {0}. Extraia tudo nesta pasta.", string.Join(", ", zips)));
            var baixando = lugares.Where(f => new[] { ".crdownload", ".part", ".opdownload", ".partial" }.Contains(f.Extension.ToLowerInvariant())).Select(f => f.Name).ToList();
            if (baixando.Count > 0) r.Avisos.Add(Textos.F("Há download ainda não terminado: {0}", string.Join(", ", baixando.Take(5))));
            return r;
        }

        /// Põe na pasta, com o nome certo, as partes achadas com outro nome ou em outra pasta do mesmo disco.
        public static void Arrumar(string raiz, Relatorio r)
        {
            foreach (var it in r.Itens.Where(x => !x.Ok && x.Achado != null))
            {
                string dest = Path.Combine(raiz, it.Nome);
                try
                {
                    if (!Path.GetPathRoot(it.Achado).Equals(Path.GetPathRoot(Path.GetFullPath(raiz)), StringComparison.OrdinalIgnoreCase))
                    { it.Motivo += ". " + Textos.F("Fica em outro disco: copie para a pasta dos arquivos"); Registro.Linha("não movido, outro disco: " + it.Achado); continue; }
                    if (File.Exists(dest)) File.Move(dest, dest + ".defeito-" + DateTime.Now.ToString("HHmmss"));
                    File.Move(it.Achado, dest);
                    Registro.Linha("movido: " + it.Achado + " -> " + dest);
                    it.Ok = true; it.Motivo = Textos.F("Arrumado pelo launcher");
                }
                catch (Exception ex) { it.Motivo += ". " + Textos.F("Não deu para mover: {0}", Explicar(ex)); Registro.Linha("falha ao mover " + it.Achado + ": " + ex); }
            }
        }

        static int Codigo(Exception ex) { var w = ex as System.ComponentModel.Win32Exception; return w != null ? w.NativeErrorCode : ex is IOException ? ex.HResult & 0xFFFF : 0; }

        public static bool DiscoCheio(Exception ex) { int c = Codigo(ex); return c == 0x70 || c == 0x27; }

        /// O motivo e o que fazer, na língua da tela. O texto do Windows vai para o registro.
        public static string Explicar(Exception ex)
        {
            if (DiscoCheio(ex)) return Textos.F("O disco encheu. Libere espaço e tente de novo.");
            if (Textos.Nossa(ex.Message)) return ex.Message;
            int c = Codigo(ex);
            if (c == 0x17) return Textos.F("O disco deu erro de leitura e pode estar com defeito. Copie os arquivos para outro disco e tente de novo.");
            if (c == 0x20 || c == 0x21) return Textos.F("Outro programa está usando o arquivo. Feche o jogo, espere o antivírus ou o download terminar e tente de novo.");
            if (c == 0xE1) return Textos.F("O antivírus bloqueou um arquivo. Veja nele qual foi e tente de novo.");
            if (c == 5 || ex is UnauthorizedAccessException) return Textos.F("O Windows negou o acesso a um arquivo ou pasta. Abra o launcher como administrador ou confira o antivírus.");
            if (c == 0x4C7) return Textos.F("Você cancelou o pedido do Windows. Nada foi mudado.");
            if (ex is System.Net.WebException) return Textos.F("Sem resposta do servidor. Confira a internet e tente de novo.");
            if (ex is FileNotFoundException || ex is DirectoryNotFoundException) return Textos.F("Um arquivo sumiu durante a tarefa. Confira se o disco está ligado e use Verificar e reparar.");
            if (ex is EndOfStreamException) return Textos.F("Um arquivo do download acabou antes da hora. Baixe de novo pela página oficial.");
            return Textos.F("Erro que o launcher não conhece: {0}. Use Relatar um problema em Ferramentas.", ex.Message.TrimEnd('.', ' '));
        }

        public static void RegistrarPasta(string raiz)
        {
            Registro.Linha("pasta dos arquivos: " + raiz);
            try { foreach (var f in new DirectoryInfo(raiz).GetFileSystemInfos()) { var a = f as FileInfo; Registro.Linha("   " + (a == null ? "[pasta]        " : a.Length.ToString("N0").PadLeft(15)) + "  " + f.Name); } }
            catch (Exception ex) { Registro.Linha("   não deu para listar: " + ex.Message); }
        }
    }
}
