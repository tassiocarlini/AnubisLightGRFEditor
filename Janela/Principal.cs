using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EditorTamanho;

static class Programa
{
    [STAThread]
    static void Main(string[] args)
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("pt-BR");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => MessageBox.Show("Algo deu errado:\n\n" + e.Exception.Message, "AnubisLightGRFEditor", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Application.Run(new Principal(args.FirstOrDefault()));
    }
}

sealed class Principal : Form
{
    static readonly Dictionary<string, string> NomesConhecidos = new()
    {
        ["B27F3EE6C466"] = "Baú", ["9E85E39D883A"] = "Bigorna", ["5213A0FC5508"] = "SSR", ["C0BD761534B7"] = "Seta", ["51502BB97AF4"] = "Feixe"
    };
    static readonly string[] OrdemFixa = { "B27F3EE6C466", "9E85E39D883A", "5213A0FC5508", "C0BD761534B7", "51502BB97AF4" };
    static readonly string[] Animacoes = { "Parado", "Andando", "Atacando", "Levando dano", "Morrendo", "Especial 1", "Especial 2", "Especial 3" };

    sealed class Passo { public string? Grupo; public Dictionary<string, (Ajuste Antes, Ajuste Depois)> Itens = new(); }

    readonly float _e;
    readonly Font _forte, _grande;
    readonly Palco _palco;
    readonly Lista _lista;
    readonly Botao _abrir, _salvar, _desfazer, _refazer, _abaMonstros, _abaDrops, _todos, _filtroMapa, _limpaMapa, _soMudados, _soEste, _marcados, _voltar, _pasta;
    readonly Botao _menos, _mais, _sobe, _desce, _marcaMenos, _marcaMais, _importar;
    readonly Label _arquivo, _estado, _altura, _marcaTam, _buscaRotulo, _aplicar, _contagem, _onde, _animRotulo;
    readonly TextBox _busca, _pct;
    readonly Deslizador _barra;
    readonly ComboBox _animacao;
    readonly FlowLayoutPanel _marcas;
    readonly Panel _esquerda, _rodape;
    readonly Cartao _cTamanho, _cMarca, _cOnde, _cAplicar;
    readonly List<Botao> _prontos = new();
    readonly ToolTip _dica = new();
    readonly Timer _previa = new() { Interval = 15 };
    readonly Stack<Passo> _feitos = new(), _desfeitos = new();
    readonly Dictionary<string, Ajuste> _exibidos = new();
    readonly Dictionary<string, Bitmap> _imagensMarca = new();
    Catalogo _cat = new(null, null);
    string? _mapa, _pastaJogo = Config.Ler("pasta");
    Dictionary<string, HashSet<string>> _mapasDosSprites = new();

    Projeto? _p;
    Grupo _grupo = Grupo.Drop;
    Spr? _spr;
    Referencia _ref = new(null);
    bool _varios, _mexendo, _ocupado, _previaSuja, _marcasProntas, _marcasNovas;
    int _vistos, _aVer;
    static readonly string Biblioteca = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AnubisLightGRFEditor", "marcadores");
    string _mensagem = "";

    int S(float v) => (int)(v * _e);

    public Principal(string? inicial)
    {
        using (var g = CreateGraphics()) _e = Math.Max(1f, g.DpiX / 96f);
        Text = "AnubisLightGRFEditor";
        Font = new Font("Segoe UI", 10f);
        _forte = new Font(Font, FontStyle.Bold); _grande = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        BackColor = Cor.Fundo; ForeColor = Cor.Tinta;
        ClientSize = new Size(S(1340), S(850));
        MinimumSize = new Size(S(1130), S(740));
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true; AllowDrop = true; DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception x) when (x is ArgumentException or IOException or NotImplementedException) { }

        // ---------- topo ----------
        var topo = new Panel { Dock = DockStyle.Top, Height = S(66), BackColor = Cor.Topo };
        _abrir = Novo("Abrir GRF", Icone.Abrir, 136, 44); _abrir.Escuro = true; _abrir.Font = _forte;
        _salvar = Novo("Salvar GRF", Icone.Salvar, 168, 44, Estilo.Solido); _salvar.Acento = Cor.Ambar; _salvar.SobreAcento = Cor.AmbarTinta; _salvar.Font = _forte;
        _desfazer = Novo("Desfazer", Icone.Desfazer, 122, 44, Estilo.Texto); _refazer = Novo("Refazer", Icone.Refazer, 114, 44, Estilo.Texto);
        _desfazer.Escuro = _refazer.Escuro = true;
        _arquivo = new Label { ForeColor = Color.White, Font = _forte, AutoEllipsis = true, TextAlign = ContentAlignment.BottomLeft, UseMnemonic = false };
        _estado = new Label { ForeColor = Color.FromArgb(0xB9, 0xC4, 0xD8), AutoEllipsis = true, UseMnemonic = false };
        topo.Controls.AddRange(new Control[] { _abrir, _salvar, _arquivo, _estado, _desfazer, _refazer });
        topo.Resize += (_, _) =>
        {
            _abrir.Location = new Point(S(14), S(11)); _salvar.Location = new Point(S(158), S(11));
            _refazer.Location = new Point(topo.Width - S(126), S(11)); _desfazer.Location = new Point(topo.Width - S(252), S(11));
            int w = Math.Max(10, topo.Width - S(610));
            _arquivo.SetBounds(S(344), S(9), w, S(24)); _estado.SetBounds(S(344), S(34), w, S(22));
        };

