// Partes do download (FB27-v0.1.0.parte01.bin, …): o fluxo contínuo dos arquivos do pacote, na ordem de partes.json,
// cortado em pedaços. O launcher lê cada arquivo direto das partes (Fonte.cs); nada é montado em outra pasta.
//
// partes.json, formato 1: "arquivos": [ { caminho, bytes } ], crus e em sequência no fluxo.
// Formato 2 (0.2.0, download menor): o fluxo é a sequência dos conteúdos, cada um uma vez só, e o arquivo aponta para o seu:
//   "conteudos": [ { sha256, bytes, grava, metodo } ]   bytes = aberto; grava = bytes no fluxo; metodo "cru" ou "deflate" (puro, sem cabeçalho)
//   "arquivos":  [ { caminho, bytes, conteudo } ]       conteudo = posição na lista acima.
// O SHA-256 do arquivo aberto continua no MANIFESTO-PACOTE.json.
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
    public class ParteInfo { public string nome; public long bytes; public string sha256; }
    public class Conteudo { public string sha256, metodo; public long bytes, grava; }
    /// ini, tam e comprimido são calculados ao ler (o que vier no json é ignorado).
    public class ArqParte { public string caminho; public long bytes; public int conteudo = -1; internal long ini, tam; internal bool comprimido; }
    public class PartesInfo { public int formato; public string versao; public List<ParteInfo> partes = new List<ParteInfo>(); public List<ArqParte> arquivos = new List<ArqParte>(); public List<Conteudo> conteudos = new List<Conteudo>(); }

    public static class Partes
    {
        public const string Nome = "partes.json";

        public static PartesInfo Ler(string raiz)
        {
            string arq = Path.Combine(raiz, Nome);
            if (!File.Exists(arq)) return null;
            return Ler(File.ReadAllBytes(arq));
        }

        public static PartesInfo Ler(byte[] json)
        {
            var p = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<PartesInfo>(Encoding.UTF8.GetString(json).TrimStart('\uFEFF'));
            if (p == null || p.formato != 1 && p.formato != 2 || p.partes.Count == 0) throw Erros.Pacote("formato desconhecido", Nome);
            foreach (var x in p.partes)
                if (x.nome.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 || x.sha256 == null || x.sha256.Length != 64) throw Erros.Pacote("parte inválida", x.nome);
            foreach (var a in p.arquivos) Caminhos.Conferir(a.caminho);
            long total = p.partes.Sum(x => x.bytes), fim = 0;
            if (p.partes.Any(x => x.bytes <= 0) || p.arquivos.Any(a => a.bytes < 0)) throw Erros.Pacote("tamanhos incoerentes", Nome);
            if (p.formato == 1) foreach (var a in p.arquivos) { a.ini = fim; a.tam = a.bytes; fim += a.bytes; }
            else
            {
                var ini = new long[p.conteudos.Count];
                for (int i = 0; i < ini.Length; i++)
                {
                    var c = p.conteudos[i]; ini[i] = fim;
                    if (c.metodo != "cru" && c.metodo != "deflate" || c.bytes < 0 || c.grava < 0 || c.grava > total - fim || c.metodo == "cru" && c.grava != c.bytes) throw Erros.Pacote("conteúdo inválido", Nome);
                    fim += c.grava;
                }
                foreach (var a in p.arquivos)
                {
                    if (a.conteudo < 0 || a.conteudo >= ini.Length || p.conteudos[a.conteudo].bytes != a.bytes) throw Erros.Pacote("conteúdo inválido", a.caminho);
                    var c = p.conteudos[a.conteudo]; a.ini = ini[a.conteudo]; a.tam = c.grava; a.comprimido = c.metodo == "deflate";
                }
            }
            if (fim != total) throw Erros.Pacote("tamanhos incoerentes", Nome);
            return p;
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
    }
}
