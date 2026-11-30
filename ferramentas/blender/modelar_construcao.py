"""V1-02: peças autorais da construção 3D, em metros, para Blender 4.5 LTS.

Executar com:
  ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python ferramentas/blender/modelar_construcao.py

Gera os 11 FBX em Jogo/Assets/_Projeto/Modelos/Construcao/ e a prévia em
Arte/Fontes/Previas/construcao.png. Não altera modelar_jangada.py nem os FBX
existentes em Modelos/Jangada/.
"""

import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

PASTA_BLENDER = Path(__file__).resolve().parent
if str(PASTA_BLENDER) not in sys.path:
    sys.path.insert(0, str(PASTA_BLENDER))

import modelar_jangada as mj


MODELOS = mj.RAIZ / "Jogo/Assets/_Projeto/Modelos/Construcao"
PREVIAS = mj.PREVIAS
SEMENTE = 301126
FOLGA = 0.006  # 6 mm nas emendas contra z-fighting com a peça vizinha
TOLERANCIA_BOUNDS = 0.03  # 3 cm de folga permitida em relação às medidas do contrato

# Orçamento máximo de triângulos por peça (o script falha com exit 1 se passar).
ORCAMENTOS = {
    "Pilar": 300,
    "Piso": 500,
    "Parede": 700,
    "Janela": 800,
    "Porta": 500,
    "FolhaPorta": 350,
    "Cerca": 350,
    "Escada": 900,
    "EscadaMao": 350,
    "Telhado": 600,
    "TelhadoInclinado": 800,
}

# Limites esperados no espaço local do Unity: (minX, maxX, minY, maxY, minZ, maxZ).
# None indica eixo livre (verificado separadamente por regras específicas de largura/espessura).
BOUNDS_ESPERADOS = {
    "Pilar": (None, None, 0.0, 2.40, None, None),
    "Piso": (-0.75, 0.75, -0.12, 0.0, -0.75, 0.75),
    "Parede": (-0.75, 0.75, 0.0, 2.40, None, None),
    "Janela": (-0.75, 0.75, 0.0, 2.40, None, None),
    "Porta": (-0.75, 0.75, 0.0, 2.40, None, None),
    "FolhaPorta": (0.0, 0.88, 0.0, 2.02, None, None),
    "Cerca": (-0.75, 0.75, 0.0, 0.85, None, None),
    "Escada": (-0.75, 0.75, 0.0, 2.40, -0.75, 0.75),
    "EscadaMao": (None, None, 0.0, 2.40, None, None),
    "Telhado": (-0.75, 0.75, -0.18, 0.0, -0.75, 0.75),
    "TelhadoInclinado": (-0.75, 0.75, -0.12, 1.20, -0.75, 0.75),
}


def de_unity(xu, yu, zu):
    """Converte ponto local do Unity (X direita, Y cima, Z frente) para Blender.

    O exportador FBX com axis_forward='-Z', axis_up='Y' e bake_space_transform=True
    leva (xb, yb, zb) -> (xb, zb, -yb) em mão-direita; ao importar no Unity (mão-esquerda),
    o eixo X é invertido -> (-xb, zb, -yb). Logo xb=-xu, yb=-zu, zb=yu devolve (xu, yu, zu).
    """
    return (-xu, -zu, yu)


def bounds_unity(obj):
    """Devolve (minX, maxX, minY, maxY, minZ, maxZ) no espaço local do Unity."""
    xs = [-v.co.x for v in obj.data.vertices]
    ys = [v.co.z for v in obj.data.vertices]
    zs = [-v.co.y for v in obj.data.vertices]
    return (min(xs), max(xs), min(ys), max(ys), min(zs), max(zs))


# ---------- Primitivas leves no estilo da jangada ----------


def tabua_u(malha, comprimento, largura, espessura, fn_unity, faixa, deslocamento,
            rng, slot=0, chanfro=0.009, deformar=True, escala_u=2.85):
    """Tábua chanfrada econômica (2 anéis, 8 lados = 28 triângulos), no estilo da jangada.

    Eixos locais da tábua: u = comprimento, v = largura, w = espessura.
    fn_unity(u, v, w) devolve coordenadas Unity (xu, yu, zu).
    """
    raio = min(chanfro, largura * 0.35, espessura * 0.35)
    torcao = math.radians(rng.uniform(-0.8, 0.8)) if deformar else 0.0
    torto = rng.uniform(-0.0015, 0.0015) if deformar else 0.0
    direcao_u = -1.0 if rng.random() < 0.5 else 1.0

    secao = mj.secao_chanfrada(largura, espessura, max(0.001, raio), 1)
    vertices, locais = [], []
    for t in (-0.5, 0.5):
        x = t * comprimento
        for y, z in secao:
            y2 = y + torto * 2.0 * t
            z2 = z + math.sin(torcao * 2.0 * t) * y
            vertices.append(de_unity(*fn_unity(x, y2, z2)))
            locais.append((x, y, z))

    faces = mj.faces_aneis(2, 8)
    uvs = _uvs_tabua(faces, locais, comprimento, largura, espessura, faixa,
                     deslocamento, direcao_u, escala_u, slot)
    malha.adicionar(vertices, faces, uvs, slot=slot)


def _uvs_tabua(faces, locais, comprimento, largura, espessura, faixa,
               deslocamento, direcao_u, escala_u, slot):
    v0, v1 = mj.FAIXAS[faixa]
    uvs = []
    for face in faces:
        largura_face = max(locais[i][1] for i in face) - min(locais[i][1] for i in face)
        tampa = len(face) > 4
        coords = []
        for i in face:
            x, y, z = locais[i]
            if slot == 1:
                if tampa:
                    u = 0.5 + (z / espessura) * 0.35
                    v = 0.5 + (y / largura) * 0.35
                else:
                    u = deslocamento + direcao_u * (x + comprimento * 0.5) / 0.38
                    transversal = z / espessura if largura_face < largura * 0.08 else y / largura
                    v = (transversal + 0.5) * max(0.4, largura / 0.26)
                coords.append((u, v))
            else:
                if tampa:
                    u = deslocamento + 0.1 + (z / espessura) * 0.04
                    v = v0 + (y / largura + 0.5) * (v1 - v0)
                else:
                    u = deslocamento + direcao_u * (x + comprimento * 0.5) / escala_u
                    transversal = z / espessura if largura_face < largura * 0.08 else y / largura
                    v = v0 + (transversal + 0.5) * (v1 - v0)
                coords.append((u, max(v0, min(v1, v))))
        uvs.append(coords)
    return uvs


