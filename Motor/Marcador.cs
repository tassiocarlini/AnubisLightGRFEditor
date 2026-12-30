namespace EditorTamanho;

/// <summary>Imagem que fica por cima de um item no chão: balão, seta, feixe.</summary>
public sealed record Marcador(string Id, int Largura, int Altura, byte[] Pixels, int X, uint Cor, float EscalaX, float EscalaY)
{
    /// <summary>Quantos itens da GRF usam este marcador, e um exemplo.</summary>
    public int Usos { get; init; }
    public string Exemplo { get; init; } = "";
    Spr.Medida? _medida;
    public Spr.Medida Medida => _medida ??= Spr.MedirCor(Pixels, 0, Largura, Altura);
    /// <summary>Altura visível no jogo, em pixels, com 100%.</summary>
    public int AlturaNoJogo => B.Arred((Medida.Base - Medida.Topo) * Math.Abs(EscalaY));

    internal static string IdDe(byte[] pixels, int largura) => B.Hash(BitConverter.GetBytes(largura), pixels).Substring(0, 12);

    internal byte[] ParaBytes()
    {
        using var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write(1); w.Write(Largura); w.Write(Altura); w.Write(X); w.Write(Cor); w.Write(EscalaX); w.Write(EscalaY); w.Write(B.Comprimir(Pixels));
        w.Flush();
        return m.ToArray();
    }

    internal static Marcador DeBytes(byte[] d)
    {
        if (d.Length < 34 || B.I32(d, 0) != 1) throw new GrfException("Marcador de versão desconhecida.");
        int l = B.I32(d, 4), a = B.I32(d, 8);
        if (l < 1 || l > 65535 || a < 1 || a > 65535) throw new GrfException("Marcador inválido.");
        var p = B.Descomprimir(B.Parte(d, 28, d.Length - 28), (long)l * a * 4, "o marcador");
        return new Marcador(IdDe(p, l), l, a, p, B.I32(d, 12), B.U32(d, 16), B.F(d, 20), B.F(d, 24));
    }
}

public static class ActMarcador
{
    const int Folga = 4; // pixels entre o item e a ponta do marcador

