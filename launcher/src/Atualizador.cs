// Atualização pelo manifesto assinado (plano v0.1, seção 4.3).
//
// No GitHub ficam só o launcher e o manifesto: manifesto.json + manifesto.json.sig (assinatura Ed25519 em base64,
// sobre os bytes exatos do manifesto.json). Os pacotes ficam nos mirrors (Google Drive, MediaFire), com link direto.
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
using System.Web.Script.Serialization;

namespace FB27Launcher
{
    class ArquivoManifesto
    {
        public string caminho; public string sha256; public long bytes; public List<string> mirrors;
    }

    class MarcadorManifesto { public string caminho; public long bytes; }

    class PatchManifesto : ArquivoManifesto
    {
        public int prioridade; public List<MarcadorManifesto> marcadores; public List<string> apagados;
    }

    class Manifesto
    {
        public int formato;
        public string versao;
        public Dictionary<string, string> notas;
        public Dictionary<string, string> launcher;
        public string discord;
        public List<ArquivoManifesto> arquivos;
        public List<string> remover;
        public List<PatchManifesto> patches;

        /// Arquivos para baixar: os do manifesto e os patches.
        public IEnumerable<ArquivoManifesto> TodosArquivos() { return (arquivos ?? new List<ArquivoManifesto>()).Concat((patches ?? new List<PatchManifesto>()).Cast<ArquivoManifesto>()); }
    }

    class Instalado
    {
        public string versao;
        public Dictionary<string, string> arquivos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // caminho -> sha256
    }

    static class Atualizador
    {
        public const string VersaoLauncher = "0.1.0";
        public static string UrlManifesto { get { return Config.Ler("Atualizacao", "Manifesto", "https://raw.githubusercontent.com/FifaFBMod/FB27-LAUNCHER/main/manifesto.json"); } }
        static string PastaAtual { get { return Jogo.Em(@"mods\FB27_ATUALIZACAO"); } }
        static string ArqInstalado { get { return Path.Combine(PastaAtual, "instalado.json"); } }

        static Atualizador()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; // TLS 1.2 e 1.3
        }

        public static Instalado LerInstalado()
        {
            try { if (File.Exists(ArqInstalado)) return new JavaScriptSerializer().Deserialize<Instalado>(File.ReadAllText(ArqInstalado, Encoding.UTF8)) ?? new Instalado(); }
            catch { }
            // sem atualização pelo launcher: vale a versão que o instalador gravou em mods\FB27_VERSAO.json
            try { string v = Jogo.Em(@"mods\FB27_VERSAO.json"); if (File.Exists(v)) { var i = new JavaScriptSerializer().Deserialize<Instalado>(File.ReadAllText(v, Encoding.UTF8)); if (i != null && !string.IsNullOrEmpty(i.versao)) return i; } }
            catch { }
            return new Instalado { versao = Config.Ler("Versao", "Instalada", "?") };
        }

