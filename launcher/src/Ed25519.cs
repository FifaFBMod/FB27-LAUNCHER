// Verificação Ed25519 (RFC 8032, seção 6), só verificar. Sem dependências: o .NET Framework 4.8 não tem Ed25519.
// Lenta (BigInteger), mas o launcher verifica só o manifesto, uma vez.
using System;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;

namespace FB27Launcher
{
    static class Ed25519
    {
        static readonly BigInteger P = BigInteger.Pow(2, 255) - 19;
        static readonly BigInteger L = BigInteger.Pow(2, 252) + BigInteger.Parse("27742317777372353535851937790883648493");
        static readonly BigInteger D = Mod(-121665 * Inv(121666));
        static readonly BigInteger I = BigInteger.ModPow(2, (P - 1) / 4, P);
        static readonly BigInteger[] G;

        static Ed25519()
        {
            BigInteger gy = Mod(4 * Inv(5));
            BigInteger gx = RecuperarX(gy, 0).Value;
            G = new[] { gx, gy, BigInteger.One, Mod(gx * gy) };
        }

        static BigInteger Mod(BigInteger a) { a %= P; return a.Sign < 0 ? a + P : a; }
        static BigInteger Inv(BigInteger x) { return BigInteger.ModPow(Mod(x), P - 2, P); }
        static BigInteger DeBytes(byte[] b) { return new BigInteger(b.Concat(new byte[] { 0 }).ToArray()); } // little-endian, sem sinal

        static BigInteger[] Somar(BigInteger[] p, BigInteger[] q)
        {
            BigInteger a = Mod((p[1] - p[0]) * (q[1] - q[0]));
            BigInteger b = Mod((p[1] + p[0]) * (q[1] + q[0]));
            BigInteger c = Mod(p[3] * 2 * D * q[3]);
            BigInteger d = Mod(p[2] * 2 * q[2]);
            BigInteger e = b - a, f = d - c, g = d + c, h = b + a;
            return new[] { Mod(e * f), Mod(g * h), Mod(f * g), Mod(e * h) };
        }

        static BigInteger[] Multiplicar(BigInteger s, BigInteger[] p)
        {
            var q = new[] { BigInteger.Zero, BigInteger.One, BigInteger.One, BigInteger.Zero };
            while (s > 0)
            {
                if (!s.IsEven) q = Somar(q, p);
                p = Somar(p, p);
                s >>= 1;
            }
            return q;
        }

        static bool Iguais(BigInteger[] p, BigInteger[] q)
        {
            return Mod(p[0] * q[2] - q[0] * p[2]).IsZero && Mod(p[1] * q[2] - q[1] * p[2]).IsZero;
        }

        static BigInteger? RecuperarX(BigInteger y, int sinal)
        {
            if (y >= P) return null;
            BigInteger x2 = Mod((y * y - 1) * Inv(D * y * y + 1));
            if (x2.IsZero) { if (sinal != 0) return null; return BigInteger.Zero; }
            BigInteger x = BigInteger.ModPow(x2, (P + 3) / 8, P);
            if (!Mod(x * x - x2).IsZero) x = Mod(x * I);
            if (!Mod(x * x - x2).IsZero) return null;
            if ((int)(x & 1) != sinal) x = P - x;
            return x;
        }

        static BigInteger[] Descomprimir(byte[] s)
        {
            if (s.Length != 32) return null;
            BigInteger y = DeBytes(s);
            int sinal = (int)(y >> 255);
            y &= (BigInteger.One << 255) - 1;
            BigInteger? x = RecuperarX(y, sinal);
            if (x == null) return null;
            return new[] { x.Value, y, BigInteger.One, Mod(x.Value * y) };
        }

        public static bool Verificar(byte[] publica, byte[] mensagem, byte[] assinatura)
        {
            if (publica == null || publica.Length != 32 || assinatura == null || assinatura.Length != 64) return false;
            var a = Descomprimir(publica);
            if (a == null) return false;
            byte[] rs = assinatura.Take(32).ToArray();
            var r = Descomprimir(rs);
            if (r == null) return false;
            BigInteger s = DeBytes(assinatura.Skip(32).ToArray());
            if (s >= L) return false;
            byte[] hash;
            using (var sha = SHA512.Create()) hash = sha.ComputeHash(rs.Concat(publica).Concat(mensagem).ToArray());
            BigInteger h = DeBytes(hash) % L;
            return Iguais(Multiplicar(s, G), Somar(r, Multiplicar(h, a)));
        }

        // Chave pública em PEM (SubjectPublicKeyInfo de Ed25519): os 32 bytes finais do DER.
        public static byte[] PublicaDePem(string pem)
        {
            string b64 = string.Concat(pem.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("-----")));
            byte[] der = Convert.FromBase64String(b64);
            if (der.Length != 44) throw new FormatException("chave pública Ed25519 inesperada");
            return der.Skip(12).ToArray();
        }
    }
}