def caixa_u(malha, x0, x1, y0, y1, z0, z1, faixa, rng, slot=0):
    """Caixa fechada leve (12 triângulos) em coordenadas Unity."""
    cantos = (
        (x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
        (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1),
    )
    vertices = [de_unity(*p) for p in cantos]
    faces = (
        (0, 3, 2, 1), (4, 5, 6, 7),
        (0, 1, 5, 4), (2, 3, 7, 6),
        (0, 4, 7, 3), (1, 2, 6, 5),
    )
    v0, v1 = mj.FAIXAS[faixa]
    desloc = rng.random()
    lx = max(0.01, x1 - x0)
    ly = max(0.01, y1 - y0)
    lz = max(0.01, z1 - z0)
    uvs = []
    for f_idx, face in enumerate(faces):
        coords = []
        for i in face:
            x, y, z = cantos[i]
            if f_idx in (0, 1):
                a, b = (x - x0) / lx, (y - y0) / ly
            elif f_idx in (2, 3):
                a, b = (x - x0) / lx, (z - z0) / lz
            else:
                a, b = (z - z0) / lz, (y - y0) / ly
            if slot == 1:
                coords.append((desloc + a * 2.0, b * 2.0))
            else:
                coords.append((desloc + a * 0.55, v0 + b * (v1 - v0)))
        uvs.append(coords)
    malha.adicionar(vertices, faces, uvs, slot=slot)


def prisma_oiton_u(malha, x0, x1, z0, z1, y_base, y_topo_z0, y_topo_z1, faixa, rng):
    """Tábua vertical com topo inclinado (12 triângulos), para fechar as laterais do telhado."""
    cantos = (
        (x0, y_base, z0), (x1, y_base, z0), (x1, y_topo_z0, z0), (x0, y_topo_z0, z0),
        (x0, y_base, z1), (x1, y_base, z1), (x1, y_topo_z1, z1), (x0, y_topo_z1, z1),
    )
    vertices = [de_unity(*p) for p in cantos]
    faces = (
        (0, 3, 2, 1), (4, 5, 6, 7),
        (0, 1, 5, 4), (2, 3, 7, 6),
        (0, 4, 7, 3), (1, 2, 6, 5),
    )
    v0, v1 = mj.FAIXAS[faixa]
    desloc = rng.random()
    lz = max(0.01, z1 - z0)
    ly = max(0.05, max(y_topo_z0, y_topo_z1) - y_base)
    lx = max(0.01, x1 - x0)
    uvs = []
    for f_idx, face in enumerate(faces):
        coords = []
        for i in face:
            x, y, z = cantos[i]
            if f_idx in (4, 5):
                u = desloc + (y - y_base) / 2.2
                v = v0 + ((z - z0) / lz) * (v1 - v0)
            elif f_idx in (0, 1):
                u = desloc + (y - y_base) / 2.2
                v = v0 + ((x - x0) / lx) * (v1 - v0)
            else:
                u = desloc + (z - z0) / 2.2
                v = v0 + ((x - x0) / lx) * (v1 - v0)
            coords.append((u, max(v0, min(v1, v))))
        uvs.append(coords)
    malha.adicionar(vertices, faces, uvs, slot=0)


def tronco_u(malha, inicio_u, fim_u, raio, faixa, rng, lados=8, aneis=3, escuro=False):
    mj.tronco(malha, de_unity(*inicio_u), de_unity(*fim_u), raio, faixa, rng,
              lados=lados, aneis=aneis, escuro=escuro)


def amarracao_poste_u(malha, xu, zu, raio, yu, voltas=1.5, passos_volta=6,
                      passo_vertical=0.026, raio_corda=0.012):
    """Espiral de corda em torno de um poste vertical (eixo +Y Unity)."""
    passos = int(round(voltas * passos_volta)) + 1
    caminho = []
    for i in range(passos):
        ang = i * math.tau / passos_volta
        caminho.append(de_unity(
            xu + math.cos(ang) * raio,
            yu + i * passo_vertical / passos_volta,
            zu + math.sin(ang) * raio,
        ))
    mj.corda(malha, caminho, raio=raio_corda, referencia=de_unity(0.0, 1.0, 0.0))


def amarracao_viga_u(malha, xu, zu, largura_x, y_alto, y_baixo, raio_corda=0.011):
    """Uma volta contínua de corda abraçando a tábua e a viga logo abaixo (68 triângulos)."""
    meia = largura_x * 0.5 + 0.005
    canto = min(0.028, (y_alto - y_baixo) * 0.32)
    contorno = (
        (-meia + canto, y_alto), (meia - canto, y_alto),
        (meia, y_alto - canto), (meia, y_baixo + canto),
        (meia - canto, y_baixo), (-meia + canto, y_baixo),
        (-meia, y_baixo + canto), (-meia, y_alto - canto),
    )
    caminho = []
    for passo in range(9):
        lx, ly = contorno[passo % 8]
        caminho.append(de_unity(xu + lx, ly, zu + (passo / 8.0 - 0.5) * 0.026))
    mj.corda(malha, caminho, raio=raio_corda, referencia=de_unity(0.0, 0.0, 1.0))


def anel_corda_u(malha, xu, zu, raio, yu, altura=0.040, lados=6):
    """Anel fechado de corda envolvendo uma haste vertical (20 triângulos)."""
    vertices = []
    for y in (yu - altura * 0.5, yu + altura * 0.5):
        for i in range(lados):
            ang = math.tau * i / lados
            vertices.append(de_unity(xu + math.cos(ang) * raio, y, zu + math.sin(ang) * raio))
    faces = mj.faces_aneis(2, lados)
    uvs = []
    for numero, face in enumerate(faces):
        if numero in (0, len(faces) - 1):
            uvs.append([(0.5 + 0.4 * math.cos(math.tau * j / lados),
                         0.5 + 0.4 * math.sin(math.tau * j / lados)) for j in range(lados)])
        else:
            lado = (numero - 1) % lados
            uvs.append([((lado + (1 if j in (1, 2) else 0)) * 0.5,
                         0.0 if (i // lados) == 0 else 1.0)
                        for j, i in enumerate(face)])
    malha.adicionar(vertices, faces, uvs, slot=1)


def clampar_malha_unity(malha, min_x=None, max_x=None, min_y=None, max_y=None, min_z=None, max_z=None):
    """Garante que pequenas deformações orgânicas nunca passem da folga das emendas."""
    novos = []
    for xb, yb, zb in malha.vertices:
        xu, yu, zu = -xb, zb, -yb
        if min_x is not None:
            xu = max(min_x, xu)
        if max_x is not None:
            xu = min(max_x, xu)
        if min_y is not None:
            yu = max(min_y, yu)
        if max_y is not None:
            yu = min(max_y, yu)
        if min_z is not None:
            zu = max(min_z, zu)
        if max_z is not None:
            zu = min(max_z, zu)
        novos.append(de_unity(xu, yu, zu))
    malha.vertices = novos


# ---------- Modelagem das 11 peças ----------


def pilar():
    rng = random.Random(SEMENTE + 1)
    malha = mj.Malha("Pilar")
    topo = 2.40 - FOLGA
    # Tronco robusto com leve inclinação orgânica (96 tris).
    tronco_u(malha, (0.0, 0.0, 0.0), (0.010, topo, -0.006), 0.078, 1, rng, lados=10, aneis=5)
    # 2 amarrações de corda (2 * 76 = 152 tris → total ~248 tris ≤ 300).
    for yu in (0.12, 2.18):
        t = yu / topo
        amarracao_poste_u(malha, 0.010 * t, -0.006 * t, 0.092, yu, voltas=1.5, passos_volta=6, raio_corda=0.011)
    clampar_malha_unity(malha, min_y=0.0, max_y=topo)
    return malha


def piso():
    rng = random.Random(SEMENTE + 2)
    malha = mj.Malha("Piso")
    meio = 0.75 - FOLGA  # 0.744 m
    lado = meio * 2.0    # 1.488 m

    # 5 tábuas longitudinais chanfradas, topo exato em y = 0.0 (5 * 28 = 140 tris).
    pesos = [rng.uniform(0.94, 1.06) for _ in range(5)]
    fresta = 0.008
    larguras = [p / sum(pesos) * (lado - 4.0 * fresta) for p in pesos]
    cursor = -meio
    anterior = -1
    centros = []
    for largura in larguras:
        cx = cursor + largura * 0.5
        faixa = rng.choice([i for i in range(4) if i != anterior])
        tabua_u(malha, lado, largura, 0.048,
                lambda u, v, w, c=cx: (c + v, -0.024 + w, u),
                faixa, rng.random(), rng, deformar=True)
        centros.append((cx, largura))
        cursor += largura + fresta
        anterior = faixa

    # Subcamada fina para vedar frestas entre andares (12 tris).
    caixa_u(malha, -meio + 0.006, meio - 0.006, -0.068, -0.049, -meio + 0.006, meio - 0.006, 2, rng)

    # 2 vigas de tronco por baixo (2 * 44 = 88 tris), base chegando a y = -0.120.
    for zu in (-0.48, 0.48):
        tronco_u(malha, (-meio + 0.006, -0.092, zu), (meio - 0.006, -0.092, zu + 0.004),
                 0.028, 2, rng, lados=8, aneis=3)

    # 2 caibros transversais de reforço nas bordas (2 * 28 = 56 tris).
    for xu in (-0.54, 0.54):
        tabua_u(malha, lado - 0.02, 0.064, 0.048,
                lambda u, v, w, c=xu: (c + v, -0.094 + w, u),
                1, rng.random(), rng, deformar=False)

    # 2 amarrações de corda abraçando tábuas e vigas (2 * 68 = 136 tris → total ~432 tris ≤ 500).
    for idx_tabua, zu in ((1, -0.48), (3, 0.48)):
        cx, larg = centros[idx_tabua]
        amarracao_viga_u(malha, cx, zu, larg, -0.011, -0.109, raio_corda=0.010)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=-0.120, max_y=0.0, min_z=-meio, max_z=meio)
    return malha


def parede():
    rng = random.Random(SEMENTE + 3)
    malha = mj.Malha("Parede")
    meio = 0.75 - FOLGA
    topo = 2.40 - FOLGA

    # 7 tábuas verticais cobrindo o vão entre os postes (7 * 28 = 196 tris).
    anterior = -1
    for i in range(7):
        cx = (i - 3) * 0.186
        altura = topo - rng.uniform(0.0, 0.018)
        faixa = rng.choice([j for j in range(4) if j != anterior])
        tabua_u(malha, altura, rng.uniform(0.172, 0.180), 0.050,
                lambda u, v, w, c=cx, h=altura: (c + v, u + h * 0.5, w),
                faixa, rng.random(), rng, deformar=True)
        anterior = faixa

    # 3 travessas horizontais estruturais (3 * 28 = 84 tris).
    for yu in (0.28, 1.22, 2.14):
        tabua_u(malha, 1.40, 0.110, 0.042,
                lambda u, v, w, h=yu: (u, h + v, 0.046 + w),
                1, rng.random(), rng, deformar=False)

    # 2 postes laterais (2 * 60 = 120 tris) + 4 amarrações de corda (4 * 60 = 240 tris → total ~640 ≤ 700).
    for xu, desvio in ((-0.662, -0.004), (0.662, 0.004)):
        tronco_u(malha, (xu, 0.0, 0.0), (xu + desvio, topo, 0.003), 0.054, 2, rng, lados=8, aneis=4)
        for yu in (0.25, 2.11):
            t = yu / topo
            amarracao_poste_u(malha, xu + desvio * t, 0.003 * t, 0.066, yu, voltas=1.2, passos_volta=6, raio_corda=0.011)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=0.0, max_y=topo, min_z=-0.085, max_z=0.090)
    return malha


def janela():
    rng = random.Random(SEMENTE + 4)
    malha = mj.Malha("Janela")
    meio = 0.75 - FOLGA
    topo = 2.40 - FOLGA
    vao_x = 0.36   # vão de 0.72 m de largura
    vao_y0 = 1.05  # vão de 0.80 m de altura (1.05 .. 1.85)
    vao_y1 = 1.85

    # 2 postes laterais (2 * 44 = 88 tris).
    for xu in (-0.662, 0.662):
        tronco_u(malha, (xu, 0.0, 0.0), (xu, topo, 0.002), 0.054, 2, rng, lados=8, aneis=3)

    # 4 tábuas inteiras nas laterais do vão (4 * 28 = 112 tris).
    for idx, cx in enumerate((-0.545, -0.420, 0.420, 0.545)):
        tabua_u(malha, topo - 0.004, 0.118, 0.050,
                lambda u, v, w, c=cx: (c + v, u + (topo - 0.004) * 0.5, w),
                idx % 4, rng.random(), rng, deformar=True)

    # 3 tábuas curtas abaixo do vão + 3 acima (6 * 28 = 168 tris).
    for i in range(3):
        cx = (i - 1) * 0.236
        tabua_u(malha, vao_y0 - 0.01, 0.226, 0.050,
                lambda u, v, w, c=cx: (c + v, u + (vao_y0 - 0.01) * 0.5, w),
                (i + 1) % 4, rng.random(), rng, deformar=False)
        h_cima = topo - vao_y1 - 0.01
        tabua_u(malha, h_cima, 0.226, 0.050,
                lambda u, v, w, c=cx, hc=h_cima: (c + v, vao_y1 + 0.01 + u + hc * 0.5, w),
                (i + 2) % 4, rng.random(), rng, deformar=False)

    # Moldura do vão: peitoril, verga e 2 batentes laterais (4 * 28 = 112 tris).
    tabua_u(malha, vao_x * 2.0 + 0.14, 0.058, 0.096,
            lambda u, v, w: (u, vao_y0 - 0.026 + v, w),
            1, rng.random(), rng, deformar=False)
    tabua_u(malha, vao_x * 2.0 + 0.14, 0.058, 0.088,
            lambda u, v, w: (u, vao_y1 + 0.026 + v, w),
            1, rng.random(), rng, deformar=False)
    for sx in (-1.0, 1.0):
        tabua_u(malha, vao_y1 - vao_y0 + 0.01, 0.048, 0.082,
                lambda u, v, w, s=sx: (s * (vao_x + 0.020) + v, (vao_y0 + vao_y1) * 0.5 + u, w),
                2, rng.random(), rng, deformar=False)

    # 2 travessas estruturais da parede (2 * 28 = 56 tris).
    for yu in (0.28, 2.14):
        tabua_u(malha, 1.38, 0.105, 0.040,
                lambda u, v, w, h=yu: (u, h + v, 0.046 + w),
                0, rng.random(), rng, deformar=False)

    # Cruz de madeira fina no vão da janela (2 * 12 = 24 tris).
    caixa_u(malha, -vao_x, vao_x, 1.435, 1.465, -0.015, 0.015, 3, rng)
    caixa_u(malha, -0.015, 0.015, vao_y0, vao_y1, -0.014, 0.014, 3, rng)

    # 4 amarrações de corda nos postes (4 * 44 = 176 tris → total ~736 ≤ 800).
    for xu in (-0.662, 0.662):
        for yu in (0.25, 2.11):
            amarracao_poste_u(malha, xu, 0.0, 0.066, yu, voltas=1.0, passos_volta=5, raio_corda=0.011)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=0.0, max_y=topo, min_z=-0.085, max_z=0.090)
    return malha


