using System.Text;

namespace EditorTamanho;

public sealed class LuaTabela
{
    public readonly Dictionary<object, object?> Itens = new();
    public object? this[object k] { get => Itens.TryGetValue(k, out var v) ? v : null; set => Itens[k] = value; }
    public object? this[int k] => this[(double)k];
    public string Texto(object k) => this[k] as string ?? "";
}

/// <summary>
/// Lê tabelas de um .lub (Lua 5.1 compilado). Só monta dados: não chama funções,
/// não acessa arquivos e para na primeira instrução que não seja de tabela.
/// </summary>
public sealed class LuaLeitor
{
    public Dictionary<string, object?> Globais { get; } = new();
    byte[] _d = new byte[0];
    int _p, _tam;

    static readonly Encoding Utf8 = new UTF8Encoding(false, true), Coreano = Encoding.GetEncoding(949), Ocidental = Encoding.GetEncoding(1252);
    public static bool Compilado(byte[] d) => d.Length > 12 && d[0] == 0x1b && d[1] == 'L' && d[2] == 'u' && d[3] == 'a';
    public static string Decodificar(byte[] d, int i, int n) { try { return Utf8.GetString(d, i, n); } catch (DecoderFallbackException) { return Antigo(d, i, n); } }

    // Sem UTF-8: texto quase todo em letras comuns é português ou inglês; o resto é coreano.
    static string Antigo(byte[] d, int i, int n)
    {
        int altos = 0;
        for (int k = i; k < i + n; k++) if (d[k] >= 128) altos++;
        return (altos * 10 < n * 4 ? Ocidental : Coreano).GetString(d, i, n);
    }

    public void Executar(byte[] d)
    {
        if (!Compilado(d) || d[4] != 0x51 || d[6] != 1 || d[7] != 4 || d[9] != 4 || d[10] != 8 || d[8] is not (4 or 8)) throw new GrfException("Arquivo .lub de um tipo que o editor não lê.");
        _d = d; _p = 12; _tam = d[8];
        try { Rodar(Funcao(0)); }
        catch (Exception x) when (x is IndexOutOfRangeException or ArgumentException or OverflowException) { throw new GrfException("O arquivo .lub está cortado ou corrompido.", x); }
    }

    int Int() { int v = B.I32(_d, _p); _p += 4; if (v < 0 || v > _d.Length) throw new IndexOutOfRangeException(); return v; }
    string? Str()
    {
        long n = _tam == 8 ? B.I64(_d, _p) : B.U32(_d, _p); _p += _tam;
        if (n == 0) return null;
        if (n < 0 || _p + n > _d.Length) throw new IndexOutOfRangeException();
        var s = Decodificar(_d, _p, (int)n - 1); _p += (int)n;
        return s;
    }

    sealed class Fn { public uint[] Codigo = new uint[0]; public object?[] K = new object?[0]; public int[] Ups = new int[0]; public int Pilha, NUps; }

    Fn Funcao(int fundo)
    {
        if (fundo > 60) throw new IndexOutOfRangeException();
        Str(); _p += 8; int ups = _d[_p]; _p += 3;
        var f = new Fn { Pilha = _d[_p++] };
        f.Codigo = new uint[Int()];
        for (int i = 0; i < f.Codigo.Length; i++, _p += 4) f.Codigo[i] = B.U32(_d, _p);
        f.K = new object?[Int()];
        for (int i = 0; i < f.K.Length; i++)
            switch (_d[_p++])
            {
                case 0: break;
                case 1: f.K[i] = _d[_p++] != 0; break;
                case 3: f.K[i] = BitConverter.ToDouble(_d, _p); _p += 8; break;
                case 4: f.K[i] = Str() ?? ""; break;
                default: throw new IndexOutOfRangeException();
            }
        f.Ups = new int[Int()];
        for (int i = 0; i < f.Ups.Length; i++) { f.Ups[i] = Funcao(fundo + 1).NUps; }
        int linhas = Int();
        _p += linhas * 4;
        for (int n = Int(); n > 0; n--) { Str(); _p += 8; }
        for (int n = Int(); n > 0; n--) Str();
        f.NUps = ups;
        return f;
    }

    void Rodar(Fn f)
    {
        var r = new object?[Math.Max(256, f.Pilha + 60)];
        for (int pc = 0; pc < f.Codigo.Length; pc++)
        {
            uint i = f.Codigo[pc];
            int op = (int)(i & 63), a = (int)(i >> 6 & 255), c = (int)(i >> 14 & 511), b = (int)(i >> 23), bx = (int)(i >> 14);
            object? RK(int x) => x >= 256 ? f.K[x - 256] : r[x];
            switch (op)
            {
                case 0: r[a] = r[b]; break;
                case 1: r[a] = f.K[bx]; break;
                case 2: r[a] = b != 0; if (c != 0) pc++; break;
                case 3: for (int j = a; j <= b; j++) r[j] = null; break;
                case 5: r[a] = Globais.TryGetValue((string)f.K[bx]!, out var g) ? g : null; break;
                case 6: r[a] = r[b] is LuaTabela t && RK(c) is { } k ? t[k] : null; break;
                case 7: Globais[(string)f.K[bx]!] = r[a]; break;
                case 9: if (r[a] is LuaTabela u && RK(b) is { } ch) u[ch] = RK(c); break;
                case 10: r[a] = new LuaTabela(); break;
                case 18: r[a] = r[b] is double n ? -n : null; break;
                case 34:
                    if (c == 0) c = (int)f.Codigo[++pc];
                    if (r[a] is not LuaTabela l) return;
                    for (int j = 1; j <= b; j++) l[(double)((c - 1) * 50 + j)] = r[a + j];
                    break;
                case 36: r[a] = null; pc += f.Ups[bx]; break; // função: ignorada
                default: return;
            }
        }
    }
}
