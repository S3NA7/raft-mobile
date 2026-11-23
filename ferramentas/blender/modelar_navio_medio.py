"""Fase E11 (Navio pirata médio — tier 2, GDD 11.4): modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  .\\ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_navio_medio.py

Convenções (idênticas ao NavioPequeno / modelar_navio.py):
- Coordenadas de construção em eixos Unity: X direita (estibordo), Y cima, Z frente (proa em +Z).
- 1 unidade = 1 metro.
- Pivôs e encaixes principais (coordenadas locais Unity no casco):
  * NavioMedio_Casco: pivô na linha d'água (0, 0, 0); ~17,0 m × ~6,0 m; convés plano em y = 1,60 m;
    tombadilho baixo na popa (z = -7,60..-4,00) com piso plano em y = 2,60 m;
    3 portinholas de canhão (2 a estibordo +X, 1 a bombordo -X);
    amurada de 1,10 m (y = 2,70 m) com 2 postos de tiro (recortes + sacos de areia + caixotes).
  * NavioMedio_Mastro: contém 2 objetos MESH nomeados MastroPrincipal (0, 0, -0,60) e MastroProa (0, 0, +4,40);
    encaixar o conjunto em (0,00, 1,60, 0,00) do Casco.
  * NavioMedio_Vela / NavioMedio_VelaRasgada: pivô no centro da verga (0, 0, 0);
    encaixar como filha de MastroPrincipal em (0,00, 6,90, 0,30) escala 1,00 e
    como filha de MastroProa em (0,00, 5,65, 0,25) escala 0,78.
  * BandeiraPirata / BandeiraBranca (do tier 1): filhas de MastroPrincipal em (0,00, 9,75, -0,09).
  * NavioMedio_Leme / NavioMedio_LemeQuebrado: pivô no eixo vertical na linha d'água (0, 0, 0);
    encaixa em (0,00, 0,00, -7,72) do Casco.
  * PirataAtirador: em pé (~1,76 m), pivô nos pés (0, 0, 0), mosquete em +Z, sem esqueleto,
    com Empty filho "Cano" exatamente no bocal em (0,165, 1,285, 1,115).
  * PirataAtirador_Caido: mesmo pirata tombado para trás no convés, pivô na base (0, 0, 0).
  * MosqueteFumaca: puff de fumaça low-poly (pivô centro, <= 80 tri).
  * BrilhoCano: esfera achatada 100% branca para tingir no jogo (pivô centro, <= 40 tri).
- Material único "CorDeVertice" usando atributo de cor "Cor" (LINEAR).
- Só grava os 10 FBX novos em Jogo/Assets/_Projeto/Modelos/Navio e 5 prévias em Arte/Fontes/Previas/navio_medio_*.png.
"""

from collections import Counter
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Navio"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 261123
NOME_MATERIAL = "CorDeVertice"

# ==================== Constantes de encaixe (Unity, metros) ====================

Y_CONVES = 1.60
Y_TOMBADILHO = 2.60
Y_AMURADA_CONVES = 2.70       # 1,10 m acima do convés principal (1,60)
Y_AMURADA_RECORTE = 2.52      # 0,92 m acima do convés no recorte do Posto 1
Y_PARAPEITO_TOMB_EST = 3.55   # 0,95 m acima do tombadilho (2,60) a estibordo
Y_PARAPEITO_TOMB_BOM = 3.66   # 1,06 m acima do tombadilho (2,60) a bombordo
Y_RECORTE_TOMB = 3.52         # 0,92 m acima do tombadilho no recorte do Posto 2

ENCAIXE_MASTROS_CONJUNTO = (0.00, Y_CONVES, 0.00)
POS_MASTRO_PRINCIPAL_LOCAL = (0.00, 0.00, -0.60)  # no casco: (0.00, 1.60, -0.60)
POS_MASTRO_PROA_LOCAL = (0.00, 0.00, 4.40)        # no casco: (0.00, 1.60, +4.40)

ENCAIXE_VELA_PRINCIPAL_NO_MASTRO = (0.00, 6.90, 0.30)
ENCAIXE_VELA_PROA_NO_MASTRO = (0.00, 5.65, 0.25)
ESCALA_VELA_PROA = 0.78
ENCAIXE_BANDEIRA_NO_MASTRO = (0.00, 9.75, -0.09)

ENCAIXE_LEME = (0.00, 0.00, -7.72)

# 3 canhões: 2 a estibordo (+X) e 1 a bombordo (-X)
ENCAIXES_CANHOES = (
    # (x, y, z, rot_y_graus)
    (2.04, Y_CONVES, 2.80, 90.0),    # Canhão 0: Estibordo Proa (+X)
    (2.14, Y_CONVES, -2.20, 90.0),   # Canhão 1: Estibordo Popa (+X)
    (-2.16, Y_CONVES, 1.00, -90.0),  # Canhão 2: Bombordo Centro (-X)
)

# 2 postos de tiro: (x, y_pe, z, rot_y_graus_inicial)
POSTOS_TIRO = (
    (2.12, Y_CONVES, 1.00, 90.0),        # Posto 1: Estibordo Centro (convés, recorte 0,92 m / sacos 1,14 m)
    (-1.72, Y_TOMBADILHO, -5.20, -90.0), # Posto 2: Bombordo Popa (tombadilho, recorte 0,92 m / sacos 1,14 m)
)

# 2 escadas de corda (rebaixo de embarque em y=2.45 -> topo da EscadaCorda em y=2.48 toca y=-0.02 na água)
ENCAIXE_ESCADA_ESTIBORDO = (3.04, 2.48, -0.60, 90.0)
ENCAIXE_ESCADA_BOMBORDO = (-3.04, 2.48, -0.60, -90.0)

# 4 pontos de saque sugeridos (local no casco): (tipo, x, y, z, rot_y_graus)
PONTOS_SAQUE = (
    ("bau", 0.45, Y_TOMBADILHO, -6.35, 0.0),      # Saque 1: Baú do Capitão no tombadilho
    ("caixote", 1.55, Y_CONVES, -3.35, 18.0),     # Saque 2: Caixote estibordo-traseiro
    ("barril", -1.75, Y_CONVES, -2.05, 0.0),      # Saque 3: Barril bombordo-traseiro
    ("caixote", -1.45, Y_CONVES, 2.90, -22.0),    # Saque 4: Caixote bombordo-dianteiro
)

# Posição local do Empty "Cano" no bocal do mosquete do PirataAtirador (Unity)
POS_CANO_MOSQUETE = (0.165, 1.285, 1.115)


# ==================== Paleta (idêntica ao NavioPequeno + pirata/sacos/efeitos) ====================

PALETA = {
    # Madeira escura envelhecida (casco, amurada, mastro, leme)
    "mad_casco_luz": "6E4E39",
    "mad_casco_base": "4F3627",
    "mad_casco_esc": "2E1F17",
    "mad_molhada": "221712",
    "mad_borda_luz": "856146",
    # Madeira do convés e tombadilho
    "conves_luz": "9B7552",
    "conves_base": "7D5B3E",
    "conves_esc": "563D29",
    # Madeira de props, coronha e caixotes
    "mad_prop_luz": "8C5F3B",
    "mad_prop_base": "694429",
    "mad_prop_esc": "412918",
    "lasca_clara": "A88057",
    # Ferro grafite (cano do mosquete, cintas, ferragens, gonzos)
    "ferro_luz": "6B7580",
    "ferro_base": "414850",
    "ferro_esc": "22262B",
    # Lona bege suja (velas)
    "lona_luz": "DFD2B8",
    "lona_base": "C2B294",
    "lona_sombra": "8B7B61",
    "lona_chamusco": "4B3E33",
    # Sacos de areia (estopa/juta quente)
    "saco_luz": "D0B98C",
    "saco_base": "AC9368",
    "saco_esc": "756143",
    # Vermelho queimado / desbotado (faixa pirata, portinholas, vela, lenço/faixa do atirador)
    "vermelho_luz": "B84B3F",
    "vermelho_base": "8F352C",
    "vermelho_esc": "5C1F1A",
    # Latão envelhecido (molduras, lanternas, fivelas, fecho do mosquete)
    "latao_luz": "DFB962",
    "latao_base": "B88E3D",
    "latao_esc": "785921",
    # Corda
    "corda_luz": "D6BC8D",
    "corda_base": "B29768",
    "corda_esc": "786240",
    # Janelas da cabine de popa
    "vidro_popa": "D6A24C",
    "vidro_popa_esc": "364752",
    # PirataAtirador — pele em 2 tons (+ leve destaque)
    "pele_luz": "E3B28C",
    "pele_base": "CA926B",
    "pele_sombra": "9E6949",
    # PirataAtirador — tecidos escuros (colete, tricórnio), calça, camisa, couro e barba
    "tecido_esc_luz": "464C59",
    "tecido_esc_base": "2B303A",
    "tecido_esc_esc": "191C23",
    "calca_luz": "5A4D44",
    "calca_base": "3E342E",
    "calca_esc": "251F1B",
    "camisa_luz": "EAE2D0",
    "camisa_base": "CEC4AE",
    "camisa_sombra": "9B907A",
    "couro_luz": "6E442B",
    "couro_base": "4B2C1B",
    "couro_esc": "2A170D",
    "barba_base": "2C211B",
    "barba_esc": "18110E",
    # Fumaça do mosquete e branco puro (BrilhoCano)
    "fumaca_luz": "F2F1EC",
    "fumaca_base": "D2D0C8",
    "fumaca_sombra": "9B9B96",
    "branco": "FFFFFF",
}

# Limites (mínimo, máximo) de triângulos por malha.
LIMITES = {
    "NavioMedio_Casco": (1800, 6000),
    "MastroPrincipal": (450, 1400),
    "MastroProa": (350, 1200),
    "NavioMedio_Vela": (140, 650),
    "NavioMedio_VelaRasgada": (140, 650),
    "NavioMedio_Leme": (160, 600),
    "NavioMedio_LemeQuebrado": (150, 600),
    "PirataAtirador": (500, 1500),
    "PirataAtirador_Caido": (500, 1500),
    "MosqueteFumaca": (24, 80),
    "BrilhoCano": (16, 40),
}

OBJETOS_BASE_ZERO = {
    "MastroPrincipal",
    "MastroProa",
    "PirataAtirador",
    "PirataAtirador_Caido",
}


# ==================== Utilitários de cor e conversão ====================


def _rgb_linear(hex_str):
    valores = [int(hex_str[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(
        v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
        for v in valores
    )


RGB = {nome: _rgb_linear(codigo) for nome, codigo in PALETA.items()}


def quantizar_cor(rgb):
    """Múltiplos de 0.004 nunca caem em .xxx5, evitando desvios no round(c, 3) do FBX."""
    return tuple(round(max(0.0, min(1.0, c)) * 250.0) / 250.0 for c in rgb) + (1.0,)


def cor_fixa(nome, delta=0.0):
    r, g, b = RGB[nome]
    f = 1.0 + delta
    return quantizar_cor((r * f, g * f, b * f))


def misturar_rgb(nome_a, nome_b, fator):
    t = max(0.0, min(1.0, fator))
    ca, cb = RGB[nome_a], RGB[nome_b]
    return tuple(a * (1.0 - t) + b * t for a, b in zip(ca, cb))


def ruido_vertice(p, amp=0.045):
    h = math.sin(p[0] * 12.9898 + p[1] * 78.233 + p[2] * 37.719) * 43758.5453
    frac = h - math.floor(h)
    return (frac - 0.5) * 2.0 * amp


def cor_gradiente(p, nome_base, nome_luz, nome_sombra,
                  y_ao_max=0.65, y_luz_ref=2.0,
                  forca_ao=0.58, forca_luz=0.45, variacao=0.05, y_base=0.0):
    c_base = RGB[nome_base]
    c_luz = RGB[nome_luz]
    c_sombra = RGB[nome_sombra]
    y_rel = p[1] - y_base
    t_luz = max(0.0, min(1.0, y_rel / max(0.001, y_luz_ref))) * forca_luz
    t_ao = max(0.0, min(1.0, 1.0 - y_rel / max(0.001, y_ao_max))) * forca_ao
    r, g, b = c_base
    if t_luz > 0.0:
        r = r * (1.0 - t_luz) + c_luz[0] * t_luz
        g = g * (1.0 - t_luz) + c_luz[1] * t_luz
        b = b * (1.0 - t_luz) + c_luz[2] * t_luz
    if t_ao > 0.0:
        r = r * (1.0 - t_ao) + c_sombra[0] * t_ao
        g = g * (1.0 - t_ao) + c_sombra[1] * t_ao
        b = b * (1.0 - t_ao) + c_sombra[2] * t_ao
    delta = ruido_vertice(p, variacao)
    return quantizar_cor((r * (1.0 + delta), g * (1.0 + delta), b * (1.0 + delta)))


def para_blender(p):
    """Converte Unity (X direita, Y cima, Z frente) para Blender (X, -Z, Y)."""
    return (p[0], -p[2], p[1])


class MalhaNavio:
    """Acumula sub-peças fechadas (manifold) com cor por vértice/canto em espaço linear."""

    def __init__(self, nome, suavizar=True, angulo_vivo=40.0):
        self.nome = nome
        self.suavizar = suavizar
        self.angulo_vivo = angulo_vivo
        self.vertices = []
        self.faces = []
        self.cores_faces = []

    def juntar_cores_vertice(self, vertices, faces, cores_vertices):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        for face in faces:
            self.faces.append(tuple(inicio + i for i in face))
            self.cores_faces.append(tuple(cores_vertices[i] for i in face))

    def juntar_cor_face(self, vertices, faces, cor_ou_lista):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        eh_unica = isinstance(cor_ou_lista, tuple) and len(cor_ou_lista) == 4 and isinstance(cor_ou_lista[0], float)
        for idx, face in enumerate(faces):
            rgba = cor_ou_lista if eh_unica else cor_ou_lista[idx]
            self.faces.append(tuple(inicio + i for i in face))
            self.cores_faces.append(tuple(rgba for _ in face))

    def assentar_base(self):
        min_y = min(v[1] for v in self.vertices)
        if abs(min_y) > 1e-6:
            self.vertices = [(x, y - min_y, z) for x, y, z in self.vertices]

    def objeto(self, material, localizacao_unity=(0.0, 0.0, 0.0)):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)
        dados.materials.append(material)

        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face, cores_canto in zip(dados.polygons, self.cores_faces):
            for loop_idx, rgba in zip(face.loop_indices, cores_canto):
                atributo.data[loop_idx].color = rgba
        dados.color_attributes.active_color = atributo

        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(a.is_manifold for a in bm.edges), self.nome + ": superfície aberta (não manifold)"
        bm.to_mesh(dados)
        bm.free()

        for face in dados.polygons:
            face.use_smooth = self.suavizar
        if self.suavizar:
            dados.set_sharp_from_angle(angle=math.radians(self.angulo_vivo))

        obj = bpy.data.objects.new(self.nome, dados)
        obj.location = para_blender(localizacao_unity)
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        triangulos = obj.modifiers.new("Triangulacao final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulos.name)
        dados.update()
        return obj


# ==================== Primitivas fechadas (manifold) ====================


def adicionar_tubo(m, centros, raios, cor_fn, lados=8, eixo=None,
                   fechar_polos=True, ondulacao_fn=None, offset_ang=0.0):
    n = len(centros)
    assert n >= 2
    vecs = [Vector(c) for c in centros]
    vertices = []
    cores = []
    u = None
    anterior = None

    if fechar_polos:
        t0 = (vecs[1] - vecs[0]).normalized()
        r0 = raios[0][0] if isinstance(raios[0], tuple) else raios[0]
        polo_ini = tuple(vecs[0] - t0 * max(0.004, min(0.025, r0 * 0.25)))
        vertices.append(polo_ini)
        cores.append(cor_fn(polo_ini, 0.0, 0.0))

    base_aneis = len(vertices)
    for i, (centro, raio) in enumerate(zip(vecs, raios)):
        t_curva = i / (n - 1)
        tangente = vecs[min(i + 1, n - 1)] - vecs[max(0, i - 1)]
        tangente.normalize()
        if anterior is None:
            guia = Vector(eixo or ((0, 0, 1) if abs(tangente.z) < 0.85 else (1, 0, 0)))
            u = tangente.cross(guia)
            if u.length < 1e-4:
                u = tangente.cross(Vector((0, 1, 0)))
            u.normalize()
        else:
            u = (anterior.rotation_difference(tangente) @ u).normalized()
        anterior = tangente.copy()
        v = tangente.cross(u).normalized()
        rx, ry = raio if isinstance(raio, tuple) else (raio, raio)
        for j in range(lados):
            ang = math.tau * j / lados + offset_ang
            fator = ondulacao_fn(t_curva, ang) if ondulacao_fn else 1.0
            p = tuple(centro + u * (rx * fator * math.cos(ang)) + v * (ry * fator * math.sin(ang)))
            vertices.append(p)
            cores.append(cor_fn(p, t_curva, ang))

    if fechar_polos:
        t1 = (vecs[-1] - vecs[-2]).normalized()
        r1 = raios[-1][0] if isinstance(raios[-1], tuple) else raios[-1]
        polo_fim = tuple(vecs[-1] + t1 * max(0.004, min(0.025, r1 * 0.25)))
        idx_fim = len(vertices)
        vertices.append(polo_fim)
        cores.append(cor_fn(polo_fim, 1.0, 0.0))

    faces = []
    if fechar_polos:
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((0, base_aneis + k, base_aneis + j))
    else:
        faces.append(tuple(reversed(range(lados))))

    for i in range(n - 1):
        a0 = base_aneis + i * lados
        a1 = base_aneis + (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))

    ultimo = base_aneis + (n - 1) * lados
    if fechar_polos:
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((ultimo + j, ultimo + k, idx_fim))
    else:
        faces.append(tuple(ultimo + j for j in range(lados)))

    m.juntar_cores_vertice(vertices, faces, cores)


def adicionar_esfera(m, centro, escala, cor_fn, lados=8, faixas=4,
                     deform_fn=None, rot_euler=(0.0, 0.0, 0.0)):
    cx, cy, cz = centro
    ex, ey, ez = escala
    rot = Euler(rot_euler, "XYZ").to_matrix()

    def ponto_local(lx, ly, lz):
        if deform_fn:
            lx, ly, lz = deform_fn(lx, ly, lz)
        v = rot @ Vector((lx * ex, ly * ey, lz * ez)) + Vector((cx, cy, cz))
        return tuple(v)

    vertices = [ponto_local(0.0, -1.0, 0.0)]
    for i in range(1, faixas):
        a = -math.pi / 2.0 + math.pi * i / faixas
        ca, sa = math.cos(a), math.sin(a)
        for j in range(lados):
            b = math.tau * j / lados
            vertices.append(ponto_local(ca * math.cos(b), sa, ca * math.sin(b)))
    topo = len(vertices)
    vertices.append(ponto_local(0.0, 1.0, 0.0))

    cores = [cor_fn(p) for p in vertices]
    faces = []
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + k, 1 + j))
        for i in range(faixas - 2):
            a0 = 1 + i * lados
            faces.append((a0 + j, a0 + k, a0 + lados + k, a0 + lados + j))
        ultimo = 1 + (faixas - 2) * lados
        faces.append((ultimo + j, ultimo + k, topo))

    m.juntar_cores_vertice(vertices, faces, cores)


