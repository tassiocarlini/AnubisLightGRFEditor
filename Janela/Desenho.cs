using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace EditorTamanho;

static class Cor
{
    static Color C(int rgb) => Color.FromArgb(255, rgb >> 16 & 255, rgb >> 8 & 255, rgb & 255);
    public static readonly Color Topo = C(0x161C2B), Fundo = C(0xE9EEF5), Cartao = Color.White, Borda = C(0xCBD5E3), Tinta = C(0x1B2333), Suave = C(0x566278),
        // cada seção tem a sua cor, usada na aba, no slider, nas setas e na seleção
        Monstros = C(0xB4232F), MonstrosClaro = C(0xFBE9EA), Drops = C(0x0A736E), DropsClaro = C(0xDFF3F1),
        // âmbar: tudo o que foi alterado, e salvar
        Ambar = C(0xF5B324), AmbarClaro = C(0xFFE9B0), AmbarTinta = C(0x5C3A00),
        Ceu = C(0xD5E5F2), Risco = C(0xB9CDE0), Grama = C(0x93B874), Chao = C(0x5F8544), Regua = C(0x3D5375);
    public static Color Misturar(Color a, Color b, double k) => Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
}

/// <summary>Um sprite pronto para desenhar. As imagens são abertas na primeira vez que aparecem.</summary>
sealed class Visual : IDisposable
{
    readonly Dictionary<int, Bitmap> _imagens = new();
    readonly Spr? _spr;
    public ActLeitura Act { get; }

    public Visual(byte[] act, Spr? spr) { Act = new ActLeitura(act); _spr = spr; }

    public static Bitmap ParaBitmap(byte[] bgra, int l, int a)
    {
        var b = new Bitmap(l, a, PixelFormat.Format32bppArgb);
        var t = b.LockBits(new Rectangle(0, 0, l, a), ImageLockMode.WriteOnly, b.PixelFormat);
        for (int y = 0; y < a; y++) Marshal.Copy(bgra, y * l * 4, t.Scan0 + y * t.Stride, l * 4);
        b.UnlockBits(t);
        return b;
    }

    Bitmap? Imagem(int tipo, int i)
    {
        if (_spr == null || !_spr.Existe(tipo, i)) return null;
        int chave = i * 2 + tipo;
        if (_imagens.TryGetValue(chave, out var b)) return b;
        var (l, a) = _spr.Dimensao(tipo, i);
        return l == 0 || a == 0 ? null : _imagens[chave] = ParaBitmap(_spr.Bgra(tipo, i), l, a);
    }

    public List<Camada> Quadro(int acao, int quadro)
    {
        if (Act.Acoes.Count == 0) return new();
        var q = Act.Acoes[Math.Min(acao, Act.Acoes.Count - 1)];
        return q.Count == 0 ? new() : q[quadro % q.Count];
    }

    public int Quadros(int acao) => Act.Acoes.Count == 0 ? 1 : Math.Max(1, Act.Acoes[Math.Min(acao, Act.Acoes.Count - 1)].Count);
    public double Milissegundos(int acao) => acao < Act.Velocidades.Count && Act.Velocidades[acao] > 0 ? Math.Max(30, Act.Velocidades[acao] * 25) : 100;

    /// <summary>Topo e base visíveis do primeiro quadro, em pixels acima do chão.</summary>
    public (int Topo, int Base) Altura(int acao, bool semMarcador)
    {
        var camadas = Quadro(acao, 0).Where(c => _spr != null && _spr.Existe(c.Tipo, c.Imagem)).ToList();
        if (semMarcador && camadas.Any(c => c.Tipo == 0)) camadas = camadas.Where(c => c.Tipo == 0).ToList();
        double topo = double.MinValue, fundo = double.MaxValue;
        foreach (var c in camadas)
        {
            var m = _spr!.Medir(c.Tipo, c.Imagem);
            if (m.Vazia) continue;
            double e = Math.Abs(c.EscalaY), meio = m.Altura / 2.0;
            topo = Math.Max(topo, -(c.Y + (m.Topo - meio) * e));
            fundo = Math.Min(fundo, -(c.Y + (m.Base - meio) * e));
        }
        return topo < fundo ? (0, 0) : (B.Arred(topo), B.Arred(fundo));
    }

    public void Desenhar(Graphics g, int acao, int quadro, float x, float chao, float zoom, bool semMarcador = false, int dx = 0, int dy = 0)
    {
        var camadas = Quadro(acao, quadro);
        bool soIndexadas = semMarcador && camadas.Any(c => c.Tipo == 0 && c.Imagem >= 0);
        foreach (var c in camadas)
        {
            if (c.Imagem < 0 || c.A == 0 || soIndexadas && c.Tipo != 0) continue;
            var b = Imagem(c.Tipo, c.Imagem);
            if (b == null) continue;
            var antes = g.Save();
            g.TranslateTransform(x + (c.X + dx) * zoom, chao + (c.Y + dy) * zoom);
            if (c.Giro != 0) g.RotateTransform(c.Giro);
            g.ScaleTransform((c.Espelho ? -1 : 1) * (Zero(c.EscalaX) * zoom), Zero(c.EscalaY) * zoom);
            g.InterpolationMode = Math.Abs(c.EscalaY * zoom) < 0.7 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TranslateTransform(-b.Width / 2f, -b.Height / 2f);
            var destino = new Rectangle(0, 0, b.Width, b.Height);
            if (c.R == 255 && c.G == 255 && c.Bl == 255 && c.A == 255) g.DrawImage(b, destino, 0, 0, b.Width, b.Height, GraphicsUnit.Pixel);
            else
            {
                using var at = new ImageAttributes();
                at.SetColorMatrix(new ColorMatrix { Matrix00 = c.R / 255f, Matrix11 = c.G / 255f, Matrix22 = c.Bl / 255f, Matrix33 = c.A / 255f });
                g.DrawImage(b, destino, 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, at);
            }
            g.Restore(antes);
        }
        static float Zero(float v) => Math.Abs(v) < 0.001f ? 0.001f : v;
    }

