using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EditorTamanho;

enum Icone { Nenhum, Abrir, Salvar, Desfazer, Refazer, Monstro, Drop, Mapa, Menos, Mais, Esquerda, Direita, Cima, Baixo, Fechar, Pasta }

static class Forma
{
    public static GraphicsPath Redondo(RectangleF r, float raio)
    {
        var p = new GraphicsPath();
        float d = Math.Max(1, Math.Min(raio * 2, Math.Min(r.Width, r.Height)));
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>Ícones de traço, numa grade de 16 por 16.</summary>
    public static void Icone(Graphics g, Icone i, RectangleF r, Color c)
    {
        var antes = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 16f, r.Height / 16f);
        using var p = new Pen(c, 1.7f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var b = new SolidBrush(c);
        PointF P(float x, float y) => new(x, y);
        switch (i)
        {
            case EditorTamanho.Icone.Abrir or EditorTamanho.Icone.Pasta:
                g.DrawLines(p, new[] { P(1.5f, 13), P(1.5f, 3), P(6, 3), P(7.5f, 5), P(13, 5), P(13, 7) }); g.DrawPolygon(p, new[] { P(1.5f, 13), P(4, 7), P(15, 7), P(12.5f, 13) }); break;
            case EditorTamanho.Icone.Salvar:
                g.DrawPolygon(p, new[] { P(2, 2), P(11.5f, 2), P(14, 4.5f), P(14, 14), P(2, 14) }); g.DrawLines(p, new[] { P(5, 2), P(5, 6), P(10, 6), P(10, 2) }); g.DrawLines(p, new[] { P(4.5f, 14), P(4.5f, 9), P(11.5f, 9), P(11.5f, 14) }); break;
            case EditorTamanho.Icone.Desfazer: g.DrawArc(p, 3, 4, 10, 9, 200, 235); g.DrawLines(p, new[] { P(3, 3), P(3, 7), P(7, 7) }); break;
            case EditorTamanho.Icone.Refazer: g.DrawArc(p, 3, 4, 10, 9, 340, -235); g.DrawLines(p, new[] { P(13, 3), P(13, 7), P(9, 7) }); break;
            case EditorTamanho.Icone.Monstro:
                g.FillPolygon(b, new[] { P(2, 1), P(5.5f, 4), P(10.5f, 4), P(14, 1), P(14, 9), P(11, 14), P(5, 14), P(2, 9) });
                g.CompositingMode = CompositingMode.SourceOver;
                break;
            case EditorTamanho.Icone.Drop:
                g.DrawPolygon(p, new[] { P(4.5f, 2.5f), P(11.5f, 2.5f), P(15, 6.5f), P(8, 14), P(1, 6.5f) }); g.DrawLine(p, 1, 6.5f, 15, 6.5f); g.DrawLines(p, new[] { P(8, 14), P(5.5f, 6.5f), P(8, 2.5f), P(10.5f, 6.5f), P(8, 14) }); break;
            case EditorTamanho.Icone.Mapa: g.DrawPolygon(p, new[] { P(1.5f, 3.5f), P(6, 2), P(10, 4), P(14.5f, 2.5f), P(14.5f, 12.5f), P(10, 14), P(6, 12), P(1.5f, 13.5f) }); g.DrawLine(p, 6, 2, 6, 12); g.DrawLine(p, 10, 4, 10, 14); break;
            case EditorTamanho.Icone.Menos: g.DrawLine(p, 3, 8, 13, 8); break;
            case EditorTamanho.Icone.Mais: g.DrawLine(p, 3, 8, 13, 8); g.DrawLine(p, 8, 3, 8, 13); break;
            case EditorTamanho.Icone.Esquerda: g.FillPolygon(b, new[] { P(11.5f, 2), P(11.5f, 14), P(3.5f, 8) }); break;
            case EditorTamanho.Icone.Direita: g.FillPolygon(b, new[] { P(4.5f, 2), P(4.5f, 14), P(12.5f, 8) }); break;
            case EditorTamanho.Icone.Cima: g.FillPolygon(b, new[] { P(2, 11), P(14, 11), P(8, 4) }); break;
            case EditorTamanho.Icone.Baixo: g.FillPolygon(b, new[] { P(2, 5), P(14, 5), P(8, 12) }); break;
            case EditorTamanho.Icone.Fechar: g.DrawLine(p, 4, 4, 12, 12); g.DrawLine(p, 12, 4, 4, 12); break;
        }
        g.Restore(antes);
    }
}

enum Estilo { Solido, Contorno, Texto }

/// <summary>Botão do programa: cor por estado, foco visível, ícone e segunda linha opcionais.</summary>
sealed class Botao : Button
{
    readonly float _e;
    readonly Timer _repete = new();
    bool _sobre, _baixo, _repetiu, _ligado;
    Color _acento = Cor.Drops;

