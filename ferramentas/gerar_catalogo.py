# Gera Arte/Fontes/Pacotes/USO-DOS-MODELOS.md: todos os modelos de todos os pacotes, cada um com destino.
# Uso: python -I gerar_catalogo.py C:\RAFT-MOBILE
import io, os, re, sys, glob

RAIZ = sys.argv[1]
PAC = os.path.join(RAIZ, 'Arte', 'Fontes', 'Pacotes')
PROJ = os.path.join(RAIZ, 'Jogo', 'Assets', '_Projeto')
EDITOR = os.path.join(PROJ, 'Scripts', 'Editor')

def nomes(padrao, recursivo=False):
    arqs = glob.glob(os.path.join(PAC, padrao), recursive=recursivo)
    return sorted({os.path.splitext(os.path.basename(a))[0] for a in arqs if a.lower().endswith('.fbx')})

# ---------- uso real ----------
# 1) Lista de modelos importados sem uso (ferramenta da janela Codex 1), se existir.
sem_uso = set()
log = os.path.join(RAIZ, 'Jogo', 'Logs', 'modelos-sem-uso.txt')
tem_log = os.path.exists(log)
if tem_log:
    for linha in io.open(log, encoding='utf-8', errors='replace'):
        m = re.search(r'([^/\\\s]+)\.fbx', linha, re.I)
        if m: sem_uso.add(m.group(1).lower())
# 2) Modelos importados no projeto (por pasta).
importados = {}
for caminho in glob.glob(os.path.join(PROJ, 'Modelos', '**', '*.fbx'), recursive=True):
    importados.setdefault(os.path.splitext(os.path.basename(caminho))[0].lower(), caminho)
# 3) Onde cada nome aparece no código dos montadores.
fontes = {}
for cs in glob.glob(os.path.join(EDITOR, '*.cs')):
    texto = io.open(cs, encoding='utf-8-sig', errors='replace').read()
    for s in set(re.findall(r'"([A-Za-z0-9_\-/\.]+)"', texto)):
        fontes.setdefault(s.split('/')[-1].lower(), set()).add(os.path.splitext(os.path.basename(cs))[0])

LUGAR = {
    'MontarIlhaCaverna': 'Ilha Caverna', 'MontarIlhaSavana': 'Ilha Savana', 'MontarIlhaPirata': 'Ilha Pirata',
    'MontarIlhaVulcao': 'Ilha Vulcão', 'MontarNavio': 'navios piratas', 'MontarNavio.Kenney': 'navios piratas',
    'MontarNavio.Tier2': 'navio T2', 'MontarTochas': 'tochas (A2)', 'MontarCena': 'cena do jogo',
    'MontarEstacoes': 'estações da jangada', 'MontarCombate': 'armas e combate', 'MontarEventosCeu': 'aviões e drops',
    'MontarPersonagens': 'personagens', 'MontarPecasJangada': 'peças da jangada', 'ImportarModelos': 'itens e entulho',
    'MontarPrototipoE1c': 'protótipo E1c', 'MontarCenaEstresse': 'cena de estresse', 'MontarProgressao': 'progressão',
}

def uso(nome):
    """Devolve o texto de 'onde' se o modelo está em uso, senão None."""
    n = nome.lower()
    lugares = sorted({LUGAR.get(f, f) for f in fontes.get(n, set()) if not f.startswith('Importar') or f == 'ImportarModelos'})
    if n in importados and n not in sem_uso and (tem_log or lugares):
        return ', '.join(lugares) if lugares else 'importado e usado por prefab/cena'
    if lugares and n in importados:
        return ', '.join(lugares)
    return None

# ---------- regras de destino para o que NÃO está em uso ----------
def R(destino, texto): return (destino, texto)
RES, FORA = 'reservado', 'fora'

