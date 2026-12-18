#if TESTE
// Testes de linha de comando (sem janela): vetores da RFC 8032 e manifesto local assinado.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FB27Launcher
{
    static class Testes
    {
        static byte[] Hex(string h) { return Enumerable.Range(0, h.Length / 2).Select(i => Convert.ToByte(h.Substring(i * 2, 2), 16)).ToArray(); }

        static void Escrever(string s) { Console.WriteLine(s); }

        /// --teste-dlls <pasta Game falsa>: confere, restaura e confere de novo (sem janela).
        public static int Dlls(string pasta)
        {
            Jogo.Pasta = pasta;
            var t = Dlls2013.Trocadas();
            Escrever("trocadas antes: " + t.Count);
            if (t.Count > 0) Dlls2013.Restaurar(t);
            int depois = Dlls2013.Trocadas().Count;
            Escrever("trocadas depois: " + depois);
            return depois == 0 ? 0 : 1;
        }

        public static int Rodar()
        {
            int falhas = 0;
            // RFC 8032, 7.1, TEST 1 (mensagem vazia) e TEST 2 (1 byte)
            var casos = new[] {
                new[] { "d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a", "", "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b" },
                new[] { "3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c", "72", "92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da085ac1e43e15996e458f3613d0f11d8c387b2eaeb4302aeeb00d291612bb0c00" },
            };
            foreach (var c in casos)
            {
                bool ok = Ed25519.Verificar(Hex(c[0]), Hex(c[1]), Hex(c[2]));
                var ruim = Hex(c[2]); ruim[5] ^= 1;
                bool recusa = !Ed25519.Verificar(Hex(c[0]), Hex(c[1]), ruim);
                Escrever("RFC8032 " + (ok ? "ok" : "FALHA") + " / adulterada recusada: " + (recusa ? "ok" : "FALHA"));
                if (!ok || !recusa) falhas++;
            }
            // caminhos do manifesto
            Jogo.Pasta = Path.GetTempPath().TrimEnd('\\');
            foreach (var mau in new[] { "../x", "mods/../../x", "C:/x", "plugins/x.asi", "\\\\srv\\x", "fifa14.exe" })
            {
                bool recusou = false;
                try { Atualizador.Local(mau); } catch (InvalidOperationException) { recusou = true; }
                Escrever("caminho recusado " + mau + ": " + (recusou ? "ok" : "FALHA"));
                if (!recusou) falhas++;
            }
            Escrever(falhas == 0 ? "PASS" : "FALHA " + falhas);
            return falhas == 0 ? 0 : 1;
        }

        // Ciclo completo sem rede: manifesto local assinado -> confere -> "baixados" vêm de uma pasta -> aplica -> volta.
        // FB27Launcher-teste.exe --teste-aplicar <pasta do jogo falso> <manifesto.json> <pasta com os arquivos>
        public static int AplicarLocal(string jogo, string arq, string origem)
        {
            Jogo.Pasta = jogo;
            byte[] json = File.ReadAllBytes(arq);
            byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(File.ReadAllBytes(arq + ".sig")).Trim());
            if (!Ed25519.Verificar(Chave.Publica, json, sig)) { Escrever("ASSINATURA INVALIDA"); return 1; }
            var m = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Manifesto>(Encoding.UTF8.GetString(json));
            m.remover = m.remover ?? new System.Collections.Generic.List<string>();
            Atualizador.Normalizar(m);
            // estado dos caminhos dos patches antes (para conferir o "Voltar")
            var caminhos = m.patches.SelectMany(p => p.marcadores.Select(k => k.caminho).Concat(p.apagados)).Distinct().ToList();
            Func<string> estado = () => string.Join("|", caminhos.Select(c => { string l = Atualizador.Local(c); return c + "=" + (File.Exists(l) ? new FileInfo(l).Length.ToString() : "-"); }));
            string antes = estado();
            var pend = Atualizador.Pendentes(m);
            Escrever("pendentes: " + pend.Count);
            var prontos = new System.Collections.Generic.List<Tuple<ArquivoManifesto, string>>();
            int i = 0;
            foreach (var a in pend)
            {
                string part = Path.Combine(jogo, "baixado" + (i++) + ".part");
                File.Copy(Path.Combine(origem, Path.GetFileName(a.caminho)), part, true);
                if (Atualizador.Sha256(part) != a.sha256.ToLowerInvariant()) { Escrever("SHA DIFERENTE " + a.caminho); return 1; }
                prontos.Add(Tuple.Create(a, part));
            }
            Atualizador.Aplicar(m, prontos);
            int depois = Atualizador.Pendentes(m).Count;
            Escrever("aplicado; pendentes depois: " + depois + "; versao " + Atualizador.LerInstalado().versao);
            if (depois != 0) return 1;
            int ruins = 0;
            foreach (var p in m.patches)
            {
                foreach (var k in p.marcadores)
                {
                    var fi = new FileInfo(Atualizador.Local(k.caminho));
                    bool ok = fi.Exists && fi.Length == k.bytes && (fi.Attributes & FileAttributes.SparseFile) != 0;
                    if (!ok) { ruins++; Escrever("MARCADOR ERRADO " + k.caminho); }
                }
                foreach (var r in p.apagados) if (File.Exists(Atualizador.Local(r))) { ruins++; Escrever("NAO APAGOU " + r); }
                Escrever("patch " + p.caminho + ": " + p.marcadores.Count + " marcadores, " + p.apagados.Count + " apagados conferidos");
            }
            if (ruins != 0) return 1;
            Atualizador.VoltarAnterior();
            bool voltou = estado() == antes;
            Escrever("voltou; versao " + Atualizador.LerInstalado().versao + "; pendentes " + Atualizador.Pendentes(m).Count + "; caminhos dos patches como antes: " + (voltou ? "ok" : "FALHA"));
            return voltou ? 0 : 1;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);

        static void Foto(System.Windows.Forms.Form f, string arq)
        {
            f.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
            f.Location = new System.Drawing.Point(-4000, -4000);
            f.ShowInTaskbar = false;
            f.Show(); System.Windows.Forms.Application.DoEvents();
            using (var bmp = new System.Drawing.Bitmap(f.Width, f.Height))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) { IntPtr dc = g.GetHdc(); PrintWindow(f.Handle, dc, 2); g.ReleaseHdc(dc); }
                bmp.Save(arq, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // FB27Launcher-teste.exe --capturas <pasta do jogo> <pasta de saída>: só lê, não grava nada no jogo.
        public static int Capturas(string jogo, string saida)
        {
            Jogo.Pasta = jogo;
            Directory.CreateDirectory(saida);
            foreach (var id in new[] { "pt", "en", "es" })
            {
                Textos.Idioma = id;
                using (var f = new JanelaPrincipal()) Foto(f, Path.Combine(saida, id + "-1-principal.png"));
                using (var f = new JanelaOpcoes())
                {
                    var abas = f.Controls.OfType<System.Windows.Forms.TabControl>().First();
                    for (int i = 0; i < abas.TabCount; i++) { abas.SelectedIndex = i; Foto(f, Path.Combine(saida, id + "-2-opcoes-" + i + ".png")); }
                }
                using (var f = new JanelaBugs()) Foto(f, Path.Combine(saida, id + "-3-bugs.png"));
                using (var f = new JanelaCreditos()) Foto(f, Path.Combine(saida, id + "-4-creditos.png"));
                using (var f = new JanelaAtualizacao(null)) Foto(f, Path.Combine(saida, id + "-5-atualizacao.png"));
            }
            Escrever("capturas em " + saida);
            return 0;
        }

        // Verifica manifesto.json + manifesto.json.sig locais com a chave embutida.
        public static int VerificarManifesto(string arq)
        {
            byte[] json = File.ReadAllBytes(arq);
            byte[] sig = Convert.FromBase64String(Encoding.ASCII.GetString(File.ReadAllBytes(arq + ".sig")).Trim());
            bool ok = Ed25519.Verificar(Chave.Publica, json, sig);
            Escrever(ok ? "ASSINATURA OK" : "ASSINATURA INVALIDA");
            return ok ? 0 : 1;
        }
    }
}
#endif