def adicionar_caixa(m, centro, tamanho, cor_ou_fn, rot_euler=(0.0, 0.0, 0.0)):
    cx, cy, cz = centro
    hx, hy, hz = tamanho[0] / 2.0, tamanho[1] / 2.0, tamanho[2] / 2.0
    rot = Euler(rot_euler, "XYZ").to_matrix()
    cantos = (
        (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
        (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
    )
    vertices = [tuple(rot @ Vector(p) + Vector((cx, cy, cz))) for p in cantos]
    faces = (
        (0, 3, 2, 1), (4, 5, 6, 7),
        (0, 1, 5, 4), (2, 3, 7, 6),
        (0, 4, 7, 3), (1, 2, 6, 5),
    )
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_bloco_8(m, face_a, face_b, cor_ou_fn):
    vertices = list(face_a) + list(face_b)
    faces = (
        (0, 3, 2, 1),
        (4, 5, 6, 7),
        (0, 1, 5, 4),
        (1, 2, 6, 5),
        (2, 3, 7, 6),
        (3, 0, 4, 7),
    )
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_faixa_continua(m, secoes_4, cor_ou_fn):
    """Tubo contínuo fechado (manifold) conectando uma sequência de seções de 4 vértices."""
    n = len(secoes_4)
    assert n >= 2
    vertices = [p for sec in secoes_4 for p in sec]
    faces = [(0, 3, 2, 1)]
    for i in range(n - 1):
        a0 = i * 4
        a1 = (i + 1) * 4
        for j in range(4):
            k = (j + 1) % 4
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult = (n - 1) * 4
    faces.append((ult, ult + 1, ult + 2, ult + 3))
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_ou_fn, escala_topo=1.0):
    k = len(contorno_xz)
    cx = sum(p[0] for p in contorno_xz) / k
    cz = sum(p[1] for p in contorno_xz) / k
    vertices = [(x, y0, z) for x, z in contorno_xz] + [
        (cx + (x - cx) * escala_topo, y1, cz + (z - cz) * escala_topo)
        for x, z in contorno_xz
    ]
    faces = [tuple(reversed(range(k)))]
    for j in range(k):
        nxt = (j + 1) % k
        faces.append((j, nxt, k + nxt, k + j))
    faces.append(tuple(k + j for j in range(k)))
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_revolucao(m, perfis_r_eixo, lados, cor_fn, eixo_z=False,
                        origem=(0.0, 0.0, 0.0), rot_euler=(0.0, 0.0, 0.0), offset_ang=0.0):
    n = len(perfis_r_eixo)
    assert n >= 2 and lados >= 3
    rot = Euler(rot_euler, "XYZ").to_matrix()
    orig = Vector(origem)
    vertices = []
    cores = []
    for i, (r, eixo_val) in enumerate(perfis_r_eixo):
        t = i / (n - 1)
        for j in range(lados):
            ang = math.tau * j / lados + offset_ang
            ca, sa = math.cos(ang), math.sin(ang)
            local = Vector((r * ca, r * sa, eixo_val)) if eixo_z else Vector((r * ca, eixo_val, r * sa))
            p = tuple(rot @ local + orig)
            vertices.append(p)
            cores.append(cor_fn(p, t, ang))

    faces = [tuple(reversed(range(lados)))]
    for i in range(n - 1):
        a0 = i * lados
        a1 = (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult = (n - 1) * lados
    faces.append(tuple(ult + j for j in range(lados)))
    m.juntar_cores_vertice(vertices, faces, cores)


def adicionar_anel_fechado(m, secao_ry, lados, cor_ou_fn, centro=(0.0, 0.0, 0.0), offset_ang=0.0):
    k = len(secao_ry)
    assert k >= 3 and lados >= 3
    cx, cy, cz = centro
    vertices = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        for r, sy in secao_ry:
            vertices.append((cx + r * ca, cy + sy, cz + r * sa))

    faces = []
    for j in range(lados):
        jn = (j + 1) % lados
        a0, a1 = j * k, jn * k
        for s in range(k):
            sn = (s + 1) % k
            faces.append((a0 + s, a0 + sn, a1 + sn, a1 + s))

    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_anel_fechado_xy(m, secao_rz, lados, cor_ou_fn, centro=(0.0, 0.0, 0.0), offset_ang=0.0):
    """Toro poligonal fechado (manifold) girando seção (r, dz) ao redor do eixo Z (plano XY)."""
    k = len(secao_rz)
    assert k >= 3 and lados >= 3
    cx, cy, cz = centro
    vertices = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        for r, sz in secao_rz:
            vertices.append((cx + r * ca, cy + r * sa, cz + sz))

    faces = []
    for j in range(lados):
        jn = (j + 1) % lados
        a0, a1 = j * k, jn * k
        for s in range(k):
            sn = (s + 1) % k
            faces.append((a0 + s, a0 + sn, a1 + sn, a1 + s))

    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_grade_espessa(m, grade_frente, grade_tras, cor_fn):
    r_n = len(grade_frente)
    c_n = len(grade_frente[0])
    assert r_n >= 2 and c_n >= 2
    verts_f = [p for linha in grade_frente for p in linha]
    verts_t = [p for linha in grade_tras for p in linha]
    vertices = verts_f + verts_t
    off = r_n * c_n
    faces = []
    for r in range(r_n - 1):
        for c in range(c_n - 1):
            a = r * c_n + c
            b = a + 1
            d = (r + 1) * c_n + c
            e = d + 1
            faces.append((a, b, e, d))
            faces.append((off + a, off + d, off + e, off + b))
    for c in range(c_n - 1):
        faces.append((c, off + c, off + c + 1, c + 1))
        t0 = (r_n - 1) * c_n + c
        faces.append((t0, t0 + 1, off + t0 + 1, off + t0))
    for r in range(r_n - 1):
        e0 = r * c_n
        e1 = (r + 1) * c_n
        faces.append((e0, e1, off + e1, off + e0))
        d0 = r * c_n + (c_n - 1)
        d1 = (r + 1) * c_n + (c_n - 1)
        faces.append((d0, off + d0, off + d1, d1))
    cores = [cor_fn(p) for p in vertices]
    m.juntar_cores_vertice(vertices, faces, cores)


# ==================== Helpers de cor compartilhados ====================


def _cor_madeira_casco(p, t=0.0, ang=0.0):
    if p[1] < 0.08:
        t_molh = max(0.0, min(1.0, (p[1] + 1.55) / 1.63))
        rgb = misturar_rgb("mad_molhada", "mad_casco_esc", t_molh)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))
    return cor_gradiente(
        p, "mad_casco_base", "mad_casco_luz", "mad_casco_esc",
        y_ao_max=1.15, y_luz_ref=3.60,
        forca_ao=0.55, forca_luz=0.48, variacao=0.045, y_base=0.0,
    )


def _cor_conves(p):
    faixa = math.sin(p[0] * 11.5) * 0.06
    borda_esc = max(0.0, min(1.0, (abs(p[0]) - 1.95) / 1.05)) * 0.30
    base_rgb = misturar_rgb("conves_base", "conves_esc", borda_esc)
    luz_rgb = RGB["conves_luz"]
    t_luz = 0.22 + max(0.0, faixa)
    r = base_rgb[0] * (1.0 - t_luz) + luz_rgb[0] * t_luz
    g = base_rgb[1] * (1.0 - t_luz) + luz_rgb[1] * t_luz
    b = base_rgb[2] * (1.0 - t_luz) + luz_rgb[2] * t_luz
    delta = ruido_vertice(p, 0.04) + min(0.0, faixa)
    return quantizar_cor((r * (1.0 + delta), g * (1.0 + delta), b * (1.0 + delta)))


def _cor_ferro(y_base=0.0, y_ref=1.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=max(0.15, y_ref * 0.25), y_luz_ref=max(0.25, y_ref),
            forca_ao=0.45, forca_luz=0.42, variacao=0.03, y_base=y_base,
        )
    return fn


def _cor_latao(y_base=0.0, y_ref=1.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "latao_base", "latao_luz", "latao_esc",
            y_ao_max=max(0.12, y_ref * 0.25), y_luz_ref=max(0.25, y_ref),
            forca_ao=0.42, forca_luz=0.48, variacao=0.03, y_base=y_base,
        )
    return fn


def _cor_vermelho(y_base=0.0, y_ref=2.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "vermelho_base", "vermelho_luz", "vermelho_esc",
            y_ao_max=max(0.18, y_ref * 0.25), y_luz_ref=max(0.35, y_ref),
            forca_ao=0.45, forca_luz=0.38, variacao=0.04, y_base=y_base,
        )
    return fn


def _cor_madeira_prop(y_base=0.0, y_ref=0.80):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "mad_prop_base", "mad_prop_luz", "mad_prop_esc",
            y_ao_max=max(0.14, y_ref * 0.28), y_luz_ref=max(0.25, y_ref),
            forca_ao=0.55, forca_luz=0.42, variacao=0.045, y_base=y_base,
        )
    return fn


def _cor_corda(p, t=0.0, ang=0.0):
    rgb = misturar_rgb("corda_esc", "corda_luz", 0.50 + 0.34 * math.sin(ang + p[1] * 4.0))
    delta = ruido_vertice(p, 0.04)
    return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))


def _cor_saco(y_base=1.60):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "saco_base", "saco_luz", "saco_esc",
            y_ao_max=0.32, y_luz_ref=0.95,
            forca_ao=0.48, forca_luz=0.45, variacao=0.045, y_base=y_base,
        )
    return fn


# ==================== 1. NavioMedio_Casco ====================


def _adicionar_saco_areia(m, centro, escala, rot_euler, cor_fn):
    """Saco de areia estilizado e fechado (esfera achatada 6×3 = 24 tri)."""
    def deform(lx, ly, lz):
        # Achata levemente a base e belisca as pontas em Z para ler como saco amarrado
        belisco = 1.0 - 0.14 * (lz * lz)
        base = ly - 0.12 if ly < 0.0 else ly
        return lx * belisco, base * 0.92, lz

    adicionar_esfera(m, centro, escala, cor_fn, lados=6, faixas=3, deform_fn=deform, rot_euler=rot_euler)


