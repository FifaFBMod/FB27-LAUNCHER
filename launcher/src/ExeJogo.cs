// Que fifa14.exe é este, e serve para o FB27?
// Os plugins do FB27 trabalham em endereços fixos do fifa14.exe e, antes de ligar, conferem o SHA-256 do arquivo inteiro
// (FB27Match, FB27Career e FB27Debug). Só dois valores passam: o exe da última atualização da EA e ele com o LAA.
// Por isso aqui só é aceito o que, comparado pelo conteúdo, é esse mesmo exe:
//   Original e Laa   o arquivo é igual, byte por byte;
//   SoCabecalho      só mudam dois campos do cabeçalho PE que não são código: Characteristics (onde fica o LAA) e CheckSum.
//                    Programas que ligam os 4 GB costumam mudar os dois. Com esses campos no valor da EA, o SHA-256 tem que
//                    dar o do original; então ligar o LAA do FB27 chega ao mesmo arquivo de sempre.
// Todo o resto é recusado com o motivo. O launcher nunca fornece, baixa ou troca esse arquivo por outro.
using System;
using System.IO;
using System.Linq;
using FB27Launcher;

namespace FB27Instalador
{
    public enum TipoExe { Original, Laa, SoCabecalho, Ausente, NaoEhExe, Incompleto, OutraVersao, SemAssinatura, Alterado }

    public class ExeJogo
    {
        const int Tamanho = 31093752, Pe = 0x130, Caracteristicas = 0x146, Checksum = 0x188, DirAssinatura = 0x1c8, IniAssinatura = 0x1DA5AF0;
        const uint Carimbo = 0x534D8768, ChecksumOriginal = 0x1DA7E5D;
        // início, tamanho e SHA-256 de cada parte do exe da EA (só para dizer qual parte é diferente)
        static readonly object[][] Secoes = {
            new object[] { "codigo", 0x1000, 0x1749A00, "45382E1BBACC262DA9BC56798D568CF3D47E58791CCC3FBFF524867D449708A7" },
            new object[] { "dados", 0x174AA00, 0x390A00, "1CB0DDCAB0BDF5C9BA32C3070C0CA5938DEDE92F9E0A867E03C4F9A47711FCF4" },
            new object[] { "dados", 0x1ADB400, 0x2BD000, "A8AD607372685AABB306EEB5B150BAF28096B57BD6D870565A6B787B311D3B2E" },
        };

        public TipoExe Tipo; public string Sha = ""; public DateTime Feito; public string[] Partes = new string[0];

        public bool Serve { get { return Tipo == TipoExe.Original || Tipo == TipoExe.Laa || Tipo == TipoExe.SoCabecalho; } }

        public static ExeJogo Analisar(string arq)
        {
            var r = new ExeJogo();
            if (!File.Exists(arq)) { r.Tipo = TipoExe.Ausente; return r; }
            r.Sha = Hash.Arquivo(arq);
            if (r.Sha == Motor.ShaOriginal) { r.Tipo = TipoExe.Original; return r; }
            if (r.Sha == Motor.ShaLaa) { r.Tipo = TipoExe.Laa; return r; }
            long n = new FileInfo(arq).Length;
            if (n > (256 << 20)) { r.Tipo = TipoExe.Alterado; return r; }
            byte[] b = File.ReadAllBytes(arq);
            int pe = b.Length >= 0x40 && b[0] == 'M' && b[1] == 'Z' ? BitConverter.ToInt32(b, 0x3C) : -1;
            if (pe < 0 || pe > b.Length - 26 || BitConverter.ToUInt32(b, pe) != 0x4550) { r.Tipo = TipoExe.NaoEhExe; return r; }
            uint t = BitConverter.ToUInt32(b, pe + 8);
            r.Feito = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(t);
            if (pe != Pe || t != Carimbo || BitConverter.ToUInt16(b, pe + 4) != 0x14C) { r.Tipo = TipoExe.OutraVersao; return r; }
            if (b.Length == Tamanho && Hash.Bytes(ComoOriginal(b)) == Motor.ShaOriginal) { r.Tipo = TipoExe.SoCabecalho; return r; }
            if (b.Length < IniAssinatura) { r.Tipo = TipoExe.Incompleto; return r; }
            r.Partes = Secoes.Where(s => Hash.Bytes(Trecho(b, (int)s[1], (int)s[2])) != (string)s[3]).Select(s => (string)s[0]).Distinct().ToArray();
            // tudo o que o jogo usa é igual e só falta (ou mudou) a assinatura digital da EA, no fim do arquivo
            var c = ComoOriginal(b); Array.Clear(c, DirAssinatura, 8);
            r.Tipo = r.Partes.Length == 0 && Hash.Bytes(Trecho(c, 0, IniAssinatura)) == "3376E51E7D42C3BFB1B10AA4824194B3740448E9261A57F0D930497496127B9C" ? TipoExe.SemAssinatura : TipoExe.Alterado;
            return r;
        }

        static byte[] Trecho(byte[] b, int i, int n) { var r = new byte[n]; Buffer.BlockCopy(b, i, r, 0, n); return r; }

        /// Cópia com o LAA e o CheckSum no valor da EA. Não muda mais nada.
        public static byte[] ComoOriginal(byte[] b)
        {
            var c = (byte[])b.Clone(); c[Caracteristicas] = 0x02; c[Caracteristicas + 1] = 0x01;
            BitConverter.GetBytes(ChecksumOriginal).CopyTo(c, Checksum); return c;
        }

        /// Por que não serve, na língua da tela.
        public string Motivo
        {
            get
            {
                switch (Tipo)
                {
                    case TipoExe.Ausente: return Textos.T("Não há fifa14.exe nesta pasta");
                    case TipoExe.NaoEhExe: return Textos.T("Este fifa14.exe não é um programa do Windows. O arquivo está estragado ou é outra coisa com esse nome.");
                    case TipoExe.Incompleto: return Textos.T("Este fifa14.exe está cortado: falta o final do arquivo.");
                    case TipoExe.OutraVersao: return Textos.F("Este fifa14.exe é de outra versão do jogo, feita em {0}. O FB27 foi feito para a de {1}, a da última atualização da EA. Nas outras, o código fica em endereços diferentes.", Dia(Feito), Dia(new DateTime(2014, 4, 15)));
                    case TipoExe.SemAssinatura: return Textos.T("Este fifa14.exe está sem a assinatura digital da EA, ou com outra. O código é igual, mas os plugins do FB27 conferem o arquivo inteiro e não ligam.");
                    case TipoExe.Alterado: return Partes.Contains("codigo") ? Textos.T("Este fifa14.exe é da versão certa, mas o código dele foi mudado. Os plugins do FB27 dependem do código original e não ligam.") : Textos.T("Este fifa14.exe é da versão certa, mas o conteúdo dele foi mudado. Os plugins do FB27 conferem o arquivo inteiro e não ligam.");
                }
                return Textos.T("FIFA 14 compatível");
            }
        }

        public static string OQueFazer { get { return Textos.T("Use a sua cópia do FIFA 14 com a última atualização da EA e o fifa14.exe original dela. O FB27 não fornece nem troca esse arquivo."); } }

        static string Dia(DateTime d) { return d.ToString(Textos.Idioma == "en" ? "MMM d, yyyy" : "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture); }

        public override string ToString() { return "fifa14.exe " + Tipo + " " + Sha + (Tipo == TipoExe.OutraVersao ? " de " + Feito.ToString("yyyy-MM-dd") : "") + (Partes.Length > 0 ? " partes diferentes: " + string.Join(", ", Partes) : ""); }
    }
}
