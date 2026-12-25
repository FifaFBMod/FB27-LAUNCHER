// Junções NTFS por P/Invoke (sem mklink, sem cmd, sem PowerShell) e utilidades de disco.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using FB27Launcher;

namespace FB27Instalador
{
    static class Nativo
    {
        const uint GENERIC_READ = 0x80000000, GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_ALL = 7, OPEN_EXISTING = 3;
        const uint FILE_FLAG_BACKUP_SEMANTICS = 0x02000000, FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000;
        const uint FSCTL_SET_REPARSE_POINT = 0x000900A4, FSCTL_GET_REPARSE_POINT = 0x000900A8;
        const uint IO_REPARSE_TAG_MOUNT_POINT = 0xA0000003;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFileW(string nome, uint acesso, uint share, IntPtr sec, uint disp, uint flags, IntPtr modelo);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool DeviceIoControl(SafeFileHandle h, uint codigo, byte[] entrada, int tamEntrada, byte[] saida, int tamSaida, out int devolvidos, IntPtr ov);

        static SafeFileHandle AbrirPasta(string pasta, uint acesso)
        {
            var h = CreateFileW(pasta, acesso, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS | FILE_FLAG_OPEN_REPARSE_POINT, IntPtr.Zero);
            if (h.IsInvalid) throw Erros.Ligacao(pasta, Marshal.GetLastWin32Error());
            return h;
        }

        public static bool EhJuncao(string pasta)
        {
            if (!Directory.Exists(pasta)) return false;
            return (File.GetAttributes(pasta) & FileAttributes.ReparsePoint) != 0;
        }

        /// Cria `juncao` (pasta vazia nova) apontando para `alvo` (caminho completo).
        public static void CriarJuncao(string juncao, string alvo)
        {
            alvo = Path.GetFullPath(alvo).TrimEnd('\\');
            Directory.CreateDirectory(juncao);
            if (Directory.GetFileSystemEntries(juncao).Length > 0) throw new IOException(Textos.F("A pasta {0} tem arquivos e não pode virar ligação. Guarde esses arquivos em outro lugar e tente de novo.", juncao));
            byte[] sub = Encoding.Unicode.GetBytes(@"\??\" + alvo), imp = Encoding.Unicode.GetBytes(alvo);
            int dados = 8 + sub.Length + 2 + imp.Length + 2;
            var buf = new byte[8 + dados];
            BitConverter.GetBytes(IO_REPARSE_TAG_MOUNT_POINT).CopyTo(buf, 0);
            BitConverter.GetBytes((ushort)dados).CopyTo(buf, 4);
            BitConverter.GetBytes((ushort)0).CopyTo(buf, 8);                   // SubstituteNameOffset
            BitConverter.GetBytes((ushort)sub.Length).CopyTo(buf, 10);
            BitConverter.GetBytes((ushort)(sub.Length + 2)).CopyTo(buf, 12);   // PrintNameOffset
            BitConverter.GetBytes((ushort)imp.Length).CopyTo(buf, 14);
            sub.CopyTo(buf, 16);
            imp.CopyTo(buf, 16 + sub.Length + 2);
            try
            {
                using (var h = AbrirPasta(juncao, GENERIC_READ | GENERIC_WRITE))
                {
                    int n;
                    if (!DeviceIoControl(h, FSCTL_SET_REPARSE_POINT, buf, buf.Length, null, 0, out n, IntPtr.Zero))
                        throw Erros.Ligacao(juncao, Marshal.GetLastWin32Error());
                }
            }
            catch { try { Directory.Delete(juncao); } catch { } throw; }
        }

        /// Alvo de uma junção (caminho completo, sem \??\), ou null se não for junção.
        public static string AlvoJuncao(string pasta)
        {
            if (!EhJuncao(pasta)) return null;
            using (var h = AbrirPasta(pasta, 0))
            {
                var buf = new byte[16384]; int n;
                if (!DeviceIoControl(h, FSCTL_GET_REPARSE_POINT, null, 0, buf, buf.Length, out n, IntPtr.Zero)) return null;
                if (BitConverter.ToUInt32(buf, 0) != IO_REPARSE_TAG_MOUNT_POINT) return null;
                int off = BitConverter.ToUInt16(buf, 8), len = BitConverter.ToUInt16(buf, 10);
                string s = Encoding.Unicode.GetString(buf, 16 + off, len);
                if (s.StartsWith(@"\??\")) s = s.Substring(4);
                return s.TrimEnd('\\');
            }
        }

        /// Remove só a junção (RemoveDirectory): o conteúdo do alvo fica intacto.
        public static void RemoverJuncao(string pasta)
        {
            if (!EhJuncao(pasta)) throw new IOException(Textos.F("A pasta {0} não é uma ligação do FB27. Nada foi apagado.", pasta));
            Directory.Delete(pasta, false);
        }

        // ───────── número da pasta no disco (NTFS): continua o mesmo quando ela é renomeada ou movida no mesmo disco ─────────

        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct INFO { public uint atributos; public long criado, lido, gravado; public uint volume, tamAlto, tamBaixo, links, idAlto, idBaixo; }
        [StructLayout(LayoutKind.Sequential)] struct IDARQ { public int tam, tipo; public long id, resto; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetFileInformationByHandle(SafeFileHandle h, out INFO i);
        [DllImport("kernel32.dll", SetLastError = true)] static extern SafeFileHandle OpenFileById(SafeFileHandle dica, ref IDARQ id, uint acesso, uint share, IntPtr sec, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern int GetFinalPathNameByHandleW(SafeFileHandle h, StringBuilder s, int n, uint flags);

        static INFO Info(string pasta)
        {
            using (var h = CreateFileW(pasta, 0, FILE_SHARE_ALL, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero))
            { INFO i; if (h.IsInvalid || !GetFileInformationByHandle(h, out i)) throw new Win32Exception(Marshal.GetLastWin32Error()); return i; }
        }

        public static string IdDaPasta(string pasta) { var i = Info(pasta); return i.volume.ToString("X8") + "-" + (((ulong)i.idAlto << 32) | i.idBaixo).ToString("X16"); }

        /// Os dois caminhos chegam à mesma pasta (letra de disco trocada por SUBST, por exemplo).
        public static bool MesmaPasta(string a, string b) { try { return Directory.Exists(a) && Directory.Exists(b) && IdDaPasta(a) == IdDaPasta(b); } catch (Win32Exception) { return false; } }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(uint acesso, bool herdar, int pid);
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool QueryFullProcessImageNameW(IntPtr h, int flags, StringBuilder nome, ref int tamanho);

        /// Caminho completo do exe de um processo, ou null se não der para ler.
        public static string CaminhoDoProcesso(int pid)
        {
            IntPtr h = OpenProcess(0x1000 /*PROCESS_QUERY_LIMITED_INFORMATION*/, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024); int n = sb.Capacity;
                return QueryFullProcessImageNameW(h, 0, sb, ref n) ? sb.ToString(0, n) : null;
            }
            finally { CloseHandle(h); }
        }

        public static string NomeDoSistemaDeArquivos(string pasta)
        {
            try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pasta))).DriveFormat; }
            catch (ArgumentException) { return Textos.T("pasta de rede"); }
        }