def navio_medio_casco():
    """Casco pirata médio (tier 2): ~17,0 m × ~6,0 m, convés plano y=1,60, tombadilho y=2,60,
    3 portinholas reais (2 estibordo + 1 bombordo), amurada ~1,10 m e 2 postos de tiro."""
    m = MalhaNavio("NavioMedio_Casco", suavizar=True, angulo_vivo=38.0)

    # Estações longitudinais (i=0 popa até i=15 proa):
    # (z_conves, z_agua, z_fundo, mb_conves, mb_agua, mb_fundo, y_fundo, y_amurada_padrao)
    estacoes = (
        (-7.60, -7.42, -7.12, 2.05, 1.84, 1.02, -1.08, 3.72),  # 0: espelho de popa (tombadilho)
        (-5.70, -5.66, -5.58, 2.52, 2.38, 1.40, -1.36, 3.66),  # 1: tombadilho (início Posto 2 bombordo)
        (-4.70, -4.68, -4.64, 2.72, 2.62, 1.56, -1.46, 3.66),  # 2: tombadilho (fim Posto 2 bombordo)
        (-4.00, -4.00, -4.00, 2.84, 2.78, 1.66, -1.50, Y_AMURADA_CONVES),  # 3: frente da cabine / convés
        (-2.65, -2.65, -2.65, 2.95, 2.92, 1.78, -1.54, Y_AMURADA_CONVES),  # 4: início portinhola Canhão 1 (+X)
        (-1.75, -1.75, -1.75, 2.98, 2.96, 1.82, -1.55, Y_AMURADA_CONVES),  # 5: fim portinhola Canhão 1 (+X)
        (-1.05, -1.05, -1.05, 3.00, 3.00, 1.84, -1.55, Y_AMURADA_CONVES),  # 6: início escadas de corda (±X)
        (-0.15, -0.15, -0.15, 3.00, 3.00, 1.84, -1.55, Y_AMURADA_CONVES),  # 7: fim escadas / centro MastroPrincipal
        (0.55, 0.55, 0.55, 3.00, 2.99, 1.84, -1.55, Y_AMURADA_CONVES),     # 8: início Posto 1 (+X) & Canhão 2 (-X)
        (1.45, 1.45, 1.45, 2.98, 2.96, 1.80, -1.55, Y_AMURADA_CONVES),     # 9: fim Posto 1 (+X) & Canhão 2 (-X)
        (2.35, 2.35, 2.35, 2.91, 2.87, 1.72, -1.52, Y_AMURADA_CONVES),     # 10: início portinhola Canhão 0 (+X)
        (3.25, 3.25, 3.25, 2.78, 2.72, 1.60, -1.48, Y_AMURADA_CONVES),     # 11: fim portinhola Canhão 0 (+X)
        (4.40, 4.36, 4.28, 2.48, 2.36, 1.34, -1.38, 2.76),                 # 12: MastroProa
        (5.70, 5.58, 5.42, 1.92, 1.74, 0.88, -1.18, 2.88),                 # 13: proa larga
        (6.85, 6.62, 6.32, 1.10, 0.92, 0.40, -0.92, 3.00),                 # 14: proa afilando
        (7.90, 7.42, 6.80, 0.18, 0.11, 0.05, -0.58, 3.12),                 # 15: bico da proa
    )
    n_est = len(estacoes)
    n_anel = 14

    cor_borda = lambda p: cor_gradiente(
        p, "mad_borda_luz", "conves_luz", "mad_casco_esc",
        y_ao_max=1.90, y_luz_ref=3.65, forca_ao=0.35, forca_luz=0.45, variacao=0.04, y_base=1.50,
    )
    cor_fer = _cor_ferro(0.0, 3.7)
    cor_lat = _cor_latao(0.0, 3.8)
    cor_verm = _cor_vermelho(0.5, 3.5)
    cor_prop = _cor_madeira_prop(1.5, 3.6)

    # ---- 1.1 Corpo fechado principal do casco (obra viva + costado + convés PLANO em y=1.60) ----
    verts = []
    cores = []
    for zc, za, zf, mbc, mba, mbf, yf, _ya in estacoes:
        zm = 0.5 * (za + zc)
        anel = (
            (0.0, yf, zf),                        # 0: fundo central
            (-mbf, yf + 0.18, zf),                # 1: bojo inf bombordo
            (-mba * 0.94, -0.50, za),             # 2: obra viva bombordo
            (-mba, 0.00, za),                     # 3: linha d'água bombordo
            (-mbc * 1.02, 0.86, zm),              # 4: costado bojo bombordo
            (-mbc, Y_CONVES, zc),                 # 5: borda convés bombordo
            (-mbc * 0.50, Y_CONVES, zc),          # 6: convés plano (-50%)
            (0.0, Y_CONVES, zc),                  # 7: convés plano (centro)
            (mbc * 0.50, Y_CONVES, zc),           # 8: convés plano (+50%)
            (mbc, Y_CONVES, zc),                  # 9: borda convés estibordo
            (mbc * 1.02, 0.86, zm),               # 10: costado bojo estibordo
            (mba, 0.00, za),                      # 11: linha d'água estibordo
            (mba * 0.94, -0.50, za),              # 12: obra viva estibordo
            (mbf, yf + 0.18, zf),                 # 13: bojo inf estibordo
        )
        for idx_v, p in enumerate(anel):
            verts.append(p)
            if 5 <= idx_v <= 9:
                cores.append(_cor_conves(p))
            else:
                cores.append(_cor_madeira_casco(p))

    idx_centro_popa = len(verts)
    p_popa = (0.0, 0.45, -7.48)
    verts.append(p_popa)
    cores.append(_cor_madeira_casco(p_popa))

    idx_centro_proa = len(verts)
    p_proa = (0.0, 0.65, 7.56)
    verts.append(p_proa)
    cores.append(_cor_madeira_casco(p_proa))

    faces = []
    for j in range(n_anel):
        k = (j + 1) % n_anel
        faces.append((idx_centro_popa, k, j))
    for i in range(n_est - 1):
        a0 = i * n_anel
        a1 = (i + 1) * n_anel
        for j in range(n_anel):
            k = (j + 1) % n_anel
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult = (n_est - 1) * n_anel
    for j in range(n_anel):
        k = (j + 1) % n_anel
        faces.append((ult + j, ult + k, idx_centro_proa))

    m.juntar_cores_vertice(verts, faces, cores)

    # ---- 1.2 Cabine / Tombadilho baixo na popa (estações i=0..3, piso plano em y=2.60) ----
    # Volume fechado (manifold) encaixado sobre o casco de z = -7.60 até z = -4.00
    tomb_verts = []
    tomb_cores = []
    n_tomb_anel = 8
    for i in (0, 1, 2, 3):
        zc = estacoes[i][0]
        mb = estacoes[i][3]
        mb_t = mb + 0.04  # leve abertura pirata para fora
        anel_t = (
            (-mb, Y_CONVES - 0.04, zc),         # 0: base bombordo
            (-mb_t, Y_TOMBADILHO, zc),          # 1: borda tombadilho bombordo
            (-mb_t * 0.48, Y_TOMBADILHO, zc),   # 2: piso tombadilho (-48%)
            (0.0, Y_TOMBADILHO, zc),            # 3: piso tombadilho (centro)
            (mb_t * 0.48, Y_TOMBADILHO, zc),    # 4: piso tombadilho (+48%)
            (mb_t, Y_TOMBADILHO, zc),           # 5: borda tombadilho estibordo
            (mb, Y_CONVES - 0.04, zc),          # 6: base estibordo
            (0.0, Y_CONVES - 0.04, zc),         # 7: base centro
        )
        for idx_v, p in enumerate(anel_t):
            tomb_verts.append(p)
            if 1 <= idx_v <= 5:
                tomb_cores.append(_cor_conves(p))
            else:
                tomb_cores.append(_cor_madeira_casco(p))

    tomb_faces = [tuple(reversed(range(n_tomb_anel)))]
    for i in range(3):
        a0 = i * n_tomb_anel
        a1 = (i + 1) * n_tomb_anel
        for j in range(n_tomb_anel):
            k = (j + 1) % n_tomb_anel
            tomb_faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult_t = 3 * n_tomb_anel
    tomb_faces.append(tuple(ult_t + j for j in range(n_tomb_anel)))
    m.juntar_cores_vertice(tomb_verts, tomb_faces, tomb_cores)

    # Detalhes na parede frontal da cabine (z = -4.00, entre y = 1.60 e y = 2.60)
    z_cab = estacoes[3][0]
    # Moldura + porta dupla da cabine no centro (x = -0.58 .. +0.58)
    adicionar_caixa(m, (0.0, 2.09, z_cab + 0.03), (1.16, 0.94, 0.09), cor_borda)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.26, 2.09, z_cab + 0.055), (0.48, 0.84, 0.06), cor_prop)
        # Dobradiça de ferro + puxador de latão
        adicionar_caixa(m, (sx * 0.44, 2.26, z_cab + 0.085), (0.14, 0.05, 0.03), cor_fer)
        adicionar_caixa(m, (sx * 0.44, 1.90, z_cab + 0.085), (0.14, 0.05, 0.03), cor_fer)
        adicionar_caixa(m, (sx * 0.07, 2.08, z_cab + 0.095), (0.045, 0.11, 0.04), cor_lat)
    # 2 janelinhas frontais da cabine (uma de cada lado da porta)
    for jx in (-0.98, 1.02):
        adicionar_caixa(m, (jx, 2.18, z_cab + 0.04), (0.44, 0.44, 0.08), cor_lat)
        adicionar_caixa(m, (jx, 2.18, z_cab + 0.065), (0.32, 0.32, 0.05), cor_fixa("vidro_popa"))
        adicionar_caixa(m, (jx, 2.18, z_cab + 0.085), (0.34, 0.04, 0.03), cor_fixa("mad_casco_esc"))
        adicionar_caixa(m, (jx, 2.18, z_cab + 0.085), (0.04, 0.34, 0.03), cor_fixa("mad_casco_esc"))

    # Escada curta de madeira subindo do convés (y=1.60) ao tombadilho (y=2.60) a bombordo (x=-1.85)
    x_esc = -1.85
    for d in range(4):
        dy = Y_CONVES + 0.14 + d * 0.24
        dz = z_cab + 0.80 - d * 0.22
        adicionar_caixa(m, (x_esc, dy, dz), (0.78, 0.07, 0.24), _cor_conves)
    # 2 vigas inclinadas laterais (limons) da escada
    for sx in (-0.41, 0.41):
        adicionar_caixa(m, (x_esc + sx, 2.10, z_cab + 0.46), (0.08, 0.16, 1.24), cor_borda, (0.76, 0.0, 0.0))

    # Balaustrada frontal do tombadilho (z = -4.02, com passagem aberta sobre a escada em x=-2.28..-1.42)
    adicionar_caixa(m, (0.62, Y_TOMBADILHO + 0.82, z_cab + 0.02), (3.92, 0.09, 0.12), cor_borda)
    adicionar_caixa(m, (0.62, Y_TOMBADILHO + 0.42, z_cab + 0.02), (3.86, 0.07, 0.08), cor_prop)
    for bx in (-1.30, -0.55, 0.20, 0.95, 1.70, 2.48):
        adicionar_caixa(m, (bx, Y_TOMBADILHO + 0.42, z_cab + 0.02), (0.10, 0.84, 0.10), cor_borda)

    # Timão (roda do leme pirata) no tombadilho (centro-frente em z = -4.55)
    z_tim = -4.55
    adicionar_caixa(m, (0.0, Y_TOMBADILHO + 0.44, z_tim), (0.24, 0.88, 0.26), cor_borda)
    cy_roda = Y_TOMBADILHO + 0.88
    secao_roda = ((0.33, -0.04), (0.41, -0.04), (0.41, 0.04), (0.33, 0.04))
    adicionar_anel_fechado_xy(m, secao_roda, 8, cor_prop, centro=(0.0, cy_roda, z_tim + 0.18))
    for j in range(4):
        ang = math.pi * j / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_tubo(
            m,
            [(-0.50 * ca, cy_roda - 0.50 * sa, z_tim + 0.18), (0.50 * ca, cy_roda + 0.50 * sa, z_tim + 0.18)],
            [0.026, 0.026], cor_lat, lados=4, eixo=(0, 0, 1), fechar_polos=False,
        )
    adicionar_esfera(m, (0.0, cy_roda, z_tim + 0.20), (0.075, 0.075, 0.065), cor_lat, lados=6, faixas=3)

    # ---- 1.3 Amuradas laterais com 3 PORTINHOLAS REAIS, 2 POSTOS DE TIRO e 2 REBAIXOS DE ESCADA ----
    esp_amurada = 0.21

    def _altura_amurada(i, lado):
        if i <= 2:
            # Tombadilho: bombordo um pouco mais alto (1,06 m) para o Posto 2; estibordo 0,95 m
            return Y_PARAPEITO_TOMB_BOM if lado < 0 else Y_PARAPEITO_TOMB_EST
        return estacoes[i][7]

    def _secao_amurada(i, lado, y0, y1, recuo_ext=0.0, esp=esp_amurada):
        zc = estacoes[i][0]
        mbc = estacoes[i][3]
        abert = 0.04 * max(0.0, y1 - Y_CONVES)
        x_ext = lado * (mbc + abert + recuo_ext)
        x_int = lado * max(0.02, mbc - esp + abert * 0.5)
        return (
            (x_ext, y0, zc),
            (x_ext, y1, zc),
            (x_int, y1, zc),
            (x_int, y0, zc),
        )

    def _eh_portinhola(i, lado):
        # 2 portinholas a estibordo (+1): i=4 (popa) e i=10 (proa); 1 a bombordo (-1): i=8 (centro)
        return (lado > 0 and i in (4, 10)) or (lado < 0 and i == 8)

    def _eh_posto_tiro(i, lado):
        # Posto 1: estibordo centro (i=8); Posto 2: bombordo tombadilho (i=1)
        return (lado > 0 and i == 8) or (lado < 0 and i == 1)

    def _eh_rebaixo_escada(i):
        # Ambos os bordos em i=6 (z = -1.05 .. -0.15)
        return i == 6

    for lado in (-1.0, 1.0):
        for i in range(n_est - 1):
            y_base_seg = (Y_TOMBADILHO - 0.04) if i <= 2 else (Y_CONVES - 0.04)
            ya0 = _altura_amurada(i, lado)
            ya1 = _altura_amurada(i + 1, lado)
            if i == 2:
                # Encerra a altura do tombadilho alinhada antes do degrau em i=3
                ya1 = ya0

            if _eh_portinhola(i, lado):
                # Portinhola real aberta: peitoril (1.56..1.80) + verga superior (2.48..ya)
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_base_seg, 1.80),
                    _secao_amurada(i + 1, lado, y_base_seg, 1.80),
                    _cor_madeira_casco,
                )
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, 2.48, ya0),
                    _secao_amurada(i + 1, lado, 2.48, ya1),
                    _cor_madeira_casco,
                )
                # Moldura vermelha desbotada + tampa aberta para cima com dobradiças de ferro
                zc0, zc1 = estacoes[i][0], estacoes[i + 1][0]
                z_mid = 0.5 * (zc0 + zc1)
                mb_mid = 0.5 * (estacoes[i][3] + estacoes[i + 1][3])
                x_ext = lado * (mb_mid + 0.05)
                for zp in (zc0 + 0.035, zc1 - 0.035):
                    adicionar_caixa(m, (x_ext - lado * 0.09, 2.14, zp), (0.25, 0.70, 0.07), cor_verm)
                tampa_ang_z = -lado * math.radians(72.0)
                tampa_c = (x_ext + lado * 0.30, 2.60, z_mid)
                adicionar_caixa(m, tampa_c, (0.06, 0.64, 0.86), _cor_madeira_casco, (0.0, 0.0, tampa_ang_z))
                for dz in (-0.24, 0.24):
                    adicionar_caixa(
                        m,
                        (tampa_c[0] + lado * 0.012, tampa_c[1] + 0.025, z_mid + dz),
                        (0.08, 0.58, 0.06), cor_fer, (0.0, 0.0, tampa_ang_z),
                    )
                # Corrimão contínuo sobre a portinhola
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, ya0 - 0.02, ya0 + 0.08, recuo_ext=0.05, esp=esp_amurada + 0.07),
                    _secao_amurada(i + 1, lado, ya1 - 0.02, ya1 + 0.08, recuo_ext=0.05, esp=esp_amurada + 0.07),
                    cor_borda,
                )

            elif _eh_posto_tiro(i, lado):
                # Posto de tiro: recorte/ameia na amurada + sacos de areia + caixote de apoio!
                y_rec = Y_RECORTE_TOMB if i <= 2 else Y_AMURADA_RECORTE
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_base_seg, y_rec),
                    _secao_amurada(i + 1, lado, y_base_seg, y_rec),
                    _cor_madeira_casco,
                )
                # Corrimão no recorte
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_rec - 0.02, y_rec + 0.05, recuo_ext=0.04, esp=esp_amurada + 0.06),
                    _secao_amurada(i + 1, lado, y_rec - 0.02, y_rec + 0.05, recuo_ext=0.04, esp=esp_amurada + 0.06),
                    cor_borda,
                )
                # 2 ombreiras curtas laterais pintadas de vermelho pirata marcando o ninho de tiro
                zc0, zc1 = estacoes[i][0], estacoes[i + 1][0]
                z_mid = 0.5 * (zc0 + zc1)
                mb_mid = 0.5 * (estacoes[i][3] + estacoes[i + 1][3])
                x_parapeito = lado * (mb_mid - 0.06)
                for zp in (zc0 + 0.06, zc1 - 0.06):
                    adicionar_caixa(m, (x_parapeito, y_rec + 0.12, zp), (0.24, 0.24, 0.10), cor_verm)

                # Sacos de areia empilhados nos cantos do recorte (proteção lateral até +0.22 m = ~1.14 m do piso)
                cor_s = _cor_saco(y_base_seg)
                for sz in (-0.30, 0.30):
                    _adicionar_saco_areia(
                        m,
                        (x_parapeito - lado * 0.03, y_rec + 0.10, z_mid + sz),
                        (0.16, 0.10, 0.23), (0.0, 0.08 * sz, 0.0), cor_s,
                    )
                # Saco baixo central de apoio do cano
                _adicionar_saco_areia(
                    m,
                    (x_parapeito - lado * 0.01, y_rec + 0.075, z_mid),
                    (0.14, 0.075, 0.22), (0.0, -0.05, 0.0), cor_s,
                )
                # Caixote de munição baixo encostado no lado interno da frente do posto (dá leitura tática!)
                y_piso_p = Y_TOMBADILHO if i <= 2 else Y_CONVES
                x_cx = lado * (mb_mid - 0.44)
                adicionar_caixa(m, (x_cx, y_piso_p + 0.22, zc1 - 0.18), (0.40, 0.44, 0.38), cor_prop)
                adicionar_caixa(m, (x_cx, y_piso_p + 0.45, zc1 - 0.18), (0.43, 0.04, 0.41), cor_borda)
                adicionar_caixa(m, (x_cx - lado * 0.205, y_piso_p + 0.22, zc1 - 0.18), (0.02, 0.12, 0.26), cor_verm)

            elif _eh_rebaixo_escada(i):
                # Rebaixo de embarque (y = 2.45) para a EscadaCorda de 2.50 m tocar a linha d'água!
                y_reb = 2.45
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_base_seg, y_reb),
                    _secao_amurada(i + 1, lado, y_base_seg, y_reb),
                    _cor_madeira_casco,
                )
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_reb - 0.02, y_reb + 0.06, recuo_ext=0.04, esp=esp_amurada + 0.06),
                    _secao_amurada(i + 1, lado, y_reb - 0.02, y_reb + 0.06, recuo_ext=0.04, esp=esp_amurada + 0.06),
                    cor_borda,
                )
                # 2 postes laterais reforçando o vão da escada
                for zi in (i, i + 1):
                    zp = estacoes[zi][0]
                    mbp = estacoes[zi][3]
                    adicionar_caixa(m, (lado * (mbp - 0.08), 2.60, zp), (0.24, 0.34, 0.12), cor_borda)

            else:
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, y_base_seg, ya0),
                    _secao_amurada(i + 1, lado, y_base_seg, ya1),
                    _cor_madeira_casco,
                )
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, ya0 - 0.02, ya0 + 0.08, recuo_ext=0.05, esp=esp_amurada + 0.07),
                    _secao_amurada(i + 1, lado, ya1 - 0.02, ya1 + 0.08, recuo_ext=0.05, esp=esp_amurada + 0.07),
                    cor_borda,
                )

        # Balizas internas (costelas estruturais no convés principal e no tombadilho)
        for i in (1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13):
            zc = estacoes[i][0]
            mbc = estacoes[i][3]
            y0_b = Y_TOMBADILHO if i <= 2 else Y_CONVES
            ya_b = _altura_amurada(i, lado)
            h_bal = max(0.75, (ya_b - y0_b) - 0.06)
            x_bal = lado * (mbc - esp_amurada - 0.04)
            adicionar_caixa(m, (x_bal, y0_b + h_bal * 0.5, zc), (0.12, h_bal, 0.14), cor_borda)

    # ---- 1.4 Espelho de popa elevado: coroamento triplo + 4 janelas + 3 lanternas + gonzos ----
    z_popa = estacoes[0][0]
    mb_popa = estacoes[0][3]
    ya_popa = estacoes[0][7]
    adicionar_caixa(
        m, (0.0, (Y_TOMBADILHO + ya_popa) * 0.5, z_popa + 0.08),
        (mb_popa * 2.08, ya_popa - Y_TOMBADILHO + 0.08, 0.25), _cor_madeira_casco,
    )
    # Coroamento superior em degraus + friso vermelho e latão
    adicionar_caixa(m, (0.0, ya_popa + 0.10, z_popa + 0.06), (mb_popa * 2.22, 0.14, 0.30), cor_borda)
    adicionar_caixa(m, (0.0, ya_popa + 0.22, z_popa + 0.04), (mb_popa * 1.48, 0.14, 0.25), cor_verm)
    adicionar_caixa(m, (0.0, ya_popa + 0.31, z_popa + 0.02), (mb_popa * 1.54, 0.06, 0.28), cor_lat)

    # 4 janelas amplas da cabine de popa
    for jx in (-1.26, -0.42, 0.42, 1.26):
        adicionar_caixa(m, (jx, 2.38, z_popa - 0.06), (0.58, 0.66, 0.09), cor_lat)
        adicionar_caixa(m, (jx, 2.38, z_popa - 0.09), (0.44, 0.52, 0.06), cor_fixa("vidro_popa"))
        adicionar_caixa(m, (jx, 2.38, z_popa - 0.115), (0.46, 0.045, 0.03), cor_fixa("mad_casco_esc"))
        adicionar_caixa(m, (jx, 2.38, z_popa - 0.115), (0.045, 0.54, 0.03), cor_fixa("mad_casco_esc"))

    # 3 lanternas hexagonais de popa (2 nos cantos + 1 central mais alta)
    lanternas = (
        (-mb_popa - 0.06, ya_popa + 0.10, z_popa - 0.12, 0.12, 0.54),
        (0.0, ya_popa + 0.34, z_popa - 0.14, 0.14, 0.64),
        (mb_popa + 0.06, ya_popa + 0.10, z_popa - 0.12, 0.12, 0.54),
    )
    for lx, ly0, lz, lr, lalt in lanternas:
        adicionar_caixa(m, (lx, ly0 - 0.04, lz + 0.11), (0.08, 0.08, 0.26), cor_fer)
        cont_lan = [(lx + lr * math.cos(math.tau * j / 6), lz + lr * math.sin(math.tau * j / 6)) for j in range(6)]
        adicionar_prisma_y(m, cont_lan, ly0, ly0 + 0.08, cor_lat, escala_topo=1.10)
        adicionar_prisma_y(m, cont_lan, ly0 + 0.08, ly0 + lalt - 0.16, cor_fixa("vidro_popa"), escala_topo=1.12)
        adicionar_prisma_y(m, cont_lan, ly0 + lalt - 0.16, ly0 + lalt, cor_lat, escala_topo=0.35)

    # 3 gonzos/suportes de ferro no cadaste para receber NavioMedio_Leme em z = -7.72
    for gy in (-0.52, 0.68, 1.88):
        adicionar_caixa(m, (0.0, gy, -7.56), (0.22, 0.11, 0.30), cor_fer)

    # ---- 1.5 Cintas externas contínuas (faixa vermelha + verdugo escuro — leves em triângulos!) ----
    for lado in (-1.0, 1.0):
        secoes_faixa = []
        secoes_verdugo = []
        for zc, za, _zf, mbc, mba, _mbf, _yf, _ya in estacoes:
            zm = 0.5 * (za + zc)
            z_f = 0.45 * zm + 0.55 * zc
            secoes_faixa.append((
                (lado * (mbc * 1.01 + 0.05), 1.22, z_f),
                (lado * (mbc * 1.00 + 0.05), 1.58, zc),
                (lado * (mbc * 0.94), 1.58, zc),
                (lado * (mbc * 0.94), 1.22, z_f),
            ))
            secoes_verdugo.append((
                (lado * (mba * 1.02 + 0.055), 0.52, zm),
                (lado * (mbc * 1.02 + 0.055), 0.72, zm),
                (lado * (mbc * 0.94), 0.72, zm),
                (lado * (mba * 0.94), 0.52, zm),
            ))
        adicionar_faixa_continua(m, secoes_faixa, cor_verm)
        adicionar_faixa_continua(m, secoes_verdugo, cor_fixa("mad_casco_esc"))

    # Friso dourado/vermelho na lateral da cabine de popa (i=0..3)
    for lado in (-1.0, 1.0):
        sec_cab = []
        for i in (0, 1, 2, 3):
            zc, mbc = estacoes[i][0], estacoes[i][3]
            sec_cab.append((
                (lado * (mbc + 0.08), Y_TOMBADILHO - 0.16, zc),
                (lado * (mbc + 0.08), Y_TOMBADILHO + 0.02, zc),
                (lado * (mbc - 0.04), Y_TOMBADILHO + 0.02, zc),
                (lado * (mbc - 0.04), Y_TOMBADILHO - 0.16, zc),
            ))
        adicionar_faixa_continua(m, sec_cab, cor_lat)

    # ---- 1.6 Quilha, cadaste, roda de proa e gurupés (comprimento total = 17.00 m!) ----
    pts_quilha = [
        (0.0, -1.16, -7.24),
        (0.0, -1.52, -4.40),
        (0.0, -1.62, 0.00),
        (0.0, -1.50, 4.20),
        (0.0, -0.92, 6.45),
        (0.0, 0.50, 7.52),
        (0.0, 1.85, 7.98),
        (0.0, 3.18, 8.24),
    ]
    raios_quilha = [
        (0.15, 0.17), (0.16, 0.20), (0.16, 0.20), (0.16, 0.20),
        (0.15, 0.19), (0.14, 0.18), (0.14, 0.17), (0.11, 0.14),
    ]
    adicionar_tubo(m, pts_quilha, raios_quilha, _cor_madeira_casco, lados=6, eixo=(1, 0, 0))

    # Cadaste vertical traseiro
    adicionar_caixa(m, (0.0, 0.45, -7.38), (0.26, 3.05, 0.30), cor_fixa("mad_casco_esc"))

    # Ornamento / carranca estilizada de proa em latão + ferro
    adicionar_caixa(m, (0.0, 2.62, 8.18), (0.28, 0.68, 0.34), cor_lat, (-0.28, 0.0, 0.0))

    # Gurupés estendendo até z = +9.40 -> comprimento total = 9.40 - (-7.60) = 17.00 m!
    pts_gurupes = [
        (0.0, 2.38, 6.20),
        (0.0, 2.86, 7.28),
        (0.0, 3.36, 8.36),
        (0.0, 3.82, 9.40),
    ]
    adicionar_tubo(m, pts_gurupes, [0.16, 0.14, 0.11, 0.065], _cor_madeira_casco, lados=8)
    for gp in ((0.0, 3.02, 7.64), (0.0, 3.44, 8.54)):
        adicionar_caixa(m, gp, (0.29, 0.29, 0.12), cor_fer, (-0.42, 0.0, 0.0))
    # Verga de cevadera cruzada no gurupés
    adicionar_tubo(
        m,
        [(-1.25, 3.36, 8.40), (0.0, 3.38, 8.40), (1.25, 3.36, 8.40)],
        [0.040, 0.066, 0.040], _cor_madeira_casco, lados=6, eixo=(0, 1, 0),
    )

    # 2 escovéns (olhos de âncora em latão) nos flancos da proa
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.98, 2.12, 5.75), (0.15, 0.28, 0.28), cor_lat, (0.0, sx * 0.45, 0.0))
        adicionar_caixa(m, (sx * 2.02, 2.12, 5.75), (0.12, 0.14, 0.14), cor_fixa("ferro_esc"), (0.0, sx * 0.45, 0.0))

    # ---- 1.7 Detalhes sutis do convés plano (sem bloquear caminhada) ----
    # 2 carlingas/anéis baixos nos pés dos 2 mastros: MastroPrincipal (z=-0.60) e MastroProa (z=+4.40)
    for zm, rm in ((POS_MASTRO_PRINCIPAL_LOCAL[2], 0.39), (POS_MASTRO_PROA_LOCAL[2], 0.34)):
        cont_carl = [(rm * math.cos(math.tau * j / 8), zm + rm * math.sin(math.tau * j / 8)) for j in range(8)]
        adicionar_prisma_y(m, cont_carl, Y_CONVES - 0.02, Y_CONVES + 0.08, cor_fer, escala_topo=0.92)

    # Escotilha de carga rasa entre os 2 mastros (z = +1.95, altura 0.05 m: caminhável)
    adicionar_caixa(m, (0.0, Y_CONVES + 0.025, 1.95), (1.42, 0.05, 1.32), cor_fixa("mad_casco_esc"))
    adicionar_caixa(m, (0.0, Y_CONVES + 0.036, 1.95), (1.18, 0.04, 1.08), cor_fixa("mad_molhada"))
    for dz in (-0.32, 0.0, 0.32):
        adicionar_caixa(m, (0.0, Y_CONVES + 0.052, 1.95 + dz), (1.20, 0.022, 0.065), cor_borda)

    # 4 cabeços de amarração de ferro encostados na borda interna da amurada
    for sx in (-1.0, 1.0):
        for cz, mb in ((-3.55, 2.52), (4.65, 2.08)):
            adicionar_caixa(m, (sx * mb, Y_CONVES + 0.14, cz), (0.15, 0.28, 0.15), cor_fer)
            adicionar_caixa(m, (sx * mb, Y_CONVES + 0.29, cz), (0.20, 0.06, 0.26), cor_fer)

    return m


