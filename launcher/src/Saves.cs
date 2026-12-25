// Cópias dos saves: Documentos\FIFA 14 (carreiras, torneios, configurações pessoais) e o estado do mod (mods\FB27_RUNTIME\state).
// Ficam em mods\FB27_BACKUP\saves: dados\<SHA-256> guarda cada conteúdo uma vez só e <data>.json lista o que havia.
// Desinstalar não apaga esta pasta.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using FB27Instalador;

namespace FB27Launcher
{
    public class ItemSave { public string lugar, nome, sha; public long bytes, mudou; }   // lugar: documentos | estado
    public class CopiaSave { public string quando, motivo; public bool automatica; public List<ItemSave> itens = new List<ItemSave>(); }

    static class Saves
    {
        const int GuardarAutomaticas = 10;
        static string Base { get { return Jogo.Em(@"mods\FB27_BACKUP\saves"); } }
        static string Dados { get { return Path.Combine(Base, "dados"); } }
        static string Estado { get { return Jogo.Em(@"mods\FB27_RUNTIME\state"); } }

        static bool EhSave(string nome)
        {
            string e = Path.GetExtension(nome).ToLowerInvariant();
            return nome.Contains("#") && e != ".ini" && !nome.StartsWith("SavedVideos", StringComparison.OrdinalIgnoreCase);
        }

        static List<KeyValuePair<string, FileInfo>> Atuais()
        {
            var r = new List<KeyValuePair<string, FileInfo>>();
            if (Directory.Exists(Jogo.Documentos)) foreach (var f in new DirectoryInfo(Jogo.Documentos).GetFiles().Where(f => EhSave(f.Name))) r.Add(new KeyValuePair<string, FileInfo>("documentos", f));
            if (Directory.Exists(Estado)) foreach (var f in new DirectoryInfo(Estado).GetFiles("*", SearchOption.AllDirectories)) r.Add(new KeyValuePair<string, FileInfo>("estado", f));
            return r;
        }

        static string Raiz(string lugar) { return lugar == "documentos" ? Jogo.Documentos : Estado; }

        public static int Carreiras()
        {
            return Directory.Exists(Jogo.Documentos) ? new DirectoryInfo(Jogo.Documentos).GetFiles("Career *").Count(f => EhSave(f.Name)) : 0;
        }

        public static List<CopiaSave> Lista()
        {
            var r = new List<CopiaSave>();
            if (!Directory.Exists(Base)) return r;
            foreach (var f in Directory.GetFiles(Base, "*.json").OrderByDescending(x => x))
                try { r.Add(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<CopiaSave>(File.ReadAllText(f, Encoding.UTF8))); } catch (Exception) { }
            return r;
        }

        public static DateTime Data(CopiaSave c) { return DateTime.ParseExact(c.quando, "yyyyMMdd-HHmmss-fff", null); }

        /// null quando não há save nenhum para guardar.
        public static CopiaSave Copiar(string motivo, bool automatica, Action<string, long, long> andar)
        {
            var atuais = Atuais();
            if (atuais.Count == 0) return null;
            Directory.CreateDirectory(Dados);
            var antes = Lista();
            var conhecidos = new Dictionary<string, string>();
            foreach (var x in antes.SelectMany(c => c.itens)) conhecidos[x.lugar + "|" + x.nome + "|" + x.bytes + "|" + x.mudou] = x.sha;
            var c2 = new CopiaSave { quando = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), motivo = motivo, automatica = automatica };
            var novos = new List<KeyValuePair<ItemSave, string>>();
            foreach (var kv in atuais)
            {
                var it = new ItemSave { lugar = kv.Key, nome = kv.Value.FullName.Substring(Raiz(kv.Key).Length + 1), bytes = kv.Value.Length, mudou = kv.Value.LastWriteTimeUtc.Ticks };
                c2.itens.Add(it);
                string s;
                if (conhecidos.TryGetValue(it.lugar + "|" + it.nome + "|" + it.bytes + "|" + it.mudou, out s) && File.Exists(Path.Combine(Dados, s)) && new FileInfo(Path.Combine(Dados, s)).Length == it.bytes) it.sha = s;
                else novos.Add(new KeyValuePair<ItemSave, string>(it, kv.Value.FullName));
            }
            long total = novos.Sum(x => x.Key.bytes), feito = 0;
            if (Nativo.EspacoLivre(Base) < total + (500L << 20)) throw new IOException(string.Format(Textos.T("Falta espaço no disco para copiar os saves: precisa de {0}"), Diagnostico.Gb(total)));
            foreach (var x in novos)
            {
                if (andar != null) andar(x.Key.nome, feito, total);
                x.Key.sha = Hash.Arquivo(x.Value);
                string d = Path.Combine(Dados, x.Key.sha);
                if (!File.Exists(d) || new FileInfo(d).Length != x.Key.bytes)
                    using (var s = new FileStream(x.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) Hash.CopiarConferindo(s, x.Key.nome, d, x.Key.sha, x.Key.bytes, null);
                feito += x.Key.bytes;
            }
            File.WriteAllText(Path.Combine(Base, c2.quando + ".json"), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(c2), new UTF8Encoding(false));
            Limpar();
            return c2;
        }

