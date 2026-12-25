// Lê e muda uma chave de um .ini sem tocar no resto: comentários, ordem, codificação e fim de linha ficam como estavam.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace FB27Launcher
{
    class Ini
    {
        readonly string arq, fimDeLinha; readonly Encoding cod; readonly byte[] bom; readonly List<string> l; bool mudou;

        public Ini(string arq)
        {
            this.arq = arq;
            byte[] b = File.Exists(arq) ? File.ReadAllBytes(arq) : new byte[0];
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { cod = new UnicodeEncoding(false, false); bom = new byte[] { 0xFF, 0xFE }; }
            else if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { cod = new UTF8Encoding(false); bom = new byte[] { 0xEF, 0xBB, 0xBF }; }
            else
            {
                bom = new byte[0]; cod = new UTF8Encoding(false, true);
                try { cod.GetString(b); } catch (DecoderFallbackException) { cod = Encoding.GetEncoding(1252); }
            }
            string t = cod.GetString(b, bom.Length, b.Length - bom.Length);
            fimDeLinha = t.Contains("\r\n") || !t.Contains("\n") ? "\r\n" : "\n";
            l = t.Split('\n').Select(x => x.TrimEnd('\r')).ToList();
        }

        int Achar(string secao, string chave, out int fimSecao)
        {
            bool dentro = false; fimSecao = -1;
            for (int i = 0; i < l.Count; i++)
            {
                string x = l[i].Trim();
                if (x.StartsWith("[") && x.Contains("]")) { if (dentro) return -1; dentro = x.Substring(1, x.IndexOf(']') - 1).Trim().Equals(secao, StringComparison.OrdinalIgnoreCase); if (dentro) fimSecao = i; continue; }
                if (!dentro || x.Length == 0) continue;
                fimSecao = i;
                if (x[0] == ';' || x[0] == '#') continue;
                int q = x.IndexOf('=');
                if (q > 0 && x.Substring(0, q).Trim().Equals(chave, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public string Ler(string secao, string chave, string padrao)
        {
            int f, i = Achar(secao, chave, out f);
            return i < 0 ? padrao : l[i].Substring(l[i].IndexOf('=') + 1).Trim();
        }

        public void Por(string secao, string chave, string valor)
        {
            int f, i = Achar(secao, chave, out f);
            if (i >= 0) { string novo = l[i].Substring(0, l[i].IndexOf('=') + 1) + valor; if (Ler(secao, chave, null) == valor) return; l[i] = novo; }
            else if (f >= 0) l.Insert(f + 1, chave + "=" + valor);
            else { l.Add("[" + secao + "]"); l.Add(chave + "=" + valor); }
            mudou = true;
        }

        public void Gravar()
        {
            if (!mudou) return;
            string tmp = arq + ".fb27tmp";
            File.WriteAllBytes(tmp, bom.Concat(cod.GetBytes(string.Join(fimDeLinha, l))).ToArray());
            if (File.Exists(arq)) File.Replace(tmp, arq, null); else File.Move(tmp, arq);
            mudou = false;
        }
    }
}