# ==================== 2. NavioMedio_Mastro (MastroPrincipal + MastroProa) ====================


def _construir_mastro_base(nome, altura, r_base, r_topo, y_verga, z_verga, larg_verga,
                           y_cesto, r_cesto, h_cesto, cintas_yr, com_suporte_bandeira=False,
                           com_flamula=False):
    m = MalhaNavio(nome, suavizar=True, angulo_vivo=38.0)

    def cor_mad(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "mad_casco_base", "mad_borda_luz", "mad_casco_esc",
            y_ao_max=0.95, y_luz_ref=altura,
            forca_ao=0.55, forca_luz=0.45, variacao=0.045, y_base=0.0,
        )

    cor_fer = _cor_ferro(0.0, altura + 0.2)
    cor_lat = _cor_latao(0.0, altura + 0.3)

    # 1. Tronco do mastro (8 anéis × 8 lados)
    n_seg = 8
    pts_mastro = [(0.0, altura * i / (n_seg - 1), 0.0) for i in range(n_seg)]
    raios_mastro = [r_base + (r_topo - r_base) * ((i / (n_seg - 1)) ** 1.15) for i in range(n_seg)]
    adicionar_tubo(m, pts_mastro, raios_mastro, cor_mad, lados=8, fechar_polos=False)

    # Cintas/aros de ferro grafite
    for cy, cr in cintas_yr:
        secao = ((cr - 0.02, -0.06), (cr + 0.025, 0.0), (cr - 0.02, 0.06))
        adicionar_anel_fechado(m, secao, 8, cor_fer, centro=(0.0, cy, 0.0))

    # 2. Verga horizontal
    meia_v = larg_verga * 0.5
    pts_verga = [
        (-meia_v, y_verga - 0.05, z_verga),
        (-meia_v * 0.70, y_verga - 0.015, z_verga),
        (-meia_v * 0.35, y_verga, z_verga),
        (0.00, y_verga, z_verga),
        (meia_v * 0.35, y_verga, z_verga),
        (meia_v * 0.70, y_verga - 0.015, z_verga),
        (meia_v, y_verga - 0.05, z_verga),
    ]
    r_v_cen = 0.135 if larg_verga > 6.0 else 0.110
    raios_verga = [r_v_cen * f for f in (0.42, 0.70, 0.88, 1.00, 0.88, 0.70, 0.42)]
    adicionar_tubo(m, pts_verga, raios_verga, cor_mad, lados=8, eixo=(0, 1, 0), fechar_polos=True)

    # Amarração central da verga (ferro + corda cruzada) + 2 ponteiras
    adicionar_caixa(m, (0.0, y_verga, z_verga * 0.55), (0.36, 0.32, 0.44), cor_fer)
    for ang_z in (-0.52, 0.52):
        adicionar_caixa(m, (0.0, y_verga, z_verga * 0.52), (0.44, 0.09, 0.48), _cor_corda, (0.0, 0.0, ang_z))
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * (meia_v - 0.18), y_verga - 0.04, z_verga), (0.16, 0.15, 0.15), cor_fer)

    # 3. Cesto da gávea octogonal com vaus e guarda-corpo
    adicionar_caixa(m, (0.0, y_cesto - 0.09, 0.0), (r_cesto * 1.78, 0.14, 0.16), cor_mad)
    adicionar_caixa(m, (0.0, y_cesto - 0.09, 0.0), (0.16, 0.14, r_cesto * 1.78), cor_mad)
    cont_cesto = [
        (r_cesto * math.cos(math.tau * j / 8 + math.pi / 8),
         r_cesto * math.sin(math.tau * j / 8 + math.pi / 8))
        for j in range(8)
    ]
    adicionar_prisma_y(m, cont_cesto, y_cesto - 0.02, y_cesto + 0.08, _cor_conves, escala_topo=1.02)

    for j in range(8):
        ang = math.tau * j / 8 + math.pi / 8
        ca, sa = math.cos(ang), math.sin(ang)
        px, pz = (r_cesto - 0.04) * ca, (r_cesto - 0.04) * sa
        adicionar_caixa(
            m, (px * 1.05, y_cesto + h_cesto * 0.56, pz * 1.05), (0.09, h_cesto * 0.94, 0.09),
            cor_mad, (0.0, -ang, 0.0),
        )
    secao_meio = ((r_cesto - 0.01, -0.08), (r_cesto + 0.07, -0.08), (r_cesto + 0.07, 0.08), (r_cesto - 0.01, 0.08))
    adicionar_anel_fechado(m, secao_meio, 8, cor_mad, centro=(0.0, y_cesto + h_cesto * 0.46, 0.0), offset_ang=math.pi / 8)
    secao_topo = ((r_cesto + 0.01, -0.055), (r_cesto + 0.12, -0.055), (r_cesto + 0.12, 0.055), (r_cesto + 0.01, 0.055))
    adicionar_anel_fechado(m, secao_topo, 8, cor_fer, centro=(0.0, y_cesto + h_cesto, 0.0), offset_ang=math.pi / 8)

    # 4. Amantilhos (cabos de apoio do topo do mastro às pontas da verga)
    y_topo_cabo = min(altura - 1.15, y_cesto + h_cesto + 0.65)
    for sx in (-1.0, 1.0):
        adicionar_tubo(
            m,
            [(sx * 0.11, y_topo_cabo, 0.04), (sx * meia_v * 0.48, 0.5 * (y_topo_cabo + y_verga), z_verga * 0.55),
             (sx * (meia_v - 0.42), y_verga + 0.04, z_verga)],
            [0.024, 0.022, 0.024], _cor_corda, lados=4, fechar_polos=False,
        )

    # 5. Ponteira de latão no tope
    adicionar_esfera(m, (0.0, altura + 0.08, 0.0), (0.125, 0.125, 0.125), cor_lat, lados=8, faixas=4)

    if com_suporte_bandeira:
        for by in (ENCAIXE_BANDEIRA_NO_MASTRO[1] - 0.40, ENCAIXE_BANDEIRA_NO_MASTRO[1] + 0.40):
            adicionar_caixa(m, (0.0, by, -0.09), (0.06, 0.05, 0.12), cor_fer)

    if com_flamula:
        # Pequena flâmula vermelha pirata no tope do MastroProa (identidade forte do tier 2!)
        y_f = altura - 0.42
        cor_v = _cor_vermelho(y_f - 0.3, altura)
        adicionar_bloco_8(
            m,
            ((-0.016, y_f - 0.22, -0.07), (0.016, y_f - 0.22, -0.07),
             (0.016, y_f + 0.22, -0.07), (-0.016, y_f + 0.22, -0.07)),
            ((0.024, y_f - 0.14, -0.65), (0.052, y_f - 0.14, -0.65),
             (0.052, y_f + 0.14, -0.65), (0.024, y_f + 0.14, -0.65)),
            cor_v,
        )
        adicionar_bloco_8(
            m,
            ((0.024, y_f - 0.14, -0.65), (0.052, y_f - 0.14, -0.65),
             (0.052, y_f + 0.14, -0.65), (0.024, y_f + 0.14, -0.65)),
            ((-0.028, y_f - 0.04, -1.22), (-0.004, y_f - 0.04, -1.22),
             (-0.004, y_f + 0.04, -1.22), (-0.028, y_f + 0.04, -1.22)),
            cor_v,
        )

    m.assentar_base()
    return m


