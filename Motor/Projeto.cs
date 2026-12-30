using System.Web.Script.Serialization;

namespace EditorTamanho;

public enum Grupo { Ads, Drop }

public sealed record Sprite(Grupo Grupo, string Nome, string CaminhoAct, string? CaminhoSpr);

/// <summary>
/// Uma GRF aberta para editar. Ao lado dela fica a pasta "[nome da GRF].originais",
/// com os arquivos de antes da primeira edição (comprimidos) e os marcadores já usados.
/// </summary>
public sealed class Projeto
{
    const string PastaAds = @"data\sprite\몬스터\", PastaDrop = @"data\sprite\아이템\";

    public sealed class Copia { public string Original { get; set; } = ""; public string Gravado { get; set; } = ""; }
    public sealed class Registro
    {
        public int Porcento { get; set; } = 100;
        public int Altura { get; set; }
        public string? Marca { get; set; }
        public int MarcaPorcento { get; set; } = 100;
        public Dictionary<string, Copia> Arquivos { get; set; } = new();
        public Registro? Anterior { get; set; }
        internal Registro SemAnterior() { var r = (Registro)MemberwiseClone(); r.Anterior = null; return r; }
    }

    sealed class Estado
    {
        public Ajuste Salvo = Ajuste.Original;
        public byte[] Act = new byte[0];
        public string? HashSprNaCopia; // nulo: o .spr da GRF ainda é o original
        public bool Tamanho, Marca; // já conferidos
    }

    readonly Dictionary<string, Registro> _registros = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Estado> _estados = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Ajuste> _atuais = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, Sprite> _porAct = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, string?> _marcaOriginal = new(StringComparer.OrdinalIgnoreCase);
    readonly object _travaMarcas = new();
    readonly Dictionary<string, Marcador> _marcadores = new();

    public GrfArquivo Grf { get; }
    public List<Sprite> Sprites { get; }
    public string PastaOriginais => Grf.Caminho + ".originais";
    string ArquivoRegistro => Path.Combine(PastaOriginais, "registro.json");
    string PastaMarcadores => Path.Combine(PastaOriginais, "marcadores");

    Projeto(GrfArquivo grf)
    {
        Grf = grf;
        Sprites = grf.Entradas.Select(ComoSprite).OfType<Sprite>().OrderBy(s => s.Nome, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var s in Sprites) _porAct[s.CaminhoAct] = s;
        foreach (var m in Embutidos) Juntar(m);
        LerBiblioteca(PastaMarcadores); // guarda a escala de fábrica dos que já foram mudados aqui
        if (!File.Exists(ArquivoRegistro)) return;
        try { foreach (var par in Json().Deserialize<Dictionary<string, Registro>>(File.ReadAllText(ArquivoRegistro)) ?? new()) _registros[par.Key] = par.Value; }
        catch (Exception x) when (x is ArgumentException or InvalidOperationException)
        {
            throw new GrfException($"O arquivo {ArquivoRegistro} está danificado. Sem ele, o editor trataria sprites já mudados como originais. Restaure o arquivo ou mova a pasta .originais para outro lugar.", x);
        }
    }

    static JavaScriptSerializer Json() => new() { MaxJsonLength = int.MaxValue };

    public static Projeto Abrir(string caminho) => new(GrfArquivo.Abrir(caminho));

    Sprite? ComoSprite(GrfEntrada e)
    {
        if (!e.Arquivo || !e.Caminho.EndsWith(".act", StringComparison.OrdinalIgnoreCase)) return null;
        Grupo g;
        if (e.Caminho.StartsWith(PastaAds, StringComparison.OrdinalIgnoreCase)) g = Grupo.Ads;
        else if (e.Caminho.StartsWith(PastaDrop, StringComparison.OrdinalIgnoreCase)) g = Grupo.Drop;
        else return null;
        string raiz = e.Caminho.Substring(0, e.Caminho.Length - 4);
        return new Sprite(g, raiz.Substring(raiz.LastIndexOf('\\') + 1), e.Caminho, Grf.Buscar(raiz + ".spr")?.Caminho);
    }

    // ---------- marcadores ----------

    /// <summary>Marcadores conhecidos até agora. <see cref="ProcurarMarcadores"/> acha os da GRF.</summary>
    public List<Marcador> Marcadores { get { lock (_travaMarcas) return _marcadores.Values.OrderByDescending(m => m.Usos).ToList(); } }

    public Marcador? MarcadorPorId(string id) { lock (_travaMarcas) return _marcadores.Pegar(id); }

