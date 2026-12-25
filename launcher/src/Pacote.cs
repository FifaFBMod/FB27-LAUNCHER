// O pacote que o instalador aplica: pasta "pacote\" com os arquivos (caminhos relativos à pasta Game)
// e MANIFESTO-PACOTE.json + MANIFESTO-PACOTE.json.sig (Ed25519 em base64, mesma chave do launcher).
//
// MANIFESTO-PACOTE.json:
// {
//   "formato": 1, "nome": "FB27", "versao": "0.1.0",
//   "arquivos": [ { "caminho": "mods/FB27_CORE/plugins/x.asi", "sha256": "…", "bytes": 123,
//                   "config": false,                                  // true: arquivo de configuração do jogador
//                   "requer": { "caminho": "data0.big", "sha256": "…" } } ],  // opcional: só instala se o .big do jogador bater
//   "exigidos":   [ ["data/loc/x.big", "mods/FB27_DATABASE/data/loc/x.big"] ], // originais da EA: basta existir um caminho de cada lista
//   "quarentena": [ "plugins/FB14Core.asi" ],                        // restos de versões antigas: vão para o backup
//   "extrair":    [ { "big": "data2.big", "nome": "data/sceneassets/stadium/stadium_177.rx3",       // originais da EA que o mod
//                     "caminho": "mods/FB27_GFX/data/...", "sha256": "…", "bytes": 123 } ]         // precisa soltos: copiados do .big do jogador
// }
// "marcador": true num arquivo = o conteúdo vem de um .fbig (mods/FB27_PACOTES); o instalador só cria um arquivo esparso de
// "bytes" zeros (não ocupa disco) e não há arquivo em pacote\ para ele. "sha256" é o SHA desses zeros.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using FB27Launcher;

namespace FB27Instalador
{
    public class Requer { public string caminho; public string sha256; }

    public class ArqPacote
    {
        public string caminho; public string sha256; public long bytes; public bool config; public bool marcador; public Requer requer;
    }

    public class Extrair { public string big; public string nome; public string caminho; public string sha256; public long bytes; }

    /// .big que o mod refaz: o resultado sai do .big da Origin do jogador (entradas que ficam) + pedaços do pacote.
    /// plano (JSON no pacote): { "cabecalho": "<rel>", "partes": [ [offset, tamanho, "o", "nome no .big da Origin"] | [offset, tamanho, "p", "<rel no pacote>"] ] }
    public class Remontar { public string big; public string origem_sha; public long origem_bytes; public string sha256; public long bytes; public string plano; public string plano_sha; }
    public class PlanoBig { public string cabecalho; public List<List<object>> partes = new List<List<object>>(); }

    public class ManifestoPacote
    {
        public int formato; public string nome; public string versao;
        public List<ArqPacote> arquivos = new List<ArqPacote>();
        public List<List<string>> exigidos = new List<List<string>>();
        public List<string> quarentena = new List<string>();
        public List<Extrair> extrair = new List<Extrair>();
        public List<Remontar> remontar = new List<Remontar>();
    }

    public class AssinaturaInvalida : Exception
    {
        public AssinaturaInvalida(string m) : base(m) { }
    }

    static class Pacote
    {
        public const string NomeManifesto = "MANIFESTO-PACOTE.json";

        /// Lê e confere a assinatura. Recusa caminhos perigosos antes de qualquer outra coisa.
        public static ManifestoPacote Carregar(string raiz)
        {
            string arq = Path.Combine(raiz, NomeManifesto), sig = arq + ".sig";
            if (!File.Exists(arq) || !File.Exists(sig)) throw Erros.Pacote("manifesto ausente", NomeManifesto);
            return Conferir(File.ReadAllBytes(arq), File.ReadAllText(sig, Encoding.ASCII));
        }