def navio_medio_mastro_principal():
    """Mastro principal (mais alto, com cesto da gávea e suporte da bandeira); local (0, 0, -0.60)."""
    return _construir_mastro_base(
        nome="MastroPrincipal",
        altura=10.45,
        r_base=0.26,
        r_topo=0.080,
        y_verga=ENCAIXE_VELA_PRINCIPAL_NO_MASTRO[1],
        z_verga=ENCAIXE_VELA_PRINCIPAL_NO_MASTRO[2],
        larg_verga=6.80,
        y_cesto=7.55,
        r_cesto=0.86,
        h_cesto=0.82,
        cintas_yr=((0.50, 0.265), (2.75, 0.232), (5.20, 0.198), (8.85, 0.140)),
        com_suporte_bandeira=True,
        com_flamula=False,
    )


def navio_medio_mastro_proa():
    """Mastro de proa (menor, com gávea compacta e flâmula pirata); local (0, 0, +4.40)."""
    return _construir_mastro_base(
        nome="MastroProa",
        altura=8.35,
        r_base=0.22,
        r_topo=0.068,
        y_verga=ENCAIXE_VELA_PROA_NO_MASTRO[1],
        z_verga=ENCAIXE_VELA_PROA_NO_MASTRO[2],
        larg_verga=5.30,
        y_cesto=6.25,
        r_cesto=0.66,
        h_cesto=0.64,
        cintas_yr=((0.45, 0.225), (2.50, 0.195), (4.60, 0.165), (7.30, 0.115)),
        com_suporte_bandeira=False,
        com_flamula=True,
    )


# ==================== 3. NavioMedio_Vela e NavioMedio_VelaRasgada ====================


def navio_medio_vela():
    """Vela inteira pirata tier 2 (pivô na verga y=0; escala 1.0 principal, 0.78 proa)."""
    m = MalhaNavio("NavioMedio_Vela", suavizar=True, angulo_vivo=48.0)

    r_n, c_n = 8, 11
    altura = 4.60
    larg_topo = 6.20
    esp = 0.044

    def cor_vela(p):
        u = max(0.0, min(1.0, -p[1] / altura))
        # Duas faixas vermelhas queimadas (identidade visual mais agressiva do tier 2!)
        if (0.20 <= u <= 0.31) or (0.64 <= u <= 0.79):
            rgb = misturar_rgb("vermelho_base", "vermelho_esc", 0.24 + 0.26 * abs(p[0]) / 3.2)
        else:
            if u < 0.16:
                rgb = misturar_rgb("lona_sombra", "lona_base", u / 0.16)
            else:
                rgb = misturar_rgb("lona_base", "lona_luz", math.sin(u * math.pi) * 0.55)
            costura = 0.045 * math.cos(p[0] * 4.2)
            rgb = (rgb[0] * (1.0 + costura), rgb[1] * (1.0 + costura), rgb[2] * (1.0 + costura))
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    grade_f, grade_t = [], []
    for r in range(r_n):
        v = r / (r_n - 1)
        y = -v * altura
        larg = larg_topo * (1.0 + 0.055 * math.sin(v * math.pi) - 0.04 * v)
        lf, lt = [], []
        for c in range(c_n):
            u = (c / (c_n - 1)) * 2.0 - 1.0
            x = u * (larg * 0.5)
            y_curv = y + (0.34 * (1.0 - u * u) if v > 0.6 else 0.0) * max(0.0, (v - 0.6) / 0.4)
            enfun = 0.85 * math.sin(v * math.pi) * (1.0 - 0.28 * u * u) + 0.24 * v
            lf.append((x, y_curv, enfun + esp * 0.5))
            lt.append((x, y_curv, enfun - esp * 0.5))
        grade_f.append(lf)
        grade_t.append(lt)

    adicionar_grade_espessa(m, grade_f, grade_t, cor_vela)

    for ax in (-2.68, -0.92, 0.92, 2.68):
        adicionar_caixa(m, (ax, 0.01, -0.02), (0.095, 0.15, 0.17), _cor_corda)

    return m


def navio_medio_vela_rasgada():
    """Vela rasgada em farrapos chamuscados (pivô na verga y=0; escala 1.0 principal, 0.78 proa)."""
    m = MalhaNavio("NavioMedio_VelaRasgada", suavizar=True, angulo_vivo=45.0)
    esp = 0.040

    def cor_farrapo(p, comp_tira):
        u = max(0.0, min(1.0, -p[1] / max(0.2, comp_tira)))
        if u > 0.74:
            rgb = misturar_rgb("lona_sombra", "lona_chamusco", (u - 0.74) / 0.26)
        elif (0.18 <= u <= 0.30 and comp_tira > 1.6) or (0.54 <= u <= 0.68 and comp_tira > 2.4):
            rgb = misturar_rgb("vermelho_base", "vermelho_esc", 0.50)
        else:
            rgb = misturar_rgb("lona_sombra", "lona_base", 0.65 - 0.35 * u)
        delta = ruido_vertice(p, 0.055)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # 1. Faixa rasgada presa à verga
    r_n, c_n = 3, 9
    gf, gt = [], []
    alt_borda = (0.52, 0.34, 0.62, 0.30, 0.48, 0.64, 0.36, 0.54, 0.42)
    for r in range(r_n):
        v = r / (r_n - 1)
        lf, lt = [], []
        for c in range(c_n):
            u = c / (c_n - 1)
            x = -3.08 + 6.16 * u
            y = -v * alt_borda[c]
            z = 0.07 * v + 0.04 * math.sin(u * 9.5) * v
            lf.append((x, y, z + esp * 0.5))
            lt.append((x, y, z - esp * 0.5))
        gf.append(lf)
        gt.append(lt)
    adicionar_grade_espessa(m, gf, gt, lambda p: cor_farrapo(p, 0.65))

    # 2. 6 farrapos rasgados de comprimentos irregulares
    farrapos = (
        (-2.55, 0.88, 2.95, -0.20, 0.28),
        (-1.52, 0.82, 1.75, 0.14, 0.20),
        (-0.48, 0.94, 3.45, -0.12, 0.36),
        (0.58, 0.86, 2.10, 0.16, 0.24),
        (1.62, 0.92, 3.10, -0.14, 0.32),
        (2.58, 0.82, 2.45, 0.18, 0.26),
    )
    for xc, larg0, comp, dx_ponta, zb in farrapos:
        tr, tc = 5, 3
        tf, tt = [], []
        for r in range(tr):
            v = r / (tr - 1)
            y = -0.20 - v * (comp - 0.20)
            larg = max(0.075, larg0 * (1.0 - 0.87 * (v ** 1.25)))
            cx_v = xc + dx_ponta * (v ** 1.4) + 0.06 * math.sin(v * 5.0 + xc)
            z_v = zb * math.sin(v * math.pi * 0.85) + 0.09 * v
            lf, lt = [], []
            for c in range(tc):
                s = c - 1.0
                x = cx_v + s * (larg * 0.5)
                lf.append((x, y, z_v + esp * 0.5))
                lt.append((x, y, z_v - esp * 0.5))
            tf.append(lf)
            tt.append(lt)
        adicionar_grade_espessa(m, tf, tt, lambda p, cp=comp: cor_farrapo(p, cp))

    for ax in (-2.68, -0.92, 0.92, 2.68):
        adicionar_caixa(m, (ax, 0.01, -0.02), (0.095, 0.15, 0.17), _cor_corda)

    return m


# ==================== 4. NavioMedio_Leme e NavioMedio_LemeQuebrado ====================