def porta():
    rng = random.Random(SEMENTE + 5)
    malha = mj.Malha("Porta")
    meio = 0.75 - FOLGA
    topo = 2.40 - FOLGA
    vao_x = 0.45   # vão livre de 0.90 m de largura
    vao_y = 2.04   # vão livre de 2.04 m de altura

    # 2 postes laterais (2 * 44 = 88 tris).
    for xu in (-0.662, 0.662):
        tronco_u(malha, (xu, 0.0, 0.0), (xu, topo, 0.002), 0.054, 2, rng, lados=8, aneis=3)

    # 2 tábuas laterais de fechamento entre o poste e o batente (2 * 28 = 56 tris).
    for idx, sx in enumerate((-1.0, 1.0)):
        tabua_u(malha, topo - 0.004, 0.135, 0.050,
                lambda u, v, w, s=sx: (s * 0.556 + v, u + (topo - 0.004) * 0.5, w),
                idx, rng.random(), rng, deformar=False)

    # 2 batentes verticais do portal (2 * 28 = 56 tris).
    for sx in (-1.0, 1.0):
        tabua_u(malha, vao_y + 0.02, 0.062, 0.086,
                lambda u, v, w, s=sx: (s * (vao_x + 0.031) + v, u + (vao_y + 0.02) * 0.5, w),
                2, rng.random(), rng, deformar=False)

    # Verga robusta sobre o vão (28 tris).
    tabua_u(malha, vao_x * 2.0 + 0.14, 0.072, 0.094,
            lambda u, v, w: (u, vao_y + 0.036 + v, w),
            1, rng.random(), rng, deformar=False)

    # 3 tábuas curtas acima da verga (3 * 28 = 84 tris).
    h_bandeira = topo - (vao_y + 0.072)
    for i in range(3):
        cx = (i - 1) * 0.295
        tabua_u(malha, h_bandeira, 0.285, 0.050,
                lambda u, v, w, c=cx, hb=h_bandeira: (c + v, vao_y + 0.072 + u + hb * 0.5, w),
                (i + 1) % 4, rng.random(), rng, deformar=False)

    # 1 travessa superior ligando os postes (28 tris).
    tabua_u(malha, 1.38, 0.095, 0.040,
            lambda u, v, w: (u, 2.24 + v, 0.046 + w),
            0, rng.random(), rng, deformar=False)

    # 2 amarrações de corda nos postes superiores (2 * 52 = 104 tris → total ~444 ≤ 500).
    for xu in (-0.662, 0.662):
        amarracao_poste_u(malha, xu, 0.0, 0.066, 2.18, voltas=1.0, passos_volta=6, raio_corda=0.011)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=0.0, max_y=topo, min_z=-0.085, max_z=0.090)
    return malha


