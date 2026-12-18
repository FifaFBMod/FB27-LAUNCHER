// Partes do Google Drive (lançamento 0.1.0): o pacote\ vem dividido em partes de até 4 GB (FB27-v0.1.0.parte01.bin, …)
// e um partes.json, tudo na mesma pasta do instalador. As partes são o fluxo contínuo dos arquivos do pacote\, na ordem
// de partes.json, cortado em pedaços. O instalador:
//   1. confere se cada parte existe e tem o tamanho certo (diz qual falta ou veio incompleta);
//   2. junta: lê as partes em ordem, recria os arquivos em pacote\ e confere o SHA-256 de cada parte (diz qual veio corrompida);
//   3. grava pacote\.fb27-juntado. Na instalação cada arquivo ainda é conferido com o manifesto assinado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace FB27Instalador
{
    public class ParteInfo { public string nome; public long bytes; public string sha256; }
    public class ArqParte { public string caminho; public long bytes; }
    public class PartesInfo { public int formato; public string versao; public List<ParteInfo> partes = new List<ParteInfo>(); public List<ArqParte> arquivos = new List<ArqParte>(); }

    public static class Partes
    {
        public const string Nome = "partes.json";

        public static PartesInfo Ler(string raiz)
        {
            string arq = Path.Combine(raiz, Nome);
            if (!File.Exists(arq)) return null;
            var p = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<PartesInfo>(File.ReadAllText(arq, Encoding.UTF8));
            if (p == null || p.formato != 1 || p.partes.Count == 0) throw new InvalidDataException("partes.json em formato desconhecido");
            foreach (var x in p.partes)
                if (x.nome.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || x.sha256 == null || x.sha256.Length != 64) throw new InvalidDataException("parte inválida em partes.json: " + x.nome);
            foreach (var a in p.arquivos) Caminhos.Conferir(a.caminho);
            if (p.partes.Sum(x => x.bytes) != p.arquivos.Sum(a => a.bytes)) throw new InvalidDataException("partes.json incoerente (tamanhos)");
            return p;
        }

        static string Marca(string raiz) { return Path.Combine(raiz, "pacote", ".fb27-juntado"); }
        static string Id(string raiz) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(Path.Combine(raiz, Nome)))).Replace("-", ""); }

        /// true se há partes e o pacote\ ainda não foi juntado a partir delas.
        public static bool PrecisaJuntar(string raiz)
        {
            if (Ler(raiz) == null) return false;
            string m = Marca(raiz);
            return !(File.Exists(m) && File.ReadAllText(m).Trim() == Id(raiz));
        }

        /// Problemas de presença e tamanho, um por parte, em linguagem do jogador. Vazio = todas presentes.
        public static List<string> Problemas(string raiz, PartesInfo p)
        {
            var r = new List<string>();
            for (int i = 0; i < p.partes.Count; i++)
            {
                var x = p.partes[i]; var fi = new FileInfo(Path.Combine(raiz, x.nome));
                if (!fi.Exists) r.Add(string.Format("falta a parte {0} de {1}: {2}", i + 1, p.partes.Count, x.nome));
                else if (fi.Length != x.bytes) r.Add(string.Format("a parte {0} de {1} está incompleta: {2} ({3:N0} de {4:N0} bytes)", i + 1, p.partes.Count, x.nome, fi.Length, x.bytes));
            }
            return r;
        }

        /// Lê as partes como um fluxo só, conferindo o SHA-256 de cada uma ao terminar de lê-la.
        class Fluxo : IDisposable
        {
            readonly string raiz; readonly PartesInfo p; int i = -1; FileStream fs; SHA256 h; long resta;
            public Fluxo(string raiz, PartesInfo p) { this.raiz = raiz; this.p = p; }
            void Proxima()
            {
                Fechar();
                i++;
                fs = new FileStream(Path.Combine(raiz, p.partes[i].nome), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
                h = SHA256.Create(); resta = p.partes[i].bytes;
            }
            void Fechar()
            {
                if (fs == null) return;
                h.TransformFinalBlock(new byte[0], 0, 0);
                string s = BitConverter.ToString(h.Hash).Replace("-", "");
                fs.Dispose(); fs = null; h.Dispose();
                if (!s.Equals(p.partes[i].sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(string.Format("a parte {0} de {1} veio corrompida: {2}. Baixe de novo só essa parte.", i + 1, p.partes.Count, p.partes[i].nome));
            }
            public int Ler(byte[] buf, int n)
            {
                while (fs == null || resta == 0) Proxima();
                int k = fs.Read(buf, 0, (int)Math.Min(n, resta));
                if (k <= 0) throw new IOException("leitura interrompida em " + p.partes[i].nome);
                h.TransformBlock(buf, 0, k, null, 0); resta -= k;
                return k;
            }
            public void Terminar() { if (resta != 0 || i != p.partes.Count - 1) throw new InvalidDataException("as partes não fecham com a lista de arquivos"); Fechar(); }
            public void Dispose() { if (fs != null) { fs.Dispose(); fs = null; } }
        }

        public static void Juntar(string raiz, Action<long, long> progresso, Action<string> log)
        {
            var p = Ler(raiz);
            var prob = Problemas(raiz, p);
            if (prob.Count > 0) throw new FileNotFoundException(string.Join("\n", prob));
            string pac = Path.Combine(raiz, "pacote");
            string m = Marca(raiz);
            if (File.Exists(m)) File.Delete(m);
            long total = p.arquivos.Sum(a => a.bytes), feito = 0;
            var buf = new byte[1 << 20];
            using (var f = new Fluxo(raiz, p))
            {
                foreach (var a in p.arquivos)
                {
                    string dest = Caminhos.Dentro(pac, a.caminho);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (File.Exists(dest)) File.SetAttributes(dest, FileAttributes.Normal);
                    using (var o = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                    {
                        long r = a.bytes;
                        while (r > 0) { int k = f.Ler(buf, (int)Math.Min(buf.Length, r)); o.Write(buf, 0, k); r -= k; feito += k; if (progresso != null) progresso(feito >> 20, total >> 20); }
                    }
                }
                f.Terminar();
            }
            File.WriteAllText(m, Id(raiz));
            if (log != null) log(string.Format("pacote juntado: {0} partes, {1:N0} arquivos, {2:N1} GB, SHA de cada parte conferido", p.partes.Count, p.arquivos.Count, total / 1073741824.0));
        }
    }
}