    /// <summary>Troca, põe ou tira o marcador. <paramref name="marca"/> nulo tira.</summary>
    public static (byte[] Act, byte[] Spr) Aplicar(byte[] act, Spr s, Ajuste ajuste, Marcador? marca, Func<string, bool> ehMarcador)
    {
        ajuste.Validar();
        Conferir(act, s);
        int v = act[3] * 100 + act[2], passo = ActTamanho.Passo(v);

        var antigos = new bool[s.Coloridas];
        for (int i = 0; i < antigos.Length; i++) antigos[i] = ehMarcador(Marcador.IdDe(s.PixelsColoridos(i), s.Dimensao(1, i).L));
        // Um item feito só da imagem não perde a própria imagem.
        bool outra = false;
        ActTamanho.Percorrer(act, (p, _) => { int i = B.I32(act, p + 8), t = B.I32(act, p + 32); if (i >= 0 && (t == 0 || i >= antigos.Length || !antigos[i])) outra = true; });
        if (!outra) antigos = new bool[antigos.Length];
        var ficam = new List<int>();
        var mapa = new int[antigos.Length];
        for (int i = 0; i < antigos.Length; i++) { mapa[i] = antigos[i] ? -1 : ficam.Count; if (!antigos[i]) ficam.Add(i); }

        // Primeiro o item, já no tamanho pedido; depois o marcador acima do topo dele.
        double topo = double.MaxValue;
        var quadros = new List<(int Inicio, int N, List<byte[]> Camadas)>();
        ActTamanho.Percorrer(act, (_, _) => { }, aoAbrirQuadro: (inicio, n) =>
        {
            var camadas = new List<byte[]>();
            for (int i = 0; i < n; i++)
            {
                var c = B.Parte(act, inicio + i * passo, passo);
                int img = B.I32(c, 8), tipo = B.I32(c, 32);
                bool cor = tipo == 1 && img >= 0 && img < mapa.Length;
                if (cor && mapa[img] < 0) continue;
                ActTamanho.Mudar(c, 0, v, ajuste);
                if ((cor || tipo == 0) && s.Existe(tipo, img) && s.Medir(tipo, img) is { Vazia: false } m)
                    topo = Math.Min(topo, B.I32(c, 4) + (m.Topo - m.Altura / 2.0) * Math.Abs(B.F(c, 24)));
                if (cor) B.P32(c, 8, mapa[img]);
                camadas.Add(c);
            }
            quadros.Add((inicio, n, camadas));
        });

        byte[]? nova = null;
        if (marca != null)
        {
            if (topo == double.MaxValue) topo = 0;
            double k = ajuste.MarcaPorcento / 100.0;
            var m = marca.Medida;
            nova = new byte[passo];
            B.P32(nova, 0, B.Arred(marca.X * k));
            B.P32(nova, 4, B.Arred(topo - Folga - (m.Base - m.Altura / 2.0) * marca.EscalaY * k));
            B.P32(nova, 8, ficam.Count);
            B.P32(nova, 16, (int)marca.Cor);
            B.PF(nova, 20, (float)(marca.EscalaX * k)); B.PF(nova, 24, (float)(marca.EscalaY * k));
            B.P32(nova, 32, 1);
            if (passo == 44) { B.P32(nova, 36, marca.Largura); B.P32(nova, 40, marca.Altura); }
        }

        using var saida = new MemoryStream();
        int copiado = 0;
        foreach (var (inicio, n, camadas) in quadros)
        {
            saida.Write(act, copiado, inicio - 4 - copiado);
            saida.Write(BitConverter.GetBytes(camadas.Count + (nova == null ? 0 : 1)), 0, 4);
            foreach (var c in camadas) saida.Write(c, 0, passo);
            if (nova != null) saida.Write(nova, 0, passo);
            copiado = inicio + n * passo;
        }
        saida.Write(act, copiado, act.Length - copiado);
        return (saida.ToArray(), s.Trocar(ficam, marca));
    }

    internal static void Conferir(byte[] act, Spr s)
    {
        ActTamanho.ContarCamadas(act);
        if (act[3] * 100 + act[2] < 204) throw new GrfException($"Arquivo .act versão {act[3]}.{act[2]} não aceita marcador.");
        if (s.Versao < 200) throw new GrfException("Este .spr é antigo e não aceita marcador.");
    }

    /// <summary>Acha marcadores: imagem colorida desenhada junto de um item indexado.</summary>
    internal static List<Marcador> Procurar(byte[] act, byte[] spr) => Procurar(act, new Spr(spr));

    internal static List<Marcador> Procurar(byte[] act, Spr s)
    {
        var lista = new List<Marcador>();
        if (act.Length < 16 || act[3] * 100 + act[2] < 204 || s.Indexadas == 0 || s.Coloridas == 0) return lista;
        var achados = new Dictionary<int, int>();
        // O marcador pode vir antes ou depois do item na ordem de desenho.
        ActTamanho.Percorrer(act, (_, _) => { }, aoAbrirQuadro: (inicio, n) =>
        {
            int passo = ActTamanho.Passo(act[3] * 100 + act[2]);
            var camadas = Enumerable.Range(0, n).Select(i => inicio + i * passo).Where(p => B.I32(act, p + 8) >= 0).ToList();
            if (!camadas.Any(p => B.I32(act, p + 32) == 0)) return;
            foreach (int p in camadas) if (B.I32(act, p + 32) == 1 && s.Existe(1, B.I32(act, p + 8)) && !achados.ContainsKey(B.I32(act, p + 8))) achados[B.I32(act, p + 8)] = p;
        });
        foreach (var par in achados)
        {
            var px = s.PixelsColoridos(par.Key);
            var (l, a) = s.Dimensao(1, par.Key);
            int p = par.Value;
            lista.Add(new Marcador(Marcador.IdDe(px, l), l, a, px, B.I32(act, p), B.U32(act, p + 16), B.F(act, p + 20), B.F(act, p + 24)));
        }
        return lista;
    }
}