def folha_porta():
    """Folha da porta separada, pivô exato na dobradiça (x=0, y=0, z=0), largura 0.88 m para +X."""
    rng = random.Random(SEMENTE + 6)
    malha = mj.Malha("FolhaPorta")
    larg_total = 0.880
    y_base = 0.015
    y_topo = 2.020
    altura = y_topo - y_base

    # 4 tábuas verticais chanfradas de x = 0.010 até 0.880 (4 * 28 = 112 tris).
    fresta = 0.006
    larg_t = (larg_total - 0.010 - 3.0 * fresta) / 4.0
    cursor = 0.010
    for i in range(4):
        cx = cursor + larg_t * 0.5
        tabua_u(malha, altura, larg_t, 0.042,
                lambda u, v, w, c=cx: (c + v, y_base + altura * 0.5 + u, w),
                i % 4, rng.random(), rng, deformar=False)
        cursor += larg_t + fresta

    # 2 travessas horizontais em Z (frente) + 1 travessa diagonal (3 * 28 = 84 tris).
    for yu in (0.36, 1.66):
        tabua_u(malha, 0.78, 0.105, 0.030,
                lambda u, v, w, h=yu: (0.445 + u, h + v, 0.032 + w),
                1, rng.random(), rng, deformar=False)

    ang = math.atan2(1.16, 0.64)
    comp_diag = math.hypot(0.64, 1.16)
    ca, sa = math.cos(ang), math.sin(ang)
    tabua_u(malha, comp_diag, 0.088, 0.026,
            lambda u, v, w: (0.445 + u * ca - v * sa, 1.01 + u * sa + v * ca, 0.030 + w),
            2, rng.random(), rng, deformar=False)

    # 2 puxadores rústicos (frente e verso, lado da maçaneta x = 0.77, y = 1.02) (2 * 20 = 40 tris).
    for sz in (-1.0, 1.0):
        tronco_u(malha, (0.77, 0.94, sz * 0.042), (0.77, 1.10, sz * 0.042),
                 0.017, 2, rng, lados=6, aneis=2, escuro=True)

    # 2 laços de corda nas dobradiças (sempre com x > 0 para não esmagar no pivô) (2 * 36 = 72 tris → total ~308 ≤ 350).
    for yu in (0.36, 1.66):
        caminho = [
            de_unity(0.068, yu - 0.018, 0.048),
            de_unity(0.018, yu - 0.008, 0.040),
            de_unity(0.012, yu, 0.0),
            de_unity(0.018, yu + 0.008, -0.040),
            de_unity(0.068, yu + 0.018, -0.048),
        ]
        mj.corda(malha, caminho, raio=0.011, referencia=de_unity(0.0, 1.0, 0.0))

    clampar_malha_unity(malha, min_x=0.0, max_x=larg_total, min_y=0.0, max_y=y_topo)
    return malha