        // ---------- esquerda ----------
        _esquerda = new Panel { Dock = DockStyle.Left, Width = S(356), BackColor = Color.White };
        _abaMonstros = Novo("MONSTROS", Icone.Monstro, 166, 66); _abaMonstros.Acento = Cor.Monstros; _abaMonstros.Font = _grande;
        _abaDrops = Novo("DROPS", Icone.Drop, 166, 66); _abaDrops.Acento = Cor.Drops; _abaDrops.Font = _grande;
        _buscaRotulo = new Label { Text = "Buscar por nome", AutoSize = true, ForeColor = Cor.Suave };
        _busca = new TextBox { BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Buscar por nome", Font = new Font("Segoe UI", 11f) };
        _filtroMapa = Novo("Todos os mapas", Icone.Mapa, 300, 38); _filtroMapa.AEsquerda = true;
        _limpaMapa = Novo("", Icone.Fechar, 38, 38); _limpaMapa.AccessibleName = "Tirar o filtro de mapa"; _dica.SetToolTip(_limpaMapa, "Tirar o filtro de mapa");
        _soMudados = Novo("Só alterados", Icone.Nenhum, 98, 34); _todos = Novo("Marcar todos", Icone.Nenhum, 128, 34);
        _contagem = new Label { ForeColor = Cor.Suave, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
        _lista = new Lista(_e);
        _pasta = Novo("Nomes em português: escolher pasta do jogo", Icone.Pasta, 330, 34, Estilo.Texto); _pasta.AEsquerda = true;
        _dica.SetToolTip(_pasta, "Lê nomes de itens e mapas da pasta System do cliente. Não altera nada nela.");
        _esquerda.Controls.AddRange(new Control[] { _abaMonstros, _abaDrops, _buscaRotulo, _busca, _filtroMapa, _limpaMapa, _soMudados, _todos, _contagem, _lista, _pasta });
        _esquerda.Resize += (_, _) => ArrumarEsquerda();

        // ---------- rodapé ----------
        _rodape = new Panel { Dock = DockStyle.Bottom, Height = S(258), BackColor = Cor.Fundo };
        _cTamanho = new Cartao(_e, "Tamanho", Cor.Fundo);
        _menos = Novo("", Icone.Esquerda, 54, 54, Estilo.Solido); _mais = Novo("", Icone.Direita, 54, 54, Estilo.Solido);
        Dica(_menos, "Diminuir 5%"); Dica(_mais, "Aumentar 5%"); _menos.Repete = _mais.Repete = true;
        _pct = new TextBox { Font = new Font("Segoe UI", 23f, FontStyle.Bold), TextAlign = HorizontalAlignment.Center, MaxLength = 4, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Tamanho em porcento" };
        _barra = new Deslizador(_e) { AccessibleName = "Tamanho, 1% por seta do teclado" };
        _cTamanho.Controls.AddRange(new Control[] { _menos, _pct, _mais, _barra });
        foreach (int n in new[] { 50, 75, 100, 125, 150, 200, 300 })
        {
            var b = Novo(n + "%", Icone.Nenhum, 58, 36); b.Tag = n;
            b.Click += (_, _) => Mudar(a => a with { Porcento = n });
            _prontos.Add(b); _cTamanho.Controls.Add(b);
        }

        _cMarca = new Cartao(_e, "Marcador acima do item", Cor.Fundo);
        _marcas = new FlowLayoutPanel { AutoScroll = true, WrapContents = true, BackColor = Color.White };
        _marcaTam = new Label { TextAlign = ContentAlignment.MiddleLeft };
        _marcaMenos = Novo("", Icone.Menos, 38, 36); _marcaMais = Novo("", Icone.Mais, 38, 36); _marcaMenos.Repete = _marcaMais.Repete = true;
        Dica(_marcaMenos, "Diminuir o marcador 5%"); Dica(_marcaMais, "Aumentar o marcador 5%");
        _importar = Novo("De outra GRF…", Icone.Nenhum, 124, 36, Estilo.Texto); _dica.SetToolTip(_importar, "Usa marcadores de outra GRF, sem alterá-la");
        _cMarca.Controls.AddRange(new Control[] { _marcas, _marcaTam, _marcaMenos, _marcaMais, _importar });

        _cOnde = new Cartao(_e, "Onde aparece", Cor.Fundo);
        _onde = new Label { AutoEllipsis = true, UseMnemonic = false, ForeColor = Cor.Tinta };
        _animRotulo = new Label { Text = "Animação da prévia", TextAlign = ContentAlignment.MiddleLeft };
        _animacao = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, AccessibleName = "Animação da prévia" };
        _cOnde.Controls.AddRange(new Control[] { _onde, _animRotulo, _animacao });

        _cAplicar = new Cartao(_e, "", Cor.Fundo);
        _aplicar = new Label { Text = "Aplicar em", TextAlign = ContentAlignment.MiddleLeft, Font = _forte };
        _soEste = Novo("Só este", Icone.Nenhum, 92, 38); _marcados = Novo("Marcados (0)", Icone.Nenhum, 130, 38);
        _altura = new Label { TextAlign = ContentAlignment.MiddleRight };
        _sobe = Novo("", Icone.Cima, 40, 38); _desce = Novo("", Icone.Baixo, 40, 38); _sobe.Repete = _desce.Repete = true;
        Dica(_sobe, "Subir 1 pixel"); Dica(_desce, "Descer 1 pixel");
        _voltar = Novo("Voltar ao original", Icone.Desfazer, 170, 38);
        _cAplicar.Controls.AddRange(new Control[] { _aplicar, _soEste, _marcados, _altura, _sobe, _desce, _voltar });
        _rodape.Controls.AddRange(new Control[] { _cTamanho, _cMarca, _cOnde, _cAplicar });
        _rodape.Resize += (_, _) => ArrumarRodape();

        _palco = new Palco(_e) { Dock = DockStyle.Fill, Referencia = _ref, Aviso = "Clique em Abrir GRF para começar.\nVocê também pode arrastar o arquivo para esta janela." };
        Controls.Add(_palco); Controls.Add(_rodape); Controls.Add(_esquerda); Controls.Add(topo);

        // ---------- ações ----------
        _abrir.Click += (_, _) => EscolherGrf();
        _salvar.Click += async (_, _) => await Salvar();
        _desfazer.Click += (_, _) => Andar(_feitos, _desfeitos, true);
        _refazer.Click += (_, _) => Andar(_desfeitos, _feitos, false);
        _abaMonstros.Click += (_, _) => TrocarAba(Grupo.Ads);
        _abaDrops.Click += (_, _) => TrocarAba(Grupo.Drop);
        _busca.TextChanged += (_, _) => Filtrar();
        _lista.SelectedIndexChanged += (_, _) => AbrirSprite();
        _lista.MudouMarca += Atualizar;
        _lista.Valor = s => { var a = Exibido(s.CaminhoAct); return (a.Porcento + "%", a != Ajuste.Original); };
        _lista.Nome = NomeDe;
        _todos.Click += (_, _) => MarcarTodos();
        _soMudados.Click += (_, _) => { _soMudados.Ligado = !_soMudados.Ligado; Filtrar(); };
        _filtroMapa.Click += (_, _) => AbrirMapas();
        _limpaMapa.Click += (_, _) => PorMapa(null);
        _pasta.Click += (_, _) => EscolherPasta();
        _importar.Click += async (_, _) => await Importar();
        _menos.Click += (_, _) => Mudar(a => a with { Porcento = B.Entre(a.Porcento - 5, Ajuste.Minimo, Ajuste.Maximo) }, "setas");
        _mais.Click += (_, _) => Mudar(a => a with { Porcento = B.Entre(a.Porcento + 5, Ajuste.Minimo, Ajuste.Maximo) }, "setas");
        _barra.Mudou += () => { if (!_mexendo) { int v = _barra.Valor; Mudar(a => a with { Porcento = v }, "barra"); } };
        _pct.Leave += (_, _) => LerDigitado();
        _pct.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { LerDigitado(); _pct.SelectAll(); e.SuppressKeyPress = true; } };
        _sobe.Click += (_, _) => Mudar(a => a with { Altura = B.Entre(a.Altura + 1, -200, 200) }, "altura");
        _desce.Click += (_, _) => Mudar(a => a with { Altura = B.Entre(a.Altura - 1, -200, 200) }, "altura");
        _marcaMenos.Click += (_, _) => TamanhoMarca(-5);
        _marcaMais.Click += (_, _) => TamanhoMarca(5);
        _soEste.Click += (_, _) => { _varios = false; Atualizar(); };
        _marcados.Click += (_, _) => { _varios = true; Atualizar(); };
        _voltar.Click += (_, _) => Mudar(_ => Ajuste.Original);
        _animacao.SelectedIndexChanged += (_, _) => { if (!_mexendo) { _palco.Acao = _animacao.SelectedIndex * 8; _palco.Invalidate(); } };
        _palco.ComecouArraste += () => _arraste++;
        _palco.Arrastou += v => Mudar(a => a with { Porcento = v }, "arraste" + _arraste);
        _previa.Tick += (_, _) => { if (_previaSuja && !_ocupado) MontarPrevia(); };
        var busca = new Timer { Interval = 400 };
        busca.Tick += (_, _) =>
        {
            string t = _p == null || _marcasProntas ? "Marcador acima do item" : _aVer == 0 ? "Marcador acima do item: procurando na GRF…" : $"Marcador acima do item: procurando na GRF, {_vistos * 100L / _aVer}%";
            if (_cMarca.Titulo != t) { _cMarca.Titulo = t; _cMarca.Invalidate(); }
            if (_marcasNovas && !_ocupado) { _marcasNovas = false; MostrarMarcas(); Atualizar(); }
        };
        busca.Start();
        _previa.Start();
        KeyDown += async (_, e) =>
        {
            if (!e.Control || _ocupado) return;
            if (e.KeyCode == Keys.O) { e.SuppressKeyPress = true; EscolherGrf(); }
            else if (e.KeyCode == Keys.S) { e.SuppressKeyPress = true; await Salvar(); }
            else if (_busca.Focused || _pct.Focused) return;
            else if (e.KeyCode == Keys.Z) { e.SuppressKeyPress = true; Andar(_feitos, _desfeitos, true); }
            else if (e.KeyCode == Keys.Y) { e.SuppressKeyPress = true; Andar(_desfeitos, _feitos, false); }
        };
        DragEnter += (_, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) => { if (!_ocupado && e.Data.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0 && PodeDescartar()) Abrir(f[0]); };
        FormClosing += (_, e) => { if (_ocupado || !PodeDescartar()) e.Cancel = true; };
        Shown += (_, _) => { if (inicial != null) Abrir(inicial); };
        Atualizar();
    }