    /// <summary>Traz os marcadores de outra GRF, sem alterá-la.</summary>
    public int ImportarMarcadores(string outraGrf)
    {
        var outra = Abrir(outraGrf);
        outra.ProcurarMarcadores();
        int n = 0;
        foreach (var m in outra.Marcadores) if (Juntar(m with { Usos = 0, Exemplo = "" })) n++;
        return n;
    }

    /// <summary>Marcadores que vêm com o programa: baú, bigorna, SSR, seta e feixe.</summary>
    static readonly List<Marcador> Embutidos = LerEmbutidos();

    static List<Marcador> LerEmbutidos()
    {
        var l = new List<Marcador>();
        using var r = typeof(Projeto).Assembly.GetManifestResourceStream("marcadores.bin");
        if (r == null) return l;
        var d = new byte[r.Length];
        B.LerTudo(r, d);
        for (int p = 0; p < d.Length;) { int n = B.I32(d, p); l.Add(Marcador.DeBytes(B.Parte(d, p + 4, n))); p += 4 + n; }
        return l;
    }

    bool Juntar(Marcador m)
    {
        lock (_travaMarcas)
        {
            if (_marcadores.TryGetValue(m.Id, out var ja)) { _marcadores[m.Id] = ja with { Usos = ja.Usos + m.Usos, Exemplo = ja.Exemplo == "" ? m.Exemplo : ja.Exemplo }; return false; }
            _marcadores[m.Id] = m;
            return true;
        }
    }

    /// <summary>Marcadores guardados em uma pasta. Devolve quantos são novos.</summary>
    public int LerBiblioteca(string pasta)
    {
        int n = 0;
        if (!Directory.Exists(pasta)) return 0;
        foreach (var arq in Directory.GetFiles(pasta, "*.marca"))
            try { if (Juntar(Marcador.DeBytes(File.ReadAllBytes(arq)))) n++; }
            catch (Exception x) when (x is GrfException or IOException or UnauthorizedAccessException) { }
        return n;
    }

    public void GuardarBiblioteca(string pasta)
    {
        foreach (var m in Marcadores.Take(60))
        {
            string arq = Path.Combine(pasta, m.Id + ".marca");
            if (!File.Exists(arq)) B.GravarSeguro(arq, m.ParaBytes());
        }
    }

    /// <summary>Percorre os itens da GRF. Pode rodar em segundo plano enquanto a tela é usada.</summary>
    /// <param name="progresso">Itens vistos, total e se apareceu um marcador novo.</param>
    public void ProcurarMarcadores(Action<int, int, bool>? progresso = null, Func<bool>? parar = null)
    {
        // Na ordem em que estão no disco, para não ficar indo e voltando.
        var itens = Sprites.Where(s => s.Grupo == Grupo.Drop && s.CaminhoSpr != null).OrderBy(s => Grf.Buscar(s.CaminhoSpr!)?.Posicao ?? 0).ToList();
        try
        {
            for (int i = 0; i < itens.Count; i++)
            {
                if (parar?.Invoke() == true) return;
                var s = itens[i];
                bool novo = false;
                try
                {
                    // Os 8 primeiros bytes já dizem se há imagem colorida; quase nenhum item comum tem.
                    if (Grf.LerEmLote(s.CaminhoSpr!, 8) is { } c && c[0] == 'S' && c[3] >= 2 && B.U16(c, 4) > 0 && B.U16(c, 6) > 0
                        && Grf.LerEmLote(s.CaminhoAct) is { } act && Grf.LerEmLote(s.CaminhoSpr!) is { } spr)
                        foreach (var m in ActMarcador.Procurar(act, spr)) novo |= Juntar(m with { Usos = 1, Exemplo = s.Nome });
                }
                catch (GrfException) { } // um sprite ilegível não impede os outros
                if (novo || i % 250 == 249 || i == itens.Count - 1) progresso?.Invoke(i + 1, itens.Count, novo);
            }
        }
        finally { Grf.FecharLote(); }
    }

    /// <summary>Marcador que o item tem no original, ou nulo.</summary>
    public string? MarcadorOriginal(string act)
    {
        if (_marcaOriginal.TryGetValue(act, out var m)) return m;
        var e = EstadoDe(act);
        var s = _porAct[act];
        return _marcaOriginal[act] = s.Grupo == Grupo.Drop && s.CaminhoSpr != null ? ActMarcador.Procurar(e.Act, OriginalSpr(act)!).FirstOrDefault()?.Id : null;
    }

    // ---------- ajustes ----------