def cerca():
    rng = random.Random(SEMENTE + 7)
    malha = mj.Malha("Cerca")
    meio = 0.75 - FOLGA
    altura = 0.85 - 0.004  # 0.846 m

    # 2 postes laterais (2 * 44 = 88 tris) + 1 poste central (32 tris).
    for xu in (-0.666, 0.666):
        tronco_u(malha, (xu, 0.0, 0.0), (xu, altura, 0.002), 0.052, 2, rng, lados=8, aneis=3)
    tronco_u(malha, (0.0, 0.0, 0.0), (0.0, altura - 0.015, 0.0), 0.040, 1, rng, lados=6, aneis=3)

    # 2 balaustres intermediários (2 * 28 = 56 tris).
    for idx, xu in enumerate((-0.333, 0.333)):
        tabua_u(malha, 0.78, 0.078, 0.036,
                lambda u, v, w, c=xu: (c + v, 0.39 + u, w),
                idx, rng.random(), rng, deformar=False)

    # 2 trilhos horizontais (2 * 28 = 56 tris).
    for idx, yu in enumerate((0.34, 0.71)):
        tabua_u(malha, 1.39, 0.095, 0.042,
                lambda u, v, w, h=yu: (u, h + v, 0.034 + w),
                (idx + 2) % 4, rng.random(), rng, deformar=False)

    # 2 amarrações de corda nos postes laterais (2 * 44 = 88 tris → total ~320 ≤ 350).
    for xu in (-0.666, 0.666):
        amarracao_poste_u(malha, xu, 0.0, 0.064, 0.68, voltas=1.0, passos_volta=5, raio_corda=0.011)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=0.0, max_y=0.85)
    return malha


def _longarina_escada(malha, x_centro, largura_x, z0, z1, faixa, rng):
    """Longarina chanfrada de 3 anéis (44 tris), com pé apoiado no chão e topo em 2.394 m."""
    meio = 0.75 - FOLGA
    topo = 2.40 - FOLGA
    secoes = (
        (z0, 0.000, 0.220),
        (z0 + 0.144, 0.000, 0.450),
        (z1, 2.090, topo),
    )
    vertices, locais = [], []
    for z, y_inf, y_sup in secoes:
        h = y_sup - y_inf
        yc = (y_inf + y_sup) * 0.5
        secao = mj.secao_chanfrada(largura_x, h, 0.008, 1)
        for dx, dy in secao:
            vertices.append(de_unity(x_centro + dx, yc + dy, z))
            locais.append((z + meio, dx, dy))
    faces = mj.faces_aneis(len(secoes), 8)
    uvs = _uvs_tabua(faces, locais, z1 - z0, largura_x, 0.24, faixa, rng.random(), 1.0, 2.4, 0)
    malha.adicionar(vertices, faces, uvs, slot=0)


def escada():
    """Escada de 10 degraus subindo para +Z local (1.5 m avanço × 2.4 m subida).

    Cada degrau fica centrado na rampa reta y = 1.6 * (z + 0.75), mantendo folga ≤ 0.12 m.
    """
    rng = random.Random(SEMENTE + 8)
    malha = mj.Malha("Escada")
    meio = 0.75 - FOLGA
    topo = 2.40 - FOLGA

    # 2 longarinas laterais + 1 longarina central (3 * 44 = 132 tris).
    for idx, xu in enumerate((-0.694, 0.694)):
        _longarina_escada(malha, xu, 0.096, -meio, meio, idx, rng)
    _longarina_escada(malha, 0.0, 0.072, -meio + 0.01, meio - 0.01, 2, rng)

    # 10 degraus chanfrados acompanhando a rampa reta com folga estrita <= 0.12 m (10 * 28 = 280 tris).
    n_degraus = 10
    passo_z = 1.5 / n_degraus
    passo_y = 2.4 / n_degraus
    for i in range(n_degraus):
        zc = -0.75 + (i + 0.5) * passo_z
        y_topo = (i + 0.5) * passo_y
        prof = 0.146  # 1.6 * (0.146/2) = 0.1168 m <= 0.12 m da rampa reta
        if i == 0:
            z_min = max(-meio, zc - prof * 0.5)
            z_max = zc + prof * 0.5
            zc = (z_min + z_max) * 0.5
            prof = z_max - z_min
        elif i == n_degraus - 1:
            z_min = zc - prof * 0.5
            z_max = min(meio, zc + prof * 0.5)
            zc = (z_min + z_max) * 0.5
            prof = z_max - z_min
        tabua_u(malha, 1.32, prof, 0.044,
                lambda u, v, w, cz=zc, yt=y_topo: (u, yt - 0.022 + w, cz + v),
                i % 4, rng.random(), rng, deformar=False)

    # 2 postes traseiros de apoio + 2 travessas traseiras (2 * 44 + 2 * 28 = 144 tris).
    for xu in (-0.662, 0.662):
        tronco_u(malha, (xu, 0.0, 0.665), (xu, 2.26, 0.665), 0.048, 2, rng, lados=8, aneis=3)
    for yu in (0.62, 1.56):
        tabua_u(malha, 1.36, 0.090, 0.040,
                lambda u, v, w, h=yu: (u, h + v, 0.692 + w),
                1, rng.random(), rng, deformar=False)

    # 4 amarrações de corda nos postes traseiros (4 * 44 = 176 tris → total ~732 ≤ 900).
    for xu in (-0.662, 0.662):
        for yu in (0.58, 2.08):
            amarracao_poste_u(malha, xu, 0.665, 0.060, yu, voltas=1.0, passos_volta=5, raio_corda=0.011)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=0.0, max_y=topo, min_z=-meio, max_z=meio)
    return malha