    public Estilo Estilo = Estilo.Contorno;
    public Icone Icone;
    public string Detalhe = "";
    public Bitmap? Imagem;
    public bool Repete, ImagemEmCima, AEsquerda;
    public bool Ligado { get => _ligado; set { if (_ligado != value) { _ligado = value; Invalidate(); } } }
    public Color Acento { get => _acento; set { if (_acento != value) { _acento = value; Invalidate(); } } }
    /// <summary>Cor do texto sobre o fundo sólido.</summary>
    public Color SobreAcento = Color.White;
    public bool Escuro; // está sobre a barra escura

    public Botao(float e)
    {
        _e = e;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand; Margin = new Padding(S(3));
        _repete.Tick += (_, _) => { _repete.Interval = 60; _repetiu = true; base.OnClick(EventArgs.Empty); };
    }

    int S(float v) => (int)(v * _e);
    protected override void Dispose(bool d) { if (d) _repete.Dispose(); base.Dispose(d); }
    protected override void OnMouseEnter(EventArgs e) { _sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _sobre = _baixo = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left) { _baixo = true; Invalidate(); if (Repete) { _repetiu = false; _repete.Interval = 400; _repete.Start(); } }
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) { _baixo = false; _repete.Stop(); Invalidate(); base.OnMouseUp(e); }
    protected override void OnLostFocus(EventArgs e) { _repete.Stop(); Invalidate(); base.OnLostFocus(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnClick(EventArgs e) { if (_repetiu) { _repetiu = false; return; } base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Color atras = Parent?.BackColor ?? Cor.Fundo;
        g.Clear(atras);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        bool cheio = Estilo == Estilo.Solido || Ligado && Estilo == Estilo.Contorno;
        Color fundo = cheio ? _acento : Estilo == Estilo.Texto ? atras : Escuro ? atras : Color.White;
        Color letra = cheio ? SobreAcento : Escuro ? Color.White : Estilo == Estilo.Texto ? _acento : Cor.Tinta;
        Color borda = cheio ? _acento : Estilo == Estilo.Texto ? atras : Escuro ? Color.FromArgb(0x6B, 0x78, 0x93) : Cor.Borda;
        if (Enabled && _baixo) fundo = Cor.Misturar(fundo, cheio ? Color.Black : _acento, cheio ? .22 : .28);
        else if (Enabled && _sobre) { fundo = Cor.Misturar(fundo, cheio ? Color.White : Escuro ? Color.White : _acento, cheio ? .14 : .12); if (!cheio && Estilo == Estilo.Contorno && !Escuro) borda = _acento; }
        if (!Enabled) { fundo = cheio ? Cor.Misturar(fundo, atras, .78) : fundo; bool noEscuro = atras.GetBrightness() < .4f; letra = Cor.Misturar(noEscuro ? Color.White : cheio ? Cor.Suave : letra, atras, .5); borda = Cor.Misturar(borda, atras, .4); }

        var r = new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f);
        using (var forma = Forma.Redondo(r, S(6)))
        {
            using (var b = new SolidBrush(fundo)) g.FillPath(b, forma);
            using (var p = new Pen(borda, 1)) g.DrawPath(p, forma);
        }
        if (Focused && Enabled)
        {
            r.Inflate(-S(3), -S(3));
            using var foco = Forma.Redondo(r, S(4));
            using var p = new Pen(letra, 1) { DashStyle = DashStyle.Dot };
            g.DrawPath(p, foco);
        }

        const TextFormatFlags F = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        if (ImagemEmCima)
        {
            int alto = Font.Height;
            if (Imagem != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(Imagem, (Width - Imagem.Width) / 2, S(5) + (Height - alto - S(9) - Imagem.Height) / 2, Imagem.Width, Imagem.Height);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(S(2), Height - alto - S(4), Width - S(4), alto), letra, F | TextFormatFlags.HorizontalCenter);
            }
            else TextRenderer.DrawText(g, Text, Font, ClientRectangle, letra, F | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        int ic = Icone == Icone.Nenhum ? 0 : Text == "" ? Math.Min(S(22), Height - S(14)) : S(Detalhe == "" ? 18 : 26), vao = ic > 0 && Text != "" ? S(8) : 0;
        using var menor = Detalhe == "" ? null : new Font(Font.FontFamily, 9f);
        int lt = Text == "" ? 0 : TextRenderer.MeasureText(g, Text, Font, Size, F).Width;
        if (menor != null) lt = Math.Max(lt, TextRenderer.MeasureText(g, Detalhe, menor, Size, F).Width);
        int total = Math.Min(Width - S(12), ic + vao + lt), x = AEsquerda ? S(12) : (Width - total) / 2;
        if (ic > 0) Forma.Icone(g, Icone, new RectangleF(x, (Height - ic) / 2f, ic, ic), letra);
        if (Icone == Icone.Monstro && ic > 0)
        {
            // olhos vazados, na cor do botão
            using var b = new SolidBrush(fundo); float u = ic / 16f, y0 = (Height - ic) / 2f;
            g.FillPolygon(b, new[] { new PointF(x + 4 * u, y0 + 6.5f * u), new PointF(x + 7 * u, y0 + 8.5f * u), new PointF(x + 4.6f * u, y0 + 9.3f * u) });
            g.FillPolygon(b, new[] { new PointF(x + 12 * u, y0 + 6.5f * u), new PointF(x + 9 * u, y0 + 8.5f * u), new PointF(x + 11.4f * u, y0 + 9.3f * u) });
        }
        if (Text == "") return;
        int tx = x + ic + vao, tw = Math.Max(1, Width - tx - S(6));
        if (menor == null) TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, 0, tw, Height), letra, F | TextFormatFlags.VerticalCenter);
        else
        {
            int h1 = Font.Height, h2 = menor.Height, y = (Height - h1 - h2) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(tx, y, tw, h1), letra, F);
            TextRenderer.DrawText(g, Detalhe, menor, new Rectangle(tx, y + h1, tw, h2), Cor.Misturar(letra, fundo, .22), F);
        }
    }
}

