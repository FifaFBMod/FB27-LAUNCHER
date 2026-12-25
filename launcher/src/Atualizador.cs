// Atualização pelo manifesto assinado (plano v0.1, seção 4.3).
//
// No GitHub ficam só o launcher e o manifesto: manifesto.json + manifesto.json.sig (assinatura Ed25519 em base64,
// sobre os bytes exatos do manifesto.json). Os arquivos ficam em qualquer servidor com link direto HTTPS; cada um pode ter vários endereços ("mirrors"), tentados em ordem.
//
// manifesto.json:
// {
//   "formato": 1,
//   "versao": "0.1.1",
//   "notas": { "pt": "...", "en": "...", "es": "..." },
//   "launcher": { "versao": "0.1.0", "pagina": "https://github.com/FifaFBMod/FB27-LAUNCHER/releases" },
//   "discord": "https://discord.gg/...",
//   "arquivos": [ { "caminho": "mods/FB27_PACOTES/escudos.fbig", "sha256": "...", "bytes": 161803984,
//                   "mirrors": [ "https://...", "https://..." ] } ],
//   "remover": [ "mods/..." ],
//   "patches": [ { "caminho": "mods/FB27_PACOTES/patch-0.1.1.fbig", "sha256": "...", "bytes": 1234, "mirrors": [ ... ],
//                  "prioridade": 101,
//                  "marcadores": [ { "caminho": "mods/FB27_KITS/data/...", "bytes": 5678 } ],
//                  "apagados": [ "mods/FB27_KITS/data/..." ] } ]
// }
//
// PATCHES (pacote de correcao, 17/12): nunca se baixa de novo um pacote base inteiro (o kits-gerados tem 7 GB).
// O patch .fbig traz so o que mudou, com PRIORIDADE no cabecalho assinado: no mesmo caminho, o FB27Pak serve o
// do patch. O launcher baixa o patch como qualquer arquivo e acerta o disco: cada caminho de "marcadores" vira
// marcador esparso (zeros, sem ocupar disco) com o tamanho novo; cada caminho de "apagados" sai do disco (o leitor
// tambem recusa o caminho, se sobrar). Tudo o que muda vai para "anterior": o "Voltar a versao anterior" desfaz.
//
// ZIPS (0.2.0): "zips": [ { "caminho": "estadio-177.zip", "sha256", "bytes", "mirrors" } ] e, no arquivo, "zip": "estadio-177.zip" no lugar
// de "mirrors". A entrada do .zip tem o caminho do arquivo ou, quando ele repete o conteúdo de outro, o "nome" indicado.
// PACOTE (0.2.0): "pacote": { "versao", "instalado": bytes, "arquivos": [ { "caminho": só o nome, "sha256", "bytes", "mirrors" } ] } =
// MANIFESTO-PACOTE.json, o .sig dele, partes.json e as partes .bin. A instalação do zero baixa tudo isto e instala; o reparo pede ao
// servidor só o trecho do arquivo estragado.
// "config": true = o jogador pode mudar este arquivo: se mudou, fica o dele, e o novo vai ao lado (.padrao-<versão>).
// Download que cai continua de onde parou, inclusive depois de fechar o launcher.
// O launcher 0.1.0 lê manifesto.json e não conhece zips: por isso este lê manifesto-0.2.json. O manifesto.json antigo só
// anuncia o launcher novo.
//
// Regras: só HTTPS; só caminhos dentro de mods\; baixa tudo primeiro e confere SHA-256 e tamanho de cada um;
// se algo falhar, nada é aplicado. Ao aplicar, os arquivos atuais vão para mods\FB27_ATUALIZACAO\anterior
// (volta com "Voltar à versão anterior"). Só com o FIFA fechado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace FB27Launcher
{
    class ArquivoManifesto
    {
        public string caminho; public string sha256; public long bytes; public List<string> mirrors;
        public string zip;    // desde a 0.2.0: vem dentro deste "zips" (milhares de arquivos soltos em poucos downloads)
        public string nome;   // entrada do .zip, se não for o próprio caminho (conteúdo repetido vai uma vez só)
        public bool config;   // configuração que o jogador pode mudar
    }

    class MarcadorManifesto { public string caminho; public long bytes; }

    class PatchManifesto : ArquivoManifesto
    {
        public int prioridade; public List<MarcadorManifesto> marcadores; public List<string> apagados;
    }

    class PacoteServidor { public string versao; public long instalado; public List<ArquivoManifesto> arquivos; }

    class Manifesto
    {
        public PacoteServidor pacote;         // instalação do zero, sem o jogador baixar nada antes
        public int formato;
        public string versao;
        public Dictionary<string, string> notas;
        public Dictionary<string, string> launcher;   // versao, pagina e, desde a 0.2.0, url + sha256 + bytes (troca do próprio launcher)
        public List<Dictionary<string, object>> novidades;
        public string discord;
        public List<ArquivoManifesto> arquivos;
        public List<string> remover;
        public List<PatchManifesto> patches;
        public List<ArquivoManifesto> zips;   // caminho = só o nome do .zip; nunca fica no jogo

        public ArquivoManifesto Zip(ArquivoManifesto a) { return zips.First(z => z.caminho == a.zip); }

        /// Arquivos para baixar: os do manifesto e os patches.
        public IEnumerable<ArquivoManifesto> TodosArquivos() { return (arquivos ?? new List<ArquivoManifesto>()).Concat((patches ?? new List<PatchManifesto>()).Cast<ArquivoManifesto>()); }
    }

    public class Instalado
    {
        public string versao;
        public Dictionary<string, string> arquivos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // caminho -> sha256
    }

    static class Atualizador
    {
        public const string VersaoLauncher = "0.2.0";
        /// Launcher de teste (rc) lê o canal rc. O manifesto.json fica para o launcher 0.1.0, que não entende os zips.
        const string Canal = "https://raw.githubusercontent.com/FifaFBMod/FB27-LAUNCHER/main/";
        static string Padrao { get { return Canal + (VersaoLauncher.Contains("-rc") ? "manifesto-rc.json" : "manifesto-0.2.json"); } }
        public static string UrlManifesto { get {
#if TESTE
            return Environment.GetEnvironmentVariable("FB27_TESTE_URL") ?? "https://localhost.invalid/";
#else
            return Config.Ler("Atualizacao", "Manifesto", Padrao);
#endif
        } }
        static string PastaAtual { get { return Jogo.Em(@"mods\FB27_ATUALIZACAO"); } }
        static string ArqInstalado { get { return Path.Combine(PastaAtual, "instalado.json"); } }

        static Atualizador()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; // TLS 1.2 e 1.3
        }

        // O manifesto e o instalado.json têm milhares de arquivos: relidos só quando mudam no disco (as telas consultam a cada clique).
        static readonly Dictionary<string, KeyValuePair<string, object>> lidos = new Dictionary<string, KeyValuePair<string, object>>(StringComparer.OrdinalIgnoreCase);
        static T UmaVez<T>(string arq, Func<T> ler) where T : class
        {
            var f = new FileInfo(arq); string marca = f.Length + "|" + f.LastWriteTimeUtc.Ticks; KeyValuePair<string, object> x;
            lock (lidos) if (lidos.TryGetValue(f.FullName, out x) && x.Key == marca) return (T)x.Value;
            var v = ler(); if (v != null) lock (lidos) lidos[f.FullName] = new KeyValuePair<string, object>(marca, v);
            return v;
        }

        public static Instalado LerInstalado()
        {
            try { if (File.Exists(ArqInstalado)) return UmaVez(ArqInstalado, () => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Instalado>(File.ReadAllText(ArqInstalado, Encoding.UTF8))) ?? new Instalado(); }
            catch (Exception e) { FB27Instalador.Registro.Linha("instalado.json ilegível: " + e.Message); }
            // sem atualização pelo launcher: vale a versão que o instalador gravou em mods\FB27_VERSAO.json
            try { string v = Jogo.Em(@"mods\FB27_VERSAO.json"); if (File.Exists(v)) { var i = new JavaScriptSerializer().Deserialize<Instalado>(File.ReadAllText(v, Encoding.UTF8)); if (i != null && !string.IsNullOrEmpty(i.versao)) return i; } }
            catch { }
            return new Instalado { versao = Config.Ler("Versao", "Instalada", "?") };
        }

        static void GravarInstalado(Instalado i, string arq)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            string tmp = arq + ".tmp";
            File.WriteAllText(tmp, new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(i), new UTF8Encoding(false));
            if (File.Exists(arq)) File.Replace(tmp, arq, null); else File.Move(tmp, arq);
            lock (lidos) lidos.Clear();
        }

        static byte[] Baixar(string url, int maxBytes)
        {
            using (var resp = Responder(url, 20000, true, null))
            using (var s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[65536]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { ms.Write(buf, 0, n); if (ms.Length > maxBytes) throw Erros.Atualizacao("resposta grande demais", "manifesto.json"); }
                return ms.ToArray();
            }
        }

        class NaoServe : IOException { public NaoServe(string m) : base(m) { } }

        /// Pede o endereço e segue o redirecionamento (o GitHub manda para outro servidor), exigindo HTTPS em cada passo.
        static WebResponse Responder(string url, int espera, bool comprimido, Action<HttpWebRequest> mais)
        {
            for (int i = 0; i < 6; i++)
            {
                try { ExigirHttps(url); } catch (InvalidOperationException e) { if (i == 0) throw; throw new NaoServe("redirecionamento recusado: " + e.Message); }
                var req = Pedido(url, espera, comprimido); var h = req as HttpWebRequest;
                if (h == null) return req.GetResponse();
                h.AllowAutoRedirect = false; if (mais != null) mais(h);
                var r = (HttpWebResponse)h.GetResponse(); int c = (int)r.StatusCode; string para = r.Headers["Location"];
                if (c < 300 || c == 304) return r;
                r.Close(); if (string.IsNullOrEmpty(para)) throw new NaoServe("redirecionamento sem destino");
                url = new Uri(new Uri(url), para).AbsoluteUri;
            }
            throw new NaoServe("redirecionamentos demais");
        }

        static WebRequest Pedido(string url, int espera, bool comprimido = false)
        {
            var req = WebRequest.Create(url); var h = req as HttpWebRequest;
            if (h != null) { h.AutomaticDecompression = comprimido ? DecompressionMethods.GZip | DecompressionMethods.Deflate : DecompressionMethods.None; h.UserAgent = "FB27Launcher/" + VersaoLauncher; h.Timeout = 30000; h.ReadWriteTimeout = espera; }
            return req;
        }

        static void ExigirHttps(string url)
        {
#if TESTE
            if (url.StartsWith("file:///") || url.StartsWith("http://127.0.0.1:")) return;   // só no build de teste: servidor falso neste PC
#endif
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) throw Erros.Atualizacao("link sem HTTPS", url);
        }

        /// Fora de mods\ só estes dois vídeos da abertura (0.2.0). O original do jogo vai para o backup da instalação e volta ao desinstalar.
        static bool Video(string rel) { return rel.Equals(@"data\movies\bootflowintro_MARKER.vp6", StringComparison.OrdinalIgnoreCase) || rel.Equals(@"data\movies\bootflowoutro.vp6", StringComparison.OrdinalIgnoreCase); }

        // Caminho do manifesto -> caminho no disco, só dentro de mods\ (e os vídeos da abertura).
        public static string Local(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || Path.IsPathRooted(caminho) || caminho.Contains("..") || caminho.Contains(":"))
                throw Erros.Atualizacao("caminho inválido no manifesto", caminho);
            string rel = caminho.Replace('/', '\\');
            string raiz = Jogo.Pasta ?? Path.GetPathRoot(Environment.SystemDirectory);   // sem jogo escolhido ainda: só confere o caminho
            if (Video(rel)) return Path.GetFullPath(Path.Combine(raiz, rel));
            if (!rel.StartsWith(@"mods\", StringComparison.OrdinalIgnoreCase)) throw Erros.Atualizacao("caminho fora de mods", caminho);
            string cheio = Path.GetFullPath(Path.Combine(raiz, rel));
            string mods = Path.GetFullPath(Path.Combine(raiz, "mods")) + "\\";
            if (!cheio.StartsWith(mods, StringComparison.OrdinalIgnoreCase)) throw Erros.Atualizacao("caminho fora de mods", caminho);
            return cheio;
        }

        /// Baixa e verifica o manifesto. Lança exceção se a assinatura não confere.
        public static Manifesto Procurar()
        {
            string url = UrlManifesto;
            byte[] json = Baixar(url, 32 << 20);
            byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(Baixar(url + ".sig", 4096)).Trim());
            var m = Interpretar(json, sig);
            if (Jogo.Pasta != null && Jogo.TemMod(Jogo.Pasta))   // antes de instalar, nada é gravado no jogo
            try { Directory.CreateDirectory(PastaAtual); File.WriteAllBytes(Path.Combine(PastaAtual, "visto.json"), json); File.WriteAllText(Path.Combine(PastaAtual, "visto.json.sig"), Convert.ToBase64String(sig)); }
            catch (Exception) { }   // sem permissão de escrita: só não guarda a cópia
            return m;
        }

        /// Manifesto guardado (visto = último baixado; aplicado = o da versão instalada). A assinatura é conferida de novo.
        public static Manifesto Guardado(string nome)
        {
            try { string f = Path.Combine(PastaAtual, nome + ".json"); return File.Exists(f) ? UmaVez(f, () => Interpretar(File.ReadAllBytes(f), Convert.FromBase64String(File.ReadAllText(f + ".sig")))) : null; }
            catch (Exception) { return null; }
        }

        public static Manifesto Interpretar(byte[] json, byte[] sig)
        {
            if (!Ed25519.Verificar(Chave.Publica, json, sig)) throw new AssinaturaInvalida();
            var m = new JavaScriptSerializer { MaxJsonLength = 64 << 20 }.Deserialize<Manifesto>(Encoding.UTF8.GetString(json).TrimStart('﻿'));
            if (m == null || m.formato != 1 || string.IsNullOrEmpty(m.versao)) throw Erros.Atualizacao("formato desconhecido", "manifesto.json");
            m.arquivos = m.arquivos ?? new List<ArquivoManifesto>();
            m.remover = m.remover ?? new List<string>();
            Normalizar(m);
            foreach (var a in m.TodosArquivos()) { Local(a.caminho); foreach (var u in a.mirrors ?? new List<string>()) ExigirHttps(u); }
            foreach (var r in m.remover) Local(r);
            if (m.pacote != null)
            {
                m.pacote.arquivos = m.pacote.arquivos ?? new List<ArquivoManifesto>();
                foreach (var a in m.pacote.arquivos)
                {
                    if (!System.Text.RegularExpressions.Regex.IsMatch(a.caminho ?? "", @"^[A-Za-z0-9._\-]+\.(bin|json|sig)$") || a.bytes <= 0) throw Erros.Atualizacao("nome de parte inválido", a.caminho);
                    foreach (var u in a.mirrors ?? new List<string>()) ExigirHttps(u);
                }
                foreach (var n in Pequenos) if (!m.pacote.arquivos.Any(a => a.caminho == n)) throw Erros.Atualizacao("pacote incompleto", n);
            }
            return m;
        }

        /// Listas vazias no lugar de null e as regras dos patches (lança exceção se algo estiver fora).
        internal static void Normalizar(Manifesto m)
        {
            m.patches = m.patches ?? new List<PatchManifesto>();
            m.zips = m.zips ?? new List<ArquivoManifesto>();
            foreach (var z in m.zips)
            {
                if (string.IsNullOrEmpty(z.caminho) || z.caminho.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !z.caminho.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw Erros.Atualizacao("nome de zip inválido", z.caminho);
                foreach (var u in z.mirrors ?? new List<string>()) ExigirHttps(u);
            }
            var nomes = new HashSet<string>(m.zips.Select(z => z.caminho)); if (nomes.Count != m.zips.Count) throw Erros.Atualizacao("zip repetido", "manifesto");
            foreach (var a in m.arquivos) if (a.zip != null && !nomes.Contains(a.zip)) throw Erros.Atualizacao("zip fora do manifesto", a.caminho);
            foreach (var p in m.patches)
            {
                p.marcadores = p.marcadores ?? new List<MarcadorManifesto>();
                p.apagados = p.apagados ?? new List<string>();
                if (p.prioridade < 1) throw Erros.Atualizacao("patch sem prioridade", p.caminho);
                if (!p.caminho.Replace('\\', '/').StartsWith("mods/FB27_PACOTES/", StringComparison.OrdinalIgnoreCase) || !p.caminho.EndsWith(".fbig", StringComparison.OrdinalIgnoreCase))
                    throw Erros.Atualizacao("patch fora de mods/FB27_PACOTES", p.caminho);
                foreach (var k in p.marcadores) { Local(k.caminho); if (k.bytes < 0) throw Erros.Atualizacao("marcador com tamanho negativo", k.caminho); }
                foreach (var k in p.apagados) Local(k);
            }
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint codigo, IntPtr entra, uint nEntra, IntPtr sai, uint nSai, out uint devolvidos, IntPtr ov);

        /// Marcador: o tamanho certo, conteúdo zero, esparso (não ocupa disco). Igual ao esparso.py.
        static void CriarMarcador(string loc, long bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(loc));
            using (var f = new FileStream(loc, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                uint n;
                if (!DeviceIoControl(f.SafeFileHandle, 0x900C4 /*FSCTL_SET_SPARSE*/, IntPtr.Zero, 0, IntPtr.Zero, 0, out n, IntPtr.Zero))
                    throw new IOException(Textos.F("O Windows não deixou criar {0}. Confira se o disco é NTFS e tente de novo.", loc));
                f.SetLength(bytes);
            }
        }

        /// O marcador já está certo? (existe, com o tamanho do patch)
        static bool MarcadorOk(MarcadorManifesto k) { string loc = Local(k.caminho); return File.Exists(loc) && new FileInfo(loc).Length == k.bytes; }

        static bool PatchNoDiscoOk(PatchManifesto p) { return p.marcadores.All(MarcadorOk) && p.apagados.All(a => !File.Exists(Local(a))); }

        public class AssinaturaInvalida : Exception { public AssinaturaInvalida() : base(Textos.F("A atualização não tem assinatura válida. Nada foi baixado")) { } }
        public class SemMirror : Exception { public SemMirror(string c) : base(Textos.F("Não deu para baixar {0}. Confira a internet e tente de novo.", c)) { } }

        public static string Sha256(string arq)
        {
            using (var sha = SHA256.Create())
            using (var f = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        /// O que precisa baixar: arquivos que faltam ou estão diferentes.
        public static List<ArquivoManifesto> Pendentes(Manifesto m)
        {
            var inst = LerInstalado();
            var r = new List<ArquivoManifesto>();
            Normalizar(m);
            foreach (var a in m.TodosArquivos())
            {
                var p = a as PatchManifesto;
                if (ArquivoOk(a, inst) && (p == null || PatchNoDiscoOk(p))) continue;
                r.Add(a); // patch com o arquivo certo mas o disco fora: entra sem baixar de novo (só acerta os marcadores)
            }
            return r;
        }

        static bool ArquivoOk(ArquivoManifesto a, Instalado inst)
        {
            string loc = Local(a.caminho), sha;
            if (a.config && File.Exists(loc) && inst.arquivos.TryGetValue(a.caminho, out sha) && sha.Equals(a.sha256, StringComparison.OrdinalIgnoreCase)) return true;   // esta versão já foi aplicada; o que mudou depois é do jogador
            return File.Exists(loc) && new FileInfo(loc).Length == a.bytes &&
                   ((inst.arquivos.TryGetValue(a.caminho, out sha) && sha.Equals(a.sha256, StringComparison.OrdinalIgnoreCase)) ||
                    Sha256(loc).Equals(a.sha256, StringComparison.OrdinalIgnoreCase));
        }

        /// Do pacote do servidor: os que descrevem as partes, baixados antes delas.
        internal static readonly string[] Pequenos = { FB27Instalador.Pacote.NomeManifesto, FB27Instalador.Pacote.NomeManifesto + ".sig", FB27Instalador.Partes.Nome };

        /// Bytes que chegaram da internet desde que o launcher abriu (para a velocidade; o que já estava no disco não conta).
        public static long Recebidos;

        /// O pacote do servidor, para instalar do zero ou consertar.
        public static PacoteServidor PacoteDe(Manifesto m)
        {
            if (m == null || m.pacote == null) m = Procurar();
            if (m.pacote == null) throw new IOException(Textos.F("O servidor ainda não tem os arquivos do FB27. Tente mais tarde."));
            return m.pacote;
        }

        /// Baixa (ou confere, se já está lá) cada arquivo do pacote que passa no filtro.
        public static void BaixarPacote(PacoteServidor p, string pasta, Func<ArquivoManifesto, bool> quais, Action<long, long> andar, CancellationToken parar)
        {
            var l = p.arquivos.Where(quais).ToList(); long feito = 0, total = l.Sum(a => a.bytes);
            Directory.CreateDirectory(pasta);
            foreach (var a in l)
            {
                parar.ThrowIfCancellationRequested();
                if (!BaixarDosMirrors(a, Path.Combine(pasta, a.caminho), parar, n => andar(feito + n, total))) throw new SemMirror(a.caminho);
                feito += a.bytes; andar(feito, total);
            }
        }

        /// Um trecho de uma parte, direto do servidor (reparo). Quem chama confere o SHA-256 do arquivo.
        public static Stream Trecho(PacoteServidor p, string parte, long ini, long fim)
        {
            var a = p.arquivos.First(x => x.caminho == parte);
            for (int volta = 0; volta < 3; volta++)
            {
                foreach (var url in a.mirrors ?? new List<string>())
                    try
                    {
                        var r = Responder(url, 60000, false, h => h.AddRange(ini, fim - 1)) as HttpWebResponse; if (r == null) continue;
                        if (r.StatusCode == HttpStatusCode.PartialContent && (r.Headers["Content-Range"] ?? "").StartsWith("bytes " + ini + "-") || ini == 0 && r.StatusCode == HttpStatusCode.OK) return r.GetResponseStream();   // sem trechos no servidor, o começo da parte ainda serve
                        r.Close();
                    }
                    catch (Exception e) { FB27Instalador.Registro.Linha("trecho falhou: " + url + ": " + e.Message); }
                if (volta < 2) Esperar(Pausas[volta], CancellationToken.None, () => { });
            }
            throw new SemMirror(parte);
        }

        /// O que vai ser baixado: os arquivos com link próprio e cada .zip uma vez.
        public static long TamanhoDownload(Manifesto m, List<ArquivoManifesto> pend)
        {
            var usados = new HashSet<string>(pend.Where(x => x.zip != null).Select(x => x.zip));
            return pend.Where(x => x.zip == null).Sum(x => x.bytes) + m.zips.Where(z => usados.Contains(z.caminho)).Sum(z => z.bytes);
        }

        /// Nome estável do arquivo em "baixando": o mesmo na próxima tentativa, e nunca o de outro conteúdo.
        static string NomeParcial(ArquivoManifesto a, string fim) { return FB27Instalador.Hash.Bytes(Encoding.UTF8.GetBytes(a.caminho.ToLowerInvariant())).Substring(0, 16) + "-" + a.sha256.Substring(0, 16).ToUpperInvariant() + fim; }

        static bool Pronto(string arq, ArquivoManifesto a) { return File.Exists(arq) && new FileInfo(arq).Length == a.bytes && Sha256(arq).Equals(a.sha256, StringComparison.OrdinalIgnoreCase); }

        /// Baixa todos os pendentes para mods\FB27_ATUALIZACAO\baixando, conferindo cada um; depois aplica.
        /// Se a internet cai, o que já desceu fica ali e a próxima tentativa continua. progresso com caminho null = montando (arquivos feitos, total).
        public static void BaixarEAplicar(Manifesto m, Action<string, long, long> progresso, CancellationToken parar)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.Tx("fifa_aberto"));
            var pend = Pendentes(m);
            if (pend.Count == 0 && LerInstalado().versao == m.versao) return;   // nada a fazer: não perde a cópia da versão anterior
            string baixando = Path.Combine(PastaAtual, "baixando");
            Directory.CreateDirectory(baixando);
            var inst = LerInstalado();
            var prontos = new List<Tuple<ArquivoManifesto, string>>();
            foreach (var a in pend) prontos.Add(Tuple.Create(a, a is PatchManifesto && ArquivoOk(a, inst) ? null : Path.Combine(baixando, NomeParcial(a, ".part"))));   // null: patch já baixado, só falta acertar o disco
            var zips = m.zips.Where(z => pend.Any(x => x.zip == z.caminho)).ToList();
            var valem = new HashSet<string>(prontos.Where(x => x.Item2 != null).Select(x => x.Item2).Concat(zips.Select(z => Path.Combine(baixando, NomeParcial(z, ".zip")))), StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var f in Directory.GetFiles(baixando)) if (!valem.Contains(f)) File.Delete(f);   // resto de outra versão
                var porZip = prontos.Where(x => x.Item1.zip != null).ToLookup(x => x.Item1.zip);
                long tem = Directory.GetFiles(baixando).Sum(f => new FileInfo(f).Length), maior = zips.Count == 0 ? 0 : zips.Max(z => z.bytes);
                long precisa = prontos.Where(x => x.Item2 != null).Sum(x => x.Item1.bytes) + maior - tem + (200L << 20), livre = FB27Instalador.Nativo.EspacoLivre(baixando);
                if (livre < precisa) throw new IOException(Textos.F("Faltam {0:N1} GB no disco do jogo. Libere espaço e tente de novo.", (precisa - livre) / 1073741824.0));

                long feito = 0, total = TamanhoDownload(m, pend);
                foreach (var z in zips)
                {
                    var faltam = porZip[z.caminho].Where(x => !Pronto(x.Item2, x.Item1)).ToList();
                    parar.ThrowIfCancellationRequested();
                    if (faltam.Count > 0)
                    {
                        string arq = Path.Combine(baixando, NomeParcial(z, ".zip"));
                        if (!BaixarDosMirrors(z, arq, parar, n => progresso(z.caminho, feito + n, total))) throw new SemMirror(z.caminho);
                        TirarDoZip(arq, faltam, parar, (n, t) => progresso(null, n, t));
                        File.Delete(arq);
                    }
                    feito += z.bytes; progresso(z.caminho, feito, total);
                }
                foreach (var x in prontos.Where(x => x.Item1.zip == null && x.Item2 != null))
                {
                    if (!BaixarDosMirrors(x.Item1, x.Item2, parar, n => progresso(x.Item1.caminho, feito + n, total))) throw new SemMirror(x.Item1.caminho);
                    feito += x.Item1.bytes;
                }
                if (Jogo.Aberto()) throw new InvalidOperationException(Textos.Tx("fifa_aberto"));
            }
            catch (SemMirror) { throw; }   // a internet caiu: guarda o que já desceu
            catch (Exception) { Limpar(baixando); throw; }
            try { Aplicar(m, DoJogador(m, prontos, inst)); }
            finally { Limpar(baixando); }
        }

        /// Configuração que o jogador mudou: fica a dele, e a nova vai ao lado, como na instalação.
        static List<Tuple<ArquivoManifesto, string>> DoJogador(Manifesto m, List<Tuple<ArquivoManifesto, string>> prontos, Instalado inst)
        {
            Dictionary<string, string> bas = null; var r = new List<Tuple<ArquivoManifesto, string>>();
            foreach (var p in prontos)
            {
                string loc = Local(p.Item1.caminho), antes;
                if (!p.Item1.config || p.Item2 == null || !File.Exists(loc)) { r.Add(p); continue; }
                if (!inst.arquivos.TryGetValue(p.Item1.caminho, out antes))
                {
                    if (bas == null) { bas = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var x in Reparo.Base(null).arquivos) bas[FB27Instalador.Caminhos.Normal(x.caminho)] = x.sha256; }
                    bas.TryGetValue(FB27Instalador.Caminhos.Normal(p.Item1.caminho), out antes);
                }
                if (antes != null && Sha256(loc).Equals(antes, StringComparison.OrdinalIgnoreCase)) { r.Add(p); continue; }
                FB27Instalador.Registro.Linha("mantida a configuração do jogador: " + p.Item1.caminho);
                r.Add(Tuple.Create(new ArquivoManifesto { caminho = p.Item1.caminho + ".padrao-" + m.versao, sha256 = p.Item1.sha256, bytes = p.Item1.bytes }, p.Item2));
            }
            return r;
        }

        static readonly int[] Pausas = { 2, 5, 15, 30, 60 };   // segundos entre uma volta e outra pelos endereços
        /// Segundos até a próxima tentativa (0 = baixando). A tela mostra.
        public static int Espera;

        /// O servidor pediu calma (429, ou 403 do GitHub) ou está com problema: vale esperar. 404 e parecidos: este endereço não serve.
        static bool Passa(int codigo) { return codigo == 0 || codigo == 403 || codigo == 408 || codigo == 429 || codigo >= 500; }

        static int PedidoDeEspera(HttpWebResponse r)
        {
            string v = r == null ? null : r.Headers["Retry-After"]; int s; DateTime d;
            if (v == null) return 0;
            if (!int.TryParse(v, out s)) s = DateTime.TryParse(v, out d) ? (int)(d.ToUniversalTime() - DateTime.UtcNow).TotalSeconds : 0;
            return Math.Max(0, Math.Min(300, s));
        }

        static void Esperar(int segundos, CancellationToken parar, Action mostrar)
        {
            int ms = 1000;
#if TESTE
            string f = Environment.GetEnvironmentVariable("FB27_TESTE_SEGUNDO"); if (f != null) ms = int.Parse(f);
#endif
            try { for (Espera = segundos; Espera > 0; Espera--) { mostrar(); if (parar.WaitHandle.WaitOne(ms)) parar.ThrowIfCancellationRequested(); } }
            finally { Espera = 0; }
        }

        static long Tamanho(string arq) { var f = new FileInfo(arq); return f.Exists ? f.Length : 0; }

        /// Tenta os endereços em ordem, continuando de onde parou. Se nenhum anda, espera e dá outra volta. O que já baixou nunca se perde.
        /// false = nenhum endereço serve. Só cancelar e disco cheio saem como erro.
        internal static bool BaixarDosMirrors(ArquivoManifesto a, string destino, CancellationToken parar, Action<long> pct)
        {
            var urls = (a.mirrors ?? new List<string>()).Distinct().ToList();
            Action<long> anda = n => { parar.ThrowIfCancellationRequested(); pct(n); };
            for (int volta = 0; urls.Count > 0; volta++)
            {
                int pedida = 0;
                foreach (var url in urls.ToList())
                    for (bool mais = true; mais;)
                    {
                        long antes = Tamanho(destino); mais = false;
                        try
                        {
                            if (BaixarArquivo(url, destino, a, anda, true)) return true;
                            FB27Instalador.Registro.Linha("download não confere: " + url);
                            if (antes > 0) mais = true; else urls.Remove(url);   // emendou com um pedaço ruim: recomeça; veio inteiro e errado: endereço ruim
                            continue;
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception e) when (FB27Instalador.Diagnostico.DiscoCheio(e)) { throw; }
                        catch (Exception e)
                        {
                            var r = e is WebException ? ((WebException)e).Response as HttpWebResponse : null; int cod = r == null ? 0 : (int)r.StatusCode;
                            FB27Instalador.Registro.Linha("download falhou: " + url + ": " + e.Message);
                            pedida = Math.Max(pedida, PedidoDeEspera(r)); if (r != null) r.Close();
                            if (e is NaoServe || !Passa(cod)) { urls.Remove(url); continue; }
                        }
                        if (Tamanho(destino) > antes) { mais = true; volta = 0; Esperar(1, parar, () => anda(Tamanho(destino))); }   // caiu no meio: continua no mesmo endereço
                    }
                if (urls.Count == 0 || volta >= Pausas.Length) break;
                Esperar(Math.Max(Pausas[volta], pedida), parar, () => anda(Tamanho(destino)));
            }
            return false;
        }

        /// Tira do .zip (já conferido) só os pedidos, cada um com o tamanho e o SHA-256 do manifesto assinado.
        static void TirarDoZip(string zip, List<Tuple<ArquivoManifesto, string>> pedidos, CancellationToken parar, Action<long, long> andar)
        {
            var buf = new byte[1 << 18]; int feitos = 0;
            using (var z = System.IO.Compression.ZipFile.OpenRead(zip))
            {
                var nomes = new Dictionary<string, System.IO.Compression.ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (var e in z.Entries) nomes[e.FullName.Replace('\\', '/')] = e;
                foreach (var p in pedidos)
                {
                    andar(feitos++, pedidos.Count);
                    System.IO.Compression.ZipArchiveEntry e; long tam = 0;
                    if (!nomes.TryGetValue(p.Item1.nome ?? p.Item1.caminho, out e) || e.Length != p.Item1.bytes) throw Erros.Atualizacao("falta no zip", p.Item1.caminho);
                    using (var h = SHA256.Create())
                    {
                        using (var s = e.Open()) using (var f = FB27Instalador.Nativo.Gravar(p.Item2))
                            for (int n; (n = s.Read(buf, 0, buf.Length)) > 0 && (tam += n) <= p.Item1.bytes;) { parar.ThrowIfCancellationRequested(); h.TransformBlock(buf, 0, n, null, 0); f.Write(buf, 0, n); }
                        h.TransformFinalBlock(buf, 0, 0);
                        if (tam != p.Item1.bytes || !FB27Instalador.Hash.Hex(h.Hash).Equals(p.Item1.sha256, StringComparison.OrdinalIgnoreCase)) throw Erros.Atualizacao("diferente no zip", p.Item1.caminho);
                    }
                }
            }
        }

        /// Para o reparo: um arquivo do manifesto, solto ou de dentro do .zip (baixado uma vez em "guarda").
        public static bool Rebaixar(ArquivoManifesto a, Manifesto m, string destino, string guarda, CancellationToken parar)
        {
            if (a.zip == null) return BaixarDosMirrors(a, destino, parar, n => { });
            var z = m.Zip(a); string arq = Path.Combine(guarda, z.caminho), parcial = arq + ".part"; Directory.CreateDirectory(guarda);
            if (!File.Exists(arq)) { if (!BaixarDosMirrors(z, parcial, parar, n => { })) return false; File.Move(parcial, arq); }
            TirarDoZip(arq, new List<Tuple<ArquivoManifesto, string>> { Tuple.Create(a, destino) }, parar, (n, t) => { }); return true;
        }

        /// Baixa e confere. false = o que veio não é o arquivo (e foi apagado). Queda no meio = IOException; com "retomar", o pedaço fica para continuar.
        public static bool BaixarArquivo(string url, string destino, ArquivoManifesto a, Action<long> pct, bool retomar = false)
        {
            ExigirHttps(url);
            long ja = retomar && File.Exists(destino) ? new FileInfo(destino).Length : 0;
            if (ja > a.bytes) ja = 0;
            using (var sha = SHA256.Create())
            {
                var buf = new byte[1 << 20]; int n; long total = 0;
                if (ja < a.bytes || a.bytes == 0)
                {
                    var resp = Responder(url, 60000, false, h => { if (ja > 0) h.AddRange(ja); });
                    if (!(resp is HttpWebResponse)) ja = 0;
                    bool curto = false;
                    using (resp)
                    using (var s = resp.GetResponseStream())
                    {
                        var hp = resp as HttpWebResponse;
                        if (ja > 0 && (hp.StatusCode != HttpStatusCode.PartialContent || !(hp.Headers["Content-Range"] ?? "").StartsWith("bytes " + ja + "-"))) ja = 0;   // o servidor mandou desde o começo
                        if (ja == 0 && hp != null && hp.ContentLength >= 0 && hp.ContentLength != a.bytes) throw new NaoServe("tamanho " + hp.ContentLength + ", esperado " + a.bytes);   // página de aviso, por exemplo: não toca no que já baixou
                        if (ja > 0) using (var v = new FileStream(destino, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) while ((n = v.Read(buf, 0, buf.Length)) > 0) { sha.TransformBlock(buf, 0, n, null, 0); total += n; pct(total); }
                        long veio = 0;
                        using (var f = FB27Instalador.Nativo.Gravar(destino, ja > 0))
                            while (total <= a.bytes && (n = s.Read(buf, 0, buf.Length)) > 0)
                            {
                                total += n; veio += n; Interlocked.Add(ref Recebidos, n); if (total > a.bytes) break;   // não é o arquivo (página de aviso, por exemplo)
                                sha.TransformBlock(buf, 0, n, null, 0); f.Write(buf, 0, n); pct(total);
                            }
                        curto = total < a.bytes && hp != null && (hp.ContentLength < 0 || veio < hp.ContentLength);
                    }
                    if (curto) { FB27Instalador.Registro.Linha("a conexão caiu em " + total + " de " + a.bytes + " bytes: " + url); throw new IOException(Textos.F("Sem resposta do servidor. Confira a internet e tente de novo.")); }
                }
                else using (var v = new FileStream(destino, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20)) while ((n = v.Read(buf, 0, buf.Length)) > 0) { sha.TransformBlock(buf, 0, n, null, 0); total += n; pct(total); }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                if (total == a.bytes && FB27Instalador.Hash.Hex(sha.Hash).Equals(a.sha256, StringComparison.OrdinalIgnoreCase)) return true;
            }
            File.Delete(destino); return false;
        }

        internal static void Aplicar(Manifesto m, List<Tuple<ArquivoManifesto, string>> prontos)
        {
            string anterior = Path.Combine(PastaAtual, "anterior");
            Limpar(anterior);
            Directory.CreateDirectory(anterior);
            var antes = LerInstalado();
            GravarInstalado(antes, Path.Combine(anterior, "instalado.json"));
            var guardados = new List<string>(); // caminhos relativos guardados em anterior
            var novos = new List<string>();     // caminhos que não existiam antes
            try
            {
                var videos = prontos.Where(p => p.Item2 != null && Video(p.Item1.caminho.Replace('/', '\\'))).Select(p => p.Item1).ToList();
                if (videos.Count > 0) new FB27Instalador.Motor(Jogo.Pasta, null) { Log = FB27Instalador.Registro.Linha }.GuardarOriginais(videos);
                foreach (var p in prontos)
                {
                    if (p.Item2 == null) continue; // patch já baixado: só acerta os marcadores abaixo
                    string loc = Local(p.Item1.caminho);
                    if (File.Exists(loc)) { Guardar(loc, p.Item1.caminho, anterior); guardados.Add(p.Item1.caminho); }
                    else novos.Add(p.Item1.caminho);
                    Directory.CreateDirectory(Path.GetDirectoryName(loc));
                    File.Move(p.Item2, loc);
                }
                foreach (var r in m.remover)
                {
                    string loc = Local(r);
                    if (File.Exists(loc)) { Guardar(loc, r, anterior); guardados.Add(r); }
                }
                // patches: marcadores com o tamanho novo e caminhos apagados (o que muda vai para "anterior")
                var feitos = new HashSet<string>(guardados.Concat(novos), StringComparer.OrdinalIgnoreCase);
                foreach (var p in m.patches)
                {
                    foreach (var k in p.marcadores)
                    {
                        if (MarcadorOk(k)) continue;
                        string loc = Local(k.caminho);
                        if (File.Exists(loc)) { if (feitos.Add(k.caminho)) { Guardar(loc, k.caminho, anterior); guardados.Add(k.caminho); } else File.Delete(loc); }
                        else if (feitos.Add(k.caminho)) novos.Add(k.caminho);
                        CriarMarcador(loc, k.bytes);
                    }
                    foreach (var r in p.apagados)
                    {
                        string loc = Local(r);
                        if (File.Exists(loc)) { if (feitos.Add(r)) { Guardar(loc, r, anterior); guardados.Add(r); } else File.Delete(loc); }
                    }
                }
            }
            catch
            {
                // desfaz o que já foi trocado
                foreach (var c in novos) { try { File.Delete(Local(c)); } catch { } }
                foreach (var c in guardados) { try { string loc = Local(c); if (File.Exists(loc)) File.Delete(loc); File.Move(Path.Combine(anterior, c.Replace('/', '\\')), loc); } catch { } }
                throw;
            }
            File.WriteAllLines(Path.Combine(anterior, "novos.txt"), novos.ToArray());
            var depois = new Instalado { versao = m.versao };
            foreach (var a in m.TodosArquivos()) depois.arquivos[a.caminho] = a.sha256.ToLowerInvariant();
            GravarInstalado(depois, ArqInstalado);
            foreach (var x in new[] { ".json", ".json.sig" })   // o reparo precisa saber o que esta versão trouxe
                try { string v = Path.Combine(PastaAtual, "visto" + x), ap = Path.Combine(PastaAtual, "aplicado" + x); if (File.Exists(ap)) File.Copy(ap, Path.Combine(anterior, "aplicado" + x), true); if (File.Exists(v)) File.Copy(v, ap, true); } catch (IOException) { }
        }

        static void Guardar(string loc, string caminho, string anterior)
        {
            string dst = Path.Combine(anterior, caminho.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Move(loc, dst);
        }

        public static string VersaoAnterior()
        {
            try { string f = Path.Combine(PastaAtual, "anterior", "instalado.json"); return UmaVez(f, () => new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Instalado>(File.ReadAllText(f, Encoding.UTF8))).versao; } catch (Exception) { return null; }
        }

        public static bool TemAnterior() { return File.Exists(Path.Combine(PastaAtual, "anterior", "instalado.json")); }

        /// Volta os arquivos guardados na última atualização.
        public static void VoltarAnterior()
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.Tx("fifa_aberto"));
            string anterior = Path.Combine(PastaAtual, "anterior");
            string novosTxt = Path.Combine(anterior, "novos.txt");
            if (File.Exists(novosTxt))
                foreach (var c in File.ReadAllLines(novosTxt).Where(l => l.Length > 0)) { string loc = Local(c); if (File.Exists(loc)) File.Delete(loc); SemPastasVazias(loc); }
            foreach (var f in Directory.GetFiles(anterior, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(anterior.Length + 1);
                if (!rel.StartsWith(@"mods\", StringComparison.OrdinalIgnoreCase) && !Video(rel)) continue;
                string loc = Local(rel);
                if (File.Exists(loc)) File.Delete(loc);
                Directory.CreateDirectory(Path.GetDirectoryName(loc));
                File.Move(f, loc);
            }
            File.Copy(Path.Combine(anterior, "instalado.json"), ArqInstalado, true);
            foreach (var x in new[] { ".json", ".json.sig" })
            {
                string g = Path.Combine(anterior, "aplicado" + x), ap = Path.Combine(PastaAtual, "aplicado" + x);
                if (File.Exists(g)) File.Copy(g, ap, true); else if (File.Exists(ap)) File.Delete(ap);
            }
            Limpar(anterior);
        }

        /// Pastas que a atualização criou e ficaram vazias, até mods\ (sem apagar ligações de pasta).
        static void SemPastasVazias(string arq)
        {
            string mods = Jogo.Em("mods"); var d = new DirectoryInfo(Path.GetDirectoryName(arq));
            try { while (d.FullName.StartsWith(mods + "\\", StringComparison.OrdinalIgnoreCase) && (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) == 0 && !d.EnumerateFileSystemInfos().Any())) { if (d.Exists) d.Delete(); d = d.Parent; } }
            catch (IOException) { }
        }

        static void Limpar(string pasta) { try { if (Directory.Exists(pasta)) Directory.Delete(pasta, true); } catch { } }

        public static int CompararVersao(string a, string b)
        {
            // "0.2.0-rc1" vem antes de "0.2.0-rc2", que vem antes da "0.2.0"
            Func<string, int> rc = s => { int k = (s ?? "").IndexOf("-rc", StringComparison.OrdinalIgnoreCase), v; return k < 0 ? int.MaxValue : int.TryParse(s.Substring(k + 3), out v) ? v : 0; };
            Func<string, int[]> p = s => (s ?? "0").Split('-')[0].Split('.').Select(x => { int v; int.TryParse(new string(x.TakeWhile(char.IsDigit).ToArray()), out v); return v; }).ToArray();
            int[] x1 = p(a), x2 = p(b);
            for (int i = 0; i < Math.Max(x1.Length, x2.Length); i++)
            {
                int c = (i < x1.Length ? x1[i] : 0).CompareTo(i < x2.Length ? x2[i] : 0);
                if (c != 0) return c;
            }
            return rc(a).CompareTo(rc(b));
        }
    }
}