def escada_mao():
    """Escada de mão encostada na borda +Z local (até 0.35 m dela), de 0 a 2.4 m."""
    rng = random.Random(SEMENTE + 9)
    malha = mj.Malha("EscadaMao")
    topo = 2.40 - FOLGA
    z_haste = 0.645  # a ~10 cm da borda +Z (0.75), folga para parede atrás e dentro de 0.35 m

    # 2 hastes verticais (2 * 44 = 88 tris).
    for xu in (-0.255, 0.255):
        tronco_u(malha, (xu, 0.0, z_haste), (xu, topo, z_haste), 0.034, 1, rng, lados=8, aneis=3)

    # 8 degraus horizontais (8 * 20 = 160 tris).
    for i in range(8):
        yu = 0.24 + i * 0.295
        tronco_u(malha, (-0.265, yu, z_haste - 0.024), (0.265, yu, z_haste - 0.024),
                 0.021, i % 4, rng, lados=6, aneis=2)

    # 4 anéis de corda prendendo os degraus extremos (4 * 20 = 80 tris → total ~328 ≤ 350).
    for xu in (-0.255, 0.255):
        for yu in (0.24, 2.305):
            anel_corda_u(malha, xu, z_haste, 0.044, yu, altura=0.042, lados=6)

    clampar_malha_unity(malha, min_x=-0.32, max_x=0.32, min_y=0.0, max_y=topo, min_z=0.45, max_z=0.744)
    return malha


def telhado():
    """Telhado reto: palha/sapê (slot 1) sobre tábuas e vigas de madeira (slot 0), topo no pivô."""
    rng = random.Random(SEMENTE + 10)
    malha = mj.Malha("Telhado")
    meio = 0.75 - FOLGA
    lado = meio * 2.0

    # 6 camadas sobrepostas de palha/sapê (6 * 28 = 168 tris, slot 1 = Corda).
    n_camadas = 6
    passo_z = lado / n_camadas
    ang = math.radians(3.5)
    ca, sa = math.cos(ang), math.sin(ang)
    for i in range(n_camadas):
        zc = -meio + (i + 0.5) * passo_z
        larg_camada = passo_z + 0.020 if i < n_camadas - 1 else passo_z - 0.008
        y_centro = -0.027 - (i % 2) * 0.003
        tabua_u(malha, lado, larg_camada, 0.036,
                lambda u, v, w, cz=zc, yc=y_centro: (u, yc + w * ca + v * sa, cz + v * ca - w * sa),
                i % 4, rng.random(), rng, slot=1, chanfro=0.008, deformar=False)

    # 4 tábuas de madeira sob a palha (4 * 28 = 112 tris).
    larg_t = lado / 4.0 - 0.004
    for i in range(4):
        cx = -meio + (i + 0.5) * (lado / 4.0)
        tabua_u(malha, lado - 0.01, larg_t, 0.038,
                lambda u, v, w, c=cx: (c + v, -0.072 + w, u),
                i % 4, rng.random(), rng, deformar=False)

    # 2 vigas de tronco por baixo (2 * 44 = 88 tris) + 2 caibros transversais (2 * 28 = 56 tris).
    for zu in (-0.48, 0.48):
        tronco_u(malha, (-meio + 0.01, -0.132, zu), (meio - 0.01, -0.132, zu),
                 0.039, 2, rng, lados=8, aneis=3)
    for xu in (-0.54, 0.54):
        tabua_u(malha, lado - 0.02, 0.068, 0.050,
                lambda u, v, w, c=xu: (c + v, -0.118 + w, u),
                1, rng.random(), rng, deformar=False)

    # 2 amarrações de corda abraçando os encontros viga/caibro (2 * 68 = 136 tris → total ~560 ≤ 600).
    for xu, zu in ((-0.54, -0.48), (0.54, 0.48)):
        amarracao_viga_u(malha, xu, zu, 0.074, -0.088, -0.168, raio_corda=0.010)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=-0.180, max_y=0.0, min_z=-meio, max_z=meio)
    return malha


def telhado_inclinado():
    """Telhado inclinado subindo 1.2 m para +Z local, com laterais triangulares fechadas."""
    rng = random.Random(SEMENTE + 11)
    malha = mj.Malha("TelhadoInclinado")
    meio = 0.75 - FOLGA  # 0.744 m
    lado = meio * 2.0    # 1.488 m
    subida = 1.200
    ang = math.atan2(subida, lado)
    ca, sa = math.cos(ang), math.sin(ang)
    comp_rampa = math.hypot(lado, subida)

    def ponto_rampa(x, s_rampa, n_perp):
        """s_rampa em [-comp_rampa/2, +comp_rampa/2]; n_perp perpendicular à superfície (+ = fora)."""
        z = s_rampa * ca - n_perp * sa
        y = (subida * 0.5) + s_rampa * sa + n_perp * ca
        return (x, y, z)

    # 5 camadas sobrepostas de palha/sapê subindo para +Z (5 * 28 = 140 tris, slot 1 = Corda).
    n_camadas = 5
    passo_s = (comp_rampa - 0.03) / n_camadas
    for i in range(n_camadas):
        sc = -(comp_rampa - 0.03) * 0.5 + (i + 0.5) * passo_s
        larg_s = passo_s + 0.014 if i < n_camadas - 1 else passo_s - 0.008
        n_desloc = -0.020 + (i % 2) * 0.004
        tabua_u(malha, lado, larg_s, 0.036,
                lambda u, v, w, s=sc, nd=n_desloc: ponto_rampa(u, s + v, nd + w),
                i % 4, rng.random(), rng, slot=1, chanfro=0.008, deformar=False)

    # 4 tábuas de madeira inclinadas sob a palha (4 * 28 = 112 tris).
    larg_t = lado / 4.0 - 0.006
    for i in range(4):
        cx = -meio + (i + 0.5) * (lado / 4.0)
        tabua_u(malha, comp_rampa - 0.05, larg_t, 0.036,
                lambda u, v, w, c=cx: ponto_rampa(c + v, u, -0.062 + w),
                i % 4, rng.random(), rng, deformar=False)

    # 2 caibros inclinados + viga de cumeeira + viga de beiral (4 * 28 = 112 tris).
    for xu in (-0.61, 0.61):
        tabua_u(malha, comp_rampa - 0.08, 0.072, 0.064,
                lambda u, v, w, c=xu: ponto_rampa(c + v, u, -0.105 + w),
                2, rng.random(), rng, deformar=False)
    tabua_u(malha, lado - 0.04, 0.076, 0.076,
            lambda u, v, w: (u, 1.06 + w, meio - 0.075 + v),
            1, rng.random(), rng, deformar=False)
    tabua_u(malha, lado - 0.04, 0.076, 0.072,
            lambda u, v, w: (u, -0.072 + w, -meio + 0.055 + v),
            1, rng.random(), rng, deformar=False)

    # Laterais fechadas (empenas triangulares em x = ±meio): 4 tábuas por lado abaixo da palha (8 * 12 = 96 tris).
    z_ini_oitao = -0.60
    z_fim_oitao = meio - 0.01
    n_oitao = 4
    passo_z = (z_fim_oitao - z_ini_oitao) / n_oitao
    for sx in (-1.0, 1.0):
        x0 = sx * (meio - 0.044) if sx > 0 else -meio
        x1 = meio if sx > 0 else -(meio - 0.044)
        for i in range(n_oitao):
            z0 = z_ini_oitao + i * passo_z
            z1 = z0 + passo_z - 0.004
            t0 = (z0 + meio) / lado
            t1 = (z1 + meio) / lado
            yt0 = max(0.050, t0 * subida - 0.042)
            yt1 = max(0.080, t1 * subida - 0.042)
            prisma_oiton_u(malha, x0, x1, z0, z1, -0.040, yt0, yt1, (i + (1 if sx > 0 else 0)) % 4, rng)

    # 2 amarrações de corda na cumeeira (2 * 52 = 104 tris → total ~564 ≤ 800).
    for xu in (-0.61, 0.61):
        amarracao_poste_u(malha, xu, meio - 0.075, 0.050, 1.03, voltas=1.0, passos_volta=6,
                          passo_vertical=0.022, raio_corda=0.010)

    clampar_malha_unity(malha, min_x=-meio, max_x=meio, min_y=-0.120, max_y=subida, min_z=-meio, max_z=meio)
    return malha