/// <summary>Slider com marca nos 100%.</summary>
sealed class Deslizador : Control
{
    readonly float _e;
    int _valor = 100;
    bool _arrasta;
    public Color Acento = Cor.Drops;
    public int Minimo = 25, Maximo = 300;
    public event Action? Mudou;
    public int Valor { get => _valor; set { value = B.Entre(value, Minimo, Maximo); if (value == _valor) return; _valor = value; Invalidate(); Mudou?.Invoke(); } }

    public Deslizador(float e)
    {
        _e = e;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; Cursor = Cursors.Hand; AccessibleRole = AccessibleRole.Slider;
    }

    int S(float v) => (int)(v * _e);
    float X(int v) => S(12) + (Width - S(24)) * (v - Minimo) / (float)(Maximo - Minimo);
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int d = e.KeyCode switch { Keys.Left or Keys.Down => -1, Keys.Right or Keys.Up => 1, Keys.PageDown => -10, Keys.PageUp => 10, _ => 0 };
        if (d != 0) { Valor += d; e.Handled = true; }
        base.OnKeyDown(e);
    }
    void Ir(int x) => Valor = Minimo + B.Arred((x - S(12)) / (double)Math.Max(1, Width - S(24)) * (Maximo - Minimo));
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) { _arrasta = true; Ir(e.X); } }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (_arrasta) Ir(e.X); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _arrasta = false; }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float y = Height / 2f, h = S(6), x = X(_valor), cem = X(100);
        Color c = Enabled ? Acento : Cor.Borda;
        using (var t = Forma.Redondo(new RectangleF(S(12), y - h / 2, Width - S(24), h), h / 2)) using (var b = new SolidBrush(Cor.Misturar(Cor.Borda, Color.White, .25))) g.FillPath(b, t);
        // a barra colorida vai dos 100% até o valor: mostra se aumentou ou diminuiu
        using (var b = new SolidBrush(c)) { g.FillRectangle(b, Math.Min(x, cem), y - h / 2, Math.Abs(x - cem), h); }
        using (var p = new Pen(Cor.Suave, Math.Max(1, S(2)))) g.DrawLine(p, cem, y - S(9), cem, y + S(9));
        using (var b = new SolidBrush(c)) g.FillEllipse(b, x - S(10), y - S(10), S(20), S(20));
        g.FillEllipse(Brushes.White, x - S(4), y - S(4), S(8), S(8));
        if (Focused) using (var p = new Pen(c, 1) { DashStyle = DashStyle.Dot }) g.DrawEllipse(p, x - S(13), y - S(13), S(26), S(26));
    }
}