        public static ManifestoPacote Conferir(byte[] json, string sig)
        {
            byte[] assinatura;
            try { assinatura = Convert.FromBase64String(sig.Trim()); }
            catch (FormatException) { throw new AssinaturaInvalida(Textos.F("A assinatura dos arquivos do mod não confere. Baixe de novo pela página oficial.")); }
            if (!Ed25519.Verificar(Chave.Publica, json, assinatura)) throw new AssinaturaInvalida(Textos.F("A assinatura dos arquivos do mod não confere. Baixe de novo pela página oficial."));
            var m = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<ManifestoPacote>(Encoding.UTF8.GetString(json));
            if (m.formato != 1) throw Erros.Pacote("formato " + m.formato + " desconhecido", NomeManifesto);
            var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in m.arquivos)
            {
                Caminhos.Conferir(a.caminho);
                if (!vistos.Add(Caminhos.Normal(a.caminho))) throw Erros.Pacote("caminho repetido", a.caminho);
                if (a.sha256 == null || a.sha256.Length != 64) throw Erros.Pacote("sha256 invalido", a.caminho);
                if (a.requer != null) Caminhos.Conferir(a.requer.caminho);
            }
            foreach (var q in m.quarentena) Caminhos.Conferir(q);
            foreach (var x in m.extrair)
            {
                Caminhos.Conferir(x.caminho); Caminhos.Conferir(x.big);
                if (!vistos.Add(Caminhos.Normal(x.caminho))) throw Erros.Pacote("caminho repetido", x.caminho);
                if (!x.big.EndsWith(".big", StringComparison.OrdinalIgnoreCase) || x.big.Contains("/")) throw Erros.Pacote("big invalido", x.big);
                if (x.sha256 == null || x.sha256.Length != 64) throw Erros.Pacote("sha256 invalido", x.caminho);
            }
            var bigs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in m.remontar)
            {
                Caminhos.Conferir(r.big); Caminhos.Conferir(r.plano);
                if (!bigs.Add(r.big) || !r.big.EndsWith(".big", StringComparison.OrdinalIgnoreCase) || r.big.Contains("/")) throw Erros.Pacote("big invalido", r.big);
                if (vistos.Contains(Caminhos.Normal(r.big))) throw Erros.Pacote("caminho repetido", r.big);
                foreach (var h in new[] { r.origem_sha, r.sha256, r.plano_sha }) if (h == null || h.Length != 64) throw Erros.Pacote("sha256 invalido", r.big);
            }
            foreach (var l in m.exigidos) foreach (var c in l) Caminhos.Conferir(c);
            return m;
        }
    }

    static class Caminhos
    {
        // O instalador nunca escreve nestes: o exe só passa pela troca do LAA (Motor.AplicarLaa).
        static readonly string[] Proibidos = { "fifa14.exe", "launch.exe", "fifa14-3dm.exe", "fifa-3dm.exe", "fifa14.3dm.dll", "core/" };

        public static string Normal(string c) { return c.Replace('\\', '/').Trim('/'); }

        public static void Conferir(string c)
        {
            if (string.IsNullOrWhiteSpace(c)) throw Erros.Pacote("caminho vazio", "?");
            string n = Normal(c);
            if (Path.IsPathRooted(c) || n.Contains(":") || n.Split('/').Any(p => p == ".." || p == "." || p.Length == 0))
                throw Erros.Pacote("caminho invalido", c);
            string low = n.ToLowerInvariant();
            if (Proibidos.Any(p => p.EndsWith("/") ? low.StartsWith(p) : low == p))
                throw Erros.Pacote("caminho reservado", c);
        }

        /// Caminho completo dentro de `raiz`; recusa o que escapar dela.
        public static string Dentro(string raiz, string rel)
        {
            raiz = Path.GetFullPath(raiz).TrimEnd('\\');
            string full = Path.GetFullPath(Path.Combine(raiz, Normal(rel).Replace('/', '\\')));
            if (!full.StartsWith(raiz + "\\", StringComparison.OrdinalIgnoreCase)) throw Erros.Pacote("fora da pasta", rel);
            return full;
        }

        public static string Relativo(string raiz, string full)
        {
            raiz = Path.GetFullPath(raiz).TrimEnd('\\') + "\\";
            full = Path.GetFullPath(full);
            if (!full.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) throw Erros.Pacote("fora da pasta", full);
            return full.Substring(raiz.Length).Replace('\\', '/');
        }
    }

    static class Hash
    {
        public static string Arquivo(string arq)
        {
            using (var s = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            using (var h = SHA256.Create()) return Hex(h.ComputeHash(s));
        }

        public static string Bytes(byte[] b) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(b)); }

        public static string Hex(byte[] b)
        {
            var sb = new StringBuilder(b.Length * 2);
            foreach (var x in b) sb.Append(x.ToString("X2"));
            return sb.ToString();
        }

        /// Copia calculando o SHA dos bytes lidos; grava num temporário e só troca se o SHA bater.
        public static void CopiarConferindo(Stream e, string nome, string destino, string shaEsperado, long bytesEsperados, Action<int> aoLer)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            string tmp = destino + ".fb27tmp";
            try {
            using (var h = SHA256.Create())
            {
                long total = 0;
                using (var s = Nativo.Gravar(tmp))
                {
                    var buf = new byte[1 << 20]; int n;
                    while ((n = e.Read(buf, 0, buf.Length)) > 0) { if (total + n > bytesEsperados) throw Erros.Pacote("maior que o esperado", nome); h.TransformBlock(buf, 0, n, null, 0); s.Write(buf, 0, n); total += n; if (aoLer != null) aoLer(n); }
                    h.TransformFinalBlock(buf, 0, 0);
                }
                if (total != bytesEsperados || !Hex(h.Hash).Equals(shaEsperado, StringComparison.OrdinalIgnoreCase))
                {
                    throw Erros.Pacote("conteúdo diferente", nome);
                }
            }
            if (File.Exists(destino)) { File.SetAttributes(destino, FileAttributes.Normal); File.Delete(destino); }
            File.Move(tmp, destino);
            } catch { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } throw; }
        }
    }

    /// Índice de um .big da EA (BIGF/BIG4): nome -> (offset, tamanho). Só lê; os bytes saem sem alteração.
    static class Big
    {
        static uint BE(byte[] b, int p) { return (uint)(b[p] << 24 | b[p + 1] << 16 | b[p + 2] << 8 | b[p + 3]); }

        public static Dictionary<string, KeyValuePair<long, long>> Indice(string arq)
        {
            var r = new Dictionary<string, KeyValuePair<long, long>>(StringComparer.OrdinalIgnoreCase);
            using (var f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var h = new byte[16];
                if (f.Read(h, 0, 16) != 16) throw Erros.Big("big curto", arq);
                string magic = Encoding.ASCII.GetString(h, 0, 4);
                if (magic != "BIGF" && magic != "BIG4") throw Erros.Big("nao e .big da EA", arq);
                uint n = BE(h, 8), hs = BE(h, 12);
                if (hs < 16 || hs > f.Length || n > 10000000) throw Erros.Big("indice invalido", arq);
                var d = new byte[hs - 16];
                if (f.Read(d, 0, d.Length) != d.Length) throw Erros.Big("indice curto", arq);
                int p = 0;
                for (uint i = 0; i < n; i++)
                {
                    if (p + 8 >= d.Length) throw Erros.Big("indice cortado", arq);
                    long off = BE(d, p), tam = BE(d, p + 4);
                    int e = Array.IndexOf(d, (byte)0, p + 8);
                    if (e < 0) throw Erros.Big("nome sem fim", arq);
                    string nome = Encoding.ASCII.GetString(d, p + 8, e - p - 8).Replace('\\', '/');
                    p = e + 1;
                    if (off + tam > f.Length) throw Erros.Big("entrada fora do arquivo: " + nome, arq);
                    r[nome] = new KeyValuePair<long, long>(off, tam);
                }
            }
            return r;
        }

        public static void Copiar(string arq, long off, long tam, string destino)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            using (var f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            using (var s = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                f.Position = off;
                var buf = new byte[1 << 20];
                long falta = tam;
                while (falta > 0)
                {
                    int n = f.Read(buf, 0, (int)Math.Min(buf.Length, falta));
                    if (n <= 0) throw new EndOfStreamException(arq);
                    s.Write(buf, 0, n); falta -= n;
                }
            }
        }
    }
}