def regra_dungeon(n):
    if n.startswith('banner'): return R(RES, 'V2-04: estandartes no navio dos esqueletos e no forte (tingidos de vermelho e preto)')
    if n.startswith(('chest', 'trunk')): return R(RES, 'V1-03: baús pequeno e grande')
    if n.startswith(('barrel', 'keg', 'box', 'crates')): return R(RES, 'V1-03 / V3-03: caixotes e barris de saque, decoração e balsas abandonadas')
    if n.startswith(('coin', 'key')): return R(RES, 'V2-04: recompensa do Pirata-Chefe (moedas, chaves do cofre)')
    if n.startswith('bottle'): return R(RES, 'V3-03: garrafa com mensagem boiando')
    if n.startswith(('plate', 'table', 'chair', 'stool', 'bed', 'shelf', 'shelves', 'candle')): return R(RES, 'V1-02: decoração livre da casa na jangada')
    if n.startswith('sword_shield'): return R(RES, 'V2-04: troféu e decoração do navio dos esqueletos')
    if n.startswith('stairs_wood'): return R(RES, 'V1-02: referência da escada de madeira')
    return R(RES, 'V3-02: interiores de ruína (cripta da Ilha Pirata, mina da Caverna) nas cenas de história')

def regra_resource(n):
    if n.startswith('fuel'): return R(RES, 'V2-02: combustível do motor (barril e galão de óleo)')
    if n.startswith('pallet'): return R(RES, 'V3-03: balsas abandonadas / V1-02 decoração')
    if n.startswith(('wood', 'stone', 'textiles', 'parts')): return R(RES, 'V1-03: itens no chão, pilhas na jangada e ícones da mochila')
    return R(RES, 'V1-03: barras e pepitas de metal como itens e ícones (fundição)')

def regra_quaternius(n):
    if n.startswith(('birch', 'maple', 'pine')): return R(FORA, 'árvore de clima temperado (bétula, bordo, pinheiro): destoa das ilhas tropicais')
    return R(RES, 'V2-01: ilhotas e recifes recorrentes entre as ilhas')

def regra_kenney_nature(n):
    if n.startswith(('ground', 'path', 'platform')): return R(FORA, 'piso em ladrilho: o terreno das ilhas é esculpido')
    if n.startswith('cliff'): return R(FORA, 'penhasco modular em bloco: os morros são esculpidos no terreno')
    if 'snow' in n or 'autumn' in n or 'pine' in n: return R(FORA, 'neve/outono/pinheiro: destoa das ilhas tropicais')
    if n.startswith(('tent', 'campfire', 'log', 'bed', 'sign', 'pot', 'canoe', 'statue', 'hanging')): return R(RES, 'V3-02: acampamentos e marcas de quem passou antes (história pelo ambiente)')
    if n.startswith(('crop', 'crops')): return R(RES, 'V3-03: horta da jangada (aves bicando, espantalho)')
    if n.startswith(('bridge', 'fence')): return R(RES, 'V1-02: cercas e passarelas da construção')
    return R(RES, 'V2-01: ilhotas e recifes recorrentes entre as ilhas')

def regra_kenney_pirate(n):
    return R(RES, 'V2-04: navio dos esqueletos (T3) e balsas abandonadas do V3-03')

def regra_kenney_survival(n):
    return R(RES, 'V1-03 / V3-02: itens e ícones; acampamentos abandonados nas ilhas')

def regra_kenney_food(n):
    return R(RES, 'V1-03: comida como item e ícone; os industrializados entram como achados nos destroços (V3-03)')

def regra_forest(n):
    return R(RES, 'V2-01: ilhotas e recifes recorrentes (tingidos por bioma)')

def regra_hex(rel):
    n = rel.split('/')[-1].lower()
    if rel.startswith('tiles/'): return R(FORA, 'ladrilho hexagonal de tabuleiro: não serve para o terreno (guia, seção 5)')
    if re.search(r'/(green|red|yellow)/', '/' + rel + '/') or re.search(r'_(green|red|yellow)$', n): return R(FORA, 'variante de cor repetida: a importação adota a azul e tinge (guia, seção 5)')
    if n.startswith(('hills', 'hill_', 'mountain', 'cloud')): return R(FORA, 'colina/montanha/nuvem de tabuleiro em miniatura: o céu e os morros são do jogo')
    if n.startswith(('fence', 'ladder', 'building_scaffolding', 'building_well', 'building_watermill')): return R(RES, 'V1-02: construção e decoração (cercas, escada de mão, andaime, poço, roda d’água)')
    if n.startswith('building_windmill'): return R(RES, 'V2-02: cata-vento da navegação')
    if n.startswith(('waterlily', 'waterplant')): return R(RES, 'V3-03: recifes rasos e água parada')
    if n.startswith(('flag',)): return R(RES, 'V2-04: bandeira do navio dos esqueletos (tingida)')
    if n.startswith(('resource_', 'projectile', 'bucket', 'crate', 'barrel', 'sack', 'pallet', 'wheelbarrow', 'weaponrack', 'target', 'tent')): return R(RES, 'V1-03 / V2-04: saque, pilhas de recurso e decoração do convés')
    if n.startswith(('trees', 'tree_', 'rock_single')): return R(RES, 'V2-01: ilhotas entre as ilhas')
    return R(RES, 'V3-02: ruínas e cenários de história')