# ---------- Validação, exportação e conferência FBX ----------


def validar_peca(obj):
    nome = obj.name
    dados = obj.data
    dados.calc_loop_triangles()
    triangulos = len(dados.loop_triangles)
    orcamento = ORCAMENTOS[nome]
    assert triangulos <= orcamento, f"{nome}: {triangulos} triangulos > orcamento {orcamento}"
    assert [m.name for m in dados.materials] == ["Madeira", "Corda"], f"{nome}: materiais incorretos"
    assert len(obj.modifiers) == 0, f"{nome}: modificador pendente"
    assert tuple(obj.location) == (0, 0, 0) and tuple(obj.scale) == (1, 1, 1), f"{nome}: transform suja"
    assert all(p.area > 1e-10 for p in dados.polygons), f"{nome}: face degenerada"
    assert all(p.material_index in (0, 1) for p in dados.polygons), f"{nome}: slot invalido"
    assert {p.material_index for p in dados.polygons} == {0, 1}, f"{nome}: faltou um dos dois materiais"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co), f"{nome}: vertice nao finito"

    b = bounds_unity(obj)
    esp = BOUNDS_ESPERADOS[nome]
    nomes_lim = ("minX", "maxX", "minY", "maxY", "minZ", "maxZ")
    for label, medido, esperado in zip(nomes_lim, b, esp):
        if esperado is not None:
            assert abs(medido - esperado) <= TOLERANCIA_BOUNDS, (
                f"{nome}: {label}={medido:.4f} fora de {esperado:.4f} +- {TOLERANCIA_BOUNDS}"
            )

    # Regras específicas por tipo de peça.
    if nome == "Pilar":
        assert max(abs(b[0]), abs(b[1]), abs(b[4]), abs(b[5])) <= 0.12 + TOLERANCIA_BOUNDS, (
            f"Pilar: raio excede colisao 0.12 m: {b}"
        )
    elif nome == "Escada":
        # Confere que sobe para +Z do Unity (média de Y em Z > 0.3 maior que em Z < -0.3).
        ys_alto = [v.co.z for v in dados.vertices if -v.co.y > 0.3]
        ys_baixo = [v.co.z for v in dados.vertices if -v.co.y < -0.3]
        assert sum(ys_alto) / len(ys_alto) > sum(ys_baixo) / len(ys_baixo) + 1.0, (
            "Escada: direcao de subida nao aponta para +Z Unity"
        )
        # Confere que os 10 degraus acompanham a rampa reta y = 1.6 * (z + 0.75) com folga <= 0.12 m.
        arvore = BVHTree.FromPolygons([v.co for v in dados.vertices],
                                      [tuple(p.vertices) for p in dados.polygons])
        for i in range(10):
            zc = -0.75 + (i + 0.5) * 0.15
            for dz in (-0.068, 0.0, 0.068):
                z_teste = max(-0.742, min(0.742, zc + dz))
                acerto = arvore.ray_cast(Vector(de_unity(0.30, 3.0, z_teste)),
                                         Vector(de_unity(0.0, -1.0, 0.0)), 4.0)
                assert acerto[0] is not None, f"Escada: degrau {i} falhou no raycast em z={z_teste:.3f}"
                y_degrau = acerto[0].z
                y_rampa = 1.6 * (z_teste + 0.75)
                assert abs(y_degrau - y_rampa) <= 0.121, (
                    f"Escada: degrau {i} fora da rampa (y={y_degrau:.3f}, rampa={y_rampa:.3f})"
                )
    elif nome == "EscadaMao":
        assert b[4] >= 0.40 - TOLERANCIA_BOUNDS and b[5] <= 0.75, (
            f"EscadaMao: deve ficar encostada na borda +Z (0.40..0.75), medido Z={b[4]:.3f}..{b[5]:.3f}"
        )
    elif nome == "TelhadoInclinado":
        # Confere que sobe para +Z do Unity até ~1.2 m.
        max_y_mais_z = max(v.co.z for v in dados.vertices if -v.co.y > 0.5)
        max_y_menos_z = max(v.co.z for v in dados.vertices if -v.co.y < -0.5)
        assert abs(max_y_mais_z - 1.20) <= TOLERANCIA_BOUNDS and max_y_menos_z <= 0.28, (
            f"TelhadoInclinado: nao sobe 1.2 m para +Z (maxY+Z={max_y_mais_z:.3f}, maxY-Z={max_y_menos_z:.3f})"
        )
    elif nome in ("Janela", "Porta"):
        arvore = BVHTree.FromPolygons([v.co for v in dados.vertices],
                                      [tuple(p.vertices) for p in dados.polygons])
        pontos_livres = (
            ((-0.18, 1.25), (0.18, 1.25), (-0.18, 1.65), (0.18, 1.65))
            if nome == "Janela" else ((0.0, 1.0), (-0.25, 1.0), (0.25, 1.0))
        )
        for xu, yu in pontos_livres:
            origem = Vector(de_unity(xu, yu, -0.5))
            direcao = Vector(de_unity(0.0, 0.0, 1.0))
            assert arvore.ray_cast(origem, direcao, 1.0)[0] is None, (
                f"{nome}: vao bloqueado em ({xu}, {yu})"
            )

    print(
        f"VALIDADO {nome:16s}: {triangulos:3d}/{orcamento:3d} tris | "
        f"Unity X=[{b[0]:+.3f},{b[1]:+.3f}] Y=[{b[2]:+.3f},{b[3]:+.3f}] Z=[{b[4]:+.3f},{b[5]:+.3f}]",
        flush=True,
    )
    return triangulos