    /// <summary>Miniatura do primeiro quadro, centralizada.</summary>
    public Bitmap Miniatura(int lado, bool semMarcador)
    {
        var s = new Bitmap(lado, lado, PixelFormat.Format32bppArgb);
        var camadas = Quadro(0, 0).Where(c => _spr != null && _spr.Existe(c.Tipo, c.Imagem)).ToList();
        if (semMarcador && camadas.Any(c => c.Tipo == 0)) camadas = camadas.Where(c => c.Tipo == 0).ToList();
        if (camadas.Count == 0) return s;
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var c in camadas)
        {
            var (l, a) = _spr!.Dimensao(c.Tipo, c.Imagem);
            float w = l * Math.Abs(c.EscalaX) / 2, h = a * Math.Abs(c.EscalaY) / 2;
            x0 = Math.Min(x0, c.X - w); x1 = Math.Max(x1, c.X + w); y0 = Math.Min(y0, c.Y - h); y1 = Math.Max(y1, c.Y + h);
        }
        float zoom = Math.Min(2f, Math.Min(lado / Math.Max(1, x1 - x0), lado / Math.Max(1, y1 - y0)));
        using var g = Graphics.FromImage(s);
        Desenhar(g, 0, 0, lado / 2f - (x0 + x1) / 2 * zoom, lado / 2f - (y0 + y1) / 2 * zoom, zoom, semMarcador);
        return s;
    }

    public void Dispose() { foreach (var b in _imagens.Values) b.Dispose(); _imagens.Clear(); }
}

/// <summary>Personagem ao lado, para comparar alturas.</summary>
sealed class Referencia : IDisposable
{
    static readonly string[] Desenho =
    {
        "....GGGG....", "...GggggG...", "..GggggggG..", "..GgssssgG..", "..GsessesG..", "..GssssssG..", "...GssssG.w.", "...GGGGGG.w.", "..GggggggGw.", ".GggggggggG.", ".GgggggggssG",
        ".GggggggGwG.", ".GggggggG.w.", ".GggggggG.w.", ".GggggggG.w.", ".GGGGGGGG.w.", "...ll.ll..w.", "...ll.ll..w.", "...ll.ll..w.", "...ll.ll..w.", "..bbb.bbb.w.", "..bbb.bbb.w."
    };
    readonly Bitmap? _proprio;
    readonly Visual? _corpo, _cabeca;
    readonly int _dx, _dy;
    public string Nome { get; }
    public int Altura { get; }

    public Referencia(GrfArquivo? grf)
    {
        if (grf != null)
            try
            {
                const string Corpo = @"data\sprite\인간족\몸통\남\초보자_남", Cabeca = @"data\sprite\인간족\머리통\남\1_남";
                if (grf.Buscar(Corpo + ".act") != null && grf.Buscar(Corpo + ".spr") != null && grf.Buscar(Cabeca + ".act") != null && grf.Buscar(Cabeca + ".spr") != null)
                {
                    _corpo = new Visual(grf.Ler(Corpo + ".act"), new Spr(grf.Ler(Corpo + ".spr")));
                    _cabeca = new Visual(grf.Ler(Cabeca + ".act"), new Spr(grf.Ler(Cabeca + ".spr")));
                    if (_corpo.Act.Encaixes[0][0] is { } a && _cabeca.Act.Encaixes[0][0] is { } b) { _dx = a.X - b.X; _dy = a.Y - b.Y; }
                    var (t, f) = _cabeca.Altura(0, false);
                    Altura = Math.Max(_corpo.Altura(0, false).Topo, t - _dy);
                    Nome = "Aprendiz";
                    if (Altura > 20) return;
                }
            }
            catch (Exception x) when (x is GrfException or ArgumentException or IndexOutOfRangeException) { }
        _corpo = _cabeca = null;
        Nome = "Referência"; Altura = 110;
        _proprio = new Bitmap(12, 22);
        for (int y = 0; y < 22; y++)
            for (int x = 0; x < 12; x++)
                _proprio.SetPixel(x, y, Desenho[y][x] switch { 'G' => Color.FromArgb(0x5a, 0x2f, 0x1c), 'g' => Color.FromArgb(0xc9, 0x71, 0x3a), 's' => Color.FromArgb(0xf0, 0xc9, 0xa0), 'e' => Cor.Tinta, 'w' => Color.FromArgb(0x7a, 0x5a, 0x34), 'l' => Cor.Suave, 'b' => Color.FromArgb(0x33, 0x26, 0x1c), _ => Color.Transparent });
    }

    public void Desenhar(Graphics g, float x, float chao, float zoom)
    {
        if (_corpo != null) { _corpo.Desenhar(g, 0, 0, x, chao, zoom); _cabeca!.Desenhar(g, 0, 0, x, chao, zoom, false, _dx, _dy); return; }
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_proprio!, new Rectangle((int)(x - 30 * zoom), (int)(chao - 110 * zoom), (int)(60 * zoom), (int)(110 * zoom)), 0, 0, 12, 22, GraphicsUnit.Pixel);
    }

    public void Dispose() { _proprio?.Dispose(); _corpo?.Dispose(); _cabeca?.Dispose(); }
}
