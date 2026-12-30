global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
using System.IO.Compression;
using System.Security.Cryptography;

// Tipos que o compilador atual usa e o .NET Framework 4.8 não tem.
namespace System.Runtime.CompilerServices { static class IsExternalInit { } }

namespace EditorTamanho
{
    static class B
    {
        public static int U16(byte[] d, int i) => d[i] | d[i + 1] << 8;
        public static int I32(byte[] d, int i) => d[i] | d[i + 1] << 8 | d[i + 2] << 16 | d[i + 3] << 24;
        public static long I64(byte[] d, int i) => BitConverter.ToInt64(d, i);
        public static uint U32(byte[] d, int i) => (uint)I32(d, i);
        public static float F(byte[] d, int i) => BitConverter.ToSingle(d, i);
        public static void P32(byte[] d, int i, int v) { d[i] = (byte)v; d[i + 1] = (byte)(v >> 8); d[i + 2] = (byte)(v >> 16); d[i + 3] = (byte)(v >> 24); }
        public static void PF(byte[] d, int i, float v) => Buffer.BlockCopy(BitConverter.GetBytes(v), 0, d, i, 4);
        public static byte[] Parte(byte[] d, int i, int n)
        {
            if (i < 0 || n < 0 || (long)i + n > d.Length) throw new IndexOutOfRangeException();
            var r = new byte[n];
            Buffer.BlockCopy(d, i, r, 0, n);
            return r;
        }
        public static int Arred(double x) => (int)Math.Round(x, MidpointRounding.AwayFromZero);
        public static int Entre(int v, int min, int max) => Math.Max(min, Math.Min(max, v));

        public static string Hash(params byte[][] partes)
        {
            using var h = SHA256.Create();
            foreach (var p in partes) h.TransformBlock(p, 0, p.Length, null, 0);
            h.TransformFinalBlock(new byte[0], 0, 0);
            return BitConverter.ToString(h.Hash).Replace("-", "");
        }

        public static void LerTudo(Stream s, byte[] d)
        {
            for (int i = 0; i < d.Length;)
            {
                int n = s.Read(d, i, d.Length - i);
                if (n <= 0) throw new EndOfStreamException();
                i += n;
            }
        }

        // zlib = 2 bytes de cabeçalho + deflate + soma de verificação
        public static byte[] Comprimir(byte[] d)
        {
            using var m = new MemoryStream();
            m.WriteByte(0x78); m.WriteByte(0x9C);
            using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) z.Write(d, 0, d.Length);
            uint soma = Adler(d);
            m.Write(new[] { (byte)(soma >> 24), (byte)(soma >> 16), (byte)(soma >> 8), (byte)soma }, 0, 4);
            return m.ToArray();
        }

        public static byte[] Descomprimir(byte[] z, long tamanho, string nome)
        {
            try
            {
                if (z.Length < 6 || (z[0] & 15) != 8 || (z[0] * 256 + z[1]) % 31 != 0 || tamanho > int.MaxValue) throw new InvalidDataException();
                var d = new byte[tamanho];
                using (var s = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress)) LerTudo(s, d);
                int f = z.Length - 4;
                if (Adler(d) != (uint)(z[f] << 24 | z[f + 1] << 16 | z[f + 2] << 8 | z[f + 3])) throw new InvalidDataException();
                return d;
            }
            catch (Exception x) when (x is InvalidDataException or IOException)
            {
                throw new GrfException($"Não foi possível descomprimir {nome}. O arquivo pode estar protegido ou corrompido.", x);
            }
        }

        /// <summary>Descomprime só o começo; nulo se não der.</summary>
        public static byte[]? Comeco(byte[] z, int n)
        {
            if (z.Length < 6 || (z[0] & 15) != 8) return null;
            try
            {
                var d = new byte[n];
                using var s = new DeflateStream(new MemoryStream(z, 2, z.Length - 2), CompressionMode.Decompress);
                LerTudo(s, d);
                return d;
            }
            catch (Exception x) when (x is InvalidDataException or IOException) { return null; }
        }

        static uint Adler(byte[] d)
        {
            uint a = 1, b = 0;
            for (int i = 0; i < d.Length;)
            {
                for (int fim = Math.Min(i + 3800, d.Length); i < fim; i++) { a += d[i]; b += a; }
                a %= 65521; b %= 65521;
            }
            return b << 16 | a;
        }

        public static void GravarSeguro(string caminho, byte[] dados)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
            string tmp = caminho + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { f.Write(dados, 0, dados.Length); f.Flush(true); }
            if (File.Exists(caminho)) File.Replace(tmp, caminho, null); else File.Move(tmp, caminho);
        }
    }

    static class Extensoes
    {
        public static V? Pegar<K, V>(this Dictionary<K, V> d, K k) where V : class => d.TryGetValue(k, out var v) ? v : null;
    }
}
