using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace EditorTamanho;

/// <summary>
/// Nomes de monstros, itens e mapas. Ordem de confiança: dados da própria GRF,
/// pasta do jogo e, no que faltar, a base embutida (derivada do rAthena).
/// </summary>
public sealed class Catalogo
{
    public sealed class Monstro { public string Nome = ""; public HashSet<string> Mapas = new(); }

    static readonly Dictionary<string, Monstro> BaseMonstros = new();
    static readonly Dictionary<string, string> BaseItens = new(), BaseMapas = new();

    readonly Dictionary<string, Monstro> _monstros = new();
    readonly Dictionary<string, string> _itens = new(), _mapas = new();

    /// <summary>De onde vieram os mapas dos monstros.</summary>
    public bool MapasDaGrf { get; private set; }
    public bool NomesDoJogo => _itens.Count > 0;

    static Catalogo()
    {
        using var r = typeof(Catalogo).Assembly.GetManifestResourceStream("base.txt.gz");
        if (r == null) return;
        using var t = new StreamReader(new GZipStream(r, CompressionMode.Decompress), Encoding.UTF8);
        for (string? l; (l = t.ReadLine()) != null;)
        {
            var c = l.Split('|');
            if (c[0] == "M") BaseMonstros[c[1]] = new Monstro { Nome = c[2], Mapas = new(c[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) };
            else if (c[0] == "I") BaseItens[c[1]] = c[2];
            else if (c[2] != "") BaseMapas[c[1]] = c[2];
        }
    }

    public Catalogo(GrfArquivo? grf, string? pastaDoJogo)
    {
        if (grf != null)
        {
            Tentar(() => LerNavegacao(grf));
            Tentar(() => LerTabelaDeMapas(grf));
            Tentar(() => LerPasta(Path.GetDirectoryName(grf.Caminho)!));
        }
        if (!string.IsNullOrEmpty(pastaDoJogo)) Tentar(() => LerPasta(pastaDoJogo!));
    }

    // Dado extra que falha não pode impedir a edição.
    static void Tentar(Action a) { try { a(); } catch (Exception x) when (x is GrfException or IOException or UnauthorizedAccessException or ArgumentException) { } }

    // ---------- fontes ----------

    void LerNavegacao(GrfArquivo grf)
    {
        const string Lua = @"data\luafiles514\lua files\";
        var arquivos = grf.Entradas.Where(e => e.Arquivo && e.Caminho.StartsWith(Lua + @"navigation\navi_mob", StringComparison.OrdinalIgnoreCase) && e.Caminho.EndsWith(".lub", StringComparison.OrdinalIgnoreCase)).Select(e => e.Caminho).ToList();
        if (arquivos.Count == 0) return;
        var sprites = new Dictionary<int, string>();
        Tentar(() =>
        {
            var l = new LuaLeitor();
            l.Executar(grf.Ler(Lua + @"datainfo\npcidentity.lub")); l.Executar(grf.Ler(Lua + @"datainfo\jobname.lub"));
            foreach (var t in l.Globais.Values.OfType<LuaTabela>()) foreach (var i in t.Itens) if (i.Key is double id && i.Value is string s) sprites[(int)id] = s.ToLowerInvariant();
        });
        foreach (var a in arquivos)
            Tentar(() =>
            {
                foreach (var (mapa, id, nome, sprite) in Linhas(grf.Ler(a)))
                {
                    if (mapa == "") continue;
                    MapasDaGrf = true;
                    foreach (var chave in new[] { sprite.ToLowerInvariant(), sprites.TryGetValue(id, out var s) ? s : "" }.Where(k => k != "").Distinct())
                    {
                        if (!_monstros.TryGetValue(chave, out var m)) _monstros[chave] = m = new Monstro();
                        if (m.Nome == "" && !nome.StartsWith("~")) m.Nome = nome;
                        m.Mapas.Add(mapa.ToLowerInvariant());
                    }
                }
            });
    }

    /// <summary>Linhas {"mapa", n, 300|301, id, "nome", "sprite", nível, …} de um navi_mob.</summary>
    public static IEnumerable<(string Mapa, int Id, string Nome, string Sprite)> Linhas(byte[] d)
    {
        if (LuaLeitor.Compilado(d))
        {
            var l = new LuaLeitor();
            l.Executar(d);
            foreach (var t in l.Globais.Values.OfType<LuaTabela>())
                foreach (var x in t.Itens.Values.OfType<LuaTabela>())
                    if (x[1] is string mapa && x[4] is double id && x[5] is string nome && x[6] is string sprite) yield return (mapa, (int)((long)id & 0xffff), nome, sprite);
            yield break;
        }
        // Servidores próprios costumam distribuir este arquivo em texto.
        string s = LuaLeitor.Decodificar(d, 0, d.Length);
        foreach (Match m in Regex.Matches(s, "\\{\\s*\"([^\"]*)\"\\s*,\\s*\\d+\\s*,\\s*30[01]\\s*,\\s*(\\d+)\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*,\\s*\"([^\"]*)\""))
            if (long.TryParse(m.Groups[2].Value, out long id)) yield return (m.Groups[1].Value, (int)(id & 0xffff), m.Groups[3].Value.Replace("\\\"", "\""), m.Groups[4].Value);
    }

    void LerTabelaDeMapas(GrfArquivo grf)
    {
        const string T = @"data\mapnametable.txt";
        if (grf.Buscar(T) == null) return;
        var d = grf.Ler(T);
        foreach (var l in LuaLeitor.Decodificar(d, 0, d.Length).Split('\n'))
        {
            var c = l.Split('#');
            if (c.Length > 1 && !l.StartsWith("//")) PorMapa(c[0], c[1]);
        }
    }

    void PorMapa(string arquivo, string nome)
    {
        string k = arquivo.Trim().ToLowerInvariant();
        if (k.EndsWith(".rsw")) k = k.Substring(0, k.Length - 4);
        if (nome.Trim() != "" && !_mapas.ContainsKey(k)) _mapas[k] = nome.Trim();
    }

    void LerPasta(string pasta)
    {
        string sis = Path.Combine(pasta, "System");
        if (!Directory.Exists(sis)) sis = pasta;
        foreach (var n in new[] { "mapInfo_ptBR.lub", "mapInfo.lub" })
            Tentar(() =>
            {
                string a = Path.Combine(sis, n);
                if (!File.Exists(a)) return;
                var l = new LuaLeitor(); l.Executar(File.ReadAllBytes(a));
                foreach (var t in l.Globais.Values.OfType<LuaTabela>()) foreach (var i in t.Itens) if (i.Key is string k && i.Value is LuaTabela x) PorMapa(k, x.Texto("displayName"));
            });
        if (_itens.Count > 0) return;
        // O cliente pode ter vários iteminfo antigos; vale o primeiro que tiver itens.
        var ordem = new[] { "iteminfo_new.lub", "iteminfo_true.lub", "itemInfo.lub", "itemInfo.lua" }.Select(n => Path.Combine(sis, n))
            .Concat(Directory.GetFiles(sis, "iteminfo*.lu*").OrderByDescending(f => new FileInfo(f).LastWriteTimeUtc));
        foreach (var a in ordem.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase)) { Tentar(() => LerItens(File.ReadAllBytes(a))); if (_itens.Count > 100) return; }
    }