def navio_medio_leme():
    """Leme reforçado do navio médio (pivô no eixo vertical na linha d'água; encaixa em z=-7.72)."""
    m = MalhaNavio("NavioMedio_Leme", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro(-1.3, 3.2)
    cor_lat = _cor_latao(1.8, 3.3)
    cor_verm = _cor_vermelho(0.6, 2.8)

    pts_eixo = [
        (0.0, -1.24, 0.0),
        (0.0, -0.45, 0.0),
        (0.0, 0.50, 0.0),
        (0.0, 1.55, 0.0),
        (0.0, 2.55, 0.0),
        (0.0, 3.12, 0.0),
    ]
    adicionar_tubo(m, pts_eixo, [0.12, 0.13, 0.13, 0.125, 0.12, 0.10], _cor_madeira_casco, lados=8, fechar_polos=False)

    faixas_pa = (
        (-1.18, -1.48, 0.105),
        (-0.22, -1.56, 0.115),
        (1.05, -1.18, 0.105),
        (2.45, -0.68, 0.092),
    )
    for i in range(len(faixas_pa) - 1):
        y0, z0, e0 = faixas_pa[i]
        y1, z1, e1 = faixas_pa[i + 1]
        face_a = ((-e0, y0, -0.04), (e0, y0, -0.04), (e0 * 0.65, y0, z0), (-e0 * 0.65, y0, z0))
        face_b = ((-e1, y1, -0.04), (e1, y1, -0.04), (e1 * 0.65, y1, z1), (-e1 * 0.65, y1, z1))
        adicionar_bloco_8(m, face_a, face_b, _cor_madeira_casco)

    # Faixa vermelha na parte emersa (leitura de ponto fraco à distância)
    adicionar_caixa(m, (0.0, 1.62, -0.52), (0.23, 0.40, 0.84), cor_verm)

    # 3 cintas/dobradiças de ferro alinhadas aos gonzos do casco (-0.52, 0.68, 1.88)
    for cy, comp_z in ((-0.52, 1.36), (0.68, 1.12), (1.88, 0.84)):
        adicionar_caixa(m, (0.0, cy, -comp_z * 0.50), (0.26, 0.12, comp_z), cor_fer)
        adicionar_caixa(m, (0.0, cy, 0.02), (0.28, 0.13, 0.26), cor_fer)

    # Cabeçote em latão + cana do leme entrando para +Z sobre o tombadilho
    adicionar_esfera(m, (0.0, 3.18, 0.0), (0.155, 0.135, 0.155), cor_lat, lados=8, faixas=4)
    adicionar_tubo(
        m,
        [(0.0, 2.94, 0.04), (0.0, 3.02, 0.62), (0.0, 3.04, 1.18)],
        [0.072, 0.058, 0.046], _cor_madeira_prop(2.2, 3.2), lados=6, eixo=(1, 0, 0),
    )
    adicionar_esfera(m, (0.0, 3.04, 1.21), (0.06, 0.06, 0.06), cor_lat, lados=6, faixas=3)
    return m


def navio_medio_leme_quebrado():
    """Leme destruído/estilhaçado do navio médio (mesmo pivô e encaixe do NavioMedio_Leme)."""
    m = MalhaNavio("NavioMedio_LemeQuebrado", suavizar=True, angulo_vivo=34.0)
    cor_fer = _cor_ferro(-1.3, 3.0)
    cor_lasca = cor_fixa("lasca_clara")

    pts_eixo = [
        (0.0, -1.10, 0.0),
        (0.0, -0.32, 0.0),
        (0.02, 0.62, -0.02),
        (0.09, 1.60, -0.07),
        (0.18, 2.34, -0.16),
    ]
    adicionar_tubo(m, pts_eixo, [0.12, 0.13, 0.125, 0.115, 0.070], _cor_madeira_casco, lados=8, fechar_polos=False)

    # Pedaços partido superior e inferior com grande rombo aberto
    adicionar_caixa(m, (0.05, 1.66, -0.38), (0.21, 0.60, 0.62), _cor_madeira_casco, (0.15, 0.10, -0.12))
    adicionar_caixa(m, (0.07, 1.58, -0.40), (0.22, 0.25, 0.48), _cor_vermelho(0.6, 2.6), (0.18, 0.10, -0.12))
    adicionar_caixa(m, (-0.06, -0.64, -0.48), (0.20, 0.72, 0.76), _cor_madeira_casco, (-0.28, -0.16, 0.22))

    lascas = (
        ((0.06, 1.24, -0.50), (0.10, 0.40, 0.15), (0.42, 0.15, -0.20)),
        ((-0.05, 1.02, -0.26), (0.09, 0.34, 0.17), (-0.35, -0.20, 0.25)),
        ((0.03, -0.16, -0.44), (0.10, 0.42, 0.16), (0.55, -0.12, 0.18)),
        ((-0.09, -0.24, -0.72), (0.09, 0.34, 0.15), (-0.48, 0.22, -0.15)),
        ((0.20, 2.46, -0.18), (0.08, 0.32, 0.10), (0.30, 0.10, -0.35)),
    )
    for pos, tam, rot in lascas:
        adicionar_caixa(m, pos, tam, cor_lasca, rot)

    # 3 cintas tortas
    adicionar_caixa(m, (0.0, -0.52, -0.26), (0.26, 0.12, 0.70), cor_fer, (-0.18, 0.10, 0.12))
    adicionar_caixa(m, (0.0, 0.68, -0.20), (0.26, 0.12, 0.54), cor_fer, (0.35, -0.22, -0.16))
    adicionar_caixa(m, (0.06, 1.88, -0.28), (0.26, 0.12, 0.62), cor_fer, (0.14, 0.12, -0.10))

    # Resto da cana do leme partida
    adicionar_tubo(
        m,
        [(0.14, 2.28, -0.08), (0.32, 2.20, 0.36), (0.48, 2.02, 0.66)],
        [0.066, 0.054, 0.038], _cor_madeira_prop(1.8, 2.8), lados=6, eixo=(1, 0, 0),
    )
    return m


# ==================== 5. PirataAtirador e PirataAtirador_Caido ====================


def _cores_pirata(y_base=0.0, y_topo=1.76):
    """Conjunto coerente de funções de cor para o pirata (tecidos escuros, vermelho, couro, pele 2 tons)."""
    escala_y = max(0.35, y_topo - y_base)

    def cor_pele(p, t=0.0, ang=0.0):
        # Pele em 2 tons principais (base quente + sombra sob queixo/chapéu + leve destaque facial)
        t_y = max(0.0, min(1.0, (p[1] - y_base) / escala_y))
        if t_y < 0.80:
            rgb = misturar_rgb("pele_sombra", "pele_base", 0.58)
        else:
            # No rosto: leve sombra abaixo e atrás, tom claro na frente/maçãs
            frente = max(0.0, min(1.0, (p[2] + 0.08) / 0.22))
            rgb = misturar_rgb("pele_sombra", "pele_luz", 0.32 + 0.52 * frente)
        delta = ruido_vertice(p, 0.025)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    def cor_tecido(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "tecido_esc_base", "tecido_esc_luz", "tecido_esc_esc",
            y_ao_max=escala_y * 0.30, y_luz_ref=escala_y,
            forca_ao=0.50, forca_luz=0.45, variacao=0.035, y_base=y_base,
        )

    def cor_calca(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "calca_base", "calca_luz", "calca_esc",
            y_ao_max=escala_y * 0.28, y_luz_ref=escala_y * 0.65,
            forca_ao=0.52, forca_luz=0.38, variacao=0.04, y_base=y_base,
        )

    def cor_camisa(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "camisa_base", "camisa_luz", "camisa_sombra",
            y_ao_max=escala_y * 0.25, y_luz_ref=escala_y * 0.85,
            forca_ao=0.48, forca_luz=0.45, variacao=0.035, y_base=y_base,
        )

    def cor_couro(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "couro_base", "couro_luz", "couro_esc",
            y_ao_max=escala_y * 0.22, y_luz_ref=escala_y * 0.60,
            forca_ao=0.52, forca_luz=0.42, variacao=0.04, y_base=y_base,
        )

    def cor_barba(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "barba_base", "couro_esc", "barba_esc",
            y_ao_max=escala_y * 0.20, y_luz_ref=escala_y,
            forca_ao=0.55, forca_luz=0.20, variacao=0.03, y_base=y_base,
        )

    return {
        "pele": cor_pele,
        "tecido": cor_tecido,
        "calca": cor_calca,
        "camisa": cor_camisa,
        "couro": cor_couro,
        "barba": cor_barba,
        "vermelho": _cor_vermelho(y_base, escala_y),
        "ferro": _cor_ferro(y_base, escala_y),
        "latao": _cor_latao(y_base, escala_y),
        "coronha": _cor_madeira_prop(y_base, escala_y),
    }


def _adicionar_tricornio(m, centro, rot_euler, c):
    """Chapéu tricórnio pirata icônico com 3 abas dobradas, fita vermelha e broche de latão."""
    rot = Euler(rot_euler, "XYZ").to_matrix()
    orig = Vector(centro)

    def tr(p):
        return tuple(rot @ Vector(p) + orig)

    # 1. Copa arredondada do chapéu (6 lados × 4 faixas = 36 tri)
    adicionar_esfera(
        m, tr((0.0, 0.045, 0.0)), (0.125, 0.095, 0.130),
        c["tecido"], lados=6, faixas=4, rot_euler=rot_euler,
    )
    # 2. Fita vermelha queimada na base da copa (6 lados × 3 = 36 tri — ou 3 caixas leves)
    for ang_deg in (0.0, 60.0, 120.0):
        rad = math.radians(ang_deg)
        r_f = Euler((rot_euler[0], rot_euler[1] + rad, rot_euler[2]), "XYZ")
        adicionar_caixa(m, tr((0.0, 0.018, 0.0)), (0.245, 0.038, 0.135), c["vermelho"], tuple(r_f))

    # 3. Aba triangular clássica com 3 pontas dobradas para cima (3 placas inclinadas = 36 tri + base = 12 tri)
    # Ponta frontal (+Z) + duas pontas traseiras-laterais (±X, -Z)
    abas = (
        # Frente-esquerda, Frente-direita, Traseira (cada uma dobrada para cima formando o tricórnio!)
        ((-0.095, 0.042, 0.065), (0.24, 0.088, 0.034), (0.36, -0.52, -0.26)),
        ((0.095, 0.042, 0.065), (0.24, 0.088, 0.034), (0.36, 0.52, 0.26)),
        ((0.000, 0.048, -0.115), (0.34, 0.092, 0.036), (-0.40, 0.0, 0.0)),
    )
    for lp, tam, lrot in abas:
        m_comb = rot @ Euler(lrot, "XYZ").to_matrix()
        adicionar_caixa(m, tr(lp), tam, c["tecido"], tuple(m_comb.to_euler("XYZ")))

    # Base plana unindo a aba à copa (prisma triangular/hexagonal curto)
    cont_aba = [
        (0.0, 0.21), (-0.12, 0.08), (-0.21, -0.11),
        (0.0, -0.14), (0.21, -0.11), (0.12, 0.08),
    ]
    verts_a = [tr((x, -0.006, z)) for x, z in cont_aba] + [tr((x * 0.96, 0.018, z * 0.96)) for x, z in cont_aba]
    faces_a = [tuple(reversed(range(6)))]
    for j in range(6):
        nxt = (j + 1) % 6
        faces_a.append((j, nxt, 6 + nxt, 6 + j))
    faces_a.append(tuple(6 + j for j in range(6)))
    m.juntar_cores_vertice(verts_a, faces_a, [c["tecido"](p) for p in verts_a])

    # Broche/emblema dourado de latão na frente esquerda do tricórnio
    adicionar_caixa(m, tr((-0.065, 0.052, 0.132)), (0.048, 0.048, 0.022), c["latao"], rot_euler)


def _adicionar_mosquete(m, origem_cano, rot_euler, c):
    """Mosquete pirata de pederneira apontando em +Z (origem no ponto de referência do cano x,y,z=0).
    Em rot=(0,0,0), a coronha vai de z=-0.02..+0.32 e o cano chega até z=+1.10 (bocal em z=+1.115)."""
    rot = Euler(rot_euler, "XYZ").to_matrix()
    orig = Vector(origem_cano)

    def tr(p):
        return tuple(rot @ Vector(p) + orig)

    # 1. Cano de ferro grafite em +Z (z = 0.25 .. 1.10; 6 perfis × 8 lados = 92 tri)
    perfis_cano = (
        (0.024, 0.25),
        (0.023, 0.48),
        (0.020, 0.84),
        (0.027, 1.08),
        (0.025, 1.10),
        (0.013, 1.10),
        (0.012, 1.01),  # boca interna escura
    )

    def cor_cano(p, t=0.0, ang=0.0):
        if t > 0.78:
            return cor_fixa("ferro_esc", -0.30)
        return c["ferro"](p)

    adicionar_revolucao(m, perfis_cano, 8, cor_cano, eixo_z=True, origem=origem_cano, rot_euler=rot_euler)

    # 2. Coronha + punho + telha de madeira sob o cano (4 blocos fechados = 48 tri)
    pecas_madeira = (
        # Soleira/coronha apoiada no ombro
        ((0.0, -0.050, 0.06), (0.048, 0.105, 0.22), (0.20, 0.0, 0.0)),
        # Pescoço/punho da coronha
        ((0.0, -0.056, 0.24), (0.040, 0.054, 0.18), (-0.18, 0.0, 0.0)),
        # Caixa de culatra em madeira
        ((0.0, -0.026, 0.42), (0.048, 0.056, 0.24), (0.0, 0.0, 0.0)),
        # Telha dianteira sob o cano
        ((0.0, -0.020, 0.72), (0.038, 0.036, 0.40), (0.0, 0.0, 0.0)),
    )
    for lp, tam, lrot in pecas_madeira:
        m_comb = rot @ Euler(lrot, "XYZ").to_matrix()
        adicionar_caixa(m, tr(lp), tam, c["coronha"], tuple(m_comb.to_euler("XYZ")))

    # Soleira de latão na ponta traseira da coronha + 2 braçadeiras de latão no cano + guarda-mato
    adicionar_caixa(m, tr((0.0, -0.056, -0.052)), (0.050, 0.108, 0.018), c["latao"], rot_euler)
    for bz in (0.50, 0.80):
        adicionar_caixa(m, tr((0.0, -0.008, bz)), (0.052, 0.058, 0.034), c["latao"], rot_euler)
    # Fecho de pederneira / cão lateral em latão e ferro + guarda-mato inferior
    adicionar_caixa(m, tr((0.028, -0.006, 0.34)), (0.018, 0.042, 0.095), c["latao"], rot_euler)
    adicionar_caixa(m, tr((0.032, 0.022, 0.32)), (0.016, 0.044, 0.026), c["ferro"], rot_euler)
    adicionar_caixa(m, tr((0.0, -0.068, 0.32)), (0.022, 0.032, 0.095), c["latao"], rot_euler)
    # Vareta inferior fina sob o cano
    adicionar_tubo(
        m, [tr((0.0, -0.034, 0.56)), tr((0.0, -0.030, 1.04))],
        [0.007, 0.006], c["ferro"], lados=4, fechar_polos=False,
    )


def pirata_atirador():
    """Pirata atirador low-poly EM PÉ (~1,76 m), sem esqueleto, mosquete em +Z, <= 1.500 tri."""
    m = MalhaNavio("PirataAtirador", suavizar=True, angulo_vivo=38.0)
    c = _cores_pirata(0.0, 1.76)

    # ---- 1. Botas de couro e pernas (postura firme de tiro: pé esquerdo à frente, direito atrás) ----
    botas = (
        # (x_base, z_base, rot_y_pe)
        (-0.145, 0.075, -0.10),   # esquerda
        (0.155, -0.075, 0.24),    # direita
    )
    for bx, bz, rot_y in botas:
        # Cano da bota (y = 0.05 .. 0.36)
        adicionar_tubo(
            m,
            [(bx, 0.05, bz), (bx, 0.22, bz - 0.005), (bx, 0.37, bz - 0.01)],
            [(0.062, 0.066), (0.066, 0.068), (0.074, 0.076)],
            c["couro"], lados=6, fechar_polos=False,
        )
        # Dobra do cano da bota (toque clássico pirata!)
        adicionar_tubo(
            m,
            [(bx, 0.31, bz - 0.01), (bx, 0.40, bz - 0.01)],
            [(0.088, 0.090), (0.084, 0.086)],
            c["couro"], lados=6, fechar_polos=False,
        )
        # Sola e bico da bota apoiados exatamente em y = 0.00
        ca, sa = math.cos(rot_y), math.sin(rot_y)
        px_f, pz_f = bx + sa * 0.065, bz + ca * 0.065
        adicionar_caixa(m, (px_f, 0.048, pz_f), (0.125, 0.096, 0.245), c["couro"], (0.0, rot_y, 0.0))

    # Calças largas (tubos de y = 0.36 até 0.88)
    adicionar_tubo(
        m,
        [(-0.145, 0.36, 0.065), (-0.135, 0.62, 0.040), (-0.105, 0.88, 0.010)],
        [(0.076, 0.082), (0.092, 0.098), (0.096, 0.102)],
        c["calca"], lados=6, fechar_polos=False,
    )
    adicionar_tubo(
        m,
        [(0.155, 0.36, -0.085), (0.140, 0.62, -0.055), (0.105, 0.88, -0.020)],
        [(0.076, 0.082), (0.092, 0.098), (0.096, 0.102)],
        c["calca"], lados=6, fechar_polos=False,
    )

    # ---- 2. Quadril, faixa vermelha queimada larga e cinto com fivela de latão ----
    adicionar_tubo(
        m,
        [(0.0, 0.82, -0.005), (0.0, 0.94, 0.0)],
        [(0.185, 0.125), (0.195, 0.132)],
        c["calca"], lados=8, fechar_polos=False,
    )
    # Faixa vermelha na cintura (y = 0.90 .. 1.05) + 2 pontas penduradas no quadril esquerdo
    adicionar_tubo(
        m,
        [(0.0, 0.90, 0.0), (0.0, 0.975, 0.004), (0.0, 1.05, 0.0)],
        [(0.205, 0.142), (0.212, 0.148), (0.198, 0.138)],
        c["vermelho"], lados=8, fechar_polos=False,
    )
    adicionar_caixa(m, (-0.215, 0.78, 0.02), (0.042, 0.28, 0.085), c["vermelho"], (0.08, 0.0, -0.14))
    adicionar_caixa(m, (-0.200, 0.81, -0.04), (0.038, 0.22, 0.072), c["vermelho"], (-0.10, 0.0, -0.08))
    # Cinto de couro + fivela de latão
    adicionar_tubo(
        m,
        [(0.0, 0.96, 0.004), (0.0, 1.01, 0.004)],
        [(0.218, 0.154), (0.218, 0.154)],
        c["couro"], lados=8, fechar_polos=False,
    )
    adicionar_caixa(m, (0.015, 0.985, 0.158), (0.082, 0.072, 0.026), c["latao"])

    # ---- 3. Torso: camisa clara + colete pirata escuro aberto + botões + lenço vermelho ----
    adicionar_tubo(
        m,
        [(0.0, 1.00, 0.0), (0.0, 1.18, 0.005), (0.0, 1.38, 0.0)],
        [(0.185, 0.125), (0.210, 0.138), (0.225, 0.130)],
        c["camisa"], lados=8, fechar_polos=False,
    )
    # Costas e flancos do colete escuro (deixando a camisa à mostra na frente!)
    adicionar_caixa(m, (0.0, 1.20, -0.075), (0.42, 0.37, 0.13), c["tecido"])
    for sx in (-1.0, 1.0):
        # Aba frontal lateral do colete
        adicionar_caixa(m, (sx * 0.135, 1.20, 0.068), (0.155, 0.36, 0.145), c["tecido"], (0.0, -sx * 0.12, 0.0))
        # Ombreira do colete
        adicionar_caixa(m, (sx * 0.175, 1.385, 0.0), (0.135, 0.048, 0.22), c["tecido"])
        # 2 botões de latão em cada aba
        for by in (1.12, 1.26):
            adicionar_caixa(m, (sx * 0.075, by, 0.145), (0.024, 0.024, 0.018), c["latao"])
    # Gola levantada do colete atrás do pescoço
    adicionar_caixa(m, (0.0, 1.41, -0.088), (0.22, 0.095, 0.055), c["tecido"], (-0.18, 0.0, 0.0))

    # Lenço vermelho queimado no pescoço + ponta triangular no peito
    adicionar_tubo(
        m,
        [(0.0, 1.355, 0.01), (0.0, 1.425, 0.01)],
        [(0.105, 0.105), (0.092, 0.092)],
        c["vermelho"], lados=6, fechar_polos=False,
    )
    adicionar_caixa(m, (0.0, 1.315, 0.135), (0.11, 0.11, 0.04), c["vermelho"], (0.15, 0.0, 0.78))

    # ---- 4. Pescoço, Cabeça (pele 2 tons), Barba, Nariz, Tapa-olho e Tricórnio ----
    adicionar_tubo(
        m, [(0.0, 1.39, 0.005), (0.0, 1.47, 0.015)],
        [0.064, 0.060], c["pele"], lados=6, fechar_polos=False,
    )

    def deform_cabeca(lx, ly, lz):
        # Queixo ligeiramente mais estreito que a testa para caráter cartoon forte
        if ly < 0.0:
            lx *= 1.0 + 0.16 * ly
            lz *= 1.0 + 0.10 * ly
        return lx, ly, lz

    adicionar_esfera(
        m, (0.0, 1.565, 0.020), (0.118, 0.134, 0.122),
        c["pele"], lados=8, faixas=5, deform_fn=deform_cabeca,
    )
    # Nariz expressivo
    adicionar_caixa(m, (0.0, 1.560, 0.145), (0.036, 0.052, 0.046), c["pele"], (0.20, 0.0, 0.0))
    # 2 orelhas
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.118, 1.565, 0.012), (0.026, 0.052, 0.036), c["pele"])

    # Barba curta pirata + bigode grosso escuro
    adicionar_caixa(m, (0.0, 1.478, 0.098), (0.155, 0.098, 0.095), c["barba"], (0.14, 0.0, 0.0))
    adicionar_caixa(m, (0.0, 1.440, 0.105), (0.105, 0.065, 0.072), c["barba"], (0.22, 0.0, 0.0))
    adicionar_caixa(m, (0.0, 1.522, 0.138), (0.128, 0.032, 0.034), c["barba"])

    # Tapa-olho preto no olho esquerdo (-X) + tira diagonal + olho direito mirando (+X)
    adicionar_caixa(m, (-0.044, 1.592, 0.132), (0.048, 0.044, 0.020), cor_fixa("tecido_esc_esc"))
    adicionar_caixa(m, (-0.010, 1.615, 0.112), (0.225, 0.016, 0.016), cor_fixa("tecido_esc_esc"), (0.0, 0.0, -0.32))
    # Olho direito (esclera + pupila escura + sobrancelha grossa franzida)
    adicionar_caixa(m, (0.044, 1.592, 0.126), (0.036, 0.026, 0.016), cor_fixa("branco"))
    adicionar_caixa(m, (0.044, 1.592, 0.136), (0.016, 0.018, 0.010), cor_fixa("barba_esc"))
    adicionar_caixa(m, (0.046, 1.618, 0.130), (0.048, 0.018, 0.022), c["barba"], (0.0, 0.0, -0.18))

    # Chapéu tricórnio (altura final ~1,76 m)
    _adicionar_tricornio(m, (0.0, 1.655, 0.012), (-0.07, 0.0, 0.03), c)

    # ---- 5. Braços e mãos segurando o mosquete em pose de tiro ----
    # Braço direito: manga até cotovelo + antebraço pele + mão no gatilho em (0.165, 1.21, 0.25)
    adicionar_tubo(
        m,
        [(0.225, 1.33, -0.01), (0.275, 1.21, 0.06), (0.270, 1.15, 0.12)],
        [0.062, 0.056, 0.052], c["camisa"], lados=6, fechar_polos=True,
    )
    adicionar_tubo(
        m,
        [(0.270, 1.15, 0.12), (0.225, 1.18, 0.19), (0.175, 1.215, 0.25)],
        [0.044, 0.040, 0.036], c["pele"], lados=6, fechar_polos=True,
    )
    adicionar_caixa(m, (0.168, 1.220, 0.265), (0.066, 0.064, 0.074), c["pele"])

    # Braço esquerdo: manga até cotovelo + antebraço pele + mão apoiando a telha em (0.145, 1.24, 0.50)
    adicionar_tubo(
        m,
        [(-0.215, 1.33, 0.03), (-0.155, 1.23, 0.15), (-0.085, 1.155, 0.25)],
        [0.062, 0.056, 0.052], c["camisa"], lados=6, fechar_polos=True,
    )
    adicionar_tubo(
        m,
        [(-0.085, 1.155, 0.25), (0.030, 1.195, 0.37), (0.135, 1.235, 0.49)],
        [0.044, 0.040, 0.036], c["pele"], lados=6, fechar_polos=True,
    )
    adicionar_caixa(m, (0.155, 1.248, 0.515), (0.068, 0.062, 0.076), c["pele"])

    # ---- 6. Mosquete de pederneira apontando reto para +Z ----
    # Origem do cano em (0.165, 1.285, 0.0) -> bocal exato em z = 1.10 -> Empty "Cano" em (0.165, 1.285, 1.115)!
    _adicionar_mosquete(m, (POS_CANO_MOSQUETE[0], POS_CANO_MOSQUETE[1], 0.0), (0.0, 0.0, 0.0), c)

    # Garante que a base já está em y=0 para que o Empty "Cano" nunca perca alinhamento com o bocal
    min_y_antes = min(v[1] for v in m.vertices)
    assert abs(min_y_antes) < 1e-4, f"PirataAtirador: base fora de y=0 ({min_y_antes:.5f}) desalinharia o Cano"
    m.assentar_base()
    return m