HALLOWEEN_FORA = ('pumpkin', 'tree_pine_orange', 'tree_pine_yellow', 'path_')
def regra_halloween(n):
    if n.startswith(HALLOWEEN_FORA) or n in ('floor_dirt', 'floor_dirt_small'): return R(FORA, 'tema de Halloween/outono ou piso de caminho (guia, seção 8: não usar)')
    if n.startswith(('skull', 'bone', 'ribcage', 'post_skull', 'coffin_decorated')): return R(RES, 'V2-04: navio dos esqueletos e forte')
    if n.startswith(('grave', 'gravestone', 'gravemarker', 'crypt', 'coffin', 'plaque', 'shrine')): return R(RES, 'V3-02: túmulos de náufragos, placas e altares com bilhetes')
    if n.startswith(('candle', 'lantern', 'post_lantern', 'bench', 'post')): return R(RES, 'V1-02: decoração livre (velas, lanternas, banco)')
    if n.startswith(('fence', 'arch', 'pillar')): return R(RES, 'V1-02 / V3-02: cercas e ruínas')
    if n.startswith('tree_dead'): return R(RES, 'V2-01: ilhotas secas')
    return R(RES, 'V3-02: cenários de história')

def regra_rpg(n):
    if n in ('compass_base', 'drafting_compass'): return R(RES, 'V2-02: bússola e receptor da navegação')
    if n.startswith(('journal', 'map_empty', 'pencil', 'magnifying')): return R(RES, 'V3-02: bilhetes, diários e objetos de história')
    if n.startswith(('blueprint',)): return R(RES, 'V1-03: blueprints como item e ícone')
    if n.startswith(('anvil', 'grindstone', 'tongs', 'file', 'chisel', 'handdrill', 'handplane', 'mallet', 'trowel', 'scissors')): return R(RES, 'V1-02 / V1-03: estações e bancada (fundição, oficina)')
    if n.startswith(('nail', 'screw', 'wrench', 'rope_bundle', 'bucket_metal', 'lantern', 'knife')): return R(RES, 'V1-03: itens e ícones da mochila')
    if n in ('axe', 'pickaxe'): return R(RES, 'V2-01: ferramentas novas da campanha (machado e picareta), quando o item for criado')
    if n in ('hammer', 'saw'): return R(RES, 'V1-02: ferramentas da construção (martelo e serrote na mão), quando o item for criado')
    return R(RES, 'V1-03: itens e ícones da mochila (ferramentas pequenas)')

def regra_fantasy(n):
    if n.startswith(('staff', 'wand')): return R(FORA, 'cajado/varinha de magia (cara de RPG de fantasia)')
    if n.startswith('fistweapon'): return R(FORA, 'soqueira com lâminas: arma de fantasia sem lugar no jogo')
    if n.startswith(('halberd', 'shield')): return R(RES, 'V2-04: armas e escudos do Pirata-Chefe e da tripulação')
    if n.startswith('axe'): return R(RES, 'V2-01: machado melhorado da campanha, quando o item for criado')
    if n.startswith('hammer'): return R(RES, 'V1-02: martelo melhorado da construção, quando o item for criado')
    if n.startswith(('bow', 'arrow')): return R(RES, 'V2-01: arco melhorado da campanha e suas flechas, quando o item for criado')
    return R(RES, 'V2-04: sabres e adagas da tripulação e do Pirata-Chefe')