/// <summary>Quadro branco com título.</summary>
sealed class Cartao : Panel
{
    readonly float _e;
    readonly Color _fora;
    public string Titulo;
    public Cartao(float e, string titulo, Color fora)
    {
        _e = e; Titulo = titulo; _fora = fora; BackColor = Cor.Cartao;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_fora);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var f = Forma.Redondo(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), 8 * _e)) using (var b = new SolidBrush(BackColor)) using (var p = new Pen(Cor.Borda)) { g.FillPath(b, f); g.DrawPath(p, f); }
        if (Titulo == "") return;
        using var forte = new Font(Font, FontStyle.Bold);
        TextRenderer.DrawText(g, Titulo, forte, new Point((int)(12 * _e), (int)(9 * _e)), Cor.Tinta, TextFormatFlags.NoPrefix);
    }
}

/// <summary>Janela suspensa com busca, para escolher um mapa.</summary>
sealed class EscolhaMapa : ToolStripDropDown
{
    readonly TextBox _busca = new() { BorderStyle = BorderStyle.FixedSingle };
    readonly ListBox _lista = new() { BorderStyle = BorderStyle.None, IntegralHeight = false };
    readonly List<(string Chave, string Texto)> _todos;
    public event Action<string?>? Escolheu;

    public EscolhaMapa(float e, Font fonte, int largura, List<(string, string)> mapas)
    {
        int S(float v) => (int)(v * e);
        _todos = mapas;
        var p = new Panel { Size = new Size(largura, S(380)), BackColor = Color.White, Font = fonte };
        var l = new Label { Text = "Digite o nome ou o código do mapa", AutoSize = true, ForeColor = Cor.Suave, Location = new Point(S(8), S(8)) };
        _busca.SetBounds(S(10), S(32), largura - S(20), S(28));
        _lista.SetBounds(S(10), S(68), largura - S(20), S(302));
        _lista.ItemHeight = S(24);
        p.Controls.AddRange(new Control[] { l, _busca, _lista });
        Padding = Padding.Empty; AutoSize = true;
        Items.Add(new ToolStripControlHost(p) { AutoSize = false, Size = p.Size, Margin = Padding.Empty, Padding = Padding.Empty });
        _busca.TextChanged += (_, _) => Filtrar();
        _busca.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.Down && _lista.Items.Count > 0) { _lista.Focus(); _lista.SelectedIndex = 0; k.Handled = true; }
            else if (k.KeyCode == Keys.Enter && _lista.Items.Count > 0) { if (_lista.SelectedIndex < 0) _lista.SelectedIndex = _busca.Text == "" ? 0 : Math.Min(1, _lista.Items.Count - 1); Pronto(); k.SuppressKeyPress = true; }
        };
        _lista.MouseClick += (_, m) => { if (_lista.IndexFromPoint(m.Location) >= 0) Pronto(); };
        _lista.KeyDown += (_, k) => { if (k.KeyCode == Keys.Enter) { Pronto(); k.SuppressKeyPress = true; } };
        Opened += (_, _) => _busca.Focus();
        Filtrar();
    }

    sealed class Linha { public string? Chave; public string Texto = ""; public override string ToString() => Texto; }

    void Filtrar()
    {
        string t = _busca.Text.Trim();
        _lista.BeginUpdate();
        _lista.Items.Clear();
        _lista.Items.Add(new Linha { Texto = "Todos os mapas" });
        foreach (var (k, x) in _todos) if (x.IndexOf(t, StringComparison.CurrentCultureIgnoreCase) >= 0) _lista.Items.Add(new Linha { Chave = k, Texto = x });
        _lista.EndUpdate();
    }

    void Pronto() { if (_lista.SelectedItem is not Linha l) return; Close(); Escolheu?.Invoke(l.Chave); }
}
