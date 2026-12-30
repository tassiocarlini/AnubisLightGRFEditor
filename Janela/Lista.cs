using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace EditorTamanho;

/// <summary>Lista de sprites com caixa de marcar, miniatura e tamanho.</summary>
sealed class Lista : ListBox
{
    readonly float _e;
    readonly Dictionary<string, Bitmap?> _miniaturas = new();
    readonly Stack<Sprite> _fila = new();
    readonly HashSet<string> _pedidas = new();
    int _geracao;
    Font? _forte, _menor;
    GrfArquivo? _grf;

    public HashSet<string> Marcados { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Func<Sprite, (string Texto, bool Mudou)> Valor = _ => ("", false);
    public Func<Sprite, string> Nome = _ => "";
    public Color Acento = Cor.Drops, Claro = Cor.DropsClaro;
    int _sobre = -1;
    public event Action? MudouMarca;

    public Lista(float escala)
    {
        _e = escala;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = S(56);
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        DoubleBuffered = true;
        AccessibleName = "Sprites";
        new Thread(Trabalhar) { IsBackground = true, Priority = ThreadPriority.BelowNormal }.Start();
    }

    int S(float v) => (int)(v * _e);
    public Sprite? Atual => SelectedItem as Sprite;

    public void Trocar(GrfArquivo grf)
    {
        lock (_fila) { _fila.Clear(); _pedidas.Clear(); _geracao++; _grf = grf; }
        foreach (var b in _miniaturas.Values) b?.Dispose();
        _miniaturas.Clear();
        Marcados.Clear();
    }

    public void Mostrar(IEnumerable<Sprite> sprites, string? manter)
    {
        var l = sprites.ToArray();
        BeginUpdate();
        Items.Clear();
        Items.AddRange(l);
        EndUpdate();
        int i = Array.FindIndex(l, s => s.CaminhoAct == manter);
        if (l.Length > 0) SelectedIndex = Math.Max(0, i);
    }

    void Trabalhar()
    {
        while (true)
        {
            Sprite s; int geracao; GrfArquivo grf;
            lock (_fila)
            {
                while (_fila.Count == 0) Monitor.Wait(_fila);
                s = _fila.Pop(); geracao = _geracao; grf = _grf!;
            }
            Bitmap? b = null;
            try
            {
                if (s.CaminhoSpr != null)
                    using (var v = new Visual(grf.Ler(s.CaminhoAct), new Spr(grf.Ler(s.CaminhoSpr)))) b = v.Miniatura(S(40), s.Grupo == Grupo.Drop);
            }
            catch (Exception x) when (x is GrfException or IOException or ArgumentException or OutOfMemoryException) { }
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (geracao != _geracao) { b?.Dispose(); return; }
                    _miniaturas[s.CaminhoAct] = b;
                    int i = Items.IndexOf(s);
                    if (i >= TopIndex && i <= TopIndex + Height / ItemHeight + 1) Invalidate(GetItemRectangle(i));
                }));
            }
            catch (InvalidOperationException) { b?.Dispose(); if (IsDisposed) return; }
        }
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count) return;
        var s = (Sprite)Items[e.Index];
        bool escolhido = (e.State & DrawItemState.Selected) != 0;
        using var tela = new Bitmap(Math.Max(1, e.Bounds.Width), Math.Max(1, e.Bounds.Height), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(tela))
        {
            // DrawString, e não TextRenderer: em um Bitmap o TextRenderer sai borrado no Windows.
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            int h = e.Bounds.Height, w = e.Bounds.Width;
            g.Clear(escolhido ? Claro : e.Index == _sobre ? Cor.Misturar(Color.White, Claro, .5) : Color.White);
            if (escolhido) using (var b0 = new SolidBrush(Acento)) g.FillRectangle(b0, 0, 0, S(4), h);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int lado = S(18);
            bool marcado = Marcados.Contains(s.CaminhoAct);
            using (var caixa = Forma.Redondo(new RectangleF(S(13), (h - lado) / 2, lado, lado), S(4)))
            {
                using (var b1 = new SolidBrush(marcado ? Acento : Color.White)) g.FillPath(b1, caixa);
                using (var p1 = new Pen(marcado ? Acento : Color.FromArgb(0x8A, 0x97, 0xAC), 1.4f * _e)) g.DrawPath(p1, caixa);
            }
            if (marcado) using (var v = new Pen(Color.White, 2.2f * _e)) g.DrawLines(v, new[] { new PointF(S(13) + lado * .24f, h / 2f), new PointF(S(13) + lado * .43f, h / 2f + lado * .2f), new PointF(S(13) + lado * .77f, h / 2f - lado * .22f) });
            if (_miniaturas.TryGetValue(s.CaminhoAct, out var b)) { if (b != null) g.DrawImage(b, S(42), (h - b.Height) / 2, b.Width, b.Height); }
            else lock (_fila) if (_pedidas.Add(s.CaminhoAct)) { _fila.Push(s); Monitor.Pulse(_fila); }
            var (texto, mudou) = Valor(s);
            _forte ??= new Font(Font, FontStyle.Bold);
            _menor ??= new Font(Font.FontFamily, 8.5f);
            int lt = (int)Math.Ceiling(g.MeasureString(texto, _forte, 999, StringFormat.GenericTypographic).Width) + S(16), x0 = S(92), lw = Math.Max(1, w - x0 - lt - S(16));
            string nome = Nome(s);
            if (nome == "") Escrever(g, s.Nome, _forte, Cor.Tinta, new RectangleF(x0, 0, lw, h), StringAlignment.Near);
            else
            {
                int a1 = _forte.Height + S(1), a2 = _menor.Height + S(1), y = (h - a1 - a2) / 2;
                Escrever(g, nome, _forte, Cor.Tinta, new RectangleF(x0, y, lw, a1), StringAlignment.Near);
                Escrever(g, s.Nome, _menor, Cor.Suave, new RectangleF(x0, y + a1, lw, a2), StringAlignment.Near);
            }
            var pilula = new Rectangle(w - lt - S(8), (h - S(24)) / 2, lt, S(24));
            if (mudou) using (var f = Forma.Redondo(pilula, S(12))) using (var b2 = new SolidBrush(Cor.AmbarClaro)) g.FillPath(b2, f);
            Escrever(g, texto, mudou ? _forte : Font, mudou ? Cor.AmbarTinta : Cor.Suave, pilula, StringAlignment.Center);
        }
        e.Graphics.DrawImageUnscaled(tela, e.Bounds.Location);
        if (escolhido && Focused) ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds);
    }

    static void Escrever(Graphics g, string t, Font f, Color c, RectangleF r, StringAlignment lado)
    {
        using var forma = new StringFormat(StringFormat.GenericTypographic) { Alignment = lado, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var b = new SolidBrush(c);
        g.DrawString(t, f, b, r, forma);
    }

    void Alternar(int i)
    {
        var s = (Sprite)Items[i];
        if (!Marcados.Remove(s.CaminhoAct)) Marcados.Add(s.CaminhoAct);
        Invalidate(GetItemRectangle(i));
        MudouMarca?.Invoke();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int i = IndexFromPoint(e.Location);
        if (e.Button == MouseButtons.Left && e.X < S(40) && i >= 0 && i < Items.Count && GetItemRectangle(i).Contains(e.Location)) { Alternar(i); return; }
        base.OnMouseDown(e);
    }

    protected override void WndProc(ref Message m)
    {
        // Clicar na caixa marca sem trocar o sprite aberto.
        if ((m.Msg == 0x201 || m.Msg == 0x203) && (short)((long)m.LParam & 0xffff) < S(40))
        {
            var p = new Point((short)((long)m.LParam & 0xffff), (short)((long)m.LParam >> 16 & 0xffff));
            int i = IndexFromPoint(p);
            if (i >= 0 && i < Items.Count && GetItemRectangle(i).Contains(p)) { Focus(); Alternar(i); return; }
        }
        base.WndProc(ref m);
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Sobre(IndexFromPoint(e.Location)); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Sobre(-1); }
    void Sobre(int i)
    {
        if (i == _sobre) return;
        int antes = _sobre; _sobre = i;
        foreach (int k in new[] { antes, i }) if (k >= 0 && k < Items.Count) Invalidate(GetItemRectangle(k));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Space && SelectedIndex >= 0) { Alternar(SelectedIndex); e.Handled = e.SuppressKeyPress = true; }
        base.OnKeyDown(e);
    }
}
