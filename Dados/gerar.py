"""Gera Dados/base.txt.gz a partir de uma cópia do rAthena (https://github.com/rathena/rathena, GPL-3.0).

Linhas: M|sprite|nome|mapas  I|chave|nome  A|mapa|nome
"""
import collections, glob, gzip, re, sys, yaml
R = sys.argv[1].rstrip('/')
L = getattr(yaml, 'CSafeLoader', yaml.SafeLoader)
corpo = lambda p: yaml.load(open(f'{R}/{p}', encoding='utf-8'), L)['Body']
texto = lambda p: open(p, encoding='utf-8', errors='replace').read()
mob = {m['Id']: (m['AegisName'], m['Name'], m.get('Class') == 'Boss' or 'MvpExp' in m) for m in corpo('db/re/mob_db.yml')}
mapas, nomes = collections.defaultdict(set), {}
spawn = re.compile(r'^([\w@\-]+),\d+,\d+(?:,\d+,\d+)?\t(?:boss_|miniboss_)?monster\t[^\t]*\t(\d+),\d+', re.M)
arqs = [p for d in ('npc/re', 'npc/mobs') for p in glob.glob(f'{R}/{d}/**/*.txt', recursive=True)]
for p in arqs:
    s = texto(p)
    for a, i in spawn.findall(s): mapas[int(i)].add(a)
    for a, n in re.findall(r'^//\s*([a-z][\w@]*_?\w*\d*)\s+-\s+([^\n=]+?)\s*$', s, re.M):
        if len(a) <= 12: nomes.setdefault(a, n)
for p in glob.glob(f'{R}/npc/re/instances/*.txt') + glob.glob(f'{R}/npc/instances/*.txt'):
    n = p.split('/')[-1][:-4]
    if 'custom' in p: continue
    chave = 'inst:' + n
    nomes[chave] = 'Instância: ' + re.sub(r'(?<=[a-z])(?=[A-Z])', ' ', n.replace('_', ' ')).strip()
    for i in re.findall(r'\bmonster\b[^\n]*?"[^"\n]*",\s*(\d{4,5})\b', texto(p)): mapas[int(i)].add(chave)
servos = collections.defaultdict(set)  # quem o chefe invoca aparece onde o chefe aparece
for l in texto(f'{R}/db/re/mob_skill_db.txt').splitlines():
    c = l.split(',')
    if not l.startswith('//') and len(c) > 16 and c[3] in ('196', '209', '349', '350'):
        for v in c[12:17]:
            if v.isdigit(): servos[int(v)].add(int(c[0]))
saida = []
por = collections.OrderedDict()
for i, (a, n, _) in mob.items():
    m = set(mapas[i])
    for s in servos[i]: m |= mapas[s]
    e = por.setdefault(a.lower(), [n, set()]); e[1] |= m
for s, (n, m) in por.items(): saida.append(f"M|{s}|{n}|{','.join(sorted(m))}")
usados = {x for _, m in por.values() for x in m}
for a in sorted(usados): saida.append(f'A|{a}|{nomes.get(a, "")}')
for p in ('usable', 'equip', 'etc'):
    for i in corpo(f'db/re/item_db_{p}.yml'):
        saida.append(f"I|{i['Id']}|{i['Name']}"); saida.append(f"I|{i['AegisName'].lower()}|{i['Name']}")
t = '\n'.join(saida).replace('\r', '')
open(sys.argv[2], 'wb').write(gzip.compress(t.encode(), 9, mtime=0))
print(len(por), 'monstros,', sum(1 for _, m in por.values() if m), 'com mapa,', len(usados), 'mapas,', sum(1 for a in usados if nomes.get(a)), 'com nome,', len(t), 'bytes')