    public Ajuste AjusteDe(string act) => _atuais.Pegar(act) ?? EstadoDe(act).Salvo;
    /// <summary>Não lê a GRF: para listas longas.</summary>
    public Ajuste AjusteRapido(string act) => _atuais.Pegar(act) ?? _estados.Pegar(act)?.Salvo ?? (_registros.ContainsKey(act) ? EstadoDe(act).Salvo : Ajuste.Original);
    public Dictionary<string, Ajuste> NaoSalvos => _atuais;
    public Sprite SpriteDe(string act) => _porAct[act];
    public byte[] Original(string act) => EstadoDe(act).Act;

    public byte[]? OriginalSpr(string act)
    {
        var e = EstadoDe(act);
        var s = _porAct[act].CaminhoSpr;
        if (s == null) return null;
        return e.HashSprNaCopia == null ? Grf.Ler(s) : LerCopia(s, e.HashSprNaCopia) ?? throw new GrfException($"A cópia original de {s} sumiu da pasta {PastaOriginais}.");
    }

    /// <summary>Muda só na memória. A GRF muda em <see cref="Salvar"/>.</summary>
    public void Ajustar(string act, Ajuste ajuste)
    {
        ajuste.Validar();
        var e = EstadoDe(act);
        if (!e.Tamanho) { ActTamanho.ContarCamadas(e.Act); e.Tamanho = true; }
        if (ajuste.Marca != null)
        {
            var s = _porAct[act];
            if (s.Grupo != Grupo.Drop) throw new GrfException("Marcador só pode ser usado em itens de drop.");
            if (s.CaminhoSpr == null) throw new GrfException($"{s.Nome} não tem .spr na GRF, então não aceita marcador.");
            if (ajuste.Marca != Ajuste.SemMarca && MarcadorPorId(ajuste.Marca) == null) throw new GrfException("Marcador não encontrado.");
            if (!e.Marca) { ActMarcador.Conferir(e.Act, new Spr(OriginalSpr(act)!)); e.Marca = true; }
        }
        if (ajuste == e.Salvo) _atuais.Remove(act); else _atuais[act] = ajuste;
    }

    /// <summary>Resultado do ajuste. Spr nulo: igual ao original.</summary>
    public (byte[] Act, byte[]? Spr) Montar(string act, Ajuste ajuste, Spr? sprOriginal = null)
    {
        var e = EstadoDe(act);
        if (ajuste.Marca == null) return (ajuste.Porcento == 100 && ajuste.Altura == 0 ? e.Act : ActTamanho.Aplicar(e.Act, ajuste), null);
        var m = ajuste.Marca == Ajuste.SemMarca ? null : MarcadorPorId(ajuste.Marca) ?? throw new GrfException("Marcador não encontrado.");
        // O marcador que o próprio item já tem é reconhecido mesmo se a busca na GRF não terminou.
        var spr = sprOriginal ?? new Spr(OriginalSpr(act)!);
        var proprios = ActMarcador.Procurar(e.Act, spr).Select(x => x.Id).ToHashSet();
        return ActMarcador.Aplicar(e.Act, spr, ajuste, m, id => proprios.Contains(id) || MarcadorPorId(id) != null);
    }

    /// <summary>
    /// O original vem da pasta de cópias só quando a GRF ainda tem exatamente o que
    /// este editor gravou. Se o servidor atualizou o sprite, o novo vira o original.
    /// </summary>
    Estado EstadoDe(string act)
    {
        if (_estados.TryGetValue(act, out var pronto)) return pronto;
        if (!_porAct.TryGetValue(act, out var sprite)) throw new GrfException($"{act} não é um sprite de ADS ou item desta GRF.");
        var atual = Grf.Ler(act);
        // "Anterior" cobre uma queda entre gravar o registro e gravar a GRF.
        for (var r = _registros.Pegar(act); r != null; r = r.Anterior)
        {
            if (!r.Arquivos.TryGetValue(act, out var ca) || B.Hash(atual) != ca.Gravado || LerCopia(act, ca.Original) is not { } original) continue;
            string? spr = null;
            if (sprite.CaminhoSpr != null && r.Arquivos.TryGetValue(sprite.CaminhoSpr, out var cs))
            {
                if (B.Hash(Grf.Ler(sprite.CaminhoSpr)) != cs.Gravado || LerCopia(sprite.CaminhoSpr, cs.Original) == null) continue;
                if (cs.Original != cs.Gravado) spr = cs.Original;
            }
            return _estados[act] = new Estado { Salvo = new Ajuste(r.Porcento, r.Altura, r.Marca, r.MarcaPorcento), Act = original, HashSprNaCopia = spr };
        }
        return _estados[act] = new Estado { Act = atual };
    }

    // ---------- cópias ----------

