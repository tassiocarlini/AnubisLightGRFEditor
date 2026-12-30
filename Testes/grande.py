"""Monta uma GRF 0x300 de mais de 4 GB a partir de uma 0x200, com um buraco no meio."""
import struct, sys, zlib
orig, dest = sys.argv[1:3]
SALTO = 4_600_000_000
chaves = bytes(range(20))  # bloco de chaves qualquer: o editor deve devolvê-lo igual
f = open(orig, 'rb'); h = f.read(46)
off, seed, n, ver = struct.unpack('<IIII', h[30:46]); assert ver == 0x200
f.seek(46 + off); c, r = struct.unpack('<II', f.read(8)); t = zlib.decompress(f.read(c))
novo, i = bytearray(), 0
while i < len(t):
    j = t.index(b'\0', i)
    novo += t[i:j + 14] + struct.pack('<q', struct.unpack_from('<I', t, j + 14)[0] + SALTO); i = j + 18
z = zlib.compress(bytes(novo))
with open(dest, 'wb') as g:
    # como nas GRF oficiais desse formato
    g.write(b'Event Horizon\0RL' + h[16:30] + struct.pack('<qiI', off + SALTO, n - seed - 7, 0x300)); g.seek(46 + SALTO); f.seek(46)
    falta = off
    while falta: b = f.read(min(1 << 20, falta)); g.write(b); falta -= len(b)
    g.write(struct.pack('<III', len(chaves), len(z), len(novo)) + z + chaves)