def pirata_atirador_caido():
    """Mesmo pirata tombado para trás de costas no convés (pivô base y=0, <= 1.500 tri)."""
    m = MalhaNavio("PirataAtirador_Caido", suavizar=True, angulo_vivo=38.0)
    c = _cores_pirata(0.0, 0.48)

    # ---- 1. Tronco deitado de costas (ombros em z=-0.56, quadril em z=-0.02, costas apoiadas em y=0.04) ----
    # Quadril + calças base
    adicionar_tubo(
        m,
        [(0.0, 0.145, 0.02), (0.0, 0.142, -0.10)],
        [(0.185, 0.125), (0.195, 0.130)],
        c["calca"], lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    # Faixa vermelha + cinto de couro + fivela virada para cima (+Y)
    adicionar_tubo(
        m,
        [(0.0, 0.144, -0.06), (0.0, 0.146, -0.13), (0.0, 0.144, -0.20)],
        [(0.205, 0.140), (0.212, 0.146), (0.198, 0.136)],
        c["vermelho"], lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    adicionar_caixa(m, (-0.21, 0.08, -0.02), (0.08, 0.04, 0.24), c["vermelho"], (0.0, 0.35, 0.0))
    adicionar_tubo(
        m,
        [(0.0, 0.146, -0.11), (0.0, 0.146, -0.16)],
        [(0.216, 0.152), (0.216, 0.152)],
        c["couro"], lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    adicionar_caixa(m, (0.01, 0.295, -0.135), (0.082, 0.026, 0.072), c["latao"])

    # Peito (camisa) + colete escuro + botões + lenço vermelho
    adicionar_tubo(
        m,
        [(0.0, 0.144, -0.16), (0.0, 0.150, -0.36), (0.0, 0.146, -0.54)],
        [(0.185, 0.125), (0.210, 0.136), (0.222, 0.126)],
        c["camisa"], lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    adicionar_caixa(m, (0.0, 0.082, -0.36), (0.42, 0.125, 0.37), c["tecido"])
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.135, 0.218, -0.36), (0.155, 0.140, 0.36), c["tecido"], (0.0, 0.0, sx * 0.10))
        adicionar_caixa(m, (sx * 0.175, 0.150, -0.545), (0.135, 0.21, 0.048), c["tecido"])
        for bz in (-0.28, -0.42):
            adicionar_caixa(m, (sx * 0.075, 0.290, bz), (0.024, 0.018, 0.024), c["latao"])
    adicionar_tubo(
        m,
        [(0.0, 0.150, -0.52), (0.0, 0.150, -0.59)],
        [(0.102, 0.102), (0.090, 0.090)],
        c["vermelho"], lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )

    # ---- 2. Pernas estendidas/caídas para +Z e botas tombadas ----
    # Esquerda: joelho levemente dobrado para cima
    adicionar_tubo(
        m,
        [(-0.11, 0.135, 0.02), (-0.17, 0.235, 0.38), (-0.20, 0.120, 0.68)],
        [(0.095, 0.098), (0.090, 0.094), (0.076, 0.080)],
        c["calca"], lados=6, fechar_polos=False,
    )
    adicionar_tubo(
        m,
        [(-0.20, 0.120, 0.66), (-0.22, 0.105, 0.94)],
        [(0.074, 0.076), (0.062, 0.066)],
        c["couro"], lados=6, fechar_polos=False,
    )
    adicionar_caixa(m, (-0.28, 0.125, 0.98), (0.22, 0.115, 0.115), c["couro"], (0.0, 0.22, -0.25))

    # Direita: estendida aberta no convés
    adicionar_tubo(
        m,
        [(0.11, 0.135, 0.02), (0.21, 0.135, 0.38), (0.28, 0.115, 0.68)],
        [(0.095, 0.098), (0.090, 0.094), (0.076, 0.080)],
        c["calca"], lados=6, fechar_polos=False,
    )
    adicionar_tubo(
        m,
        [(0.28, 0.115, 0.66), (0.33, 0.100, 0.94)],
        [(0.074, 0.076), (0.062, 0.066)],
        c["couro"], lados=6, fechar_polos=False,
    )
    adicionar_caixa(m, (0.40, 0.120, 0.98), (0.22, 0.115, 0.115), c["couro"], (0.0, -0.30, 0.25))

    # ---- 3. Braços espalhados no chão ----
    # Esquerdo aberto
    adicionar_tubo(
        m,
        [(-0.21, 0.155, -0.50), (-0.42, 0.105, -0.44), (-0.52, 0.085, -0.38)],
        [0.060, 0.054, 0.050], c["camisa"], lados=6, fechar_polos=True,
    )
    adicionar_tubo(
        m,
        [(-0.52, 0.085, -0.38), (-0.64, 0.070, -0.22)],
        [0.042, 0.036], c["pele"], lados=6, fechar_polos=True,
    )
    adicionar_caixa(m, (-0.67, 0.065, -0.18), (0.068, 0.056, 0.074), c["pele"], (0.0, 0.45, 0.0))

    # Direito caído perto do mosquete
    adicionar_tubo(
        m,
        [(0.21, 0.155, -0.50), (0.39, 0.110, -0.36), (0.46, 0.090, -0.26)],
        [0.060, 0.054, 0.050], c["camisa"], lados=6, fechar_polos=True,
    )
    adicionar_tubo(
        m,
        [(0.46, 0.090, -0.26), (0.50, 0.072, -0.06)],
        [0.042, 0.036], c["pele"], lados=6, fechar_polos=True,
    )
    adicionar_caixa(m, (0.51, 0.066, -0.01), (0.066, 0.056, 0.074), c["pele"], (0.0, -0.22, 0.0))

    # ---- 4. Cabeça tombada para trás + barba + tapa-olho + tricórnio caído ao lado ----
    adicionar_tubo(
        m, [(0.0, 0.145, -0.56), (0.02, 0.152, -0.64)],
        [0.062, 0.058], c["pele"], lados=6, fechar_polos=False,
    )
    adicionar_esfera(
        m, (0.03, 0.165, -0.74), (0.118, 0.120, 0.132),
        c["pele"], lados=8, faixas=5, rot_euler=(0.0, 0.18, 0.0),
    )
    adicionar_caixa(m, (0.04, 0.285, -0.74), (0.036, 0.046, 0.052), c["pele"])
    adicionar_caixa(m, (0.02, 0.238, -0.655), (0.152, 0.090, 0.095), c["barba"])
    adicionar_caixa(m, (0.03, 0.278, -0.695), (0.125, 0.032, 0.032), c["barba"])
    # Tapa-olho voltado para cima
    adicionar_caixa(m, (-0.015, 0.275, -0.768), (0.048, 0.022, 0.044), cor_fixa("tecido_esc_esc"))
    adicionar_caixa(m, (0.020, 0.258, -0.790), (0.215, 0.016, 0.016), cor_fixa("tecido_esc_esc"), (0.0, 0.30, 0.0))
    # Olho direito fechado (traço escuro)
    adicionar_caixa(m, (0.074, 0.272, -0.765), (0.040, 0.014, 0.014), c["barba"])

    # Chapéu tricórnio caído de lado no chão perto da cabeça
    _adicionar_tricornio(m, (-0.34, 0.105, -0.80), (0.42, -0.65, 0.58), c)

    # Mosquete solto caído de lado no chão ao lado direito do pirata
    _adicionar_mosquete(m, (0.56, 0.072, -0.22), (0.02, 0.22, 1.48), c)

    m.assentar_base()
    return m


# ==================== 6. MosqueteFumaca e BrilhoCano ====================


def mosquete_fumaca():
    """Pequeno puff de fumaça low-poly para o tiro do mosquete (pivô no centro, 72 tri <= 80)."""
    m = MalhaNavio("MosqueteFumaca", suavizar=True, angulo_vivo=60.0)

    def cor_puff(p):
        t_y = max(0.0, min(1.0, (p[1] + 0.22) / 0.44))
        if t_y < 0.45:
            rgb = misturar_rgb("fumaca_sombra", "fumaca_base", t_y / 0.45)
        else:
            rgb = misturar_rgb("fumaca_base", "fumaca_luz", (t_y - 0.45) / 0.55)
        delta = ruido_vertice(p, 0.035)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    def deform_puff(lx, ly, lz):
        onda = 1.0 + 0.08 * math.sin(3.2 * lx + 2.4 * ly) * math.cos(2.8 * lz)
        return lx * onda, ly * onda, lz * onda

    # 3 lóbulos sobrepostos de 24 tri cada (6 lados × 3 faixas) = 72 triângulos, 100% manifold!
    adicionar_esfera(m, (0.00, 0.00, 0.00), (0.20, 0.18, 0.19), cor_puff, lados=6, faixas=3, deform_fn=deform_puff)
    adicionar_esfera(m, (0.12, 0.08, 0.06), (0.14, 0.13, 0.14), cor_puff, lados=6, faixas=3, deform_fn=deform_puff)
    adicionar_esfera(m, (-0.11, -0.06, -0.05), (0.13, 0.12, 0.13), cor_puff, lados=6, faixas=3, deform_fn=deform_puff)
    return m


def brilho_cano():
    """Esfera achatada pequena, 100% branca para tingir no jogo (emissivo do aviso no cano; 36 tri <= 40).
    Diâmetro ~0,96 × 0,96 × 0,56 m (escala de referência unitária para casar com o Lerp(0.05, 0.22) do AtiradorPirata.cs)."""
    m = MalhaNavio("BrilhoCano", suavizar=True, angulo_vivo=60.0)
    cor_branca = cor_fixa("branco")
    # 6 lados × 4 faixas = 36 triângulos (<= 40), achatada em Z para ler como clarão frontal no bocal
    adicionar_esfera(m, (0.0, 0.0, 0.0), (0.48, 0.48, 0.28), lambda p: cor_branca, lados=6, faixas=4)
    return m


# ==================== Validação, Exportação e Conferência FBX ====================


def validar(obj):
    dados = obj.data
    dados.calc_loop_triangles()
    n = len(dados.loop_triangles)
    minimo, maximo = LIMITES[obj.name]
    assert minimo <= n <= maximo, f"{obj.name}: {n} tri fora do limite [{minimo}, {maximo}]"
    assert not obj.modifiers, obj.name + ": modificador pendente"
    assert tuple(obj.scale) == (1.0, 1.0, 1.0), obj.name + ": escala não aplicada"
    assert all(p.area > 1e-11 for p in dados.polygons), obj.name + ": face degenerada"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co), obj.name + ": coordenada não finita"
    assert len(dados.materials) == 1 and dados.materials[0].name == NOME_MATERIAL, obj.name + ": material inválido"
    assert dados.color_attributes.active_color is not None, obj.name + ": sem atributo de cor"

    # No Blender, Z corresponde ao Y (vertical) do Unity.
    ys_unity = [v.co.z for v in dados.vertices]
    min_y, max_y = min(ys_unity), max(ys_unity)

    if obj.name in OBJETOS_BASE_ZERO:
        assert abs(min_y) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y:.4f})"

    if obj.name == "NavioMedio_Casco":
        assert obj.location.length < 1e-6, "NavioMedio_Casco: pivô fora da origem"
        assert min_y < -1.1 and max_y > 3.5, f"NavioMedio_Casco: linha d'água inválida (y=[{min_y:.2f}, {max_y:.2f}])"
        comp_z = obj.dimensions.y
        larg_x = obj.dimensions.x
        assert 16.0 <= comp_z <= 18.0, f"NavioMedio_Casco: comprimento fora de ~17 m ({comp_z:.2f} m)"
        assert 5.7 <= larg_x <= 7.5, f"NavioMedio_Casco: largura fora de 5,7–7,5 m (inclui escadas e reforços laterais) ({larg_x:.2f} m)"

    if obj.name == "PirataAtirador":
        assert obj.location.length < 1e-6, "PirataAtirador: pivô fora da origem"
        assert 1.65 <= max_y <= 1.85, f"PirataAtirador: altura fora de ~1,75 m (max_y={max_y:.3f})"

    if obj.name == "PirataAtirador_Caido":
        assert obj.location.length < 1e-6, "PirataAtirador_Caido: pivô fora da origem"
        assert max_y < 0.65, f"PirataAtirador_Caido: alto demais para caído (max_y={max_y:.3f})"

    if obj.name in ("MosqueteFumaca", "BrilhoCano"):
        assert obj.location.length < 1e-6, f"{obj.name}: pivô fora da origem"
        assert abs((min_y + max_y) * 0.5) < 0.04, f"{obj.name}: pivô fora do centro (meio_y={(min_y + max_y) * 0.5:.4f})"

    if obj.name == "BrilhoCano":
        cor_attr = dados.color_attributes.active_color
        assert all(
            abs(d.color[0] - 1.0) < 1e-3 and abs(d.color[1] - 1.0) < 1e-3 and abs(d.color[2] - 1.0) < 1e-3
            for d in cor_attr.data
        ), "BrilhoCano: cor de vértice precisa ser 100% branca para tingir"

    dimensoes_unity = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    print(
        f"VALIDADO {obj.name}: {n} tri; dimensões Unity XYZ={tuple(round(v, 3) for v in dimensoes_unity)}",
        flush=True,
    )
    return n


def _nome_base(nome):
    return nome.split(".")[0]


def exportar_conferir_grupo(nome_fbx, objetos_exportar, incluir_empties=False):
    """Exporta 1 ou mais objetos (MESH e opcionalmente EMPTY) em um único FBX e reimporta para conferir tudo."""
    destino = MODELOS / (nome_fbx + ".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objetos_exportar:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objetos_exportar[0]
    bpy.context.view_layer.update()

    tipos = {"MESH", "EMPTY"} if incluir_empties else {"MESH"}
    bpy.ops.export_scene.fbx(
        filepath=str(destino), use_selection=True, object_types=tipos,
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True, use_tspace=False,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False, embed_textures=False,
        use_custom_props=False,
    )

    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=str(destino), colors_type="LINEAR")
    bpy.context.view_layer.update()
    novos = list(set(bpy.data.objects) - anteriores)

    esperados_por_nome = {o.name: o for o in objetos_exportar}
    novos_por_nome = {_nome_base(o.name): o for o in novos}
    assert set(novos_por_nome.keys()) == set(esperados_por_nome.keys()), (
        f"{nome_fbx}: objetos reimportados {sorted(novos_por_nome.keys())} != {sorted(esperados_por_nome.keys())}"
    )

    def contar(atributo):
        return Counter(tuple(round(c, 3) for c in d.color) for d in atributo.data)

    for nome_obj, orig in esperados_por_nome.items():
        novo = novos_por_nome[nome_obj]
        assert novo.type == orig.type, f"{nome_fbx}/{nome_obj}: tipo alterado ({novo.type} != {orig.type})"

        pos_orig = orig.matrix_world.translation
        pos_novo = novo.matrix_world.translation
        assert (pos_orig - pos_novo).length < 0.0005, (
            f"{nome_fbx}/{nome_obj}: posição alterada no FBX ({tuple(round(c, 4) for c in pos_novo)} != "
            f"{tuple(round(c, 4) for c in pos_orig)})"
        )

        if orig.type == "MESH":
            v_orig = sorted(tuple(round(c, 5) for c in (orig.matrix_world @ v.co)) for v in orig.data.vertices)
            v_novo = sorted(tuple(round(c, 5) for c in (novo.matrix_world @ v.co)) for v in novo.data.vertices)
            assert len(v_orig) == len(v_novo), f"{nome_fbx}/{nome_obj}: número de vértices alterado no FBX"
            assert all(
                abs(a - b) < 0.00015 for v, w in zip(v_orig, v_novo) for a, b in zip(v, w)
            ), f"{nome_fbx}/{nome_obj}: escala ou eixos alterados no FBX"
            assert len(novo.data.polygons) == len(orig.data.polygons), f"{nome_fbx}/{nome_obj}: triângulos alterados"
            assert len(novo.data.materials) == 1, f"{nome_fbx}/{nome_obj}: slots de material alterados"

            cores = novo.data.color_attributes.active_color
            orig_cores = orig.data.color_attributes.active_color
            assert cores and len(cores.data) == len(orig_cores.data), f"{nome_fbx}/{nome_obj}: atributo de cor alterado"
            assert contar(cores) == contar(orig_cores), f"{nome_fbx}/{nome_obj}: cores de vértice alteradas no FBX"
        elif orig.type == "EMPTY":
            if orig.parent is not None:
                assert novo.parent is not None and _nome_base(novo.parent.name) == orig.parent.name, (
                    f"{nome_fbx}/{nome_obj}: hierarquia pai/filho perdida no FBX"
                )

    for novo in novos:
        dados = novo.data if novo.type == "MESH" else None
        bpy.data.objects.remove(novo, do_unlink=True)
        if dados is not None and dados.users == 0:
            bpy.data.meshes.remove(dados)
    for mat in set(bpy.data.materials) - materiais_anteriores:
        if mat.users == 0:
            bpy.data.materials.remove(mat)

    resumo = ", ".join(f"{o.name}({o.type})" for o in objetos_exportar)
    print(f"FBX CONFERIDO: {nome_fbx}.fbx [{resumo}] — escala, eixos, origem, triângulos e cores", flush=True)


# ==================== Prévias Workbench (navio_medio_*.png) ====================


def apontar(camera, alvo):
    camera.rotation_euler = (Vector(alvo) - camera.location).to_track_quat("-Z", "Y").to_euler()


def _clonar_para_render(obj, nome_copia, pos, rot=(0.0, 0.0, 0.0), esc=1.0):
    copia = obj.copy()
    copia.name = nome_copia
    copia.location = pos
    copia.rotation_euler = rot
    copia.scale = (esc, esc, esc)
    copia.hide_render = False
    bpy.context.collection.objects.link(copia)
    return copia