def regra_adventurers_item(n):
    if n.startswith(('spellbook', 'staff', 'wand', 'smokebomb')): return R(FORA, 'magia/fantasia (guia, seção 7: não usar)')
    if n.startswith('mug'): return R(RES, 'V1-03: caneca como item e ícone')
    return R(RES, 'V2-04: armas e escudos da tripulação e do chefe')

def regra_skeleton(n):
    if n.lower() == 'skeleton_staff': return R(FORA, 'cajado de mago (cara de masmorra)')
    if n.lower() == 'skeleton_mage': return R(RES, 'V2-04 (opcional): 4º tipo de esqueleto, sem chapéu de mago')
    return R(RES, 'V2-04: tripulação de esqueletos e Pirata-Chefe')

def regra_anim(n):
    m = n.lower()
    if m.startswith('rig_large') or 'mannequin' in m: return R(FORA, 'Rig_Large/manequim: o chefe grandão não vem na versão grátis (guia, seção 6)')
    if 'tools' in m: return R(RES, 'V5: amigos do co-op pescando, cortando e martelando')
    if 'simulation' in m: return R(RES, 'V3-02 / V5: deitar, sentar, acenar e comemorar (náufrago, resgate, amigos)')
    return R(RES, 'V2-04: esqueletos (andar, atacar, levantar do chão, morrer) / V5 amigos')

# ---------- pacotes ----------
def kk(p): return os.path.join(p, '*', 'Assets', 'fbx(unity)', '*.fbx')
PACOTES = [
    ('KayKit Dungeon', nomes(kk('kaykit_dungeon-pack')), regra_dungeon),
    ('KayKit ResourceBits', nomes(os.path.join('kaykit_resource-bits', '*', 'Assets', 'fbx(unity)', '*.fbx')), regra_resource),
    ('KayKit Forest Nature', nomes(kk('kaykit_forest-nature')), regra_forest),
    ('KayKit Halloween Bits', nomes(kk('kaykit_halloween-bits')), regra_halloween),
    ('KayKit RPG Tools', nomes(kk('kaykit_rpg-tools')), regra_rpg),
    ('KayKit Fantasy Weapons', nomes(kk('kaykit_fantasy-weapons')), regra_fantasy),
    ('KayKit Adventurers (itens)', nomes(kk('kaykit_adventurers')), regra_adventurers_item),
    ('KayKit Adventurers (personagens)', nomes(os.path.join('kaykit_adventurers', '*', 'Characters', 'fbx', '*.fbx')),
        lambda n: R(RES, 'V5: amigos do co-op (sem capa, chapéu e aljava) / V3-02: náufrago e resgate')),
    ('KayKit Skeletons (itens)', nomes(os.path.join('kaykit_skeletons', '*', 'assets', 'fbx(unity)', '*.fbx')), regra_skeleton),
    ('KayKit Skeletons (personagens)', nomes(os.path.join('kaykit_skeletons', '*', 'characters', 'fbx', '*.fbx')), regra_skeleton),
    ('KayKit Character Animations', nomes(os.path.join('kaykit_character-animations', '**', '*.fbx'), True), regra_anim),
    ('Quaternius Ultimate Stylized Nature', nomes(os.path.join('quaternius_ultimate-stylized-nature', 'FBX', '*.fbx')), regra_quaternius),
    ('Kenney Nature Kit', nomes(os.path.join('kenney_nature-kit', 'Models', 'FBX format', '*.fbx')), regra_kenney_nature),
    ('Kenney Pirate Kit', nomes(os.path.join('kenney_pirate-kit', 'Models', 'FBX format', '*.fbx')), regra_kenney_pirate),
    ('Kenney Survival Kit', nomes(os.path.join('kenney_survival-kit', 'Models', 'FBX format', '*.fbx')), regra_kenney_survival),
    ('Kenney Food Kit', nomes(os.path.join('kenney_food-kit', 'Models', 'FBX format', '*.fbx')), regra_kenney_food),
    ('Kenney Animated Characters (Protagonists)', nomes(os.path.join('kenney_animated-characters-protagonists', '**', '*.fbx'), True),
        lambda n: R(FORA, 'outro esqueleto e outro estilo: os personagens do jogo vêm do KayKit (Adventurers e Skeletons)')),
]

