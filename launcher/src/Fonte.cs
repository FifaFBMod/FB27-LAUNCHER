// De onde saem os arquivos do mod: das partes .bin (lidas direto, sem montar nada em outra pasta) ou de uma pasta pacote\.
// O manifesto vem da pasta quando a assinatura confere; senão, vale o que está embutido no launcher.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using FB27Launcher;

namespace FB27Instalador
{
    public class Fonte
    {
        public string Raiz;
        public ManifestoPacote Manifesto;
        public PartesInfo Info;              // null = pasta pacote\
        public byte[] Json; public string Sig;
        internal PacoteServidor Remoto;      // reparo: as partes ficam no servidor e só o trecho pedido desce
        Dictionary<string, ArqParte> onde;

        public static Fonte Abrir(string raiz)
        {
            var f = new Fonte { Raiz = Path.GetFullPath(raiz) };
            string man = Path.Combine(raiz, Pacote.NomeManifesto);
            bool naPasta = File.Exists(man) && File.Exists(man + ".sig");
            Exception erro = null;
            if (naPasta)
                try { f.Json = File.ReadAllBytes(man); f.Sig = File.ReadAllText(man + ".sig"); f.Manifesto = Pacote.Conferir(f.Json, f.Sig); }
                catch (Exception e) { erro = e; f.Manifesto = null; Registro.Linha("manifesto da pasta recusado: " + e.Message); }
            if (f.Manifesto == null)
            {
#if TESTE
                if (erro != null) throw erro;   // o embutido é o oficial, assinado com outra chave
#endif
                f.Json = Diagnostico.Embutido(Pacote.NomeManifesto);
                f.Sig = Encoding.ASCII.GetString(Diagnostico.Embutido(Pacote.NomeManifesto + ".sig"));
                f.Manifesto = Pacote.Conferir(f.Json, f.Sig);
            }
            try { f.Info = Partes.Ler(raiz); } catch (Exception e) { Registro.Linha("partes.json da pasta recusado: " + e.Message); }
            if (f.Info == null && Directory.Exists(Path.Combine(raiz, "pacote"))) return f;
            if (f.Info == null || f.Info.versao != f.Manifesto.versao) f.Info = Partes.Ler(Diagnostico.Embutido(Partes.Nome));
            f.onde = new Dictionary<string, ArqParte>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in f.Info.arquivos) f.onde[Caminhos.Normal(a.caminho)] = a;
            return f;
        }

        string NaPasta(string rel) { return Caminhos.Dentro(Path.Combine(Raiz, "pacote"), rel); }

        public bool Tem(string rel, long bytes)
        {
            if (Info == null) { var fi = new FileInfo(NaPasta(rel)); return fi.Exists && fi.Length == bytes; }
            ArqParte x; return onde.TryGetValue(Caminhos.Normal(rel), out x) && x.bytes == bytes;
        }

        public Stream Abrir2(string rel)
        {
            ArqParte x;
            if (!onde.TryGetValue(Caminhos.Normal(rel), out x)) throw Erros.Pacote("não está nas partes", rel);
            var p = new Pedaco(this, x.ini, x.tam);
            return !x.comprimido ? p : (Stream)new System.IO.Compression.DeflateStream(p, System.IO.Compression.CompressionMode.Decompress);
        }

        public Stream Ver(string rel) { return Info == null ? new FileStream(NaPasta(rel), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20) : Abrir2(rel); }
        public byte[] Ler(string rel) { using (var s = Ver(rel)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }
        public string[] Linhas(string rel) { using (var r = new StreamReader(new MemoryStream(Ler(rel)), Encoding.UTF8, true)) return r.ReadToEnd().Replace("\r", "").Split('\n'); }

        /// Mensagem que diz qual parte baixar de novo.
        public string Culpado(string rel)
        {
            if (Info == null) return Textos.F("Os arquivos do mod estão com defeito: {0}. Baixe de novo pela página oficial.", rel);
            var x = onde[Caminhos.Normal(rel)]; long ini = 0; var ruins = new List<string>();
            foreach (var p in Info.partes) { if (x.ini < ini + p.bytes && x.ini + x.tam > ini) ruins.Add(p.nome); ini += p.bytes; }
            return Textos.F("Download corrompido: baixe de novo {0}", string.Join(", ", ruins));
        }

        /// SHA-256 de cada parte, para achar o download ruim antes de mexer no jogo.
        public void ConferirPartes(Action<int, long, long> andar, CancellationToken parar)
        {
            if (Info == null) return;
            long feito = 0, total = Info.partes.Sum(p => p.bytes);
            var buf = new byte[1 << 20];
            for (int i = 0; i < Info.partes.Count; i++)
            {
                var p = Info.partes[i];
                using (var h = SHA256.Create())
                {
                    using (var s = new FileStream(Path.Combine(Raiz, p.nome), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
                    {
                        int n;
                        while ((n = s.Read(buf, 0, buf.Length)) > 0) { parar.ThrowIfCancellationRequested(); h.TransformBlock(buf, 0, n, null, 0); feito += n; andar(i, feito, total); }
                        h.TransformFinalBlock(buf, 0, 0);
                    }
                    if (!Hash.Hex(h.Hash).Equals(p.sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(Textos.F("Download corrompido: baixe de novo {0}", p.nome));
                }
            }
        }

        /// Um trecho do fluxo das partes, que pode atravessar de uma parte para a outra.
        class Pedaco : Stream
        {
            readonly Fonte f; long pos; readonly long fim; readonly long tam; Stream s; long limite;
            public Pedaco(Fonte f, long ini, long tam) { this.f = f; pos = ini; fim = ini + tam; this.tam = tam; }
            public override int Read(byte[] b, int off, int n)
            {
                if (pos >= fim) return 0;
                if (s == null || pos >= limite)
                {
                    if (s != null) s.Dispose();
                    long ini = 0; int i = 0;
                    while (pos >= ini + f.Info.partes[i].bytes) ini += f.Info.partes[i++].bytes;
                    limite = ini + f.Info.partes[i].bytes;
                    if (f.Remoto != null) s = Atualizador.Trecho(f.Remoto, f.Info.partes[i].nome, pos - ini, Math.Min(fim, limite) - ini);
                    else { s = new FileStream(Path.Combine(f.Raiz, f.Info.partes[i].nome), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
                    s.Position = pos - ini; }
                }
                int k = s.Read(b, off, (int)Math.Min(n, Math.Min(fim, limite) - pos));
                if (k <= 0) throw new EndOfStreamException("parte incompleta");
                pos += k; return k;
            }
            protected override void Dispose(bool d) { if (d && s != null) s.Dispose(); base.Dispose(d); }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } }
            public override long Length { get { return tam; } } public override long Position { get { return tam - (fim - pos); } set { throw new NotSupportedException(); } }
            public override void Flush() { } public override long Seek(long o, SeekOrigin q) { throw new NotSupportedException(); }
            public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int n) { throw new NotSupportedException(); }
        }
    }
}
