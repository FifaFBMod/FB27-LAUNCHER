// FB27 Launcher — DLLs de 2013 do motor de competições.
// Os módulos do FB27 foram feitos para a FootballCompEngzf.dll e a powdllzf.dll de 2013. A Origin pode trocá-las pelas
// de 2014 (último patch): aí os módulos se desligam e a carreira quebra. O instalador põe as de 2013 e guarda uma reserva
// em mods\FB27_CORE\dlls2013; ao abrir, o launcher confere o SHA-256 e, se a Origin trocou, oferece restaurar da reserva.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace FB27Launcher
{
    static class Dlls2013
    {
        static readonly string[][] Lista = {
            new[] { @"dlc\dlc_FootballCompEng\dlc\FootballCompEng\FootballCompEngzf.dll", @"mods\FB27_CORE\dlls2013\FootballCompEngzf.dll", "4AC3937D4A690931EDCA1A20036293F86A7E6694CCB3F1C4671C9311A9B7AD6C" },
            new[] { @"dlc\dlc_powdll\dlc\powdll\powdllzf.dll",                         @"mods\FB27_CORE\dlls2013\powdllzf.dll",          "E61D747394FA7752E33ECE339B1B5A889014042BF474E3540168B42AA3ADC2FC" },
        };

        static string Sha(string p)
        {
            using (var s = SHA256.Create()) using (var f = File.OpenRead(p))
                return BitConverter.ToString(s.ComputeHash(f)).Replace("-", "");
        }

        /// DLLs que não são as de 2013 e têm reserva boa para restaurar.
        public static List<string[]> Trocadas()
        {
            var r = new List<string[]>();
            foreach (var d in Lista)
            {
                string res = Jogo.Em(d[1]), dll = Jogo.Em(d[0]);
                if (!File.Exists(res)) continue;   // instalação sem reserva: nada a fazer
                if (File.Exists(dll) && Sha(dll).Equals(d[2], StringComparison.OrdinalIgnoreCase)) continue;
                r.Add(d);
            }
            return r;
        }

        /// Guarda a DLL atual em mods\FB27_BACKUP\origin-dlls\<data>\ e copia a de 2013 da reserva (conferida).
        public static void Restaurar(List<string[]> lista)
        {
            string bk = Jogo.Em(@"mods\FB27_BACKUP\origin-dlls\" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            foreach (var d in lista)
            {
                string res = Jogo.Em(d[1]), dll = Jogo.Em(d[0]);
                if (!Sha(res).Equals(d[2], StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("reserva corrompida: " + d[1]);
                if (File.Exists(dll))
                {
                    Directory.CreateDirectory(bk);
                    File.Copy(dll, Path.Combine(bk, Path.GetFileName(dll)), true);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dll));
                string tmp = dll + ".fb27tmp";
                File.Copy(res, tmp, true);
                if (File.Exists(dll)) { File.SetAttributes(dll, FileAttributes.Normal); File.Delete(dll); }
                File.Move(tmp, dll);
                if (!Sha(dll).Equals(d[2], StringComparison.OrdinalIgnoreCase)) throw new IOException("a cópia não confere: " + d[0]);
            }
        }

        /// Chamado ao abrir o launcher.
        public static void Conferir()
        {
            List<string[]> t;
            try { t = Trocadas(); } catch { return; }
            if (t.Count == 0) return;
            var nomes = new List<string>();
            foreach (var d in t) nomes.Add("  " + d[0]);
            var q = MessageBox.Show(Textos.Tx("dll_trocada") + "\n\n" + string.Join("\n", nomes) + "\n\n" + Textos.Tx("dll_pergunta"),
                Textos.Tx("titulo"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (q != DialogResult.Yes) return;
            try
            {
                Restaurar(t);
                MessageBox.Show(Textos.Tx("dll_ok"), Textos.Tx("titulo"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (UnauthorizedAccessException) { MessageBox.Show(Textos.Tx("dll_erro") + "\n\n" + Textos.Tx("dll_admin"), Textos.Tx("titulo"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            catch (Exception ex) { MessageBox.Show(Textos.Tx("dll_erro") + "\n\n" + ex.Message, Textos.Tx("titulo"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }
}