        /// Só as cópias automáticas mais velhas saem; as que o jogador fez ficam.
        static void Limpar()
        {
            var todas = Lista();
            foreach (var c in todas.Where(x => x.automatica).Skip(GuardarAutomaticas).ToList()) { File.Delete(Path.Combine(Base, c.quando + ".json")); todas.Remove(c); }
            if (Directory.GetFiles(Base, "*.json").Length != todas.Count) return;   // lista ilegível: não apagar conteúdo
            var uso = new HashSet<string>(todas.SelectMany(c => c.itens).Select(i => i.sha));
            foreach (var f in Directory.GetFiles(Dados)) if (!uso.Contains(Path.GetFileName(f))) File.Delete(f);
        }

        /// Volta tudo como estava na cópia. Antes confere a cópia inteira e guarda os saves atuais.
        public static void Voltar(CopiaSave c)
        {
            if (Jogo.Aberto()) throw new InvalidOperationException(Textos.T("Feche o FIFA 14 primeiro"));
            foreach (var i in c.itens)
            {
                if (i.lugar == "documentos" ? i.nome.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 : (Path.IsPathRooted(i.nome) || i.nome.Contains(".."))) throw new InvalidDataException(Textos.T("Esta cópia está danificada. Nada foi mudado"));
                string d = Path.Combine(Dados, i.sha);
                if (!File.Exists(d) || Hash.Arquivo(d) != i.sha) throw new InvalidDataException(Textos.T("Esta cópia está danificada. Nada foi mudado"));
            }
            Copiar(Textos.T("Antes de voltar uma cópia"), false, null);
            var quer = new HashSet<string>(c.itens.Select(i => Path.Combine(Raiz(i.lugar), i.nome)), StringComparer.OrdinalIgnoreCase);
            Devolver(c.itens);
            foreach (var kv in Atuais()) if (!quer.Contains(kv.Value.FullName)) kv.Value.Delete();   // já estão na cópia feita acima
        }

        static void Devolver(IEnumerable<ItemSave> itens)
        {
            foreach (var i in itens)
            {
                string dest = Path.Combine(Raiz(i.lugar), i.nome);
                using (var s = File.OpenRead(Path.Combine(Dados, i.sha))) Hash.CopiarConferindo(s, i.nome, dest, i.sha, i.bytes, null);
                File.SetLastWriteTimeUtc(dest, new DateTime(i.mudou, DateTimeKind.Utc));
            }
        }

        /// Instalação nova depois de desinstalar: o estado das carreiras volta para o mod, se lá não houver nenhum.
        public static bool DevolverEstado()
        {
            if (Directory.Exists(Estado) && Directory.EnumerateFiles(Estado, "*", SearchOption.AllDirectories).Any()) return false;
            var c = Lista().FirstOrDefault(x => x.itens.Any(i => i.lugar == "estado"));
            if (c == null) return false;
            Devolver(c.itens.Where(i => i.lugar == "estado"));
            return true;
        }
    }
}
