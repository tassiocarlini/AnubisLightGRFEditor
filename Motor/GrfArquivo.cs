using System.Text;

namespace EditorTamanho;

public sealed class GrfException : Exception
{
    public GrfException(string mensagem, Exception? causa = null) : base(mensagem, causa) { }
}

public sealed class GrfEntrada
{
    internal byte[] NomeBruto = new byte[0];
    public string Caminho { get; internal set; } = "";
    public uint Comprimido { get; internal set; }
    public uint Alinhado { get; internal set; }
    public uint Tamanho { get; internal set; }
    public byte Tipo { get; internal set; }
    public long Posicao { get; internal set; }
    // 1: arquivo comum; 0x80: arquivo cifrado pela Gravity; 2 e 4: cifras antigas
    public bool Arquivo => (Tipo & 0x81) != 0;
    public bool Protegido => (Tipo & 0x86) != 0;
    internal GrfEntrada Copia() => (GrfEntrada)MemberwiseClone();
}

/// <summary>Conteúdo novo já comprimido, para não manter dezenas de imagens grandes na memória.</summary>
public sealed class Pronto
{
    internal readonly byte[] Z;
    internal readonly int Tamanho;
    public Pronto(byte[] dados) { Z = B.Comprimir(dados); Tamanho = dados.Length; }
}

/// <summary>
/// Lê e grava GRF 0x200 (até 4 GB) e 0x300 (posições de 64 bits). A gravação nunca toca em bytes que o índice atual usa:
/// os dados e o índice novos vão para espaço livre, e só então o cabeçalho
/// (4 ou 8 bytes) passa a apontar para o índice novo. Se algo falhar antes disso,
/// a GRF continua valendo como estava.
/// </summary>
public sealed class GrfArquivo
{
    const int Cabecalho = 46, PosicaoDoIndice = 30;
    static readonly Encoding Coreano = Encoding.GetEncoding(949);

    readonly object _trava = new();
    readonly List<GrfEntrada> _entradas = new();
    readonly Dictionary<string, GrfEntrada> _porCaminho = new(StringComparer.OrdinalIgnoreCase);
    long _indiceInicio, _indiceFim, _tamanho;
    bool _v3, _cabecalho64;
    byte[] _chaves = new byte[0]; // bloco opcional do 0x300, regravado sem mudança
    DateTime _modificado;

    public string Caminho { get; }

    /// <summary>Usado pelos testes para interromper a gravação em cada etapa.</summary>
    public Action<string>? AoGravar { get; set; }

    GrfArquivo(string caminho) => Caminho = Path.GetFullPath(caminho);

    public static GrfArquivo Abrir(string caminho)
    {
        var grf = new GrfArquivo(caminho);
        grf.Carregar();
        return grf;
    }

    public List<GrfEntrada> Entradas { get { lock (_trava) return _entradas.ToList(); } }
    public GrfEntrada? Buscar(string caminho) { lock (_trava) return _porCaminho.Pegar(caminho); }

