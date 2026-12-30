using System.Diagnostics;

namespace EditorTamanho;

static class Testes
{
    static int ok, falhas;
    static void Ver(string nome, bool certo) { if (certo) ok++; else falhas++; Console.WriteLine((certo ? "ok     " : "FALHOU ") + nome); }
    static bool Lanca<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
    static Dictionary<string, string> Hashes(string g) { var x = GrfArquivo.Abrir(g); return x.Entradas.ToDictionary(e => e.Caminho, e => B.Hash(x.Ler(e.Caminho))); }
    static bool Iguais(Dictionary<string, string> a, Dictionary<string, string> b) => a.Count == b.Count && a.All(h => b[h.Key] == h.Value);
    static bool Mudaram(Dictionary<string, string> a, Dictionary<string, string> b, params string[] quais) => b.Where(h => a[h.Key] != h.Value).Select(h => h.Key).ToHashSet().SetEquals(quais);

    /// <summary>GRF 0x300 com mais de 4 GB, montada por fora (veja grande.py).</summary>
    static int Grande(string grf, string foto)
    {
        const string Ads = @"data\sprite\몬스터\timeholder2.act", Exp = @"data\sprite\아이템\EXP1.act", ExpSpr = @"data\sprite\아이템\EXP1.spr";
        long tamanho = new FileInfo(grf).Length;
        var antes = Hashes(grf);
        Ver($"abre {tamanho / 1073741824.0:0.00} GB e lê os {antes.Count} arquivos", antes.Count > 4000 && tamanho > uint.MaxValue);
        var p = Projeto.Abrir(grf);
        Ver("posições passam de 4 GB", p.Grf.Buscar(Ads)!.Posicao > uint.MaxValue);
        p.ProcurarMarcadores(); string ssr = p.Marcadores[2].Id;
        p.Ajustar(Ads, new(150, 0)); p.Ajustar(Exp, new(200, 0, ssr));
        p.Grf.AoGravar = e => { if (e == "antes de confirmar") Process.Start("cp", $"--sparse=always {grf} {foto}").WaitForExit(); };
        p.Salvar();
        Ver("salva só os 3 arquivos", Mudaram(antes, Hashes(grf), Ads, Exp, ExpSpr));
        Ver("queda antes de confirmar: tudo original", Iguais(antes, Hashes(foto)));
        p = Projeto.Abrir(grf);
        Ver("reabrir lembra os ajustes", p.AjusteDe(Ads).Porcento == 150 && p.AjusteDe(Exp).Marca == ssr);
        for (int i = 0; i < 5; i++) { p.Ajustar(Ads, new(110 + i, 0)); p.Salvar(); }
        Ver($"6 salvamentos: cresce {(new FileInfo(grf).Length - tamanho) / 1024} KB", new FileInfo(grf).Length - tamanho < 2 << 20);
        p.Ajustar(Ads, Ajuste.Original); p.Ajustar(Exp, Ajuste.Original); p.Salvar();
        Ver("voltar ao original devolve tudo idêntico", Iguais(antes, Hashes(grf)));
        p.Ajustar(Ads, new(150, 0)); p.Salvar(); // fica assim para a conferência por fora
        Console.WriteLine($"\n{ok} ok, {falhas} falhas");
        return falhas == 0 ? 0 : 1;
    }