def exportar_fbx(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(MODELOS / (obj.name + ".fbx")), use_selection=True,
        object_types={"MESH"}, global_scale=1.0, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False,
        use_triangles=True, bake_anim=False, add_leaf_bones=False,
        path_mode="RELATIVE", embed_textures=False, use_custom_props=False,
    )


def conferir_fbx(original):
    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=str(MODELOS / (original.name + ".fbx")))
    importados = list(set(bpy.data.objects) - anteriores)
    assert len(importados) == 1 and importados[0].type == "MESH"
    importado = importados[0]
    matriz = importado.matrix_basis
    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in original.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in (matriz @ v.co)) for v in importado.data.vertices)
    assert len(esperados) == len(recebidos), original.name + ": vertices alterados no FBX"
    assert all(abs(a - b) < 0.00003 for v, w in zip(esperados, recebidos)
               for a, b in zip(v, w)), original.name + ": escala/eixos alterados"
    assert importado.location.length < 0.00001, original.name + ": origem alterada"
    assert [m.name.split(".")[0] for m in importado.data.materials] == ["Madeira", "Corda"]
    assert len(importado.data.polygons) == len(original.data.polygons)
    assert importado.data.uv_layers.active is not None
    malha_importada = importado.data
    bpy.data.objects.remove(importado, do_unlink=True)
    bpy.data.meshes.remove(malha_importada)
    for mat in set(bpy.data.materials) - materiais_anteriores:
        if mat.users == 0:
            bpy.data.materials.remove(mat)
    print("FBX CONFERIDO: " + original.name, flush=True)


# ---------- Prévia visual ----------


def renderizar_previa(por_nome):
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_EEVEE_NEXT"
    cena.render.resolution_x = 1800
    cena.render.resolution_y = 1100
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.render.film_transparent = False
    cena.view_settings.view_transform = "AgX"
    cena.view_settings.look = "AgX - Medium High Contrast"
    cena.world.use_nodes = True
    fundo = cena.world.node_tree.nodes.get("Background")
    fundo.inputs["Color"].default_value = (0.24, 0.62, 0.86, 1.0)
    fundo.inputs["Strength"].default_value = 0.65

    # Duas fileiras em espaço Unity (convertidas para Blender).
    posicoes_unity = {
        "Pilar": (-4.0, 0.0, -1.6),
        "Cerca": (-2.4, 0.0, -1.6),
        "Parede": (-0.6, 0.0, -1.6),
        "Janela": (1.2, 0.0, -1.6),
        "Porta": (3.0, 0.0, -1.6),
        "FolhaPorta": (2.555, 0.0, -1.6),
        "Piso": (-3.6, 0.35, 1.5),
        "Escada": (-1.6, 0.0, 1.5),
        "EscadaMao": (0.1, 0.0, 1.2),
        "Telhado": (1.8, 0.45, 1.5),
        "TelhadoInclinado": (3.8, 0.15, 1.5),
    }
    for nome, pos_u in posicoes_unity.items():
        por_nome[nome].location = de_unity(*pos_u)
    # Folha levemente entreaberta na prévia para mostrar o pivô na dobradiça.
    por_nome["FolhaPorta"].rotation_euler = (0.0, 0.0, math.radians(-28.0))

    mj.luz("Sol lateral", "SUN", (-5, -6, 9), 2.3, (1.0, 0.88, 0.72))
    mj.luz("Preenchimento ceu", "AREA", (4, -7, 7), 420, (0.68, 0.84, 1.0), tamanho=8)
    mj.luz("Reflexo agua", "AREA", (0, -5, -4), 220, (0.60, 0.84, 1.0), tamanho=8)

    dados_cam = bpy.data.cameras.new("Camera previa construcao")
    camera = bpy.data.objects.new("Camera previa construcao", dados_cam)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados_cam.type = "ORTHO"
    dados_cam.ortho_scale = 11.2
    camera.location = de_unity(-6.2, 6.4, -10.2)
    mj.apontar(camera, de_unity(0.0, 1.0, 0.0))

    destino = PREVIAS / "construcao.png"
    cena.render.filepath = str(destino)
    print("Renderizando " + str(destino), flush=True)
    bpy.ops.render.render(write_still=True)


def executar():
    for arquivo in ("MadeiraCor.png", "MadeiraNormal.png", "Corda.png"):
        if not (mj.TEXTURAS / arquivo).is_file():
            raise FileNotFoundError("Textura necessaria: " + str(mj.TEXTURAS / arquivo))

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)

    cena = bpy.context.scene
    cena.unit_settings.system = "METRIC"
    cena.unit_settings.scale_length = 1.0

    materiais = (
        mj.material("Madeira", "MadeiraCor.png", "MadeiraNormal.png"),
        mj.material("Corda", "Corda.png"),
    )

    construtores = (
        pilar, piso, parede, janela, porta, folha_porta,
        cerca, escada, escada_mao, telhado, telhado_inclinado,
    )
    objetos = [fn().objeto(materiais) for fn in construtores]
    bpy.context.view_layer.update()

    total_tris = 0
    for obj in objetos:
        total_tris += validar_peca(obj)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar_fbx(obj)
        conferir_fbx(obj)

    renderizar_previa({obj.name: obj for obj in objetos})
    print(
        f"Concluido: {len(objetos)} FBX em {MODELOS} ({total_tris} triangulos no total) "
        f"e previa em {PREVIAS / 'construcao.png'}.",
        flush=True,
    )


if __name__ == "__main__":
    try:
        executar()
    except Exception as erro:
        print("ERRO em modelar_construcao.py:", erro, file=sys.stderr, flush=True)
        sys.exit(1)