# Medieval Hexagon: nome com subpasta.
hex_base = glob.glob(os.path.join(PAC, 'kaykit_medieval-hexagon', '*', 'Assets', 'fbx(unity)'))[0]
hex_rel = sorted(os.path.relpath(a, hex_base).replace('\\', '/')[:-4] for a in glob.glob(os.path.join(hex_base, '**', '*.fbx'), recursive=True))

linhas, contagem = [], {'usado': 0, RES: 0, FORA: 0}
def linha(pacote, nome, rotulo_nome, destino, onde):
    contagem[destino] += 1
    linhas.append(f'| {pacote} | `{rotulo_nome}` | {destino} | {onde} |')

secoes = []
for pacote, lista, regra in PACOTES[:2]:
    secoes.append((pacote, lista, regra))
for pacote, lista, regra in secoes + PACOTES[2:]:
    pass

def emitir(pacote, itens):
    titulo = pacote
    pacote = pacote.split(' (')[0]  # a coluna Pacote tem que bater com a pasta (teste ModelosSemUsoTestes)
    linhas.append(f'\n### {titulo} ({len(itens)})\n')
    linhas.append('| Pacote | Modelo | Destino | Onde / fase / motivo |')
    linhas.append('|---|---|---|---|')
    for nome, rotulo, regra in itens:
        onde = uso(nome)
        sufixo = f' (`{rotulo}`)' if regra is regra_hex else ''
        coluna = nome if regra is regra_hex else rotulo
        if onde and not (regra is regra_hex and regra_hex(rotulo)[0] == FORA and rotulo != nome and not rotulo.endswith(nome)):
            linha(pacote, nome, coluna, 'usado', onde + sufixo)
        else:
            d, t = regra(nome) if regra is not regra_hex else regra_hex(rotulo)
            linha(pacote, nome, coluna, d, t + sufixo)

for pacote, lista, regra in PACOTES:
    emitir(pacote, [(n, n, regra) for n in lista])
# Hexagon: uma variante de cor importada por modelo; as outras ficam "fora".
vistos = set()
itens_hex = []
for rel in hex_rel:
    n = rel.split('/')[-1]
    base = re.sub(r'_(blue|green|red|yellow)$', '', n)
    # Importado (contrato da Codex 1): neutral e blue, sem sufixo; green/red/yellow e tiles ficam fora.
    importado = not rel.startswith('tiles/') and not re.search(r'/(green|red|yellow)/', '/' + rel + '/') and not re.search(r'_(green|red|yellow)$', n)
    itens_hex.append((base if importado else n, rel, regra_hex))
emitir('KayKit Medieval Hexagon', itens_hex)

total = sum(contagem.values())
cab = f'''# Uso dos modelos dos pacotes

**Gerado em 29/11/2026 pelo Claude Code** (`ferramentas/gerar_catalogo.py`), a partir dos pacotes em `Arte/Fontes/Pacotes` e do log `Jogo/Logs/modelos-sem-uso.txt`.

- **Regra do Arthur (A7):** nenhum modelo sem destino. Cada um está **usado** (onde), **reservado** (fase do `Plano-evolucao.md`) ou **fora** (motivo).
- **Prova automática:** o teste `ModelosSemUsoTestes` falha se algum modelo importado e sem uso não estiver aqui como reservado ou fora.
- **Total:** {total} modelos — **{contagem["usado"]} usados**, **{contagem[RES]} reservados**, **{contagem[FORA]} fora**.
- **Códigos de fase:** V1-02 construção · V1-03 mochila e baús · V2-01 campanha e ilhotas · V2-02 navegação · V2-04 esqueletos e chefe · V3-02 história · V3-03 mar vivo · V5 cooperativo.
'''
io.open(os.path.join(PAC, 'USO-DOS-MODELOS.md'), 'w', encoding='utf-8', newline='\n').write(cab + '\n'.join(linhas) + '\n')
print('total', total, contagem, 'log' if tem_log else 'SEM LOG')
