# comparar_saves.py — confere se a atualização do save (v3 -> v4) não perdeu nada.
#
# Uso: python -I -X utf8 ferramentas/comparar_saves.py <save antes.json> <save depois.json>
# Código de saída: 0 = nada sumiu · 1 = algo sumiu ou diminuiu (ou o "depois" não é v4) · 2 = não deu para ler ·
#                  3 = o "antes" não tem nada para comparar.
#
# O jogo continua rodando depois de atualizar: fome, hora do dia e posições mudam e não são comparadas.
import json
import sys
from collections import Counter


def itens(save):
    """Tudo o que o jogador tem: mochila, itens-chave, sobras, baús e redes (e a lista antiga da v3)."""
    total = Counter()
    listas = [save.get(c) or [] for c in ('inventario', 'mochila', 'bolsaChave', 'sobras')]
    for estacao in (save.get('jangada') or {}).get('estacoes') or []:
        listas.append(estacao.get('bau') or [])
        listas.append(estacao.get('guardado') or [])
    for lista in listas:
        for pilha in lista:
            if pilha and pilha.get('id') and int(pilha.get('quantidade') or 0) > 0:
                total[pilha['id']] += int(pilha['quantidade'])
    return total


def estacoes(save):
    # A v3 não tinha andar: o que falta vale 0.
    return Counter((e.get('tipo', ''), e.get('x', 0), e.get('z', 0), e.get('andar', 0))
                   for e in (save.get('jangada') or {}).get('estacoes') or [])


def comparar(antes, depois):
    problemas, resumo = [], []

    def conta(nome, a, b):
        resumo.append(f'{nome}: {a} -> {b}')
        if b < a:
            problemas.append(f'{nome} diminuiu: {a} -> {b}')

    a, b = itens(antes), itens(depois)
    resumo.append(f'itens: {sum(a.values())} unidades de {len(a)} tipos -> {sum(b.values())} de {len(b)}')
    for item, quantidade in sorted(a.items()):
        if b[item] < quantidade:
            problemas.append(f'{item}: {quantidade} -> {b[item]}')

    ja, jd = antes.get('jangada') or {}, depois.get('jangada') or {}
    celulas = lambda j: {(c.get('x', 0), c.get('z', 0)) for c in j.get('celulas') or []}
    conta('fundações', len(celulas(ja)), len(celulas(jd)))
    for celula in sorted(celulas(ja) - celulas(jd)):
        problemas.append(f'sumiu a fundação {celula}')
    ea, ed = estacoes(antes), estacoes(depois)
    conta('estações', sum(ea.values()), sum(ed.values()))
    for estacao in sorted((ea - ed).elements()):
        problemas.append(f'sumiu ou mudou de lugar a estação {estacao}')
    paredes = len(ja.get('paredes') or [])
    conta('paredes e peças', paredes + len(ja.get('pecas') or []), len(jd.get('paredes') or []) + len(jd.get('pecas') or []))

    for campo in ('receitasConhecidas', 'receitas'):
        if campo in antes:
            ra, rd = set(antes[campo] or []), set(depois.get(campo) or [])
            conta(campo, len(ra), len(rd))
            for receita in sorted(ra - rd):
                problemas.append(f'sumiu a receita {receita}')

    pa, pd = antes.get('progressao') or {}, depois.get('progressao') or {}
    na, nd = (pa.get('nivel', 0), pa.get('xp', 0)), (pd.get('nivel', 0), pd.get('xp', 0))
    resumo.append(f'nível e XP: {na} -> {nd}')
    if nd < na:
        problemas.append(f'nível e XP diminuíram: {na} -> {nd}')
    conta('tempo de jogo (s)', round(float(antes.get('tempoDeJogo') or 0)), round(float(depois.get('tempoDeJogo') or 0)))

    # Listas de progresso (ilhas, puzzles, colecionáveis...): nenhuma pode encolher.
    for campo, valor in sorted(antes.items()):
        if isinstance(valor, list) and campo not in ('inventario', 'mochila', 'bolsaChave', 'sobras', 'receitasConhecidas', 'receitas'):
            conta(campo, len(valor), len(depois.get(campo) or []))
    if (depois.get('versao') or 0) < 4:
        problemas.append(f"o save de depois é da versão {depois.get('versao')}: não foi atualizado para a 4")
    return problemas, resumo


def principal(argumentos):
    if len(argumentos) != 2:
        print('Uso: comparar_saves.py <antes.json> <depois.json>')
        return 2
    try:
        dados = []
        for caminho in argumentos:
            with open(caminho, encoding='utf-8-sig') as arquivo:
                dados.append(json.load(arquivo))
    except (OSError, ValueError) as erro:
        print('Não deu para ler:', erro)
        return 2
    antes, depois = dados
    if not isinstance(antes, dict) or not isinstance(depois, dict):
        print('Não deu para ler: o arquivo não tem o formato de um save')
        return 2
    print(f"versão: {antes.get('versao')} -> {depois.get('versao')}")
    if not itens(antes) and not (antes.get('jangada') or {}).get('celulas'):
        print('O save de antes não tem itens nem jangada: não há o que comparar (não conta como aprovado).')
        return 3
    problemas, resumo = comparar(antes, depois)
    for linha in resumo:
        print('  ' + linha)
    if problemas:
        print('PROBLEMAS:')
        for linha in problemas:
            print('  - ' + linha)
        return 1
    print('Nada sumiu: tudo o que foi comparado está igual ou maior.')
    return 0


if __name__ == '__main__':
    sys.exit(principal(sys.argv[1:]))
