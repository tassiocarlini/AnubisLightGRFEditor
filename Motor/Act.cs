namespace EditorTamanho;

/// <summary>Marca nula mantém o marcador do item, crescendo junto com ele.</summary>
public sealed record Ajuste(int Porcento, int Altura, string? Marca = null, int MarcaPorcento = 100)
{
    public const int Minimo = 25, Maximo = 300, MarcaMinimo = 10;
    public const string SemMarca = "nenhum";
    public static readonly Ajuste Original = new(100, 0);
    public void Validar()
    {
        if (Porcento < Minimo || Porcento > Maximo) throw new ArgumentOutOfRangeException(nameof(Porcento), $"O tamanho deve ficar entre {Minimo}% e {Maximo}%.");
        if (MarcaPorcento < MarcaMinimo || MarcaPorcento > Maximo) throw new ArgumentOutOfRangeException(nameof(MarcaPorcento), $"O marcador deve ficar entre {MarcaMinimo}% e {Maximo}%.");
    }
}

public sealed class Camada
{
    public int X, Y, Imagem, Tipo, Giro;
    public bool Espelho;
    public byte R, G, Bl, A;
    public float EscalaX, EscalaY;
}

/// <summary>Um .act para mostrar na tela.</summary>
public sealed class ActLeitura
{
    public List<List<List<Camada>>> Acoes { get; } = new();
    public List<float> Velocidades { get; } = new();
    /// <summary>Ponto de encaixe de cada quadro: une corpo e cabeça dos personagens.</summary>
    public List<List<(int X, int Y)?>> Encaixes { get; } = new();

    public ActLeitura(byte[] d)
    {
        int fim = ActTamanho.Percorrer(d, (p, v) =>
        {
            var c = new Camada { X = B.I32(d, p), Y = B.I32(d, p + 4), Imagem = B.I32(d, p + 8), Espelho = B.I32(d, p + 12) != 0, R = d[p + 16], G = d[p + 17], Bl = d[p + 18], A = d[p + 19], EscalaX = B.F(d, p + 20) };
            int q = p + 24;
            if (v >= 204) { c.EscalaY = B.F(d, q); q += 4; } else c.EscalaY = c.EscalaX;
            c.Giro = B.I32(d, q); c.Tipo = B.I32(d, q + 4);
            Acoes[Acoes.Count - 1].Last().Add(c);
        }, () => { Acoes.Add(new()); Encaixes.Add(new()); }, () => Acoes[Acoes.Count - 1].Add(new()), (p, n) =>
        {
            int v = d[3] * 100 + d[2], q = p + n * ActTamanho.Passo(v) + 4;
            bool tem = v >= 203 && q + 16 <= d.Length && B.I32(d, q) > 0;
            Encaixes[Encaixes.Count - 1].Add(tem ? (B.I32(d, q + 8), B.I32(d, q + 12)) : null);
        });
        int versao = d[3] * 100 + d[2];
        if (versao >= 202 && fim + 4 <= d.Length)
        {
            long p = fim + 4 + (long)Math.Max(0, B.I32(d, fim)) * 40;
            for (int i = 0; i < Acoes.Count && p + 4 <= d.Length; i++, p += 4) Velocidades.Add(B.F(d, (int)p));
        }
    }
}

/// <summary>
/// Muda o tamanho direto nos bytes do .act. Tudo o que não é escala ou posição
/// (sons, velocidade, cores, versão, bytes desconhecidos) fica idêntico.
/// </summary>
public static class ActTamanho
{
    /// <param name="original">Sempre o .act original, para o arredondamento não acumular.</param>
    public static byte[] Aplicar(byte[] original, Ajuste ajuste)
    {
        ajuste.Validar();
        var saida = (byte[])original.Clone();
        Percorrer(original, (p, v) => Mudar(saida, p, v, ajuste));
        return saida;
    }

    internal static void Mudar(byte[] d, int p, int versao, Ajuste a)
    {
        double k = a.Porcento / 100.0;
        B.P32(d, p, B.Arred(B.I32(d, p) * k));
        B.P32(d, p + 4, B.Arred(B.I32(d, p + 4) * k) - a.Altura); // no .act, Y negativo é para cima
        B.PF(d, p + 20, (float)(B.F(d, p + 20) * k));
        if (versao >= 204) B.PF(d, p + 24, (float)(B.F(d, p + 24) * k));
    }

    /// <summary>Confere se o arquivo pode ser editado, sem mudar nada.</summary>
    public static int ContarCamadas(byte[] act)
    {
        int n = 0;
        Percorrer(act, (_, _) => n++);
        return n;
    }

    /// <summary>Visita cada camada (posição, versão) e devolve onde terminam as ações.</summary>
    internal static int Percorrer(byte[] d, Action<int, int> camada, Action? acao = null, Action? quadro = null, Action<int, int>? aoAbrirQuadro = null)
    {
        if (d.Length < 16 || d[0] != 'A' || d[1] != 'C') throw new GrfException("O arquivo não é um .act válido.");
        int v = d[3] * 100 + d[2];
        if (v < 200 || v > 205) throw new GrfException($"Arquivo .act versão {d[3]}.{d[2]} ainda não é aceito.");
        int passo = Passo(v), p = 16;
        try
        {
            for (int a = B.U16(d, 4); a > 0; a--)
            {
                acao?.Invoke();
                for (int q = Contagem(d, ref p); q > 0; q--)
                {
                    quadro?.Invoke();
                    p += 32;
                    int n = Contagem(d, ref p);
                    if (p + (long)n * passo > d.Length) throw new IndexOutOfRangeException();
                    aoAbrirQuadro?.Invoke(p, n);
                    for (; n > 0; n--, p += passo) camada(p, v);
                    p += 4;
                    if (v >= 203) { int ancoras = Contagem(d, ref p); p = checked(p + ancoras * 16); }
                }
            }
            if (p > d.Length) throw new IndexOutOfRangeException();
            return p;
        }
        catch (Exception x) when (x is IndexOutOfRangeException or OverflowException)
        {
            throw new GrfException("O arquivo .act está cortado ou corrompido.", x);
        }
    }

    internal static int Passo(int v) => v >= 205 ? 44 : v >= 204 ? 36 : 32;

    static int Contagem(byte[] d, ref int p)
    {
        int n = B.I32(d, p);
        p += 4;
        if (n < 0 || n > d.Length) throw new IndexOutOfRangeException();
        return n;
    }
}