    static int Main(string[] args)
    {
        if (args.Length > 1) return Grande(args[0], args[1]);
        string origem = args[0], pasta = Path.Combine(Path.GetTempPath(), "motor" + Process.GetCurrentProcess().Id), grf = Path.Combine(pasta, "t.grf");
        Directory.CreateDirectory(pasta);
        void Limpar() { File.Copy(origem, grf, true); if (Directory.Exists(grf + ".originais")) Directory.Delete(grf + ".originais", true); }
        const string M = @"data\sprite\몬스터\", I = @"data\sprite\아이템\";
        const string Ads = M + "timeholder2.act", Bau = I + "보물상자.act", Exp = I + "EXP1.act", Eter = I + "etel_dust.act";
        string Spr_(string a) => a.Substring(0, a.Length - 4) + ".spr";

        Limpar();
        var antes = Hashes(grf);
        Ver($"lê os {antes.Count} arquivos", antes.Count > 0);
        var p = Projeto.Abrir(grf);
        Ver($"lista {p.Sprites.Count(s => s.Grupo == Grupo.Ads)} monstros e {p.Sprites.Count(s => s.Grupo == Grupo.Drop)} itens", p.Sprites.Count > 0);
        int bons = 0, lidos = 0, sprs = 0;
        foreach (var s in p.Sprites)
        {
            var o = p.Grf.Ler(s.CaminhoAct);
            if (ActTamanho.Aplicar(o, Ajuste.Original).SequenceEqual(o)) bons++;
            if (new ActLeitura(o).Acoes.Sum(a => a.Sum(q => q.Count)) == ActTamanho.ContarCamadas(o)) lidos++;
        }
        Ver($"100% devolve bytes idênticos em {bons} de {p.Sprites.Count} .act", bons == p.Sprites.Count);
        Ver($"a prévia lê {lidos} de {p.Sprites.Count} .act", lidos == p.Sprites.Count);
        var comSpr = p.Sprites.Where(s => s.CaminhoSpr != null).ToList(); var ruins = new List<string>();
        foreach (var s in comSpr) try { new Spr(p.Grf.Ler(s.CaminhoSpr!)); sprs++; } catch (GrfException x) { ruins.Add(s.Nome + ": " + x.Message); }
        Ver($"abre {sprs} de {comSpr.Count} .spr {string.Join("; ", ruins.Take(3))}", sprs == comSpr.Count);

        p.Ajustar(Ads, new(150, 0)); p.Ajustar(Bau, new(200, 3));
        Ver("ajustar não altera a GRF", Iguais(antes, Hashes(grf)));
        p.Salvar();
        Ver("salvar muda só os 2 sprites", Mudaram(antes, Hashes(grf), Ads, Bau));
        p = Projeto.Abrir(grf);
        Ver("reabrir lembra 150% e 200%/+3", p.AjusteDe(Ads) == new Ajuste(150, 0) && p.AjusteRapido(Bau) == new Ajuste(200, 3));
        for (int i = 0; i < 20; i++) { p.Ajustar(Ads, new(110 + i, 0)); p.Salvar(); p = Projeto.Abrir(grf); }
        long cresceu = new FileInfo(grf).Length - new FileInfo(origem).Length;
        Ver($"20 salvamentos seguidos: GRF cresce {cresceu / 1024} KB", cresceu < 1024 * 1024);
        p.Ajustar(Ads, Ajuste.Original); p.Ajustar(Bau, Ajuste.Original); p.Salvar();
        Ver("voltar ao original devolve tudo idêntico", Iguais(antes, Hashes(grf)));

        foreach (var etapa in new[] { "dados", "indice", "antes de confirmar" })
        {
            Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0)); p.Ajustar(Bau, new(150, 0));
            p.Grf.AoGravar = e => { if (e == etapa) throw new IOException("disco cheio (simulado)"); };
            bool caiu = Lanca<IOException>(() => p.Salvar());
            Ver($"erro em '{etapa}': GRF intacta", caiu && new FileInfo(grf).Length == new FileInfo(origem).Length && Iguais(antes, Hashes(grf)));
            p.Grf.AoGravar = null; p.Salvar();
            Ver("  e salva na segunda tentativa", Projeto.Abrir(grf).AjusteDe(Ads).Porcento == 150);
            Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0));
            string foto = Path.Combine(pasta, "queda.grf");
            p.Grf.AoGravar = e => { if (e == etapa) Process.Start("cp", $"{grf} {foto}").WaitForExit(); };
            p.Salvar();
            Ver($"queda em '{etapa}': GRF abre com tudo original", Iguais(antes, Hashes(foto)));
        }

        Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0)); p.Salvar();
        string g150 = Path.Combine(pasta, "150.grf"); File.Copy(grf, g150, true);
        p.Ajustar(Ads, new(200, 0)); p.Salvar(); File.Copy(g150, grf, true);
        p = Projeto.Abrir(grf);
        Ver("queda entre registro e GRF: ainda reconhece 150% e o original", p.AjusteDe(Ads).Porcento == 150 && B.Hash(p.Original(Ads)) == antes[Ads]);

        Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0));
        File.AppendAllText(grf, "x");
        Ver("recusa salvar se outro programa mudou a GRF, duas vezes", Lanca<GrfException>(() => p.Salvar()) && Lanca<GrfException>(() => p.Salvar()));
        Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0));
        using (new FileStream(grf, FileMode.Open, FileAccess.Read, FileShare.None)) Ver("avisa se a GRF está em uso", Lanca<GrfException>(() => p.Salvar()));

        Limpar(); p = Projeto.Abrir(grf); p.Ajustar(Ads, new(150, 0)); p.Salvar();
        var g = GrfArquivo.Abrir(grf); var outro = g.Ler(M + "timeholder.act");
        g.Salvar(new Dictionary<string, Pronto> { [Ads] = new Pronto(outro) });
        p = Projeto.Abrir(grf);
        Ver("sprite atualizado pelo servidor vira o novo original", p.AjusteDe(Ads) == Ajuste.Original && p.Original(Ads).SequenceEqual(outro));

        // ---------- marcadores ----------
        Limpar(); p = Projeto.Abrir(grf);
        Ver("5 marcadores prontos ao abrir, sem procurar", p.Marcadores.Count == 5);
        var t = Stopwatch.StartNew(); p.ProcurarMarcadores(); var marcas = p.Marcadores;
        Ver($"acha 5 marcadores em {t.ElapsedMilliseconds} ms: {string.Join(", ", marcas.Select(m => m.Usos))} usos", marcas.Select(m => m.Usos).SequenceEqual(new[] { 90, 34, 26, 1, 1 }));
        string ssr = marcas[2].Id, seta = marcas.First(m => m.Exemplo == "etel_dust").Id;
        p.Ajustar(Exp, new(100, 0, ssr)); p.Ajustar(Bau, new(150, 0, seta, 30)); p.Ajustar(Eter, new(100, 0, Ajuste.SemMarca)); p.Salvar();
        Ver("mudaram só os 3 itens (.act e .spr)", Mudaram(antes, Hashes(grf), Exp, Spr_(Exp), Bau, Spr_(Bau), Eter, Spr_(Eter)));
        p = Projeto.Abrir(grf);
        Ver("reabrir lembra os marcadores", p.AjusteDe(Exp).Marca == ssr && p.AjusteDe(Bau) == new Ajuste(150, 0, seta, 30) && p.AjusteDe(Eter).Marca == Ajuste.SemMarca && p.MarcadorOriginal(Eter) == seta);
        p.ProcurarMarcadores();
        Ver("a seta continua na lista, com a escala de fábrica", p.Marcadores.Count == 5 && p.MarcadorPorId(seta)!.EscalaY == marcas.First(m => m.Id == seta).EscalaY);
        string bib = Path.Combine(pasta, "biblioteca"); p.GuardarBiblioteca(bib);
        var semBusca = Projeto.Abrir(grf); int lidos2 = semBusca.LerBiblioteca(bib);
        Ver("biblioteca: marcadores prontos sem procurar", semBusca.Marcadores.Count == 5 && semBusca.MarcadorPorId(ssr) != null);
        string limpo = Path.Combine(pasta, "limpo.grf"); File.Copy(origem, limpo, true);
        var l1 = Projeto.Abrir(limpo); l1.LerBiblioteca(bib); l1.Ajustar(Eter, new(100, 0, ssr)); var (la, ls) = l1.Montar(Eter, l1.AjusteDe(Eter));
        Ver("troca o marcador próprio antes de a busca terminar", ActMarcador.Procurar(la, ls!).Select(m => m.Id).SequenceEqual(new[] { ssr }));
        p.Ajustar(Bau, new(200, 0, ssr)); p.Salvar(); p.Ajustar(Bau, new(120, 0)); p.Salvar();
        Ver("trocar de novo e manter o original: .spr volta idêntico", B.Hash(p.Grf.Ler(Spr_(Bau))) == antes[Spr_(Bau)] && p.Grf.Ler(Bau).SequenceEqual(ActTamanho.Aplicar(p.Original(Bau), new(120, 0))));
        foreach (var a in new[] { Exp, Bau, Eter }) p.Ajustar(a, Ajuste.Original);
        p.Salvar();
        Ver("voltar ao original devolve .act e .spr idênticos", Iguais(antes, Hashes(grf)));
        Ver("recusa marcador em monstro", Lanca<GrfException>(() => p.Ajustar(Ads, new(100, 0, ssr))));
        Ver("recusa marcador que não existe", Lanca<GrfException>(() => p.Ajustar(Exp, new(100, 0, "ABC"))));

        p = Projeto.Abrir(grf); p.ProcurarMarcadores(); t.Restart();
        var drops = p.Sprites.Where(s => s.Grupo == Grupo.Drop).ToList();
        foreach (var s in drops) p.Ajustar(s.CaminhoAct, new(125, 0, ssr));
        long tAjuste = t.ElapsedMilliseconds; t.Restart(); p.Salvar();
        Ver($"SSR nos {drops.Count} itens: ajustar {tAjuste} ms, salvar {t.ElapsedMilliseconds} ms, GRF {(new FileInfo(grf).Length - new FileInfo(origem).Length) / 1048576.0:+0.0;-0.0} MB, cópias {Directory.GetFiles(grf + ".originais", "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1048576} MB, memória {Process.GetCurrentProcess().PeakWorkingSet64 / 1048576} MB", Projeto.Abrir(grf).AjusteDe(Exp).Marca == ssr);
        p = Projeto.Abrir(grf); foreach (var s in drops) p.Ajustar(s.CaminhoAct, Ajuste.Original); p.Salvar();
        Ver("e os 195 voltam idênticos", Iguais(antes, Hashes(grf)));

        Ver("recusa 24% e 301%", Lanca<ArgumentOutOfRangeException>(() => p.Ajustar(Ads, new(24, 0))) && Lanca<ArgumentOutOfRangeException>(() => p.Ajustar(Ads, new(301, 0))));
        Ver("recusa .act cortado", Lanca<GrfException>(() => ActTamanho.ContarCamadas(B.Parte(outro, 0, outro.Length / 2))));
        string antiga = Path.Combine(Path.GetDirectoryName(origem)!, "event.grf");
        if (File.Exists(antiga)) Ver("recusa versão 0x102 com aviso", Lanca<GrfException>(() => GrfArquivo.Abrir(antiga)));
        Directory.Delete(pasta, true);
        Console.WriteLine($"\n{ok} ok, {falhas} falhas");
        return falhas == 0 ? 0 : 1;
    }
}
