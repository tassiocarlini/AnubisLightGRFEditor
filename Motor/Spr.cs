namespace EditorTamanho;

/// <summary>Um .spr. As imagens só são abertas quando alguém pede.</summary>
public sealed class Spr
{
    public readonly struct Medida
    {
        public readonly int Largura, Altura, Topo, Base; // Topo e Base: linhas visíveis
        public Medida(int l, int a, int t, int b) { Largura = l; Altura = a; Topo = t; Base = b; }
        public bool Vazia => Base <= Topo;
    }

    readonly byte[] _d;
    readonly List<(int L, int A, int P, int N)> _idx = new(), _cor = new();
    readonly int _inicioCores, _fimCores;
    readonly Dictionary<int, Medida> _medidas = new();
    public int Versao { get; }
    public int Indexadas => _idx.Count;
    public int Coloridas => _cor.Count;

    public Spr(byte[] d)
    {
        _d = d;
        if (d.Length < 8 || d[0] != 'S' || d[1] != 'P') throw new GrfException("O arquivo não é um .spr válido.");
        Versao = d[3] * 100 + d[2];
        if (Versao is not (101 or 200 or 201)) throw new GrfException($"Arquivo .spr versão {d[3]}.{d[2]} ainda não é aceito.");
        try
        {
            int n8 = B.U16(d, 4), n32 = Versao >= 200 ? B.U16(d, 6) : 0, p = Versao >= 200 ? 8 : 6;
            for (; n8 > 0; n8--)
            {
                int l = B.U16(d, p), a = B.U16(d, p + 2), n = l * a; p += 4;
                if (Versao == 201) { n = B.U16(d, p); p += 2; }
                _idx.Add((l, a, p, n)); p = checked(p + n);
            }
            _inicioCores = p;
            for (; n32 > 0; n32--)
            {
                int l = B.U16(d, p), a = B.U16(d, p + 2), n = checked(l * a * 4); p += 4;
                _cor.Add((l, a, p, n)); p = checked(p + n);
            }
            _fimCores = p;
            if (p > d.Length || _idx.Count > 0 && p + 1024 > d.Length) throw new IndexOutOfRangeException();
        }
        catch (Exception x) when (x is IndexOutOfRangeException or OverflowException)
        {
            throw new GrfException("O arquivo .spr está cortado ou corrompido.", x);
        }
    }

    public bool Existe(int tipo, int i) => i >= 0 && i < (tipo == 0 ? _idx.Count : _cor.Count);
    public (int L, int A) Dimensao(int tipo, int i) { var o = tipo == 0 ? _idx[i] : _cor[i]; return (o.L, o.A); }
    public byte[] PixelsColoridos(int i) => B.Parte(_d, _cor[i].P, _cor[i].N);

    byte[] Indices(int i)
    {
        var (l, a, p, n) = _idx[i];
        if (Versao != 201) return B.Parte(_d, p, n);
        var o = new byte[l * a];
        for (int fim = p + n, q = 0; p < fim && q < o.Length;)
        {
            byte c = _d[p++];
            if (c != 0) o[q++] = c;
            else if (p < fim) q += _d[p++]; // zeros repetidos
        }
        return o;
    }

    /// <summary>Pixels em BGRA, de cima para baixo, prontos para um Bitmap.</summary>
    public byte[] Bgra(int tipo, int i)
    {
        var (l, a) = Dimensao(tipo, i);
        var s = new byte[l * a * 4];
        if (tipo == 0)
        {
            var o = Indices(i);
            int pal = _d.Length - 1024;
            for (int k = 0; k < o.Length; k++)
            {
                if (o[k] == 0) continue; // cor 0 é o fundo transparente
                int c = pal + o[k] * 4;
                s[k * 4] = _d[c + 2]; s[k * 4 + 1] = _d[c + 1]; s[k * 4 + 2] = _d[c]; s[k * 4 + 3] = 255;
            }
            return s;
        }
        CorParaBgra(_d, _cor[i].P, l, a, s);
        return s;
    }

    /// <summary>No .spr as imagens coloridas vêm em ABGR, de baixo para cima.</summary>
    public static void CorParaBgra(byte[] d, int p, int l, int a, byte[] s)
    {
        for (int y = 0; y < a; y++)
            for (int x = 0, de = p + (a - 1 - y) * l * 4, para = y * l * 4; x < l; x++, de += 4, para += 4)
            { s[para + 3] = d[de]; s[para] = d[de + 1]; s[para + 1] = d[de + 2]; s[para + 2] = d[de + 3]; }
    }

    public Medida Medir(int tipo, int i)
    {
        int chave = i * 2 + (tipo == 0 ? 0 : 1);
        if (_medidas.TryGetValue(chave, out var m)) return m;
        var (l, a) = Dimensao(tipo, i);
        if (tipo != 0) return _medidas[chave] = MedirCor(_d, _cor[i].P, l, a);
        var o = Indices(i);
        int topo = a, fim = 0;
        for (int k = 0; k < o.Length; k++) if (o[k] != 0) { topo = Math.Min(topo, k / l); fim = k / l + 1; }
        return _medidas[chave] = new(l, a, topo, fim);
    }

    public static Medida MedirCor(byte[] d, int p, int l, int a)
    {
        int topo = a, fim = 0;
        for (int y = 0; y < a; y++)
            for (int x = 0, q = p + y * l * 4; x < l; x++, q += 4)
                if (d[q] > 32) { int linha = a - 1 - y; topo = Math.Min(topo, linha); fim = Math.Max(fim, linha + 1); break; }
        return new(l, a, topo, fim);
    }

    /// <summary>Refaz o arquivo com as imagens coloridas que ficam, mais uma nova no fim.</summary>
    public byte[] Trocar(List<int> ficam, Marcador? nova)
    {
        int total = ficam.Count + (nova == null ? 0 : 1);
        if (total > ushort.MaxValue) throw new GrfException("O .spr tem imagens demais.");
        using var m = new MemoryStream(_d.Length + (nova?.Pixels.Length ?? 0) + 4);
        m.Write(_d, 0, 6);
        m.Write(BitConverter.GetBytes((ushort)total), 0, 2);
        m.Write(_d, 8, _inicioCores - 8);
        foreach (int i in ficam) m.Write(_d, _cor[i].P - 4, _cor[i].N + 4);
        if (nova != null)
        {
            m.Write(BitConverter.GetBytes((ushort)nova.Largura), 0, 2);
            m.Write(BitConverter.GetBytes((ushort)nova.Altura), 0, 2);
            m.Write(nova.Pixels, 0, nova.Pixels.Length);
        }
        m.Write(_d, _fimCores, _d.Length - _fimCores);
        return m.ToArray();
    }
}