    void Carregar()
    {
        using var f = new FileStream(Caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (f.Length < Cabecalho + 8) throw new GrfException("O arquivo é pequeno demais para ser uma GRF.");
        var h = new byte[Cabecalho];
        B.LerTudo(f, h);
        // "Master of Magic" é a assinatura clássica; as GRF 0x300 oficiais usam "Event Horizon".
        string assinatura = new string(Encoding.ASCII.GetString(h, 0, 16).TakeWhile(c => c != 0).Select(c => c is >= ' ' and < (char)127 ? c : '?').ToArray());
        if (assinatura is not ("Master of Magic" or "Event Horizon")) throw new GrfException($"O arquivo não começa como uma GRF conhecida. Início encontrado: \"{assinatura}\", versão 0x{B.U32(h, 42):X}.");
        uint versao = B.U32(h, 42);
        if (versao is not (0x200 or 0x300)) throw new GrfException($"Esta GRF é da versão 0x{versao:X}. O editor abre as versões 0x200 e 0x300.");
        _v3 = versao == 0x300;
        // Há GRF 0x300 com o cabeçalho antigo, de 32 bits.
        _cabecalho64 = _v3 && h[35] == 0 && h[36] == 0 && h[37] == 0;
        int tamanhos = _v3 ? 12 : 8;

        _indiceInicio = Cabecalho + (_cabecalho64 ? B.I64(h, PosicaoDoIndice) : B.U32(h, PosicaoDoIndice));
        if (_indiceInicio < Cabecalho || _indiceInicio + tamanhos > f.Length) throw new GrfException("O índice aponta para fora da GRF.");
        f.Position = _indiceInicio;
        var t = new byte[tamanhos];
        B.LerTudo(f, t);
        uint chaves = _v3 ? B.U32(t, 0) : 0, comprimido = B.U32(t, tamanhos - 8), real = B.U32(t, tamanhos - 4);
        _indiceFim = _indiceInicio + tamanhos + comprimido + chaves;
        if (_indiceFim > f.Length) throw new GrfException("O índice da GRF está cortado.");
        var bruto = new byte[comprimido];
        B.LerTudo(f, bruto);
        _chaves = new byte[chaves];
        B.LerTudo(f, _chaves);
        LerIndice(B.Descomprimir(bruto, real, "o índice"), f.Length);

        long esperado = _cabecalho64 ? B.U32(h, 38) : (long)B.U32(h, 38) - B.U32(h, 34) - 7;
        if (esperado != _entradas.Count) throw new GrfException($"O cabeçalho indica {esperado} arquivos, mas o índice tem {_entradas.Count}.");
        _tamanho = f.Length;
        _modificado = File.GetLastWriteTimeUtc(Caminho);
    }

    void LerIndice(byte[] d, long tamanhoDoArquivo)
    {
        _entradas.Clear();
        _porCaminho.Clear();
        int resto = _v3 ? 22 : 18;
        for (int i = 0; i < d.Length;)
        {
            int fim = Array.IndexOf(d, (byte)0, i);
            if (fim < 0 || fim + resto > d.Length) throw new GrfException("O índice da GRF está corrompido.");
            var nome = B.Parte(d, i, fim - i);
            var e = new GrfEntrada
            {
                NomeBruto = nome, Caminho = Coreano.GetString(nome),
                Comprimido = B.U32(d, fim + 1), Alinhado = B.U32(d, fim + 5), Tamanho = B.U32(d, fim + 9), Tipo = d[fim + 13], Posicao = _v3 ? B.I64(d, fim + 14) : B.U32(d, fim + 14)
            };
            if (e.Arquivo && (e.Posicao < 0 || e.Posicao > tamanhoDoArquivo || Fim(e) > tamanhoDoArquivo)) throw new GrfException($"O arquivo {e.Caminho} aponta para fora da GRF.");
            _entradas.Add(e);
            // Nome repetido: vale o primeiro.
            if (e.Arquivo && !_porCaminho.ContainsKey(e.Caminho)) _porCaminho[e.Caminho] = e;
            i = fim + resto;
        }
    }

    static long Fim(GrfEntrada e) => Cabecalho + e.Posicao + Math.Max(e.Alinhado, e.Comprimido);

    public byte[] Ler(string caminho)
    {
        lock (_trava)
        {
            var e = _porCaminho.Pegar(caminho) ?? throw new GrfException($"{caminho} não existe na GRF.");
            if (e.Protegido) throw new GrfException($"{caminho} está protegido e não pode ser editado.");
            using var f = new FileStream(Caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            f.Position = Cabecalho + e.Posicao;
            var bruto = new byte[e.Comprimido];
            B.LerTudo(f, bruto);
            return B.Descomprimir(bruto, e.Tamanho, caminho);
        }
    }

    FileStream? _lote;

    /// <summary>
    /// Para ler milhares de arquivos: mantém a GRF aberta entre as leituras, porque abrir
    /// um arquivo de 4 GB a cada vez é lento no Windows. Termine com <see cref="FecharLote"/>.
    /// </summary>
    /// <param name="inicio">Só os primeiros bytes, sem descomprimir o resto; 0 lê tudo.</param>
    public byte[]? LerEmLote(string caminho, int inicio = 0)
    {
        lock (_trava)
        {
            var e = _porCaminho.Pegar(caminho);
            if (e == null || e.Protegido || e.Tamanho < inicio) return null;
            _lote ??= new FileStream(Caminho, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096);
            _lote.Position = Cabecalho + e.Posicao;
            var bruto = new byte[inicio > 0 ? Math.Min(e.Comprimido, inicio * 4 + 512) : e.Comprimido];
            B.LerTudo(_lote, bruto);
            return inicio > 0 ? B.Comeco(bruto, inicio) : B.Descomprimir(bruto, e.Tamanho, caminho);
        }
    }

    public void FecharLote() { lock (_trava) { _lote?.Dispose(); _lote = null; } }

    /// <summary>Troca o conteúdo de arquivos que já existem, na própria GRF.</summary>
    public void Salvar(IDictionary<string, Pronto> mudancas)
    {
        if (mudancas.Count == 0) return;
        lock (_trava) { FecharLote(); SalvarTravado(mudancas); Carregar(); }
    }

    void SalvarTravado(IDictionary<string, Pronto> mudancas)
    {
        var novas = _entradas.Select(e => e.Copia()).ToList();
        var porNome = new Dictionary<string, GrfEntrada>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in novas) if (e.Arquivo && !porNome.ContainsKey(e.Caminho)) porNome[e.Caminho] = e;

        FileStream f;
        try { f = new FileStream(Caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException x) { throw new GrfException("A GRF está em uso por outro programa. Feche o jogo e outros editores e tente de novo.", x); }
        catch (UnauthorizedAccessException x) { throw new GrfException("O Windows não permitiu gravar nesta GRF. Veja se o arquivo é somente leitura.", x); }
        bool confirmado = false, conferida = false;
        try
        {
            if (f.Length != _tamanho || File.GetLastWriteTimeUtc(Caminho) != _modificado)
                throw new GrfException("A GRF mudou desde que foi aberta. Abra o arquivo de novo antes de salvar.");
            conferida = true;
            var livres = EspacosLivres();
            foreach (var par in mudancas)
            {
                var e = porNome.Pegar(par.Key) ?? throw new GrfException($"{par.Key} não existe na GRF.");
                if (e.Protegido) throw new GrfException($"{par.Key} está protegido e não pode ser editado.");
                var z = par.Value.Z;
                int alinhado = (z.Length + 7) & ~7;
                long pos = Reservar(livres, alinhado);
                long relativa = Relativa(pos + alinhado) - alinhado;
                f.Position = pos;
                f.Write(z, 0, z.Length);
                f.Write(new byte[8], 0, alinhado - z.Length);
                e.Posicao = relativa;
                e.Comprimido = (uint)z.Length;
                e.Alinhado = (uint)alinhado;
                e.Tamanho = (uint)par.Value.Tamanho;
                AoGravar?.Invoke("dados");
            }

            var indice = MontarIndice(novas);
            // O índice fica sempre no fim do arquivo, sem cobrir o índice em uso.
            long fimDosDados = novas.Where(e => e.Arquivo).Select(Fim).DefaultIfEmpty(Cabecalho).Max();
            long inicio = FaixaLivre(fimDosDados, indice.Length) ? fimDosDados : Math.Max(fimDosDados, Ocupados().Max(o => o.Fim));
            long relativo = Relativa(inicio);
            f.Position = inicio;
            f.Write(indice, 0, indice.Length);
            AoGravar?.Invoke("indice");
            f.Flush(true);

            AoGravar?.Invoke("antes de confirmar");
            // Os 8 bytes ficam no mesmo setor do disco, então entram juntos.
            f.Position = PosicaoDoIndice;
            f.Write(BitConverter.GetBytes(relativo), 0, _cabecalho64 ? 8 : 4);
            confirmado = true;
            f.Flush(true);
            f.SetLength(inicio + indice.Length);
            f.Flush(true);
        }
        catch when (!confirmado)
        {
            // Nada em uso foi alterado; só remove a sobra escrita depois do fim.
            if (conferida)
            {
                try { if (f.Length > _tamanho) f.SetLength(_tamanho); } catch (IOException) { }
                f.Dispose();
                _modificado = File.GetLastWriteTimeUtc(Caminho);
                _tamanho = new FileInfo(Caminho).Length;
            }
            throw;
        }
        finally { f.Dispose(); }
    }

    IEnumerable<(long Inicio, long Fim)> Ocupados()
    {
        yield return (0, Cabecalho);
        yield return (_indiceInicio, _indiceFim);
        foreach (var e in _entradas) if (e.Arquivo) yield return (Cabecalho + e.Posicao, Fim(e));
    }

    bool FaixaLivre(long inicio, long tamanho) => Ocupados().All(o => o.Fim <= inicio || o.Inicio >= inicio + tamanho);

    List<(long Inicio, long Fim)> EspacosLivres()
    {
        var livres = new List<(long, long)>();
        long cursor = 0;
        foreach (var (inicio, fim) in Ocupados().OrderBy(o => o.Inicio))
        {
            if (inicio > cursor) livres.Add((cursor, inicio));
            cursor = Math.Max(cursor, fim);
        }
        livres.Add((cursor, long.MaxValue));
        return livres;
    }

    static long Reservar(List<(long Inicio, long Fim)> livres, int tamanho)
    {
        int i = livres.FindIndex(l => l.Fim - l.Inicio >= tamanho);
        var (inicio, fim) = livres[i];
        livres[i] = (inicio + tamanho, fim);
        return inicio;
    }

    long Relativa(long posicao)
    {
        long r = posicao - Cabecalho;
        if (r > uint.MaxValue && !_cabecalho64) throw new GrfException("A GRF passaria de 4 GB, o limite da versão 0x200. Nada foi salvo.");
        return r;
    }

    byte[] MontarIndice(List<GrfEntrada> entradas)
    {
        using var m = new MemoryStream();
        var w = new BinaryWriter(m);
        foreach (var e in entradas)
        {
            w.Write(e.NomeBruto); w.Write((byte)0);
            w.Write(e.Comprimido); w.Write(e.Alinhado); w.Write(e.Tamanho); w.Write(e.Tipo);
            if (_v3) w.Write(e.Posicao); else w.Write((uint)e.Posicao);
        }
        w.Flush();
        var z = B.Comprimir(m.ToArray());
        int c = _v3 ? 12 : 8;
        var saida = new byte[c + z.Length + _chaves.Length];
        if (_v3) B.P32(saida, 0, _chaves.Length);
        B.P32(saida, c - 8, z.Length);
        B.P32(saida, c - 4, (int)m.Length);
        z.CopyTo(saida, c);
        _chaves.CopyTo(saida, c + z.Length);
        return saida;
    }
}