    int _arraste;

    // ---------- peças ----------

    Botao Novo(string texto, Icone icone, int l, int a, Estilo estilo = Estilo.Contorno) => new(_e) { Text = texto, Icone = icone, Size = new Size(S(l), S(a)), Estilo = estilo };
    void Dica(Botao b, string t) { b.AccessibleName = t; _dica.SetToolTip(b, t); }

    void ArrumarEsquerda()
    {
        int m = S(12), w = _esquerda.Width - m * 2, meio = (w - S(8)) / 2, y = S(12);
        _abaMonstros.SetBounds(m, y, meio, S(66)); _abaDrops.SetBounds(m + meio + S(8), y, w - meio - S(8), S(66)); y += S(76);
        _buscaRotulo.Location = new Point(m - S(2), y); y += S(22);
        _busca.SetBounds(m, y, w, S(30)); y += S(38);
        bool mon = _grupo == Grupo.Ads;
        _filtroMapa.Visible = mon; _limpaMapa.Visible = mon && _mapa != null;
        if (mon) { _filtroMapa.SetBounds(m, y, _mapa == null ? w : w - S(44), S(38)); _limpaMapa.SetBounds(m + w - S(38), y, S(38), S(38)); y += S(46); }
        _todos.Location = new Point(m, y); _soMudados.Location = new Point(m + S(132), y);
        _contagem.SetBounds(m + S(232), y, w - S(232), S(34)); y += S(42);
        bool pede = !_cat.NomesDoJogo;
        _pasta.Visible = pede;
        _lista.SetBounds(0, y, _esquerda.Width - 1, Math.Max(S(60), _esquerda.Height - y - (pede ? S(42) : 0)));
        _pasta.SetBounds(S(4), _esquerda.Height - S(38), _esquerda.Width - S(8), S(34));
    }