    byte[]? LerCopia(string caminho, string hash)
    {
        string arq = CaminhoDaCopia(caminho);
        if (!File.Exists(arq)) return null;
        try
        {
            var z = File.ReadAllBytes(arq);
            if (z.Length < 4) return null;
            var d = B.Descomprimir(B.Parte(z, 4, z.Length - 4), B.U32(z, 0), arq);
            return B.Hash(d) == hash ? d : null;
        }
        catch (GrfException) { return null; }
    }

    void GuardarCopia(string caminho, byte[] d, string hash)
    {
        if (LerCopia(caminho, hash) != null) return;
        B.GravarSeguro(CaminhoDaCopia(caminho), BitConverter.GetBytes(d.Length).Concat(B.Comprimir(d)).ToArray());
    }

    string CaminhoDaCopia(string caminho)
    {
        string raiz = Path.GetFullPath(PastaOriginais) + Path.DirectorySeparatorChar;
        string destino = Path.GetFullPath(Path.Combine(raiz, caminho.Replace('\\', Path.DirectorySeparatorChar) + ".z"));
        if (!destino.StartsWith(raiz, StringComparison.Ordinal)) throw new GrfException($"Caminho inválido na GRF: {caminho}");
        return destino;
    }

    void GuardarMarcador(string? id)
    {
        if (id == null || id == Ajuste.SemMarca || MarcadorPorId(id) is not { } m) return;
        string arq = Path.Combine(PastaMarcadores, m.Id + ".marca");
        if (!File.Exists(arq)) B.GravarSeguro(arq, m.ParaBytes());
    }

    // ---------- salvar ----------

    /// <param name="progresso">Sprites prontos e total.</param>
    public int Salvar(Action<int, int>? progresso = null)
    {
        if (_atuais.Count == 0) return 0;
        var mudancas = new Dictionary<string, Pronto>(StringComparer.OrdinalIgnoreCase);
        var registros = new Dictionary<string, Registro>(_registros, StringComparer.OrdinalIgnoreCase);
        var sprNaCopia = new Dictionary<string, string?>();
        int feitos = 0;
        foreach (var par in _atuais)
        {
            string act = par.Key;
            var a = par.Value;
            var e = EstadoDe(act);
            var reg = new Registro { Porcento = a.Porcento, Altura = a.Altura, Marca = a.Marca, MarcaPorcento = a.MarcaPorcento, Anterior = _registros.Pegar(act)?.SemAnterior() };
            string Trocar(string caminho, byte[] original, byte[] novo)
            {
                string h = B.Hash(original);
                GuardarCopia(caminho, original, h);
                mudancas[caminho] = new Pronto(novo);
                reg.Arquivos[caminho] = new Copia { Original = h, Gravado = B.Hash(novo) };
                return h;
            }
            try
            {
                bool mexeNoSpr = _porAct[act].CaminhoSpr != null && (a.Marca != null || e.HashSprNaCopia != null);
                var spr = mexeNoSpr ? OriginalSpr(act) : null;
                var (novoAct, novoSpr) = Montar(act, a, spr != null && a.Marca != null ? new Spr(spr) : null);
                Trocar(act, e.Act, novoAct);
                if (spr != null)
                {
                    string h = Trocar(_porAct[act].CaminhoSpr!, spr, novoSpr ?? spr);
                    sprNaCopia[act] = novoSpr == null ? null : h;
                }
                GuardarMarcador(a.Marca);
                // Trocar ou tirar um marcador não pode fazê-lo sumir da lista de escolhas.
                if (a.Marca != null && spr != null)
                    foreach (var antigo in ActMarcador.Procurar(e.Act, spr)) { if (MarcadorPorId(antigo.Id) == null) Juntar(antigo); GuardarMarcador(antigo.Id); }
            }
            catch (GrfException x) { throw new GrfException($"{_porAct[act].Nome}: {x.Message}\nNada foi salvo.", x); }
            registros[act] = reg;
            progresso?.Invoke(++feitos, _atuais.Count);
        }
        // O registro vai antes da GRF: se a gravação falhar, o hash não bate e ele é ignorado.
        GravarRegistro(registros);
        try { Grf.Salvar(mudancas); }
        catch { GravarRegistro(_registros); throw; }
        foreach (var par in registros) _registros[par.Key] = par.Value;
        int n = _atuais.Count;
        foreach (var par in _atuais) _estados[par.Key].Salvo = par.Value;
        foreach (var par in sprNaCopia) _estados[par.Key].HashSprNaCopia = par.Value;
        _atuais.Clear();
        return n;
    }

    void GravarRegistro(Dictionary<string, Registro> r) => B.GravarSeguro(ArquivoRegistro, System.Text.Encoding.UTF8.GetBytes(Json().Serialize(r)));
}