    void LerItens(byte[] d)
    {
        var varios = new Dictionary<string, int>();
        void Por(string sprite, string nome)
        {
            string k = sprite.ToLowerInvariant();
            if (k == "" || nome == "") return;
            if (!_itens.TryGetValue(k, out var ja)) _itens[k] = nome;
            else if (ja != nome) varios[k] = varios.TryGetValue(k, out int n) ? n + 1 : 1;
        }
        // Um sprite pode servir a muitos itens, como o das cartas.
        void Fechar() { foreach (var v in varios) if (v.Value > 2) _itens[v.Key] += $" e mais {v.Value}"; }
        if (LuaLeitor.Compilado(d))
        {
            var l = new LuaLeitor(); l.Executar(d);
            foreach (var t in l.Globais.Values.OfType<LuaTabela>()) foreach (var i in t.Itens.Values.OfType<LuaTabela>()) Por(i.Texto("identifiedResourceName"), i.Texto("identifiedDisplayName"));
            Fechar();
            foreach (var t in l.Globais.Values.OfType<LuaTabela>()) foreach (var i in t.Itens) if (i.Key is double id && i.Value is LuaTabela x && x.Texto("identifiedDisplayName") is { Length: > 0 } n && !_itens.ContainsKey(id.ToString())) _itens[id.ToString()] = n;
            return;
        }
        string s = LuaLeitor.Decodificar(d, 0, d.Length);
        foreach (Match m in Regex.Matches(s, "[^n]identifiedDisplayName\\s*=\\s*\"([^\"]*)\"\\s*,\\s*identifiedResourceName\\s*=\\s*\"([^\"]*)\"")) Por(m.Groups[2].Value, m.Groups[1].Value);
        Fechar();
    }

    // ---------- consultas ----------

    static string SemNumero(string s) => s.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_');

    /// <summary>Nome para mostrar, ou vazio.</summary>
    public string Nome(Sprite s)
    {
        string k = s.Nome.ToLowerInvariant();
        if (s.Grupo == Grupo.Drop) return _itens.Pegar(k) ?? BaseItens.Pegar(k) ?? "";
        string n = _monstros.Pegar(k)?.Nome ?? "";
        return n != "" ? n : BaseMonstros.Pegar(k)?.Nome ?? "";
    }

    /// <summary>Mapas onde o monstro aparece. Variações numeradas usam os do sprite principal.</summary>
    public HashSet<string> Mapas(Sprite s)
    {
        if (s.Grupo != Grupo.Ads) return Nenhum;
        foreach (var k in new[] { s.Nome.ToLowerInvariant(), SemNumero(s.Nome.ToLowerInvariant()) })
        {
            if (_monstros.Pegar(k)?.Mapas is { Count: > 0 } a) return a;
            if (BaseMonstros.Pegar(k)?.Mapas is { Count: > 0 } b) return b;
        }
        return Nenhum;
    }

    static readonly HashSet<string> Nenhum = new();

    public string NomeDoMapa(string mapa)
    {
        string n = _mapas.Pegar(mapa) ?? BaseMapas.Pegar(mapa) ?? "";
        if (mapa.StartsWith("inst:")) return n;
        return n == "" ? mapa : $"{n} ({mapa})";
    }
}