def _carregar_props_tier1_para_previa(material):
    """Instancia em memória apenas os props compartilhados de modelar_navio.py para compor as prévias."""
    pasta_scripts = str(Path(__file__).resolve().parent)
    if pasta_scripts not in sys.path:
        sys.path.insert(0, pasta_scripts)
    import modelar_navio as nav1

    construtores = (
        nav1.canhao_navio,
        nav1.canhao_navio_quebrado,
        nav1.bandeira_pirata,
        nav1.bandeira_branca,
        nav1.escada_corda,
        nav1.prancha,
        nav1.bau_navio_base,
        nav1.bau_navio_tampa,
        nav1.barril_navio,
        nav1.caixote_navio,
    )
    props = {}
    for fn in construtores:
        obj = fn().objeto(material)
        obj.hide_render = True
        props[obj.name] = obj
    return props, nav1.ENCAIXE_TAMPA_BAU


def renderizar(objetos_dict, material):
    props_t1, encaixe_tampa_bau = _carregar_props_tier1_para_previa(material)
    todos = dict(objetos_dict)
    todos.update(props_t1)

    cena = bpy.context.scene
    cena.render.engine = "BLENDER_WORKBENCH"
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.view_settings.view_transform = "Standard"

    sombra = cena.display.shading
    sombra.light = "STUDIO"
    sombra.studio_light = "paint.sl"
    sombra.studiolight_rotate_z = 0.42
    sombra.color_type = "VERTEX"
    sombra.show_shadows = True
    sombra.show_cavity = True
    sombra.cavity_type = "BOTH"
    sombra.curvature_ridge_factor = 0.7
    sombra.curvature_valley_factor = 0.35
    sombra.show_specular_highlight = False
    sombra.background_type = "WORLD"
    cena.world.color = (0.48, 0.72, 0.85)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_NavioMedio")
    camera = bpy.data.objects.new(dados_cam.name, dados_cam)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados_cam.type = "ORTHO"

    def esconder_todos():
        for obj in todos.values():
            obj.hide_render = True
            obj.location = (0.0, 0.0, 0.0)
            obj.rotation_euler = (0.0, 0.0, 0.0)
            obj.scale = (1.0, 1.0, 1.0)

    def posicionar(nome, pos_bl, rot_bl=(0.0, 0.0, 0.0), esc=1.0):
        obj = todos[nome]
        obj.hide_render = False
        obj.location = pos_bl
        obj.rotation_euler = rot_bl
        obj.scale = (esc, esc, esc)

    def limpar_copias(copias):
        for c in copias:
            bpy.data.objects.remove(c, do_unlink=True)

    def montar_navio_medio(danificado=False, incluir_prancha=False, esconder_velas=False):
        copias = []
        posicionar("NavioMedio_Casco", (0.0, 0.0, 0.0))

        # 2 Mastros
        mp_u = (0.0, Y_CONVES, POS_MASTRO_PRINCIPAL_LOCAL[2])
        mr_u = (0.0, Y_CONVES, POS_MASTRO_PROA_LOCAL[2])
        posicionar("MastroPrincipal", para_blender(mp_u))
        posicionar("MastroProa", para_blender(mr_u))

        # 2 Velas (principal escala 1.0, proa escala 0.78)
        if not esconder_velas:
            nome_vela = "NavioMedio_VelaRasgada" if danificado else "NavioMedio_Vela"
            vp_u = tuple(a + b for a, b in zip(mp_u, ENCAIXE_VELA_PRINCIPAL_NO_MASTRO))
            vr_u = tuple(a + b for a, b in zip(mr_u, ENCAIXE_VELA_PROA_NO_MASTRO))
            posicionar(nome_vela, para_blender(vp_u))
            copias.append(_clonar_para_render(todos[nome_vela], "Render_VelaProa", para_blender(vr_u), esc=ESCALA_VELA_PROA))

        # Bandeira no tope do MastroPrincipal
        band_u = tuple(a + b for a, b in zip(mp_u, ENCAIXE_BANDEIRA_NO_MASTRO))
        posicionar("BandeiraBranca" if danificado else "BandeiraPirata", para_blender(band_u))

        # Leme
        posicionar("NavioMedio_LemeQuebrado" if danificado else "NavioMedio_Leme", para_blender(ENCAIXE_LEME))

        # 3 Canhões (2 estibordo + 1 bombordo)
        nome_canhao = "CanhaoNavioQuebrado" if danificado else "CanhaoNavio"
        for idx, (cx, cy, cz, rot_y) in enumerate(ENCAIXES_CANHOES):
            copias.append(_clonar_para_render(
                todos[nome_canhao], f"Render_{nome_canhao}_{idx}",
                para_blender((cx, cy, cz)), (0.0, 0.0, math.radians(rot_y)),
            ))

        # 2 Piratas Atiradores nos 2 postos de tiro (em pé quando intacto, caídos quando danificado)
        nome_pirata = "PirataAtirador_Caido" if danificado else "PirataAtirador"
        for idx, (px, py, pz, rot_y) in enumerate(POSTOS_TIRO):
            # Se caído, puxa 0.35 m para dentro do convés para deitar confortavelmente atrás da amurada
            dx_in = -0.35 if px > 0 else 0.35
            pos_p = (px + (dx_in if danificado else 0.0), py, pz)
            copias.append(_clonar_para_render(
                todos[nome_pirata], f"Render_Pirata_{idx}",
                para_blender(pos_p), (0.0, 0.0, math.radians(rot_y)),
            ))

        # 2 Escadas de corda (estibordo e bombordo)
        ex, ey, ez, erot = ENCAIXE_ESCADA_ESTIBORDO
        posicionar("EscadaCorda", para_blender((ex, ey, ez)), (0.0, 0.0, math.radians(erot)))
        bx, by, bz, brot = ENCAIXE_ESCADA_BOMBORDO
        copias.append(_clonar_para_render(
            todos["EscadaCorda"], "Render_EscadaBombordo",
            para_blender((bx, by, bz)), (0.0, 0.0, math.radians(brot)),
        ))

        # 4 Pontos de Saque (baú no tombadilho, 2 caixotes e 1 barril no convés)
        for idx, (tipo, sx, sy, sz, srot) in enumerate(PONTOS_SAQUE):
            if tipo == "bau":
                posicionar("BauNavio_Base", para_blender((sx, sy, sz)), (0.0, 0.0, math.radians(srot)))
                pos_tampa = (
                    sx + encaixe_tampa_bau[0],
                    sy + encaixe_tampa_bau[1],
                    sz + encaixe_tampa_bau[2],
                )
                rot_tx = math.radians(-70.0) if danificado else 0.0
                posicionar("BauNavio_Tampa", para_blender(pos_tampa), (rot_tx, 0.0, math.radians(srot)))
            elif tipo == "barril":
                copias.append(_clonar_para_render(
                    todos["BarrilNavio"], f"Render_Barril_{idx}",
                    para_blender((sx, sy, sz)), (0.0, 0.0, math.radians(srot)),
                ))
            else:
                copias.append(_clonar_para_render(
                    todos["CaixoteNavio"], f"Render_Caixote_{idx}",
                    para_blender((sx, sy, sz)), (0.0, 0.0, math.radians(srot)),
                ))

        if incluir_prancha:
            posicionar("Prancha", para_blender((5.55, 2.52, -0.60)), (0.0, 0.0, math.radians(90.0)))

        return copias

    # 1) navio_medio_montado_3q.png — Vista 3/4 proa-estibordo completo com 2 mastros, canhões e atiradores
    esconder_todos()
    copias = montar_navio_medio(danificado=False, incluir_prancha=False)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1200
    camera.location = (22.0, -18.5, 12.2)
    apontar(camera, (0.0, -0.4, 5.2))
    dados_cam.ortho_scale = 21.5
    cena.render.filepath = str(PREVIAS / "navio_medio_montado_3q.png")
    print("Renderizando navio_medio_montado_3q.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 2) navio_medio_conves_topo.png — Vista 3/4 alta (velas ocultas) mostrando convés, tombadilho, 3 canhões, 2 postos, escadas e saque
    esconder_todos()
    copias = montar_navio_medio(danificado=False, incluir_prancha=True, esconder_velas=True)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1150
    camera.location = (14.0, -12.0, 26.0)
    apontar(camera, (0.8, 0.4, 2.2))
    dados_cam.ortho_scale = 20.5
    cena.render.filepath = str(PREVIAS / "navio_medio_conves_topo.png")
    print("Renderizando navio_medio_conves_topo.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 3) navio_medio_danificado.png — Vista 3/4 popa-bombordo: velas rasgadas, bandeira branca, leme quebrado, atiradores caídos, popa 3 lanternas
    esconder_todos()
    copias = montar_navio_medio(danificado=True, incluir_prancha=True)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1200
    camera.location = (-21.0, 19.5, 12.0)
    apontar(camera, (0.0, 0.6, 5.0))
    dados_cam.ortho_scale = 22.0
    cena.render.filepath = str(PREVIAS / "navio_medio_danificado.png")
    print("Renderizando navio_medio_danificado.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 4) navio_medio_piratas.png — Catálogo próximo: PirataAtirador (3/4 frente, perfil lateral com brilho+fumaça, costas), PirataAtirador_Caido, MosqueteFumaca e BrilhoCano
    esconder_todos()
    copias = []
    # 3/4 frente (esquerda)
    posicionar("PirataAtirador", (-2.10, 0.0, 0.0), (0.0, 0.0, math.radians(-28.0)))
    # Perfil lateral direito (+Z apontando para a direita +X na câmera!) com BrilhoCano + MosqueteFumaca na ponta do cano
    copias.append(_clonar_para_render(todos["PirataAtirador"], "Pirata_Perfil", (-0.65, 0.0, 0.0), (0.0, 0.0, math.radians(90.0))))
    # No perfil girado +90° em Z do Blender, Unity (+X, +Y, +Z) -> Blender (x, -z, y) girado +90° Z = (z, x, y)
    cx_p, cy_p, cz_p = POS_CANO_MOSQUETE
    pos_bocal_perfil = (-0.65 + cz_p, cx_p, cy_p)
    posicionar("BrilhoCano", pos_bocal_perfil, (0.0, 0.0, math.radians(90.0)), 0.22)
    posicionar("MosqueteFumaca", (pos_bocal_perfil[0] + 0.24, pos_bocal_perfil[1], pos_bocal_perfil[2] + 0.04), (0.0, 0.0, 0.0), 0.85)
    # Costas (meio-direita)
    copias.append(_clonar_para_render(todos["PirataAtirador"], "Pirata_Costas", (1.20, 0.0, 0.0), (0.0, 0.0, math.radians(152.0))))
    # Caído (direita)
    posicionar("PirataAtirador_Caido", (2.65, 0.15, 0.0), (0.0, 0.0, math.radians(-35.0)))
    # Efeitos isolados em destaque embaixo à direita
    copias.append(_clonar_para_render(todos["MosqueteFumaca"], "Fumaca_Destaque", (1.85, -0.75, 0.35), (0.0, 0.0, 0.4), 1.35))
    copias.append(_clonar_para_render(todos["BrilhoCano"], "Brilho_Destaque", (2.55, -0.75, 0.35), (0.0, 0.0, 0.0), 0.38))

    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1080
    camera.location = (0.35, -12.0, 3.2)
    apontar(camera, (0.35, 0.0, 0.90))
    dados_cam.ortho_scale = 6.2
    cena.render.filepath = str(PREVIAS / "navio_medio_piratas.png")
    print("Renderizando navio_medio_piratas.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 5) navio_medio_pecas.png — Catálogo próximo: Lemes (inteiro/quebrado), Velas (inteira/rasgada) e os 2 Mastros
    esconder_todos()
    posicionar("NavioMedio_Leme", (-5.8, 0.0, 1.30), (0.0, 0.0, math.radians(78.0)), 0.85)
    posicionar("NavioMedio_LemeQuebrado", (-4.0, 0.0, 1.30), (0.0, 0.0, math.radians(78.0)), 0.85)
    posicionar("NavioMedio_Vela", (-0.8, 0.0, 4.90), (0.0, 0.0, math.radians(-18.0)), 0.65)
    posicionar("NavioMedio_VelaRasgada", (3.6, 0.0, 4.90), (0.0, 0.0, math.radians(-18.0)), 0.65)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1080
    camera.location = (-0.8, -18.0, 5.2)
    apontar(camera, (-0.8, 0.0, 2.75))
    dados_cam.ortho_scale = 12.8
    cena.render.filepath = str(PREVIAS / "navio_medio_pecas.png")
    print("Renderizando navio_medio_pecas.png", flush=True)
    bpy.ops.render.render(write_still=True)

    # Remove props temporários do tier 1
    for obj in props_t1.values():
        dados = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if dados.users == 0:
            bpy.data.meshes.remove(dados)


# ==================== Execução principal ====================


def criar_material():
    mat = bpy.data.materials.new(NOME_MATERIAL)
    mat.diffuse_color = (1.0, 1.0, 1.0, 1.0)
    mat.use_nodes = True
    nos = mat.node_tree.nodes
    atrib = nos.new("ShaderNodeVertexColor")
    atrib.layer_name = "Cor"
    bsdf = nos.get("Principled BSDF")
    mat.node_tree.links.new(atrib.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.86
    bsdf.inputs["Specular IOR Level"].default_value = 0.18
    return mat


def executar():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)

    cena = bpy.context.scene
    cena.unit_settings.system = "METRIC"
    cena.unit_settings.scale_length = 1.0

    material = criar_material()

    obj_casco = navio_medio_casco().objeto(material)
    obj_mastro_principal = navio_medio_mastro_principal().objeto(material, POS_MASTRO_PRINCIPAL_LOCAL)
    obj_mastro_proa = navio_medio_mastro_proa().objeto(material, POS_MASTRO_PROA_LOCAL)
    obj_vela = navio_medio_vela().objeto(material)
    obj_vela_rasgada = navio_medio_vela_rasgada().objeto(material)
    obj_leme = navio_medio_leme().objeto(material)
    obj_leme_quebrado = navio_medio_leme_quebrado().objeto(material)
    obj_pirata = pirata_atirador().objeto(material)
    obj_pirata_caido = pirata_atirador_caido().objeto(material)
    obj_fumaca = mosquete_fumaca().objeto(material)
    obj_brilho = brilho_cano().objeto(material)

    # Ponto vazio "Cano" exatamente no bocal do mosquete como filho de PirataAtirador
    empty_cano = bpy.data.objects.new("Cano", None)
    empty_cano.empty_display_type = "PLAIN_AXES"
    empty_cano.empty_display_size = 0.12
    empty_cano.parent = obj_pirata
    empty_cano.location = para_blender(POS_CANO_MOSQUETE)
    empty_cano.rotation_euler = (0.0, 0.0, 0.0)
    empty_cano.scale = (1.0, 1.0, 1.0)
    bpy.context.collection.objects.link(empty_cano)

    bpy.context.view_layer.update()

    objetos_malha = (
        obj_casco,
        obj_mastro_principal,
        obj_mastro_proa,
        obj_vela,
        obj_vela_rasgada,
        obj_leme,
        obj_leme_quebrado,
        obj_pirata,
        obj_pirata_caido,
        obj_fumaca,
        obj_brilho,
    )
    contagens = {}
    for obj in objetos_malha:
        contagens[obj.name] = validar(obj)

    tri_mastros = contagens["MastroPrincipal"] + contagens["MastroProa"]
    assert tri_mastros <= 2400, f"NavioMedio_Mastro (2 mastros) ultrapassou 2400 tri ({tri_mastros})"
    print(f"VALIDADO NavioMedio_Mastro (MastroPrincipal + MastroProa): {tri_mastros} tri (<= 2400)", flush=True)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)

    # Exportação e conferência dos 10 FBX
    exportar_conferir_grupo("NavioMedio_Casco", [obj_casco])
    exportar_conferir_grupo("NavioMedio_Mastro", [obj_mastro_principal, obj_mastro_proa])
    exportar_conferir_grupo("NavioMedio_Vela", [obj_vela])
    exportar_conferir_grupo("NavioMedio_VelaRasgada", [obj_vela_rasgada])
    exportar_conferir_grupo("NavioMedio_Leme", [obj_leme])
    exportar_conferir_grupo("NavioMedio_LemeQuebrado", [obj_leme_quebrado])
    exportar_conferir_grupo("PirataAtirador", [obj_pirata, empty_cano], incluir_empties=True)
    exportar_conferir_grupo("PirataAtirador_Caido", [obj_pirata_caido])
    exportar_conferir_grupo("MosqueteFumaca", [obj_fumaca])
    exportar_conferir_grupo("BrilhoCano", [obj_brilho])

    # Restaura o Empty "Cano" escondido fora das prévias e renderiza as 5 imagens
    objetos_dict = {obj.name: obj for obj in objetos_malha}
    renderizar(objetos_dict, material)
    print(
        f"Concluído: 10 FBX conferidos em {MODELOS.relative_to(RAIZ)} e 5 prévias navio_medio_*.png.",
        flush=True,
    )


if __name__ == "__main__":
    executar()
