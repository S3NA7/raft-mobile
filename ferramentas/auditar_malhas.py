"""FIX-01: diz de onde vem a malha de cada prefab do jogo (pacote CC0, Blender do projeto, gerada por código ou primitiva).

Uso (na pasta do projeto): python -I -X utf8 ferramentas/auditar_malhas.py C:\\RAFT-MOBILE
Só lê. Escreve a tabela em Arte/Fontes/Pacotes/AUDITORIA-MALHAS.md (fora do Git) e um resumo na tela.
"""
import io
import os
import re
import sys
from collections import Counter

RAIZ = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else '.')
P = os.path.join(RAIZ, 'Jogo', 'Assets', '_Projeto')
PRIMITIVAS = {'10202': 'cubo', '10206': 'cilindro', '10207': 'esfera', '10208': 'cápsula', '10209': 'plano', '10210': 'quad'}


def ler(caminho):
    return io.open(caminho, encoding='utf-8', errors='ignore').read()


arquivos = {}
for raiz, _, nomes in os.walk(P):
    for n in nomes:
        if n.endswith('.meta'):
            m = re.search(r'^guid: (\w+)', ler(os.path.join(raiz, n)), re.M)
            if m:
                arquivos[m.group(1)] = os.path.relpath(os.path.join(raiz, n[:-5]), P).replace('\\', '/')


def origem(caminho):
    if caminho is None:
        return 'arquivo não encontrado'
    c = caminho.lower()
    for pacote in ('kaykit', 'kenney', 'quaternius'):
        if pacote in c:
            return 'pacote ' + pacote
    if c.endswith(('.fbx', '.blend', '.obj')):
        return 'Blender do projeto'
    return 'gerada por código'


def malhas(caminho, visitados):
    """Todas as malhas do prefab, seguindo os prefabs aninhados."""
    if caminho in visitados or not os.path.exists(os.path.join(P, caminho)):
        return
    visitados.add(caminho)
    texto = ler(os.path.join(P, caminho))
    for fid, guid in re.findall(r'm_(?:Mesh|SharedMesh): \{fileID: (-?\d+)(?:, guid: (\w+))?', texto):
        if fid == '0':
            continue
        if guid and guid.startswith('0000000000000000'):
            yield 'primitiva', PRIMITIVAS.get(fid, fid)
        elif guid:
            arq = arquivos.get(guid)
            yield origem(arq), arq or guid
        else:
            yield 'gerada por código', caminho + ' (dentro do arquivo)'
    for guid in re.findall(r'm_SourcePrefab: \{fileID: -?\d+, guid: (\w+)', texto):
        arq = arquivos.get(guid)
        if arq and arq.endswith('.prefab'):
            for item in malhas(arq, visitados):
                yield item
        elif arq:
            yield origem(arq), arq


linhas, total = [], Counter()
for raiz, _, nomes in os.walk(P):
    for n in sorted(nomes):
        if not n.endswith('.prefab'):
            continue
        rel = os.path.relpath(os.path.join(raiz, n), P).replace('\\', '/')
        lista = list(malhas(rel, set()))
        if not lista:
            continue
        tipos = Counter(t for t, _ in lista)
        for t in tipos:
            total[t] += 1
        feitas = sorted({os.path.basename(str(c)) for t, c in lista if t in ('gerada por código', 'primitiva', 'arquivo não encontrado')})
        linhas.append((rel, tipos, feitas))

so_codigo = [l for l in linhas if set(l[1]) <= {'gerada por código', 'primitiva', 'arquivo não encontrado'}]
mistos = [l for l in linhas if l not in so_codigo and l[2]]
saida = os.path.join(RAIZ, 'Arte', 'Fontes', 'Pacotes', 'AUDITORIA-MALHAS.md')
with io.open(saida, 'w', encoding='utf-8', newline='\n') as f:
    f.write('# Auditoria das malhas dos prefabs (FIX-01)\n\nGerado por `ferramentas/auditar_malhas.py`.\n')
    for titulo, grupo in (('Só malha feita por código ou primitiva', so_codigo), ('Misturam pacote ou Blender com malha feita por código', mistos),
                          ('Só pacote ou Blender', [l for l in linhas if not l[2]])):
        f.write('\n## %s (%d)\n\n| Prefab | Origem (partes) | Malhas feitas por código |\n|---|---|---|\n' % (titulo, len(grupo)))
        for rel, tipos, feitas in sorted(grupo):
            f.write('| `%s` | %s | %s |\n' % (rel, ', '.join('%s %d' % x for x in tipos.most_common()), ', '.join(feitas[:8]) or '-'))
print('prefabs com malha:', len(linhas), '| só código/primitiva:', len(so_codigo), '| mistos:', len(mistos))
print('prefabs por origem:', dict(total))
for rel, tipos, feitas in sorted(so_codigo):
    print('  ', rel, '|', ', '.join(feitas[:4]))
print('tabela em', saida)
