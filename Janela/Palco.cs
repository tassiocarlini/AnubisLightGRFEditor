using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EditorTamanho;

/// <summary>Régua de alturas: referência, original e editado no mesmo chão.</summary>
sealed class Palco : Control
{
    static readonly float[] Zooms = { 2f, 1.5f, 1f, 0.75f, 0.5f, 0.35f, 0.25f, 0.15f };
    readonly float _e;
    readonly Timer _relogio = new() { Interval = 40 };
    readonly System.Diagnostics.Stopwatch _tempo = System.Diagnostics.Stopwatch.StartNew();
    int _quadro = -1;
    float _zoom = 1;
    bool _arrastando;
    int _arrasteY, _arrastePct;

    public Visual? Original, Editado;
    public Referencia? Referencia;
    public int Acao, Porcento = 100;
    public bool Drop;
    public string Titulo = "", Caminho = "", Aviso = "";
    public Color Acento = Cor.Drops;
    public event Action? ComecouArraste;
    public event Action<int>? Arrastou;

    public Palco(float escala)
    {
        _e = escala;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        AccessibleName = "Comparação entre original e editado";
        _relogio.Tick += (_, _) => { int q = Atual(Editado); if (q != _quadro && Editado != null && Editado.Quadros(Acao) > 1) { _quadro = q; Invalidate(); } };
        _relogio.Start();
    }

    protected override void Dispose(bool d) { if (d) _relogio.Dispose(); base.Dispose(d); }

    int S(float v) => (int)(v * _e);
    int Atual(Visual? v) => v == null ? 0 : (int)(_tempo.ElapsedMilliseconds / v.Milissegundos(Acao)) % v.Quadros(Acao);
    int Chao => Height - S(84);
    float X(double fracao) => (float)(Width * fracao);
    const double XRef = .15, XOrig = .38, XEdit = .70;

    void EscolherZoom()
    {
        if (_arrastando) return;
        int alto = Math.Max(Referencia?.Altura ?? 0, Math.Max(Original?.Altura(Acao, false).Topo ?? 0, Editado?.Altura(Acao, false).Topo ?? 0));
        float cabe = (Chao - S(78)) / (float)Math.Max(1, alto) / _e;
        _zoom = Zooms.Where(z => z <= (Drop ? 2f : 1f)).FirstOrDefault(z => z <= cabe);
        if (_zoom == 0) _zoom = Zooms[Zooms.Length - 1];
    }

    Rectangle Alca()
    {
        if (Editado == null) return Rectangle.Empty;
        int topo = Editado.Altura(Acao, false).Topo;
        int y = Math.Max(S(52), Chao - (int)(topo * _zoom * _e) - S(16));
        return new Rectangle((int)X(XEdit) - S(36), y - S(5), S(72), S(10));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        EscolherZoom();
        float z = _zoom * _e;
        g.Clear(Cor.Ceu);
        using var tinta = new SolidBrush(Cor.Tinta);
        using var regua = new SolidBrush(Cor.Regua);
        using var pequena = new Font(Font.FontFamily, 8.5f);
        using var titulo = new Font(Font.FontFamily, 15f, FontStyle.Bold);
        using var negrito = new Font(Font, FontStyle.Bold);
        using (var risco = new Pen(Cor.Risco))
        {
            int passo = new[] { 25, 50, 100, 200, 500 }.First(p => p * z >= S(38) || p == 500);
            for (int n = passo; Chao - n * z > S(76); n += passo)
            {
                int y = Chao - (int)(n * z);
                g.DrawLine(risco, 0, y, Width, y);
                g.DrawString(n + " px", pequena, regua, S(10), y - S(17));
            }
        }
        using (var grama = new SolidBrush(Cor.Grama)) g.FillRectangle(grama, 0, Chao, Width, Height - Chao);
        using (var chao = new SolidBrush(Cor.Chao)) g.FillRectangle(chao, 0, Chao, Width, S(3));

        float tx = S(14);
        g.DrawString(Titulo, titulo, tinta, tx, S(8));
        g.DrawString(Caminho, pequena, regua, tx + S(3), S(38));
        if (Aviso != "")
        {
            using var meio = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(Aviso, Font, tinta, new RectangleF(S(40), S(60), Width - S(80), Chao - S(70)), meio);
        }
        if (Original == null || Editado == null) return;

        Referencia?.Desenhar(g, X(XRef), Chao, z);
        Original.Desenhar(g, Acao, Atual(Original), X(XOrig), Chao, z);
        Editado.Desenhar(g, Acao, Atual(Editado), X(XEdit), Chao, z);
        g.InterpolationMode = InterpolationMode.Default;
        g.PixelOffsetMode = PixelOffsetMode.Default;

        var (to, bo) = Original.Altura(Acao, Drop);
        var (te, be) = Editado.Altura(Acao, Drop);
        int yo = Chao - (int)(to * z);
        using (var tracejada = new Pen(Cor.Tinta, Math.Max(1, S(2))) { DashStyle = DashStyle.Dash }) g.DrawLine(tracejada, X(XOrig), yo, X(XEdit), yo);

        var a = Alca();
        using (var alca = new SolidBrush(Cor.Ambar)) { g.FillRectangle(tinta, a); a.Inflate(-S(2), -S(2)); g.FillRectangle(alca, a); }

        Legenda(XRef, Referencia?.Nome ?? "", (Referencia?.Altura ?? 0) + " px");
        Legenda(XOrig, "Original", to - bo + " px");
        Legenda(XEdit, "Editado", te - be + " px");
        if (_zoom != 1) g.DrawString("Visão em " + Math.Round(_zoom * 100) + "%", pequena, regua, Width - S(112), S(14));

        void Legenda(double f, string nome, string valor)
        {
            using var centro = new StringFormat { Alignment = StringAlignment.Center };
            // Item grande passa do chão; o fundo mantém a legenda legível.
            using (var fundo = new SolidBrush(Color.FromArgb(215, Cor.Grama))) g.FillRectangle(fundo, X(f) - S(48), Chao + S(31), S(96), S(48));
            g.DrawString(nome, negrito, tinta, X(f), Chao + S(34), centro);
            g.DrawString(valor, Font, tinta, X(f), Chao + S(55), centro);
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        var a = Alca();
        a.Inflate(S(12), S(14));
        if (e.Button != MouseButtons.Left || !a.Contains(e.Location)) return;
        _arrastando = true; _arrasteY = e.Y; _arrastePct = Porcento; Capture = true;
        ComecouArraste?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_arrastando)
        {
            var a = Alca();
            a.Inflate(S(12), S(14));
            Cursor = Editado != null && a.Contains(e.Location) ? Cursors.SizeNS : Cursors.Default;
            return;
        }
        int altura = Math.Max(8, Original?.Altura(Acao, Drop).Topo ?? 0);
        Arrastou?.Invoke(B.Entre(_arrastePct + B.Arred((_arrasteY - e.Y) / (_zoom * _e) / altura * 100), Ajuste.Minimo, Ajuste.Maximo));
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_arrastando) return;
        _arrastando = false; Capture = false; Invalidate();
    }
}