        static void GravarInstalado(Instalado i, string arq)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            File.WriteAllText(arq, new JavaScriptSerializer().Serialize(i), new UTF8Encoding(false));
        }

        static byte[] Baixar(string url, int maxBytes)
        {
            ExigirHttps(url);
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "FB27Launcher/" + VersaoLauncher;
            req.Timeout = 20000; req.ReadWriteTimeout = 20000;
            using (var resp = req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[65536]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) { ms.Write(buf, 0, n); if (ms.Length > maxBytes) throw new IOException("resposta grande demais"); }
                return ms.ToArray();
            }
        }

        static void ExigirHttps(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps) throw new InvalidOperationException("link sem HTTPS: " + url);
        }

        // Caminho do manifesto -> caminho no disco, só dentro de mods\.
        public static string Local(string caminho)
        {
            if (string.IsNullOrEmpty(caminho) || Path.IsPathRooted(caminho) || caminho.Contains("..") || caminho.Contains(":"))
                throw new InvalidOperationException("caminho inválido no manifesto: " + caminho);
            string rel = caminho.Replace('/', '\\');
            if (!rel.StartsWith(@"mods\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("caminho fora de mods: " + caminho);
            string cheio = Path.GetFullPath(Path.Combine(Jogo.Pasta, rel));
            string mods = Path.GetFullPath(Path.Combine(Jogo.Pasta, "mods")) + "\\";
            if (!cheio.StartsWith(mods, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("caminho fora de mods: " + caminho);
            return cheio;
        }

        /// Baixa e verifica o manifesto. Lança exceção se a assinatura não confere.
        public static Manifesto Procurar()
        {
            string url = UrlManifesto;
            byte[] json = Baixar(url, 4 << 20);
            byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(Baixar(url + ".sig", 4096)).Trim());
            if (!Ed25519.Verificar(Chave.Publica, json, sig)) throw new AssinaturaInvalida();
            var m = new JavaScriptSerializer { MaxJsonLength = 16 << 20 }.Deserialize<Manifesto>(Encoding.UTF8.GetString(json).TrimStart('﻿'));
            if (m == null || m.formato != 1 || string.IsNullOrEmpty(m.versao)) throw new InvalidOperationException("manifesto em formato desconhecido");
            m.arquivos = m.arquivos ?? new List<ArquivoManifesto>();
            m.remover = m.remover ?? new List<string>();
            Normalizar(m);
            foreach (var a in m.TodosArquivos()) { Local(a.caminho); foreach (var u in a.mirrors ?? new List<string>()) ExigirHttps(u); }
            foreach (var r in m.remover) Local(r);
            return m;
        }

        /// Listas vazias no lugar de null e as regras dos patches (lança exceção se algo estiver fora).
        internal static void Normalizar(Manifesto m)
        {
            m.patches = m.patches ?? new List<PatchManifesto>();
            foreach (var p in m.patches)
            {
                p.marcadores = p.marcadores ?? new List<MarcadorManifesto>();
                p.apagados = p.apagados ?? new List<string>();
                if (p.prioridade < 1) throw new InvalidOperationException("patch sem prioridade: " + p.caminho);
                if (!p.caminho.Replace('\\', '/').StartsWith("mods/FB27_PACOTES/", StringComparison.OrdinalIgnoreCase) || !p.caminho.EndsWith(".fbig", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("patch fora de mods/FB27_PACOTES: " + p.caminho);
                foreach (var k in p.marcadores) { Local(k.caminho); if (k.bytes < 0) throw new InvalidOperationException("marcador com tamanho negativo: " + k.caminho); }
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
                    throw new IOException("marcador esparso falhou: " + loc);
                f.SetLength(bytes);
            }
        }

        /// O marcador já está certo? (existe, com o tamanho do patch)
        static bool MarcadorOk(MarcadorManifesto k) { string loc = Local(k.caminho); return File.Exists(loc) && new FileInfo(loc).Length == k.bytes; }

        static bool PatchNoDiscoOk(PatchManifesto p) { return p.marcadores.All(MarcadorOk) && p.apagados.All(a => !File.Exists(Local(a))); }

        public class AssinaturaInvalida : Exception { }
        public class ArquivoDiferente : Exception { public ArquivoDiferente(string c) : base(c) { } }
        public class SemMirror : Exception { public SemMirror(string c) : base(c) { } }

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
            return File.Exists(loc) && new FileInfo(loc).Length == a.bytes &&
                   ((inst.arquivos.TryGetValue(a.caminho, out sha) && sha.Equals(a.sha256, StringComparison.OrdinalIgnoreCase)) ||
                    Sha256(loc).Equals(a.sha256, StringComparison.OrdinalIgnoreCase));
        }

        /// Baixa todos os pendentes para mods\FB27_ATUALIZACAO\baixando, conferindo cada um; depois aplica.
        public static void BaixarEAplicar(Manifesto m, Action<string> progresso)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.Tx("fifa_aberto"));
            var pend = Pendentes(m);
            string baixando = Path.Combine(PastaAtual, "baixando");
            Directory.CreateDirectory(baixando);
            var prontos = new List<Tuple<ArquivoManifesto, string>>();
            var inst = LerInstalado();
            int i = 0;
            foreach (var a in pend)
            {
                i++;
                if (a is PatchManifesto && ArquivoOk(a, inst)) { prontos.Add(Tuple.Create(a, (string)null)); continue; } // só o disco
                string part = Path.Combine(baixando, i + ".part");
                bool ok = false;
                foreach (var url in a.mirrors ?? new List<string>())
                {
                    try
                    {
                        progresso(string.Format("{0}/{1}  {2}", i, pend.Count, Path.GetFileName(a.caminho)));
                        if (BaixarArquivo(url, part, a, p => progresso(string.Format("{0}/{1}  {2}  {3}%", i, pend.Count, Path.GetFileName(a.caminho), p)))) { ok = true; break; }
                    }
                    catch (Exception) { }
                }
                if (!ok)
                {
                    Limpar(baixando);
                    throw new SemMirror(a.caminho);
                }
                prontos.Add(Tuple.Create(a, part));
            }
            if (Jogo.Aberto()) { Limpar(baixando); throw new InvalidOperationException(Textos.Tx("fifa_aberto")); }
            Aplicar(m, prontos);
            Limpar(baixando);
        }

        static bool BaixarArquivo(string url, string destino, ArquivoManifesto a, Action<int> pct)
        {
            ExigirHttps(url);
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "FB27Launcher/" + VersaoLauncher;
            req.Timeout = 30000; req.ReadWriteTimeout = 60000;
            using (var resp = req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var f = new FileStream(destino, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            using (var sha = SHA256.Create())
            {
                var buf = new byte[1 << 20]; int n; long total = 0; int ultimo = -1;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    total += n;
                    if (total > a.bytes) return false; // não é o arquivo (página HTML de aviso, por exemplo)
                    sha.TransformBlock(buf, 0, n, null, 0);
                    f.Write(buf, 0, n);
                    int p = (int)(total * 100 / Math.Max(1, a.bytes));
                    if (p != ultimo) { ultimo = p; pct(p); }
                }
                sha.TransformFinalBlock(new byte[0], 0, 0);
                string h = BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
                return total == a.bytes && h.Equals(a.sha256, StringComparison.OrdinalIgnoreCase);
            }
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
        }

        static void Guardar(string loc, string caminho, string anterior)
        {
            string dst = Path.Combine(anterior, caminho.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            File.Move(loc, dst);
        }

        public static bool TemAnterior() { return File.Exists(Path.Combine(PastaAtual, "anterior", "instalado.json")); }

        /// Volta os arquivos guardados na última atualização.
        public static void VoltarAnterior()
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.Tx("fifa_aberto"));
            string anterior = Path.Combine(PastaAtual, "anterior");
            string novosTxt = Path.Combine(anterior, "novos.txt");
            if (File.Exists(novosTxt))
                foreach (var c in File.ReadAllLines(novosTxt).Where(l => l.Length > 0)) { string loc = Local(c); if (File.Exists(loc)) File.Delete(loc); }
            foreach (var f in Directory.GetFiles(anterior, "*", SearchOption.AllDirectories))
            {
                string rel = f.Substring(anterior.Length + 1);
                if (!rel.StartsWith(@"mods\", StringComparison.OrdinalIgnoreCase)) continue;
                string loc = Local(rel);
                if (File.Exists(loc)) File.Delete(loc);
                Directory.CreateDirectory(Path.GetDirectoryName(loc));
                File.Move(f, loc);
            }
            File.Copy(Path.Combine(anterior, "instalado.json"), ArqInstalado, true);
            Limpar(anterior);
        }

        static void Limpar(string pasta) { try { if (Directory.Exists(pasta)) Directory.Delete(pasta, true); } catch { } }

        public static int CompararVersao(string a, string b)
        {
            Func<string, int[]> p = s => (s ?? "0").Split('.').Select(x => { int v; int.TryParse(new string(x.TakeWhile(char.IsDigit).ToArray()), out v); return v; }).ToArray();
            int[] x1 = p(a), x2 = p(b);
            for (int i = 0; i < Math.Max(x1.Length, x2.Length); i++)
            {
                int c = (i < x1.Length ? x1[i] : 0).CompareTo(i < x2.Length ? x2[i] : 0);
                if (c != 0) return c;
            }
            return 0;
        }
    }
}