    void ArrumarRodape()
    {
        int m = S(10), w = _rodape.Width - m * 2, a = Math.Max(S(376), (int)(w * .46)), alto = S(176);
        _cTamanho.SetBounds(m, m, a, alto);
        foreach (var c in new[] { _cMarca, _cOnde }) c.SetBounds(m + a + m, m, w - a - m, alto);
        _cAplicar.SetBounds(m, m + alto + S(8), w, S(56));

        int p = S(12);
        _menos.Location = new Point(p, S(38)); _pct.SetBounds(p + S(60), S(39), S(116), S(52)); _mais.Location = new Point(p + S(182), S(38));
        // o número digitável fica alinhado aos botões
        _menos.Height = _mais.Height = _pct.Height;
        _barra.SetBounds(p + S(244), S(38), Math.Max(S(90), a - p - S(256)), _pct.Height);
        int l = (a - p * 2 - S(4) * 6) / 7;
        for (int i = 0; i < _prontos.Count; i++) _prontos[i].SetBounds(p + i * (l + S(4)), alto - S(56), l, S(40));

        int b = _cMarca.Width;
        _marcas.SetBounds(S(8), S(32), b - S(12), alto - S(80));
        _marcaTam.SetBounds(p, alto - S(44), S(190), S(36));
        _marcaMenos.Location = new Point(p + S(192), alto - S(44)); _marcaMais.Location = new Point(p + S(234), alto - S(44));
        _importar.Location = new Point(b - S(132), alto - S(44));
        _onde.SetBounds(p, S(36), b - p * 2, alto - S(88));
        _animRotulo.SetBounds(p, alto - S(44), S(136), S(32)); _animacao.SetBounds(p + S(138), alto - S(42), S(150), S(30));

        _aplicar.SetBounds(p, S(9), S(100), S(38)); _soEste.Location = new Point(p + S(104), S(9)); _marcados.Location = new Point(p + S(200), S(9));
        _voltar.Location = new Point(w - S(182), S(9));
        _desce.Location = new Point(w - S(232), S(9)); _sobe.Location = new Point(w - S(276), S(9)); _altura.SetBounds(w - S(460), S(9), S(178), S(38));
    }

    // ---------- abrir ----------