        /// O arquivo que vai ser gravado. No build de teste, FB27_TESTE_CHEIO=<bytes> faz o disco "encher" depois dessa conta.
        public static Stream Gravar(string arq, bool continuar = false)
        {
            Stream s = new FileStream(arq, continuar ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
#if TESTE
            long n; if (long.TryParse(Environment.GetEnvironmentVariable("FB27_TESTE_CHEIO"), out n)) return new Cheio { s = s, cabe = n };
#endif
            return s;
        }
#if TESTE
        class Cheio : Stream
        {
            static long usado; public Stream s; public long cabe;
            public override void Write(byte[] b, int o, int n) { if ((usado += n) > cabe) throw new IOException("There is not enough space on the disk.", unchecked((int)0x80070070)); s.Write(b, o, n); }
            protected override void Dispose(bool d) { if (d) s.Dispose(); base.Dispose(d); }
            public override void Flush() { s.Flush(); } public override bool CanRead { get { return false; } } public override bool CanSeek { get { return s.CanSeek; } } public override bool CanWrite { get { return true; } }
            public override long Length { get { return s.Length; } } public override long Position { get { return s.Position; } set { s.Position = value; } }
            public override int Read(byte[] b, int o, int n) { throw new NotSupportedException(); } public override long Seek(long o, SeekOrigin q) { return s.Seek(o, q); } public override void SetLength(long v) { s.SetLength(v); }
        }
#endif

        const uint FSCTL_SET_SPARSE = 0x900C4;

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern uint GetCompressedFileSizeW([MarshalAs(UnmanagedType.LPWStr)] string nome, out uint alto);

        /// Marcador: arquivo esparso de `tamanho` zeros, sem ocupar clusters (o conteúdo vem de um .fbig).
        public static void CriarMarcador(string arq, long tamanho)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            using (var f = new FileStream(arq, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                int n;
                if (!DeviceIoControl(f.SafeFileHandle, FSCTL_SET_SPARSE, null, 0, null, 0, out n, IntPtr.Zero))
                    throw new IOException(Textos.F("O Windows não deixou criar {0}. Confira se o disco é NTFS e tente de novo.", arq));
                f.SetLength(tamanho);
            }
        }

        /// Ocupação real no disco (0 num marcador esparso).
        public static long Ocupacao(string arq)
        {
            uint alto; uint baixo = GetCompressedFileSizeW(arq, out alto);
            return ((long)alto << 32) | baixo;
        }

        public static long EspacoLivre(string pasta)
        {
            return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pasta))).AvailableFreeSpace;
        }
    }
}