    bool PodeDescartar()
    {
        if (_p == null || _p.NaoSalvos.Count == 0) return true;
        return MessageBox.Show(this, $"Há {_p.NaoSalvos.Count} alteração(ões) não salva(s) em {Path.GetFileName(_p.Grf.Caminho)}.\n\nDescartar essas alterações?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    void EscolherGrf()
    {
        if (_ocupado || !PodeDescartar()) return;
        using var d = new OpenFileDialog { Title = "Abrir GRF", Filter = "Arquivos GRF (*.grf)|*.grf|Todos os arquivos (*.*)|*.*" };
        if (d.ShowDialog(this) == DialogResult.OK) Abrir(d.FileName);
    }

    void Abrir(string caminho)
    {
        Projeto p;
        Cursor = Cursors.WaitCursor;
        try { p = Projeto.Abrir(caminho); }
        catch (Exception x) when (x is GrfException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Erro("Não foi possível abrir o arquivo.", x); return;
        }
        finally { Cursor = Cursors.Default; }
        _p = p;
        _mapa = null; _soMudados.Ligado = false;
        LerCatalogo();
        _feitos.Clear(); _desfeitos.Clear(); _exibidos.Clear(); _varios = false; _marcasProntas = false; _mensagem = "";
        _lista.Trocar(p.Grf);
        _ref.Dispose(); _palco.Referencia = _ref = new Referencia(p.Grf);
        // Marcadores já vistos em outras GRF aparecem na hora.
        p.LerBiblioteca(Biblioteca);
        _vistos = 0; _aVer = 0;
        MostrarMarcas();
        if (!p.Sprites.Any(s => s.Grupo == _grupo)) _grupo = _grupo == Grupo.Ads ? Grupo.Drop : Grupo.Ads;
        _mexendo = true; _busca.Text = ""; _mexendo = false;
        TrocarAba(_grupo);
        if (p.Sprites.Count == 0) { _palco.Aviso = "Esta GRF não tem sprites de monstros nem de drops."; _palco.Invalidate(); }
        Task.Run(() =>
        {
            p.ProcurarMarcadores((v, t, novo) => { _vistos = v; _aVer = t; if (novo) _marcasNovas = true; }, () => _p != p);
            try { p.GuardarBiblioteca(Biblioteca); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }).ContinueWith(t =>
        {
            if (_p != p) return;
            _marcasProntas = true; _marcasNovas = false;
            if (t.IsFaulted) _mensagem = "a busca de marcadores parou: " + t.Exception!.InnerException!.Message;
            MostrarMarcas(); Atualizar();
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    void Erro(string titulo, Exception x) => MessageBox.Show(this, titulo + "\n\n" + x.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    // ---------- lista ----------

    void LerCatalogo()
    {
        Cursor = Cursors.WaitCursor;
        _cat = new Catalogo(_p?.Grf, _pastaJogo);
        _mapasDosSprites = _p == null ? new() : _p.Sprites.Where(s => s.Grupo == Grupo.Ads).ToDictionary(s => s.CaminhoAct, s => _cat.Mapas(s));
        _nomes.Clear();
        Cursor = Cursors.Default;
    }

    readonly Dictionary<string, string> _nomes = new();
    string NomeDe(Sprite s) => _nomes.TryGetValue(s.CaminhoAct, out var n) ? n : _nomes[s.CaminhoAct] = _cat.Nome(s);
    string Chamado(Sprite s) => NomeDe(s) is { Length: > 0 } n ? n : s.Nome;

    void AbrirMapas()
    {
        if (_p == null) return;
        var conta = new Dictionary<string, int>();
        foreach (var v in _mapasDosSprites.Values) foreach (var m in v) conta[m] = conta.TryGetValue(m, out int n) ? n + 1 : 1;
        var lista = conta.Select(x => (x.Key, _cat.NomeDoMapa(x.Key) + $"  [{x.Value}]"))
            // (2) antes de (10)
            .OrderBy(x => System.Text.RegularExpressions.Regex.Replace(x.Item2, @"\d+", n => n.Value.PadLeft(4, '0')), StringComparer.CurrentCultureIgnoreCase).ToList();
        var d = new EscolhaMapa(_e, Font, _filtroMapa.Width + (_limpaMapa.Visible ? S(44) : 0), lista);
        d.Escolheu += PorMapa;
        d.Show(_filtroMapa, new Point(0, _filtroMapa.Height + 2));
    }

    void PorMapa(string? m)
    {
        _mapa = m;
        _filtroMapa.Text = m == null ? "Todos os mapas" : _cat.NomeDoMapa(m); _filtroMapa.Ligado = m != null;
        ArrumarEsquerda();
        Filtrar();
    }

    void EscolherPasta()
    {
        using var d = new FolderBrowserDialog { Description = "Escolha a pasta do jogo (a que tem a pasta System). O programa só lê os nomes.", ShowNewFolderButton = false };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        _pastaJogo = d.SelectedPath;
        LerCatalogo();
        if (!_cat.NomesDoJogo) { MessageBox.Show(this, "Não encontrei nomes de itens nessa pasta.\n\nEscolha a pasta principal do jogo, que contém a pasta System.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); }
        else Config.Gravar("pasta", _pastaJogo);
        PorMapa(_mapa);
        AbrirSprite();
    }

    void TrocarAba(Grupo g)
    {
        if (g != _grupo) { _mexendo = true; _busca.Text = ""; _mexendo = false; }
        _grupo = g; _varios = false;
        ArrumarEsquerda();
        _lista.Acento = Acento; _lista.Claro = g == Grupo.Ads ? Cor.MonstrosClaro : Cor.DropsClaro;
        Filtrar();
    }

    void Filtrar()
    {
        if (_p == null || _mexendo) return;
        string t = _busca.Text.Trim();
        var l = _p.Sprites.Where(s => s.Grupo == _grupo
            && (t == "" || Tem(s.Nome) || Tem(NomeDe(s)))
            && (_mapa == null || _grupo != Grupo.Ads || _mapasDosSprites[s.CaminhoAct].Contains(_mapa))
            && (!_soMudados.Ligado || Exibido(s.CaminhoAct) != Ajuste.Original))
            .OrderBy(s => NomeDe(s) == "").ThenBy(Chamado, StringComparer.CurrentCultureIgnoreCase).ToList();
        bool Tem(string onde) => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(onde, t, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        _lista.Mostrar(l, _lista.Atual?.CaminhoAct);
        if (l.Count == 0) { LimparPalco(_soMudados.Ligado ? "Nenhum sprite alterado com esses filtros." : "Nenhum sprite com esses filtros.\nMude a busca ou o mapa."); }
        Atualizar();
    }

    Color Acento => _grupo == Grupo.Ads ? Cor.Monstros : Cor.Drops;
    IEnumerable<string> MarcadosDaAba => _p == null ? Enumerable.Empty<string>() : _lista.Marcados.Where(a => _p.SpriteDe(a).Grupo == _grupo);

    void MarcarTodos()
    {
        var l = _lista.Items.Cast<Sprite>().Select(s => s.CaminhoAct).ToList();
        bool todos = l.All(_lista.Marcados.Contains);
        foreach (var a in l) if (todos) _lista.Marcados.Remove(a); else _lista.Marcados.Add(a);
        _lista.Invalidate();
        Atualizar();
    }

    Ajuste Exibido(string act)
    {
        // Enquanto salva em segundo plano, a tela usa só o que já foi lido.
        if (_ocupado || _p == null) return _exibidos.Pegar(act) ?? Ajuste.Original;
        try { return _exibidos[act] = _p.AjusteRapido(act); } catch (GrfException) { return Ajuste.Original; }
    }

    // ---------- sprite aberto ----------

    void LimparPalco(string aviso)
    {
        _palco.Original?.Dispose(); _palco.Editado?.Dispose();
        _palco.Original = _palco.Editado = null; _spr = null;
        _palco.Titulo = _palco.Caminho = ""; _palco.Aviso = aviso;
        _palco.Invalidate();
    }

    void AbrirSprite()
    {
        if (_p == null || _ocupado || _lista.Atual is not { } s) return;
        LimparPalco("");
        _palco.Titulo = Chamado(s); _palco.Caminho = s.CaminhoAct; _palco.Drop = s.Grupo == Grupo.Drop; _palco.Acao = 0;
        try
        {
            var spr = _p.OriginalSpr(s.CaminhoAct);
            _spr = spr == null ? null : new Spr(spr);
            _palco.Original = new Visual(_p.Original(s.CaminhoAct), _spr);
            if (_spr == null) _palco.Aviso = "Este sprite não tem imagem (.spr) nesta GRF. O tamanho pode ser mudado, mas sem prévia.";
        }
        catch (Exception x) when (x is GrfException or IOException) { _palco.Original = null; _spr = null; _palco.Aviso = x.Message; }
        _mexendo = true;
        _animacao.Items.Clear();
        int n = Math.Min(Animacoes.Length, (_palco.Original?.Act.Acoes.Count ?? 0) / 8);
        for (int i = 0; i < n; i++) _animacao.Items.Add(Animacoes[i]);
        if (n > 0) _animacao.SelectedIndex = 0;
        _mexendo = false;
        MontarPrevia();
        Atualizar();
    }

    void MontarPrevia()
    {
        _previaSuja = false;
        if (_p == null || _palco.Original == null || _lista.Atual is not { } s) { _palco.Invalidate(); return; }
        try
        {
            var a = _p.AjusteDe(s.CaminhoAct);
            var (act, spr) = _p.Montar(s.CaminhoAct, a, _spr);
            var novo = new Visual(act, spr == null ? _spr : new Spr(spr));
            _palco.Editado?.Dispose();
            _palco.Editado = novo; _palco.Porcento = a.Porcento;
        }
        catch (GrfException x) { _palco.Aviso = x.Message; }
        _palco.Invalidate();
    }

    // ---------- mudar ----------

    void Mudar(Func<Ajuste, Ajuste> f, string? grupo = null)
    {
        if (_p == null || _ocupado || _mexendo) return;
        var alvos = _varios ? MarcadosDaAba.ToList() : _lista.Atual is { } s ? new List<string> { s.CaminhoAct } : new();
        var passo = new Passo { Grupo = grupo == null ? null : grupo + (_varios ? "*" : "") + string.Join("|", alvos.Take(3)) + alvos.Count };
        var erros = new List<string>();
        Cursor = alvos.Count > 50 ? Cursors.WaitCursor : Cursors.Default;
        foreach (var act in alvos)
            try
            {
                var antes = _p.AjusteDe(act);
                var depois = f(antes);
                if (antes == depois) continue;
                _p.Ajustar(act, depois);
                passo.Itens[act] = (antes, depois);
            }
            catch (Exception x) when (x is GrfException or IOException) { erros.Add(Chamado(_p.SpriteDe(act)) + ": " + x.Message); }
        Cursor = Cursors.Default;
        if (passo.Itens.Count > 0)
        {
            // Arrastar o slider inteiro é um passo só no Desfazer.
            if (grupo != null && _feitos.Count > 0 && _feitos.Peek() is { } ult && ult.Grupo == passo.Grupo)
                foreach (var i in passo.Itens) ult.Itens[i.Key] = (ult.Itens.TryGetValue(i.Key, out var v) ? v.Antes : i.Value.Antes, i.Value.Depois);
            else _feitos.Push(passo);
            _desfeitos.Clear();
            _mensagem = "";
        }
        _previaSuja = true;
        _lista.Invalidate();
        Atualizar();
        if (erros.Count > 0) MessageBox.Show(this, $"{erros.Count} sprite(s) não puderam ser mudados:\n\n" + string.Join("\n", erros.Take(8)) + (erros.Count > 8 ? "\n…" : ""), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void Andar(Stack<Passo> de, Stack<Passo> para, bool volta)
    {
        if (_p == null || _ocupado || de.Count == 0) return;
        var passo = de.Pop();
        foreach (var i in passo.Itens) _p.Ajustar(i.Key, volta ? i.Value.Antes : i.Value.Depois);
        passo.Grupo = null;
        para.Push(passo);
        _previaSuja = true;
        _lista.Invalidate();
        Atualizar();
    }

    void LerDigitado()
    {
        if (_p == null || _mexendo || _lista.Atual == null) return;
        if (int.TryParse(_pct.Text.Trim().TrimEnd('%'), out int v))
        {
            v = B.Entre(v, Ajuste.Minimo, Ajuste.Maximo);
            if (v != AjusteAtual.Porcento) Mudar(a => a with { Porcento = v });
        }
        Atualizar();
    }

    Ajuste AjusteAtual => _lista.Atual is { } s ? Exibido(s.CaminhoAct) : Ajuste.Original;

    // ---------- marcadores ----------

    void MostrarMarcas()
    {
        _marcas.SuspendLayout();
        foreach (Control c in _marcas.Controls.Cast<Control>().ToList()) c.Dispose();
        _marcas.Controls.Clear();
        foreach (var b in _imagensMarca.Values) b.Dispose();
        _imagensMarca.Clear();
        if (_p != null)
        {
            Opcao("Original", null, null, "Mantém o que o item já tinha");
            Opcao("Nenhum", Ajuste.SemMarca, null, "Tira o marcador do item");
            int n = 0;
            foreach (var m in _p.Marcadores.OrderBy(m => Array.IndexOf(OrdemFixa, m.Id) is var o && o < 0 ? 99 : o).Take(40))
            {
                n++;
                string dica = m.Usos == 0 ? "Nenhum item desta GRF usa ainda" : $"{m.Usos} item(ns) usam";
                Opcao(NomesConhecidos.Pegar(m.Id) ?? "Nº " + n, m.Id, Mini(m), dica + $"\nAltura em 100%: {m.AlturaNoJogo} px");
            }
        }
        _marcas.ResumeLayout();

        void Opcao(string nome, string? id, Bitmap? img, string dica)
        {
            var b = Novo(nome, Icone.Nenhum, 63, 80); b.Tag = id ?? ""; b.Imagem = img; b.ImagemEmCima = true; b.Margin = new Padding(S(2)); b.Font = _menor;
            _dica.SetToolTip(b, dica);
            b.Click += (_, _) => PorMarca(id);
            _marcas.Controls.Add(b);
        }
    }

    readonly Font _menor = new("Segoe UI", 9f);

    Bitmap Mini(Marcador m)
    {
        var px = new byte[m.Largura * m.Altura * 4];
        Spr.CorParaBgra(m.Pixels, 0, m.Largura, m.Altura, px);
        using var cheia = Visual.ParaBitmap(px, m.Largura, m.Altura);
        double w = m.Largura * Math.Abs(m.EscalaX), h = m.Altura * Math.Abs(m.EscalaY), k = S(42) / Math.Max(w, h);
        var b = new Bitmap(Math.Max(S(8), (int)(w * k)), S(42));
        using (var g = Graphics.FromImage(b)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(cheia, 0, 0, b.Width, b.Height); }
        return _imagensMarca[m.Id] = b;
    }

    void PorMarca(string? id)
    {
        if (_p == null) return;
        if (id == null || id == Ajuste.SemMarca) { Mudar(a => a with { Marca = id, MarcaPorcento = 100 }); return; }
        // A seta em 100% passa de 500 px; começa num tamanho que cabe na tela do jogo.
        int alto = _p.MarcadorPorId(id)?.AlturaNoJogo ?? 100;
        int sugestao = alto <= 160 ? 100 : B.Entre(160 * 20 / alto * 5, Ajuste.MarcaMinimo, 100);
        Mudar(a => a.Marca == id ? a : a with { Marca = id, MarcaPorcento = sugestao });
    }

    void TamanhoMarca(int d) => Mudar(a => a.Marca is null or Ajuste.SemMarca ? a : a with { MarcaPorcento = B.Entre(a.MarcaPorcento + d, Ajuste.MarcaMinimo, Ajuste.Maximo) }, "marca");

    async Task Importar()
    {
        if (_p == null || _ocupado) return;
        using var d = new OpenFileDialog { Title = "Trazer marcadores de outra GRF", Filter = "Arquivos GRF (*.grf)|*.grf" };
        if (d.ShowDialog(this) != DialogResult.OK) return;
        var p = _p;
        Ocupar("lendo marcadores…");
        try
        {
            int n = await Task.Run(() => p.ImportarMarcadores(d.FileName));
            _mensagem = n == 0 ? "nenhum marcador novo naquela GRF" : $"{n} marcador(es) trazido(s)";
            MostrarMarcas();
        }
        catch (Exception x) when (x is GrfException or IOException or UnauthorizedAccessException) { Erro("Não foi possível ler essa GRF.", x); }
        finally { Desocupar(); }
    }

    // ---------- salvar ----------

    void Ocupar(string texto)
    {
        _ocupado = true; _mensagem = texto;
        foreach (Control c in Controls) if (c != _palco) c.Enabled = false;
        UseWaitCursor = true;
        Atualizar();
    }

    void Desocupar()
    {
        _ocupado = false; UseWaitCursor = false;
        foreach (Control c in Controls) c.Enabled = true;
        Atualizar();
    }

    string Descrever(Ajuste a)
    {
        string t = a.Porcento + "%";
        if (a.Altura != 0) t += $", altura {a.Altura:+0;-0} px";
        if (a.Marca == Ajuste.SemMarca) t += ", sem marcador";
        else if (a.Marca != null) t += $", {NomesConhecidos.Pegar(a.Marca) ?? "marcador"} {a.MarcaPorcento}%";
        return a == Ajuste.Original ? "volta ao original" : t;
    }

    async Task Salvar()
    {
        if (_p == null || _ocupado) return;
        LerDigitado();
        if (_p.NaoSalvos.Count == 0 || !Confirmar()) return;
        var p = _p;
        Ocupar("salvando…");
        try
        {
            int n = await Task.Run(() => p.Salvar((feito, total) => BeginInvoke(new Action(() => { if (_ocupado) { _mensagem = $"preparando {feito} de {total}…"; Atualizar(); } }))));
            _mensagem = n == 1 ? "1 sprite salvo" : $"{n} sprites salvos";
        }
        catch (Exception x) when (x is GrfException or IOException or UnauthorizedAccessException) { _mensagem = ""; Erro("Não foi possível salvar a GRF.", x); }
        finally { Desocupar(); }
        _lista.Invalidate();
    }

    bool Confirmar()
    {
        using var f = new Form { Text = "Salvar GRF", Font = Font, BackColor = Color.White, ForeColor = Cor.Tinta, ClientSize = new Size(S(560), S(430)), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent };
        var l = new ListView { View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, Location = new Point(S(18), S(50)), Size = new Size(S(524), S(250)) };
        l.Columns.Add("Nome", S(230)); l.Columns.Add("Mudança", S(268));
        l.Items.AddRange(_p!.NaoSalvos.Select(x => new ListViewItem(new[] { Chamado(_p.SpriteDe(x.Key)), Descrever(x.Value) })).ToArray());
        int n = _p.NaoSalvos.Count;
        f.Controls.Add(new Label { Text = $"{n} {(n == 1 ? "sprite será gravado" : "sprites serão gravados")} em {Path.GetFileName(_p.Grf.Caminho)}:", Location = new Point(S(16), S(16)), Size = new Size(S(528), S(26)), AutoEllipsis = true });
        f.Controls.Add(l);
        f.Controls.Add(new Label { Text = "Feche o jogo antes de salvar. Os originais ficam guardados na pasta " + Path.GetFileName(_p.PastaOriginais) + ", ao lado da GRF. Não apague essa pasta: ela permite voltar ao original.", ForeColor = Cor.Suave, Location = new Point(S(16), S(308)), Size = new Size(S(528), S(62)) });
        var sim = Novo("Salvar GRF", Icone.Salvar, 150, 42, Estilo.Solido); sim.Acento = Cor.Ambar; sim.SobreAcento = Cor.AmbarTinta; sim.Font = _forte; sim.Location = new Point(S(392), S(376)); sim.DialogResult = DialogResult.OK;
        var nao = Novo("Cancelar", Icone.Nenhum, 104, 42); nao.Location = new Point(S(280), S(376)); nao.DialogResult = DialogResult.Cancel;
        f.Controls.Add(sim); f.Controls.Add(nao); f.AcceptButton = sim; f.CancelButton = nao;
        return f.ShowDialog(this) == DialogResult.OK;
    }

    // ---------- tela ----------

    void Atualizar()
    {
        if (_mexendo) return;
        _mexendo = true;
        var a = AjusteAtual;
        bool tem = _p != null && _lista.Atual != null, drop = _grupo == Grupo.Drop;
        if (!_ocupado)
        {
            _salvar.Enabled = _p != null && _p.NaoSalvos.Count > 0;
            _desfazer.Enabled = _feitos.Count > 0; _refazer.Enabled = _desfeitos.Count > 0;
            foreach (Control c in _rodape.Controls) c.Enabled = tem;
            foreach (var b in new Control[] { _filtroMapa, _todos, _soMudados, _busca, _pasta }) b.Enabled = _p != null;
        }
        int pendentes = _p == null || _ocupado ? 0 : _p.NaoSalvos.Count;
        _salvar.Text = pendentes > 0 ? $"Salvar GRF ({pendentes})" : "Salvar GRF";
        _arquivo.Text = _p == null ? "Nenhuma GRF aberta" : Path.GetFileName(_p.Grf.Caminho);
        string t = pendentes == 1 ? "1 alteração não salva" : pendentes > 1 ? pendentes + " alterações não salvas" : "";
        _estado.Text = _p == null ? "Abra uma GRF para começar" : t != "" ? t + (_mensagem != "" ? ", " + _mensagem : "") : _mensagem != "" ? _mensagem : "Tudo salvo";
        _estado.ForeColor = t != "" ? Cor.Ambar : Color.FromArgb(0xB9, 0xC4, 0xD8);
        _abaMonstros.Ligado = !drop; _abaDrops.Ligado = drop;
        _abaMonstros.Detalhe = _p == null ? "" : _p.Sprites.Count(s => s.Grupo == Grupo.Ads).ToString("N0"); _abaDrops.Detalhe = _p == null ? "" : _p.Sprites.Count(s => s.Grupo == Grupo.Drop).ToString("N0");
        _abaMonstros.Invalidate(); _abaDrops.Invalidate();
        foreach (var b in new[] { _menos, _mais, _filtroMapa, _limpaMapa, _soMudados, _todos, _soEste, _marcados, _sobe, _desce, _voltar, _marcaMenos, _marcaMais, _importar, _pasta }.Concat(_prontos)) b.Acento = Acento;
        if (_barra.Acento != Acento) { _barra.Acento = Acento; _barra.Invalidate(); }
        _palco.Acento = Acento;
        _pct.Text = a.Porcento + "%";
        _pct.BackColor = a.Porcento != 100 ? Cor.AmbarClaro : Color.White; _pct.ForeColor = a.Porcento != 100 ? Cor.AmbarTinta : Cor.Tinta;
        _barra.Valor = a.Porcento;
        foreach (var b in _prontos) b.Ligado = (int)b.Tag == a.Porcento;
        _altura.Text = $"Altura do chão: {(a.Altura > 0 ? "+" : "")}{a.Altura} px";
        int m = MarcadosDaAba.Count();
        if (m == 0) _varios = false;
        _marcados.Text = $"Marcados ({m})"; _marcados.Enabled = m > 0;
        _soEste.Ligado = !_varios; _marcados.Ligado = _varios;
        bool todos = _lista.Items.Count > 0 && _lista.Items.Cast<Sprite>().All(s => _lista.Marcados.Contains(s.CaminhoAct));
        _todos.Text = todos ? "Desmarcar todos" : "Marcar todos";
        _contagem.Text = _p == null ? "" : _lista.Items.Count.ToString("N0") + (drop ? _lista.Items.Count == 1 ? " drop" : " drops" : _lista.Items.Count == 1 ? " monstro" : " monstros");
        _cMarca.Visible = drop; _cOnde.Visible = !drop;
        if (!drop && _lista.Atual is { } atual)
        {
            var nomes = _cat.Mapas(atual).Select(_cat.NomeDoMapa).OrderBy(x => x).ToList();
            _onde.Text = nomes.Count == 0 ? "Mapa desconhecido. Este sprite não está nos dados de navegação nem na base do programa." : string.Join("\n", nomes.Take(4)) + (nomes.Count > 4 ? $"\ne mais {nomes.Count - 4} mapa(s)" : "");
            _onde.ForeColor = nomes.Count == 0 ? Cor.Suave : Cor.Tinta;
        }
        _animRotulo.Visible = _animacao.Visible = _animacao.Items.Count > 1;
        bool comMarca = a.Marca is not null and not Ajuste.SemMarca;
        _marcaTam.Text = comMarca ? $"Tamanho do marcador: {a.MarcaPorcento}%" : "Tamanho do marcador: –";
        _marcaMenos.Enabled = _marcaMais.Enabled = comMarca;
        foreach (Control c in _marcas.Controls) if (c is Botao { Tag: string id } b) { b.Acento = Acento; b.Ligado = id == (a.Marca ?? ""); }
        _mexendo = false;
    }
}


/// <summary>Preferências do programa, em %AppData%.</summary>
static class Config
{
    static string Arquivo(string nome, string programa = "AnubisLightGRFEditor") => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), programa, nome + ".txt");
    // "EditorTamanho" era o nome antigo do programa.
    public static string? Ler(string nome) { try { return new[] { Arquivo(nome), Arquivo(nome, "EditorTamanho") }.Where(File.Exists).Select(File.ReadAllText).FirstOrDefault(); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { return null; } }
    public static void Gravar(string nome, string v) { try { B.GravarSeguro(Arquivo(nome), System.Text.Encoding.UTF8.GetBytes(v)); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } }
}
