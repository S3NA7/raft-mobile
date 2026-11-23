"""Fase E5 (Ilha Savana): 20 modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_savana.py

Convenções:
- Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
- 1 unidade = 1 metro; pivô na base (y = 0) para objetos de chão;
  pivô no centro para pedras-símbolo e fruta seca;
  pivô na dobradiça para Bau_Tampa (montar em localPosition = (0, 0.42, -0.28) do Bau_Base);
  cabo na origem (0, 0, 0) seguindo +Y para Pa e Tocha (compatível com Mao.fbx).
- Material único "CorDeVertice" usando atributo de cor "Cor" (LINEAR).
- Só grava os 20 FBX em Jogo/Assets/_Projeto/Modelos/Savana e prévias em Arte/Fontes/Previas.
"""

from collections import Counter
import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Savana"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 260511
NOME_MATERIAL = "CorDeVertice"

PALETA = {
    # Terra dourada / ocre
    "terra_clara": "E2B771",
    "terra_media": "C9954E",
    "terra_escura": "95652F",
    # Capim palha seco
    "capim_base": "9F7837",
    "capim_meio": "CFA858",
    "capim_ponta": "E8CA7B",
    # Rochas terracota / arenito desértico
    "rocha_luz": "D17F58",
    "rocha_base": "B46241",
    "rocha_media": "954D34",
    "rocha_sombra": "6D3828",
    # Pedra de totem e pintura rupestre
    "totem_luz": "C2AA8C",
    "totem_base": "9E8468",
    "totem_sombra": "6A5542",
    "totem_encaixe": "463629",
    "totem_entalhe": "B15B3B",
    "pintura_ocre": "9E3F28",
    # Madeira cinza seca (baobá e árvores secas)
    "baoba_luz": "A69582",
    "baoba_base": "877666",
    "baoba_sombra": "5B4D41",
    "seca_luz": "9E907F",
    "seca_base": "7D6F61",
    "seca_sombra": "52473E",
    # Verde oliva apagado (copas e poucas folhas)
    "oliva_luz": "8F9856",
    "oliva_base": "6E7942",
    "oliva_sombra": "4A532D",
    # Pedras-símbolo e símbolos (Sol, Lua, Onda)
    "pedra_simb_luz": "B9A78F",
    "pedra_simb": "9E8B74",
    "pedra_simb_esc": "6F5F4D",
    "simb_sol": "E6A135",
    "simb_sol_luz": "F5CB64",
    "simb_lua": "DDE6EE",
    "simb_lua_esc": "A6B9C9",
    "simb_onda": "3B99AE",
    "simb_onda_luz": "64BCCC",
    # Baú, pá e tocha
    "madeira_bau_clara": "C48C56",
    "madeira_bau": "A46D3D",
    "madeira_bau_esc": "6E4524",
    "ferro_luz": "8996A2",
    "ferro_base": "5B636D",
    "ferro_esc": "383E45",
    "ouro_fecho": "DBA946",
    "ouro_esc": "A97A28",
    "cabo_luz": "D19E67",
    "cabo_madeira": "B98550",
    "cabo_escuro": "7F542F",
    "corda_luz": "EAD2A2",
    "corda": "D8BA84",
    "corda_esc": "A98B5B",
    "pano_luz": "D6C3A0",
    "pano_base": "C0AA85",
    "pano_esc": "877052",
    "pano_topo": "543F32",
    # Fruta seca
    "fruta_luz": "D48F50",
    "fruta_base": "B06B3B",
    "fruta_sombra": "734222",
    "fruta_talo": "5E523E",
}

# Limites (mínimo, máximo) de triângulos por modelo.
LIMITES = {
    "Baoba_A": (600, 1500),
    "Baoba_B": (600, 1500),
    "ArvoreSeca_A": (300, 800),
    "ArvoreSeca_B": (300, 800),
    "CapimSeco_A": (40, 120),
    "CapimSeco_B": (40, 120),
    "Rocha_A": (80, 300),
    "Rocha_B": (80, 300),
    "Rocha_C": (80, 300),
    "Totem": (180, 600),
    "PedraSimbolo_Sol": (60, 200),
    "PedraSimbolo_Lua": (60, 200),
    "PedraSimbolo_Onda": (60, 200),
    "PinturaRupestre": (120, 300),
    "MonteDeTerra": (100, 300),
    "Bau_Base": (120, 350),
    "Bau_Tampa": (100, 300),
    "Pa": (140, 400),
    "Tocha": (120, 300),
    "FrutaSeca": (50, 150),
}

OBJETOS_CHAO = {
    "Baoba_A", "Baoba_B", "ArvoreSeca_A", "ArvoreSeca_B",
    "CapimSeco_A", "CapimSeco_B", "Rocha_A", "Rocha_B", "Rocha_C",
    "Totem", "PinturaRupestre", "MonteDeTerra", "Bau_Base",
}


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
    """Variação determinística suave por posição do vértice."""
    h = math.sin(p[0] * 12.9898 + p[1] * 78.233 + p[2] * 37.719) * 43758.5453
    frac = h - math.floor(h)
    return (frac - 0.5) * 2.0 * amp


def cor_gradiente(p, nome_base, nome_luz, nome_sombra,
                  y_ao_max=0.65, y_luz_ref=2.0,
                  forca_ao=0.58, forca_luz=0.45, variacao=0.05, y_base=0.0):
    """Calcula cor linear com AO falso na base, leve luz no topo e ruído por vértice."""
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


class MalhaSavana:
    """Acumula sub-peças fechadas (manifold) com cor por vértice/canto em espaço linear."""

    def __init__(self, nome, suavizar=True, angulo_vivo=40.0):
        self.nome = nome
        self.suavizar = suavizar
        self.angulo_vivo = angulo_vivo
        self.vertices = []
        self.faces = []
        self.cores_faces = []  # lista de tuplas de RGBA, uma por vértice de cada face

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
        """Translada a malha em Y para apoiar exatamente em y = 0 sem colapsar faces."""
        min_y = min(v[1] for v in self.vertices)
        if abs(min_y) > 1e-6:
            self.vertices = [(x, y - min_y, z) for x, y, z in self.vertices]

    def objeto(self, material):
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
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        triangulos = obj.modifiers.new("Triangulacao final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulos.name)
        dados.update()
        return obj


# ==================== Primitivas fechadas (manifold) ====================


def curva_catmull(pontos, raios, quantidade):
    """Interpola suavemente pontos e raios ao longo de uma spline Catmull-Rom."""
    resultado, grossuras = [], []
    for i in range(quantidade):
        param = i / (quantidade - 1) * (len(pontos) - 1)
        idx = min(int(param), len(pontos) - 2)
        t = param - idx
        p0, p1, p2, p3 = [
            Vector(pontos[max(0, min(j, len(pontos) - 1))])
            for j in (idx - 1, idx, idx + 1, idx + 2)
        ]
        p = 0.5 * (
            (2.0 * p1)
            + (-p0 + p2) * t
            + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t * t
            + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t * t * t
        )
        resultado.append(tuple(p))
        grossuras.append(raios[idx] * (1.0 - t) + raios[idx + 1] * t)
    return resultado, grossuras


def adicionar_tubo(m, centros, raios, cor_fn, lados=8, eixo=None,
                   fechar_polos=True, ondulacao_fn=None, offset_ang=0.0):
    """Tubo fechado (manifold) com transporte paralelo de seção e cor por vértice."""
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
        polo_ini = tuple(vecs[0] - t0 * max(0.004, min(0.025, r0 * 0.28)))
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
        polo_fim = tuple(vecs[-1] + t1 * max(0.004, min(0.025, r1 * 0.28)))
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
    """Esfera / massa orgânica ou facetada fechada com deformação opcional."""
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
    """Bloco fechado de 12 triângulos com cor fixa ou por vértice."""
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


def adicionar_prisma_z(m, contorno_xy, z0, z1, cor_frente, cor_lado=None):
    """Extruda um polígono 2D convexo em Z=[z0, z1] (contorno anti-horário)."""
    k = len(contorno_xy)
    assert k >= 3
    vertices = [(x, y, z0) for x, y in contorno_xy] + [(x, y, z1) for x, y in contorno_xy]
    c_lado = cor_lado if cor_lado is not None else cor_frente
    faces = [tuple(reversed(range(k)))]
    cores = [c_lado]
    for j in range(k):
        nxt = (j + 1) % k
        faces.append((j, nxt, k + nxt, k + j))
        cores.append(c_lado)
    faces.append(tuple(k + j for j in range(k)))
    cores.append(cor_frente)
    m.juntar_cor_face(vertices, faces, cores)


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_fn, escala_topo=1.0):
    """Extruda um polígono convexo no plano XZ de y0 até y1."""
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
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices])


def adicionar_faixa_curva_z(m, pontos_xy, meias_larguras, z0, z1, cor_frente, cor_lado=None):
    """Faixa curva fechada em quads convexos extrudada em Z=[z0, z1] (seguro p/ Lua e Onda)."""
    n = len(pontos_xy)
    assert n >= 2
    c_lado = cor_lado if cor_lado is not None else cor_frente
    vertices = []
    for i, ((px, py), w) in enumerate(zip(pontos_xy, meias_larguras)):
        p_ant = pontos_xy[max(0, i - 1)]
        p_pos = pontos_xy[min(n - 1, i + 1)]
        tx, ty = p_pos[0] - p_ant[0], p_pos[1] - p_ant[1]
        comp = math.hypot(tx, ty)
        tx, ty = tx / comp, ty / comp
        nx, ny = -ty, tx
        ex, ey = px + nx * w, py + ny * w
        dx, dy = px - nx * w, py - ny * w
        # 4 vértices por estação: 0=esq_tras, 1=dir_tras, 2=dir_frente, 3=esq_frente
        vertices.extend([
            (ex, ey, z0),
            (dx, dy, z0),
            (dx, dy, z1),
            (ex, ey, z1),
        ])
    faces = [(0, 3, 2, 1)]
    cores = [c_lado]
    for i in range(n - 1):
        a0 = i * 4
        a1 = (i + 1) * 4
        # Trás (0-1), Direita (1-2), Frente (2-3), Esquerda (3-0)
        for j, cor_quad in ((0, c_lado), (1, c_lado), (2, cor_frente), (3, c_lado)):
            k = (j + 1) % 4
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
            cores.append(cor_quad)
    u = (n - 1) * 4
    faces.append((u + 0, u + 1, u + 2, u + 3))
    cores.append(c_lado)
    m.juntar_cor_face(vertices, faces, cores)


def adicionar_lamina_capim(m, base, meio, ponta, largura, espessura, cor_fn):
    """Lâmina fechada (manifold) de 10 triângulos, visível de ambos os lados."""
    p0, p1, p2 = Vector(base), Vector(meio), Vector(ponta)
    dir_rad = Vector((p2.x - p0.x, 0.0, p2.z - p0.z))
    if dir_rad.length < 1e-4:
        dir_rad = Vector((1.0, 0.0, 0.0))
    dir_rad.normalize()
    lat = Vector((-dir_rad.z, 0.0, dir_rad.x))  # perpendicular horizontal

    w0 = largura * 0.50
    e0 = espessura
    w1 = largura * 0.38
    e1 = espessura * 0.72

    vertices = [
        # Anel base (triângulo fino em y = base.y)
        tuple(p0 - lat * w0),
        tuple(p0 + lat * w0),
        tuple(p0 + dir_rad * e0),
        # Anel meio
        tuple(p1 - lat * w1),
        tuple(p1 + lat * w1),
        tuple(p1 + dir_rad * e1),
        # Ponta única
        tuple(p2),
    ]
    faces = [
        (0, 2, 1),
        (0, 1, 4, 3),
        (1, 2, 5, 4),
        (2, 0, 3, 5),
        (3, 4, 6),
        (4, 5, 6),
        (5, 3, 6),
    ]
    cores = [cor_fn(p) for p in vertices]
    m.juntar_cores_vertice(vertices, faces, cores)


# ==================== 1-2. Baobás (Baoba_A, Baoba_B) ====================


def _construir_baoba(nome, semente_offset, altura, raio_base, inclinacao_xy,
                     n_raizes, galhos_def, subgalhos_def, copas_def):
    rng = random.Random(SEMENTE + semente_offset)
    m = MalhaSavana(nome, suavizar=True, angulo_vivo=42.0)

    def cor_tronco(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "baoba_base", "baoba_luz", "baoba_sombra",
            y_ao_max=1.35, y_luz_ref=altura * 0.85,
            forca_ao=0.62, forca_luz=0.42, variacao=0.055,
        )

    def cor_copa(p):
        # Parte de baixo de cada almofada da copa recebe sombra oliva mais escura.
        y_rel = max(0.0, min(1.0, (p[1] - (altura - 1.9)) / 1.9))
        base_rgb = misturar_rgb("oliva_sombra", "oliva_base", min(1.0, y_rel * 1.4))
        topo_rgb = RGB["oliva_luz"]
        t_luz = max(0.0, (y_rel - 0.35) / 0.65) * 0.58
        r = base_rgb[0] * (1.0 - t_luz) + topo_rgb[0] * t_luz
        g = base_rgb[1] * (1.0 - t_luz) + topo_rgb[1] * t_luz
        b = base_rgb[2] * (1.0 - t_luz) + topo_rgb[2] * t_luz
        delta = ruido_vertice(p, 0.065)
        return quantizar_cor((r * (1.0 + delta), g * (1.0 + delta), b * (1.0 + delta)))

    # Tronco grosso de garrafa (8 anéis × 12 lados = 192 tri)
    perfis_tronco = (
        (0.00, 1.02),
        (0.10, 0.94),
        (0.28, 0.92),
        (0.48, 0.86),
        (0.68, 0.74),
        (0.84, 0.64),
        (0.94, 0.68),
        (1.00, 0.56),
    )
    h_tronco = altura * 0.68
    centros = []
    raios = []
    for frac, mult in perfis_tronco:
        dx = inclinacao_xy[0] * (frac ** 1.3) + 0.08 * math.sin(frac * math.pi * 1.5)
        dz = inclinacao_xy[1] * (frac ** 1.3) + 0.06 * math.cos(frac * math.pi)
        centros.append((dx, frac * h_tronco + 0.05, dz))
        raios.append(raio_base * mult)

    fase_sulco = rng.uniform(0.0, math.tau)

    def ondulacao_baoba(t_curva, ang):
        # Contrafortes marcantes na base e casca levemente sulcada no bojo.
        peso_base = max(0.0, 1.0 - t_curva * 2.2)
        sulco_base = 0.14 * peso_base * math.cos(5.0 * ang + fase_sulco)
        casca = 0.045 * math.sin(3.0 * ang - t_curva * 2.5 + fase_sulco)
        return 1.0 + sulco_base + casca

    adicionar_tubo(m, centros, raios, cor_tronco, lados=12, ondulacao_fn=ondulacao_baoba)

    # Raízes salientes assentando o tronco no chão (4 anéis × 6 lados = 48 tri cada)
    for idx in range(n_raizes):
        ang = fase_sulco + idx * math.tau / n_raizes + rng.uniform(-0.22, 0.22)
        ca, sa = math.cos(ang), math.sin(ang)
        pts_raiz = [
            (ca * raio_base * 0.52, 0.78, sa * raio_base * 0.52),
            (ca * raio_base * 0.95, 0.42, sa * raio_base * 0.95),
            (ca * raio_base * 1.24, 0.16, sa * raio_base * 1.24),
            (ca * raio_base * 1.42, 0.06, sa * raio_base * 1.42),
        ]
        raios_raiz = [0.27, 0.22, 0.15, 0.07]
        adicionar_tubo(m, pts_raiz, raios_raiz, cor_tronco, lados=6)

    # Galhos principais curtos e grossos saindo do ombro do tronco
    topo_x, topo_y, topo_z = centros[-2]
    for g_pts, g_raios in galhos_def:
        pts_abs = [(topo_x + x, topo_y + y, topo_z + z) for x, y, z in g_pts]
        pts_suaves, rs_suaves = curva_catmull(pts_abs, g_raios, len(g_pts))
        adicionar_tubo(m, pts_suaves, rs_suaves, cor_tronco, lados=6)

    # Sub-galhos curtos nas extremidades
    for sg_pts, sg_raios in subgalhos_def:
        pts_abs = [(topo_x + x, topo_y + y, topo_z + z) for x, y, z in sg_pts]
        adicionar_tubo(m, pts_abs, sg_raios, cor_tronco, lados=5)

    # Copa pequena e achatada em nuvens/almofadas low-poly
    for cx, cy, cz, ex, ey, ez, lados_c, faixas_c in copas_def:
        fase = rng.uniform(0.0, math.tau)

        def deform_copa(lx, ly, lz, f=fase):
            # Achata levemente embaixo e ondula o contorno para parecer folhagem em tufos.
            if ly < 0.0:
                ly *= 0.62
            onda = 1.0 + 0.13 * math.sin(3.0 * math.atan2(lz, lx) + f) + 0.07 * math.cos(5.0 * ly + f)
            return lx * onda, ly, lz * onda

        adicionar_esfera(
            m, (topo_x + cx, topo_y + cy, topo_z + cz), (ex, ey, ez),
            cor_copa, lados=lados_c, faixas=faixas_c, deform_fn=deform_copa,
        )

    m.assentar_base()
    return m


def baoba_a():
    galhos = [
        # 5 galhos curtos e grossos (5 pontos -> 60 tri cada = 300 tri)
        ([(0.25, -0.15, 0.18), (0.85, 0.42, 0.55), (1.35, 1.05, 0.78), (1.72, 1.52, 0.92), (1.92, 1.75, 0.98)],
         [0.34, 0.27, 0.21, 0.15, 0.09]),
        ([(-0.22, -0.10, 0.22), (-0.82, 0.50, 0.65), (-1.40, 1.15, 0.85), (-1.78, 1.62, 0.95), (-1.95, 1.85, 0.98)],
         [0.33, 0.26, 0.20, 0.14, 0.09]),
        ([(0.12, -0.12, -0.25), (0.62, 0.48, -0.82), (1.05, 1.12, -1.28), (1.32, 1.60, -1.55), (1.46, 1.82, -1.68)],
         [0.32, 0.25, 0.19, 0.14, 0.09]),
        ([(-0.24, -0.14, -0.16), (-0.88, 0.38, -0.68), (-1.45, 0.98, -1.02), (-1.82, 1.44, -1.18), (-2.00, 1.68, -1.25)],
         [0.31, 0.24, 0.19, 0.14, 0.08]),
        ([(0.02, 0.05, 0.02), (0.14, 0.72, -0.10), (0.24, 1.38, -0.14), (0.18, 1.88, -0.05), (0.10, 2.15, 0.02)],
         [0.32, 0.26, 0.21, 0.15, 0.10]),
    ]
    subgalhos = [
        # 4 sub-galhos curtos (3 pontos -> 30 tri cada = 120 tri)
        ([(1.15, 0.82, 0.68), (1.58, 1.25, 0.22), (1.85, 1.58, -0.08)], [0.16, 0.11, 0.07]),
        ([(-1.12, 0.88, 0.72), (-1.62, 1.34, 0.25), (-1.92, 1.65, -0.05)], [0.16, 0.11, 0.07]),
        ([(0.82, 0.85, -1.05), (0.45, 1.35, -1.52), (0.18, 1.72, -1.78)], [0.15, 0.11, 0.07]),
        ([(-1.18, 0.75, -0.85), (-0.75, 1.28, -1.35), (-0.42, 1.62, -1.62)], [0.15, 0.10, 0.06]),
    ]
    copas = [
        # 6 almofadas achatadas (8x4 = 48 tri) + 2 menores (6x3 = 24 tri) = 336 tri
        (0.08, 2.38, 0.02, 1.75, 0.56, 1.65, 8, 4),
        (1.88, 1.92, 0.92, 1.38, 0.44, 1.28, 8, 4),
        (-1.90, 2.00, 0.90, 1.35, 0.45, 1.25, 8, 4),
        (1.42, 1.98, -1.58, 1.32, 0.43, 1.26, 8, 4),
        (-1.92, 1.84, -1.18, 1.36, 0.42, 1.22, 8, 4),
        (0.00, 1.90, -1.65, 1.15, 0.38, 1.05, 8, 4),
        (1.78, 1.74, -0.10, 0.96, 0.34, 0.92, 6, 3),
        (-1.82, 1.80, -0.06, 0.94, 0.34, 0.90, 6, 3),
    ]
    return _construir_baoba("Baoba_A", 1, 7.6, 1.32, (0.14, -0.08), 3, galhos, subgalhos, copas)


def baoba_b():
    galhos = [
        # 6 galhos curtos mais espalhados (4 pontos -> 48 tri cada = 288 tri)
        ([(0.26, -0.10, 0.14), (1.02, 0.46, 0.48), (1.68, 0.98, 0.72), (2.10, 1.34, 0.84)],
         [0.34, 0.25, 0.18, 0.10]),
        ([(-0.24, -0.08, 0.20), (-0.98, 0.52, 0.68), (-1.62, 1.08, 1.00), (-2.02, 1.42, 1.16)],
         [0.33, 0.24, 0.17, 0.10]),
        ([(0.16, -0.12, -0.24), (0.85, 0.42, -0.88), (1.42, 0.96, -1.36), (1.76, 1.32, -1.62)],
         [0.32, 0.24, 0.17, 0.09]),
        ([(-0.22, -0.14, -0.18), (-0.94, 0.36, -0.78), (-1.56, 0.90, -1.16), (-1.92, 1.26, -1.38)],
         [0.31, 0.23, 0.16, 0.09]),
        ([(0.00, 0.02, 0.26), (0.08, 0.68, 1.02), (0.12, 1.24, 1.52), (0.10, 1.56, 1.76)],
         [0.29, 0.22, 0.15, 0.09]),
        ([(-0.04, 0.04, -0.04), (-0.16, 0.72, -0.16), (-0.20, 1.36, -0.22), (-0.12, 1.76, -0.16)],
         [0.31, 0.24, 0.18, 0.10]),
    ]
    subgalhos = [
        # 3 sub-galhos (3 pontos -> 30 tri cada = 90 tri)
        ([(1.15, 0.62, 0.52), (1.58, 1.06, -0.15), (1.88, 1.38, -0.48)], [0.16, 0.11, 0.07]),
        ([(-1.12, 0.68, 0.75), (-1.58, 1.16, 0.08), (-1.85, 1.44, -0.26)], [0.15, 0.10, 0.07]),
        ([(0.88, 0.65, -0.92), (0.35, 1.18, -1.48), (0.02, 1.48, -1.75)], [0.15, 0.10, 0.06]),
    ]
    copas = [
        # 7 almofadas achatadas (8x4 = 48 tri cada = 336 tri)
        (-0.10, 1.98, -0.12, 1.85, 0.52, 1.72, 8, 4),
        (2.05, 1.54, 0.78, 1.42, 0.42, 1.30, 8, 4),
        (-1.98, 1.62, 1.12, 1.38, 0.43, 1.28, 8, 4),
        (1.72, 1.52, -1.55, 1.32, 0.40, 1.25, 8, 4),
        (-1.88, 1.46, -1.32, 1.35, 0.40, 1.24, 8, 4),
        (0.10, 1.72, 1.72, 1.22, 0.38, 1.14, 8, 4),
        (0.05, 1.64, -1.68, 1.16, 0.36, 1.08, 8, 4),
    ]
    return _construir_baoba("Baoba_B", 2, 6.8, 1.42, (-0.22, 0.14), 4, galhos, subgalhos, copas)


# ==================== 3-4. Árvores Secas (ArvoreSeca_A, ArvoreSeca_B) ====================


def _cor_madeira_seca(altura_ref):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "seca_base", "seca_luz", "seca_sombra",
            y_ao_max=0.95, y_luz_ref=altura_ref,
            forca_ao=0.65, forca_luz=0.45, variacao=0.06,
        )
    return fn


def arvore_seca_a():
    """Árvore seca retorcida sem folhas (~4.5 m), madeira cinza seca."""
    m = MalhaSavana("ArvoreSeca_A", suavizar=True, angulo_vivo=38.0)
    cor = _cor_madeira_seca(4.4)

    # Tronco tortuoso (7 anéis × 8 lados = 112 tri)
    tronco_pts = [
        (0.00, 0.04, 0.00),
        (0.08, 0.62, -0.06),
        (0.22, 1.24, -0.10),
        (0.14, 1.88, 0.04),
        (-0.04, 2.48, 0.14),
        (0.06, 3.04, 0.08),
        (0.16, 3.52, -0.04),
    ]
    tronco_r = [0.30, 0.25, 0.22, 0.19, 0.16, 0.12, 0.06]
    adicionar_tubo(m, tronco_pts, tronco_r, cor, lados=8)

    # 3 raízes retorcidas na base (3 × 30 = 90 tri)
    raizes = [
        [(0.12, 0.42, 0.06), (0.44, 0.18, 0.26), (0.72, 0.04, 0.40)],
        [(-0.14, 0.40, 0.10), (-0.46, 0.16, 0.28), (-0.70, 0.04, 0.36)],
        [(0.02, 0.44, -0.14), (0.08, 0.18, -0.48), (0.14, 0.04, -0.76)],
    ]
    for pts in raizes:
        adicionar_tubo(m, pts, [0.14, 0.09, 0.04], cor, lados=5)

    # 4 galhos principais retorcidos (4 × 60 = 240 tri)
    galhos = [
        ([(0.16, 1.75, 0.02), (0.68, 2.15, 0.32), (1.12, 2.68, 0.48), (1.42, 3.28, 0.36), (1.62, 3.74, 0.44)],
         [0.14, 0.11, 0.085, 0.06, 0.025]),
        ([(-0.02, 2.35, 0.12), (-0.62, 2.72, 0.40), (-1.18, 3.16, 0.56), (-1.52, 3.68, 0.42), (-1.70, 4.08, 0.52)],
         [0.13, 0.10, 0.08, 0.055, 0.024]),
        ([(0.04, 2.75, 0.06), (0.48, 3.18, -0.46), (0.86, 3.66, -0.88), (1.08, 4.12, -1.10), (1.22, 4.46, -1.24)],
         [0.12, 0.095, 0.07, 0.05, 0.022]),
        ([(-0.04, 2.22, 0.06), (-0.54, 2.55, -0.45), (-0.98, 2.98, -0.82), (-1.28, 3.45, -1.04), (-1.45, 3.82, -1.16)],
         [0.12, 0.09, 0.07, 0.05, 0.022]),
    ]
    for pts, rs in galhos:
        adicionar_tubo(m, pts, rs, cor, lados=6)

    # 5 bifurcações finas e pontudas (5 × 40 = 200 tri)
    pontas = [
        ([(0.95, 2.48, 0.42), (1.25, 2.82, 0.88), (1.42, 3.18, 1.12), (1.48, 3.45, 1.24)], [0.065, 0.05, 0.032, 0.015]),
        ([(-0.92, 2.95, 0.48), (-1.05, 3.44, 0.92), (-1.02, 3.86, 1.16), (-0.95, 4.18, 1.26)], [0.062, 0.048, 0.03, 0.015]),
        ([(0.68, 3.42, -0.68), (0.32, 3.84, -0.96), (0.04, 4.22, -1.08), (-0.12, 4.50, -1.12)], [0.06, 0.045, 0.03, 0.014]),
        ([(-0.82, 2.82, -0.68), (-1.28, 3.12, -0.52), (-1.64, 3.44, -0.44), (-1.85, 3.70, -0.38)], [0.06, 0.044, 0.028, 0.014]),
        ([(0.12, 3.24, 0.02), (-0.12, 3.74, 0.16), (-0.28, 4.16, 0.24), (-0.34, 4.48, 0.30)], [0.075, 0.055, 0.034, 0.016]),
    ]
    for pts, rs in pontas:
        adicionar_tubo(m, pts, rs, cor, lados=5)

    m.assentar_base()
    return m


def arvore_seca_b():
    """Árvore seca inclinada (~3.7 m) com galhos abertos e poucas folhas oliva apagadas."""
    m = MalhaSavana("ArvoreSeca_B", suavizar=True, angulo_vivo=38.0)
    cor = _cor_madeira_seca(3.8)

    def cor_folha_seca(p):
        return cor_gradiente(
            p, "oliva_base", "oliva_luz", "oliva_sombra",
            y_ao_max=0.30, y_luz_ref=0.80,
            forca_ao=0.55, forca_luz=0.45, variacao=0.07, y_base=3.15,
        )

    # Tronco inclinado (6 anéis × 8 lados = 96 tri)
    tronco_pts = [
        (0.00, 0.04, 0.00),
        (-0.14, 0.56, 0.08),
        (-0.34, 1.12, 0.16),
        (-0.46, 1.66, 0.14),
        (-0.38, 2.18, 0.06),
        (-0.22, 2.66, -0.04),
    ]
    adicionar_tubo(m, tronco_pts, [0.27, 0.23, 0.20, 0.17, 0.13, 0.07], cor, lados=8)

    # 2 raízes de sustentação (2 × 30 = 60 tri)
    adicionar_tubo(m, [(0.12, 0.38, -0.06), (0.48, 0.16, -0.22), (0.76, 0.04, -0.34)], [0.13, 0.09, 0.04], cor, lados=5)
    adicionar_tubo(m, [(-0.18, 0.36, 0.14), (-0.54, 0.15, 0.30), (-0.82, 0.04, 0.44)], [0.13, 0.085, 0.04], cor, lados=5)

    # 4 galhos abertos (4 × 60 = 240 tri)
    galhos = [
        ([(-0.42, 1.58, 0.14), (0.15, 1.98, 0.36), (0.74, 2.44, 0.44), (1.18, 2.94, 0.38), (1.46, 3.28, 0.34)],
         [0.14, 0.11, 0.085, 0.06, 0.028]),
        ([(-0.40, 1.88, 0.10), (-0.98, 2.26, 0.42), (-1.48, 2.68, 0.62), (-1.82, 3.12, 0.72), (-2.00, 3.42, 0.78)],
         [0.13, 0.10, 0.075, 0.055, 0.025]),
        ([(-0.32, 2.24, 0.02), (-0.72, 2.62, -0.52), (-1.05, 3.04, -0.96), (-1.24, 3.44, -1.24), (-1.34, 3.68, -1.36)],
         [0.11, 0.085, 0.065, 0.048, 0.022]),
        ([(-0.24, 2.52, -0.04), (0.24, 2.92, -0.44), (0.64, 3.30, -0.76), (0.88, 3.60, -0.92), (1.02, 3.78, -0.98)],
         [0.10, 0.08, 0.06, 0.042, 0.020]),
    ]
    for pts, rs in galhos:
        adicionar_tubo(m, pts, rs, cor, lados=6)

    # 4 raminhos curtos (4 × 30 = 120 tri)
    raminhos = [
        ([(0.68, 2.38, 0.42), (0.98, 2.68, 0.84), (1.18, 2.96, 1.05)], [0.065, 0.042, 0.018]),
        ([(-1.35, 2.56, 0.56), (-1.62, 2.92, 0.12), (-1.78, 3.22, -0.18)], [0.06, 0.04, 0.018]),
        ([(-0.92, 2.88, -0.82), (-0.52, 3.28, -1.16), (-0.28, 3.56, -1.32)], [0.055, 0.036, 0.016]),
        ([(0.48, 3.16, -0.64), (0.76, 3.46, -0.24), (0.92, 3.68, -0.02)], [0.052, 0.034, 0.016]),
    ]
    for pts, rs in raminhos:
        adicionar_tubo(m, pts, rs, cor, lados=5)

    # 3 tufinhos de folhas secas ralas (3 × 36 = 108 tri)
    tufos = (
        (1.42, 3.34, 0.34, 0.56, 0.22, 0.52),
        (-1.95, 3.46, 0.74, 0.54, 0.20, 0.50),
        (0.96, 3.80, -0.94, 0.48, 0.19, 0.46),
    )
    for cx, cy, cz, ex, ey, ez in tufos:
        adicionar_esfera(m, (cx, cy, cz), (ex, ey, ez), cor_folha_seca, lados=6, faixas=4)

    m.assentar_base()
    return m


# ==================== 5-6. Capim Seco (CapimSeco_A, CapimSeco_B) ====================


def _cor_capim(altura_max):
    def fn(p):
        t = max(0.0, min(1.0, p[1] / max(0.01, altura_max)))
        if t < 0.45:
            rgb = misturar_rgb("capim_base", "capim_meio", t / 0.45)
        else:
            rgb = misturar_rgb("capim_meio", "capim_ponta", (t - 0.45) / 0.55)
        delta = ruido_vertice(p, 0.05)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))
    return fn


def capim_seco_a():
    """Tufo dourado alto de 9 lâminas em cruz/estrela (90 tri, 100% manifold)."""
    rng = random.Random(SEMENTE + 5)
    m = MalhaSavana("CapimSeco_A", suavizar=True, angulo_vivo=45.0)
    cor = _cor_capim(0.82)

    # 3 lâminas centrais mais eretas + 6 lâminas externas curvadas em cruz
    configs = [
        (0.20, 0.04, 0.82, 0.18, 0.095),
        (2.35, 0.05, 0.78, 0.20, 0.092),
        (4.40, 0.04, 0.75, 0.19, 0.090),
        (0.00, 0.08, 0.66, 0.34, 0.090),
        (1.05, 0.09, 0.62, 0.36, 0.088),
        (2.08, 0.08, 0.68, 0.35, 0.090),
        (3.14, 0.09, 0.60, 0.37, 0.086),
        (4.18, 0.08, 0.65, 0.34, 0.088),
        (5.24, 0.09, 0.58, 0.38, 0.086),
    ]
    for ang, r0, alt, curv, larg in configs:
        a = ang + rng.uniform(-0.12, 0.12)
        ca, sa = math.cos(a), math.sin(a)
        base = (ca * r0, 0.0, sa * r0)
        meio = (ca * (r0 + curv * 0.46), alt * 0.58, sa * (r0 + curv * 0.46))
        ponta = (ca * (r0 + curv), alt * 0.94, sa * (r0 + curv))
        adicionar_lamina_capim(m, base, meio, ponta, larg, 0.018, cor)

    m.assentar_base()
    return m


def capim_seco_b():
    """Tufo dourado mais baixo e espalhado de 8 lâminas (80 tri, 100% manifold)."""
    rng = random.Random(SEMENTE + 6)
    m = MalhaSavana("CapimSeco_B", suavizar=True, angulo_vivo=45.0)
    cor = _cor_capim(0.62)

    configs = [
        (0.50, 0.04, 0.60, 0.22, 0.105),
        (3.65, 0.05, 0.56, 0.24, 0.100),
        (0.00, 0.10, 0.48, 0.44, 0.098),
        (1.05, 0.11, 0.52, 0.40, 0.096),
        (2.10, 0.10, 0.46, 0.45, 0.098),
        (3.15, 0.11, 0.50, 0.42, 0.095),
        (4.20, 0.10, 0.45, 0.46, 0.096),
        (5.25, 0.11, 0.49, 0.41, 0.095),
    ]
    for ang, r0, alt, curv, larg in configs:
        a = ang + rng.uniform(-0.14, 0.14)
        ca, sa = math.cos(a), math.sin(a)
        base = (ca * r0, 0.0, sa * r0)
        meio = (ca * (r0 + curv * 0.48), alt * 0.60, sa * (r0 + curv * 0.48))
        ponta = (ca * (r0 + curv), alt * 0.86, sa * (r0 + curv))
        adicionar_lamina_capim(m, base, meio, ponta, larg, 0.018, cor)

    m.assentar_base()
    return m


# ==================== 7-9. Rochas Desérticas (Rocha_A, Rocha_B, Rocha_C) ====================


def _adicionar_rocha(m, centro, escala, lados, faixas, semente_local,
                     altura_ref, achatar_topo=0.25, rot_y=0.0):
    rng = random.Random(SEMENTE + semente_local)
    fase1 = rng.uniform(0.0, math.tau)
    fase2 = rng.uniform(0.0, math.tau)
    inclin_x = rng.uniform(-0.16, 0.16)
    inclin_z = rng.uniform(-0.16, 0.16)

    def deform(lx, ly, lz):
        ang = math.atan2(lz, lx)
        # Facetas angulosas + leve estratificação horizontal de arenito desértico.
        estrato = 1.0 + 0.11 * math.cos(4.0 * ly + fase1)
        fator = (
            1.0
            + 0.16 * math.sin(3.0 * ang + fase1)
            + 0.10 * math.cos(5.0 * ang - 2.0 * ly + fase2)
        ) * estrato
        nx = lx * fator + ly * inclin_x
        nz = lz * fator + ly * inclin_z
        ny = ly
        if ny > 0.55 and achatar_topo > 0.0:
            ny = 0.55 + (ny - 0.55) * (1.0 - achatar_topo)
        if ny < -0.50:
            ny = -0.50 + (ny + 0.50) * 0.28
        return nx, ny, nz

    def cor_rocha(p):
        return cor_gradiente(
            p, "rocha_base", "rocha_luz", "rocha_sombra",
            y_ao_max=max(0.35, altura_ref * 0.35),
            y_luz_ref=max(0.7, altura_ref * 0.95),
            forca_ao=0.68, forca_luz=0.52, variacao=0.07,
        )

    adicionar_esfera(m, centro, escala, cor_rocha, lados=lados, faixas=faixas,
                     deform_fn=deform, rot_euler=(0.0, rot_y, 0.0))


def rocha_a():
    """Bloco desértico grande tabuleirado com pedra acoplada (164 tri, facetado)."""
    m = MalhaSavana("Rocha_A", suavizar=False)
    _adicionar_rocha(m, (0.0, 0.68, 0.0), (1.18, 0.92, 0.98), 10, 6, 11, 1.55, achatar_topo=0.42, rot_y=0.3)
    _adicionar_rocha(m, (0.78, 0.40, 0.44), (0.62, 0.56, 0.58), 8, 5, 12, 1.55, achatar_topo=0.25, rot_y=1.1)
    m.assentar_base()
    return m


def rocha_b():
    """Rocha alta angular em pináculo desértico com contrafortes (168 tri, facetado)."""
    m = MalhaSavana("Rocha_B", suavizar=False)
    _adicionar_rocha(m, (0.0, 1.10, 0.0), (0.82, 1.48, 0.74), 9, 6, 13, 2.45, achatar_topo=0.12, rot_y=-0.4)
    _adicionar_rocha(m, (-0.56, 0.52, 0.36), (0.58, 0.72, 0.54), 7, 4, 14, 2.45, achatar_topo=0.22, rot_y=0.9)
    _adicionar_rocha(m, (0.52, 0.34, -0.34), (0.48, 0.48, 0.46), 6, 4, 15, 2.45, achatar_topo=0.30, rot_y=2.0)
    m.assentar_base()
    return m


def rocha_c():
    """Agrupamento baixo e largo de rochas terracota (150 tri, facetado)."""
    m = MalhaSavana("Rocha_C", suavizar=False)
    _adicionar_rocha(m, (-0.12, 0.42, 0.04), (1.02, 0.58, 0.86), 9, 5, 16, 0.95, achatar_topo=0.45, rot_y=0.5)
    _adicionar_rocha(m, (0.76, 0.30, -0.26), (0.56, 0.42, 0.52), 7, 4, 17, 0.95, achatar_topo=0.35, rot_y=-0.7)
    _adicionar_rocha(m, (-0.72, 0.24, 0.46), (0.44, 0.34, 0.40), 6, 4, 18, 0.95, achatar_topo=0.25, rot_y=1.4)
    m.assentar_base()
    return m


# ==================== 10. Totem (com encaixe real em +Z) ====================


def _octogono_chanfrado(hx, hz, chanfro):
    return [
        (-hx + chanfro, -hz), (hx - chanfro, -hz),
        (hx, -hz + chanfro), (hx, hz - chanfro),
        (hx - chanfro, hz), (-hx + chanfro, hz),
        (-hx, hz - chanfro), (-hx, -hz + chanfro),
    ]


def totem():
    """Pilar de pedra esculpido (~2.25 m) com encaixe na frente (+Z) em (0, 1.15, 0.23)."""
    m = MalhaSavana("Totem", suavizar=False)

    def cor_pedra(p):
        return cor_gradiente(
            p, "totem_base", "totem_luz", "totem_sombra",
            y_ao_max=0.48, y_luz_ref=2.15,
            forca_ao=0.60, forca_luz=0.45, variacao=0.05,
        )

    def cor_entalhe(p):
        return cor_gradiente(
            p, "totem_entalhe", "rocha_luz", "rocha_sombra",
            y_ao_max=0.40, y_luz_ref=2.20,
            forca_ao=0.35, forca_luz=0.35, variacao=0.04,
        )

    # 1. Pedestal escalonado em 2 degraus chanfrados (y = 0.00..0.36; 56 tri)
    adicionar_prisma_y(m, _octogono_chanfrado(0.47, 0.42, 0.09), 0.00, 0.20, cor_pedra, escala_topo=0.95)
    adicionar_prisma_y(m, _octogono_chanfrado(0.39, 0.35, 0.07), 0.19, 0.36, cor_pedra, escala_topo=0.94)

    # 2. Corpo do pilar com ENCAIXE REAL em x in [-0.17, +0.17], y in [0.95, 1.35], z in [0.16, 0.32]
    # Bloco traseiro sólido (chanfrado atrás, plano em z=+0.16; 28 tri)
    contorno_tras = [
        (-0.33, -0.22), (-0.24, -0.31), (0.24, -0.31), (0.33, -0.22),
        (0.33, 0.16), (-0.33, 0.16),
    ]
    adicionar_prisma_y(m, contorno_tras, 0.35, 1.72, cor_pedra, escala_topo=0.96)

    # Pilar frontal abaixo do encaixe (y = 0.35..0.95; 28 tri)
    contorno_frente = [
        (-0.32, 0.13), (0.32, 0.13), (0.32, 0.27), (0.25, 0.32),
        (-0.25, 0.32), (-0.32, 0.27),
    ]
    adicionar_prisma_y(m, contorno_frente, 0.35, 0.95, cor_pedra, escala_topo=1.0)
    # Pilar frontal acima do encaixe (y = 1.35..1.72; 28 tri)
    adicionar_prisma_y(m, contorno_frente, 1.35, 1.72, cor_pedra, escala_topo=0.97)

    # 2 ombreiras laterais que formam as paredes do encaixe (24 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.245, 1.15, 0.225), (0.15, 0.42, 0.19), cor_pedra)

    # Fundo escuro do encaixe para leitura clara quando vazio (12 tri)
    adicionar_caixa(m, (0.0, 1.15, 0.162), (0.32, 0.38, 0.024), cor_fixa("totem_encaixe"))

    # Moldura saliente esculpida em volta do encaixe (48 tri)
    adicionar_caixa(m, (0.0, 1.375, 0.328), (0.44, 0.065, 0.055), cor_entalhe)
    adicionar_caixa(m, (0.0, 0.925, 0.328), (0.44, 0.065, 0.055), cor_entalhe)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.195, 1.15, 0.325), (0.058, 0.40, 0.048), cor_entalhe)

    # 3. Capitel e coroa esculpida no topo (y = 1.70..2.26)
    adicionar_prisma_y(m, _octogono_chanfrado(0.41, 0.36, 0.08), 1.70, 1.86, cor_pedra, escala_topo=1.04)
    adicionar_prisma_y(m, _octogono_chanfrado(0.32, 0.28, 0.06), 1.85, 2.12, cor_pedra, escala_topo=0.88)
    # Crista superior em degrau + orelhas/asas laterais + entalhes frontais
    adicionar_prisma_y(m, _octogono_chanfrado(0.20, 0.18, 0.04), 2.11, 2.26, cor_entalhe, escala_topo=0.78)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.35, 1.97, 0.02), (0.14, 0.18, 0.14), cor_pedra, (0.0, 0.0, sx * -0.22))
        adicionar_caixa(m, (sx * 0.11, 1.98, 0.275), (0.11, 0.055, 0.045), cor_entalhe, (0.0, 0.0, sx * -0.18))
    # Entalhe decorativo abaixo do encaixe
    adicionar_caixa(m, (0.0, 0.64, 0.322), (0.34, 0.06, 0.036), cor_entalhe)

    return m


# ==================== 11-13. Pedras-Símbolo (Sol, Lua, Onda) ====================


def _base_pedra_simbolo(m):
    """Lajota octogonal chanfrada (0.27 × 0.31 × 0.09 m), centro na origem, frente +Z (44 tri)."""
    lados = 8
    rx, ry = 0.132, 0.152
    aneis_z = ((-0.045, 0.85), (0.000, 1.00), (0.045, 0.88))
    vertices = []
    cores = []
    for z, esc in aneis_z:
        for j in range(lados):
            ang = math.tau * j / lados + math.pi / 8.0
            p = (rx * esc * math.cos(ang), ry * esc * math.sin(ang), z)
            # Leve chanfro/luz no topo da pedra e sombra embaixo.
            t_y = (p[1] + ry) / (2.0 * ry)
            if t_y >= 0.5:
                rgb = misturar_rgb("pedra_simb", "pedra_simb_luz", (t_y - 0.5) * 0.7)
            else:
                rgb = misturar_rgb("pedra_simb_esc", "pedra_simb", t_y * 2.0)
            delta = ruido_vertice(p, 0.04)
            vertices.append(p)
            cores.append(quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta))))

    faces = [tuple(reversed(range(lados)))]
    for i in range(len(aneis_z) - 1):
        a0, a1 = i * lados, (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ultimo = (len(aneis_z) - 1) * lados
    faces.append(tuple(ultimo + j for j in range(lados)))
    m.juntar_cores_vertice(vertices, faces, cores)


def _simbolo_sol(m, cx, cy, escala, z0, z1, lados_disco=8, n_raios=6):
    """Símbolo do Sol em relevo: disco + raios triangulares pontudos."""
    r_disco = 0.42 * escala
    disco = [(cx + r_disco * math.cos(math.tau * j / lados_disco),
              cy + r_disco * math.sin(math.tau * j / lados_disco))
             for j in range(lados_disco)]
    adicionar_prisma_z(m, disco, z0, z1, cor_fixa("simb_sol_luz"), cor_fixa("simb_sol"))

    r_in = 0.50 * escala
    r_out = 0.96 * escala
    meia_abert = math.radians(17.0)
    for i in range(n_raios):
        a = math.tau * i / n_raios + math.pi / 6.0
        tri = [
            (cx + r_in * math.cos(a - meia_abert), cy + r_in * math.sin(a - meia_abert)),
            (cx + r_out * math.cos(a), cy + r_out * math.sin(a)),
            (cx + r_in * math.cos(a + meia_abert), cy + r_in * math.sin(a + meia_abert)),
        ]
        adicionar_prisma_z(m, tri, z0, z1 - 0.002, cor_fixa("simb_sol"), cor_fixa("simb_sol", -0.10))


def _simbolo_lua(m, cx, cy, escala, z0, z1, passos=6):
    """Símbolo da Lua crescente + pequena estrela de 4 pontas no vão."""
    raio = 0.68 * escala
    pontos = []
    larguras = []
    for i in range(passos):
        t = i / (passos - 1)
        ang = math.radians(52.0 + 256.0 * t)
        pontos.append((cx + 0.08 * escala + raio * math.cos(ang), cy + raio * math.sin(ang)))
        larguras.append(escala * (0.07 + 0.19 * math.sin(t * math.pi)))
    adicionar_faixa_curva_z(m, pontos, larguras, z0, z1, cor_fixa("simb_lua"), cor_fixa("simb_lua_esc"))

    # Estrelinha em losango dentro da curva da lua (12 tri)
    sx, sy = cx + 0.34 * escala, cy + 0.06 * escala
    sr = 0.17 * escala
    losango = [(sx, sy - sr), (sx + sr * 0.85, sy), (sx, sy + sr), (sx - sr * 0.85, sy)]
    adicionar_prisma_z(m, losango, z0, z1 - 0.002, cor_fixa("simb_lua"), cor_fixa("simb_lua_esc"))


def _simbolo_onda(m, cx, cy, escala, z0, z1, passos=6, dupla=True):
    """Símbolo da Onda (uma ou duas faixas senoidais paralelas)."""
    deslocamentos = (0.32 * escala, -0.30 * escala) if dupla else (0.0,)
    largura = 0.145 * escala if dupla else 0.22 * escala
    amp = 0.24 * escala if dupla else 0.34 * escala
    meia_x = 0.86 * escala
    for dy in deslocamentos:
        pts = []
        ws = []
        for i in range(passos):
            t = i / (passos - 1)
            x = cx - meia_x + 2.0 * meia_x * t
            y = cy + dy + amp * math.sin(t * math.tau)
            pts.append((x, y))
            ws.append(largura * (0.80 + 0.22 * math.sin(t * math.pi)))
        adicionar_faixa_curva_z(m, pts, ws, z0, z1, cor_fixa("simb_onda_luz"), cor_fixa("simb_onda"))


def pedra_simbolo_sol():
    m = MalhaSavana("PedraSimbolo_Sol", suavizar=False)
    _base_pedra_simbolo(m)
    _simbolo_sol(m, 0.0, 0.0, 0.095, 0.036, 0.066, lados_disco=8, n_raios=6)
    return m


def pedra_simbolo_lua():
    m = MalhaSavana("PedraSimbolo_Lua", suavizar=False)
    _base_pedra_simbolo(m)
    _simbolo_lua(m, 0.0, 0.0, 0.098, 0.036, 0.066, passos=6)
    return m


def pedra_simbolo_onda():
    m = MalhaSavana("PedraSimbolo_Onda", suavizar=False)
    _base_pedra_simbolo(m)
    _simbolo_onda(m, 0.0, 0.0, 0.098, 0.036, 0.066, passos=6, dupla=True)
    return m


# ==================== 14. Pintura Rupestre (3 símbolos em ordem) ====================


def pintura_rupestre():
    """Laje de pedra (~2.30 × 1.45 m) com Sol (I) > Lua (II) > Onda (III) em ordem (268 tri)."""
    m = MalhaSavana("PinturaRupestre", suavizar=False)

    # Contorno irregular da laje em XY, base reta em y = 0 (8 vértices, convexo)
    contorno = [
        (-1.12, 0.00), (1.14, 0.00), (1.18, 0.42), (1.06, 1.18),
        (0.54, 1.44), (-0.42, 1.46), (-1.04, 1.24), (-1.18, 0.46),
    ]
    k = len(contorno)
    aneis_z = (
        (-0.22, 0.88, 0.90),  # verso mais estreito
        (0.02, 1.00, 1.00),   # meio cheio
        (0.16, 0.96, 0.97),   # face frontal plana onde ficam os símbolos
    )
    vertices = []
    cores = []
    for z, sx, sy in aneis_z:
        for x, y in contorno:
            p = (x * sx, y * sy, z)
            vertices.append(p)
            cores.append(cor_gradiente(
                p, "totem_base", "totem_luz", "totem_sombra",
                y_ao_max=0.45, y_luz_ref=1.40,
                forca_ao=0.58, forca_luz=0.46, variacao=0.05,
            ))
    faces = [tuple(reversed(range(k)))]
    for i in range(len(aneis_z) - 1):
        a0, a1 = i * k, (i + 1) * k
        for j in range(k):
            nxt = (j + 1) % k
            faces.append((a0 + j, a0 + nxt, a1 + nxt, a1 + j))
    ultimo = (len(aneis_z) - 1) * k
    faces.append(tuple(ultimo + j for j in range(k)))
    m.juntar_cores_vertice(vertices, faces, cores)

    # Símbolos pintados em relevo bem raso (6 mm) sobre a face frontal z = 0.16
    # Ordem: 1. Sol (I) -> 2. Lua (II) -> 3. Onda (III)
    z0, z1 = 0.156, 0.168
    _simbolo_sol(m, -0.62, 0.86, 0.25, z0, z1, lados_disco=6, n_raios=6)
    _simbolo_lua(m, 0.00, 0.86, 0.26, z0, z1, passos=5)
    _simbolo_onda(m, 0.62, 0.86, 0.26, z0, z1, passos=6, dupla=False)

    # Setas '>' em ocre rupestre entre os símbolos reforçando a ordem (2 × 8 = 16 tri)
    cor_seta = cor_fixa("pintura_ocre")
    cor_seta_esc = cor_fixa("pintura_ocre", -0.12)
    for sx in (-0.31, 0.31):
        tri_seta = [(sx - 0.045, 0.78), (sx + 0.055, 0.86), (sx - 0.045, 0.94)]
        adicionar_prisma_z(m, tri_seta, z0, z1, cor_seta, cor_seta_esc)

    # Tracinhos de ordem I, II, III embaixo de cada símbolo (6 × 8 = 48 tri)
    grupos_tracos = (
        (-0.62, (0.0,)),
        (0.00, (-0.045, 0.045)),
        (0.62, (-0.085, 0.0, 0.085)),
    )
    for cx, offsets in grupos_tracos:
        for dx in offsets:
            x = cx + dx
            # Prisma triangular fino alongado verticalmente (8 tri cada)
            traco = [(x - 0.018, 0.28), (x + 0.018, 0.28), (x, 0.45)]
            adicionar_prisma_z(m, traco, z0, z1, cor_seta, cor_seta_esc)

    m.assentar_base()
    return m


# ==================== 15. Monte de Terra (baú enterrado) ====================


def monte_de_terra():
    """Montinho de areia/terra dourada (~1.55 m) com 5 pedras ao redor (200 tri)."""
    rng = random.Random(SEMENTE + 15)
    m = MalhaSavana("MonteDeTerra", suavizar=True, angulo_vivo=36.0)

    def cor_terra(p):
        return cor_gradiente(
            p, "terra_media", "terra_clara", "terra_escura",
            y_ao_max=0.18, y_luz_ref=0.46,
            forca_ao=0.60, forca_luz=0.52, variacao=0.055,
        )

    def cor_pedrinha(p):
        return cor_gradiente(
            p, "rocha_base", "rocha_luz", "rocha_sombra",
            y_ao_max=0.14, y_luz_ref=0.35,
            forca_ao=0.62, forca_luz=0.42, variacao=0.06,
        )

    # Domo irregular fechado com base plana em y = 0 (3 anéis × 10 lados + 2 polos = 80 tri)
    lados = 10
    perfis = (
        (0.76, 0.00),
        (0.56, 0.20),
        (0.28, 0.39),
    )
    vertices = [(0.0, 0.0, 0.0)]  # polo inferior no chão
    for idx_r, (raio, alt) in enumerate(perfis):
        for j in range(lados):
            ang = math.tau * j / lados
            ond = 1.0 + 0.09 * math.sin(3.0 * ang + idx_r * 0.9) + 0.05 * math.cos(2.0 * ang - 0.6)
            x = raio * ond * math.cos(ang)
            z = raio * 0.92 * ond * math.sin(ang)
            y = alt * (1.0 + 0.06 * math.sin(2.0 * ang + 0.5)) if alt > 0.0 else 0.0
            vertices.append((x, y, z))
    topo = len(vertices)
    vertices.append((0.02, 0.46, -0.02))

    faces = []
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + k, 1 + j))
        for i in range(len(perfis) - 1):
            a0 = 1 + i * lados
            faces.append((a0 + j, a0 + k, a0 + lados + k, a0 + lados + j))
        ultimo = 1 + (len(perfis) - 1) * lados
        faces.append((ultimo + j, ultimo + k, topo))
    m.juntar_cores_vertice(vertices, faces, [cor_terra(p) for p in vertices])

    # 5 pedras pequenas meio enterradas ao redor (5 × 24 = 120 tri)
    pedras = (
        (0.58, 0.08, 0.34, 0.16, 0.10, 0.13, 0.4),
        (-0.54, 0.09, 0.38, 0.18, 0.11, 0.14, 1.2),
        (-0.62, 0.07, -0.28, 0.14, 0.09, 0.12, -0.5),
        (0.46, 0.09, -0.46, 0.17, 0.11, 0.15, 2.1),
        (0.06, 0.10, 0.60, 0.15, 0.09, 0.12, 0.8),
    )
    for cx, cy, cz, ex, ey, ez, ry in pedras:
        fase = rng.uniform(0.0, math.tau)
        adicionar_esfera(
            m, (cx, cy, cz), (ex, ey, ez), cor_pedrinha, lados=6, faixas=3,
            deform_fn=lambda lx, ly, lz, f=fase: (
                lx * (1.0 + 0.12 * math.sin(3.0 * math.atan2(lz, lx) + f)),
                max(-0.75, ly),
                lz * (1.0 + 0.12 * math.cos(2.0 * math.atan2(lz, lx) - f)),
            ),
            rot_euler=(0.0, ry, 0.0),
        )

    m.assentar_base()
    return m


# ==================== 16-17. Baú (Bau_Base, Bau_Tampa) ====================


def _cor_madeira_bau(y_ref=0.55):
    def fn(p):
        return cor_gradiente(
            p, "madeira_bau", "madeira_bau_clara", "madeira_bau_esc",
            y_ao_max=0.14, y_luz_ref=y_ref,
            forca_ao=0.55, forca_luz=0.40, variacao=0.04,
        )
    return fn


def _cor_ferro(y_ref=0.55):
    def fn(p):
        return cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=0.12, y_luz_ref=y_ref,
            forca_ao=0.45, forca_luz=0.38, variacao=0.03,
        )
    return fn


def bau_base():
    """Corpo do baú de madeira com ferragens (0.90 × 0.42 × 0.56 m), pivô base (252 tri)."""
    m = MalhaSavana("Bau_Base", suavizar=False)
    cor_mad = _cor_madeira_bau(0.45)
    cor_fer = _cor_ferro(0.45)

    # Caixa oca por cima (fundo + 4 paredes, y = 0.00..0.42; 60 tri)
    adicionar_caixa(m, (0.0, 0.03, 0.0), (0.86, 0.06, 0.52), cor_fixa("madeira_bau_esc"))
    adicionar_caixa(m, (0.0, 0.23, 0.25), (0.90, 0.38, 0.06), cor_mad)   # frente (+Z)
    adicionar_caixa(m, (0.0, 0.23, -0.25), (0.90, 0.38, 0.06), cor_mad)  # trás (-Z)
    adicionar_caixa(m, (-0.42, 0.23, 0.0), (0.06, 0.38, 0.44), cor_mad)  # esquerda
    adicionar_caixa(m, (0.42, 0.23, 0.0), (0.06, 0.38, 0.44), cor_mad)   # direita

    # 2 cintas metálicas verticais abraçando frente, trás e base (6 × 12 = 72 tri)
    for sx in (-0.28, 0.28):
        adicionar_caixa(m, (sx, 0.21, 0.286), (0.056, 0.42, 0.018), cor_fer)
        adicionar_caixa(m, (sx, 0.21, -0.286), (0.056, 0.42, 0.018), cor_fer)
        adicionar_caixa(m, (sx, 0.012, 0.0), (0.056, 0.024, 0.56), cor_fer)

    # 4 cantoneiras / pés metálicos reforçados na base (48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.425, 0.055, sz * 0.255), (0.08, 0.11, 0.08), cor_fer)

    # 2 frisos horizontais de reforço nas bordas frontais/traseiras (24 tri)
    adicionar_caixa(m, (0.0, 0.39, 0.284), (0.88, 0.044, 0.016), cor_fer)
    adicionar_caixa(m, (0.0, 0.39, -0.284), (0.88, 0.044, 0.016), cor_fer)

    # Fechadura dourada frontal + miolo escuro (24 tri)
    adicionar_caixa(m, (0.0, 0.34, 0.296), (0.11, 0.12, 0.028), cor_fixa("ouro_fecho"))
    adicionar_caixa(m, (0.0, 0.33, 0.312), (0.028, 0.048, 0.014), cor_fixa("ferro_esc"))

    # 2 alças laterais de ferro (24 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.464, 0.25, 0.0), (0.028, 0.042, 0.18), cor_fer)

    return m


def bau_tampa():
    """Tampa abobadada com pivô na dobradiça (0,0,0); montar em (0, 0.42, -0.28) do Bau_Base (230 tri)."""
    m = MalhaSavana("Bau_Tampa", suavizar=False)
    cor_mad = _cor_madeira_bau(0.24)
    cor_fer = _cor_ferro(0.24)

    # Perfil convexo em YZ (9 pontos: base z=0..0.56 e arco até y=0.22)
    z_c, y_c, rz, ry = 0.28, 0.05, 0.28, 0.17
    perfil_yz = [(0.00, 0.00), (0.00, y_c)]
    for deg in (150.0, 120.0, 90.0, 60.0, 30.0):
        rad = math.radians(deg)
        perfil_yz.append((z_c + rz * math.cos(rad), y_c + ry * math.sin(rad)))
    perfil_yz.extend([(0.56, y_c), (0.56, 0.00)])

    k = len(perfil_yz)
    xs = (-0.45, 0.00, 0.45)
    vertices = []
    cores = []
    for x in xs:
        sal_y = 0.006 if x == 0.0 else 0.0
        for z, y in perfil_yz:
            p = (x, y + (sal_y if y > 0.06 else 0.0), z)
            vertices.append(p)
            cores.append(cor_mad(p))
    faces = [tuple(reversed(range(k)))]
    for i in range(len(xs) - 1):
        a0, a1 = i * k, (i + 1) * k
        for j in range(k):
            nxt = (j + 1) % k
            faces.append((a0 + j, a0 + nxt, a1 + nxt, a1 + j))
    ultimo = (len(xs) - 1) * k
    faces.append(tuple(ultimo + j for j in range(k)))
    m.juntar_cores_vertice(vertices, faces, cores)

    # 4 cintas metálicas arqueadas (2 centrais alinhadas à base + 2 nas bordas laterais; 4 × 36 = 144 tri)
    # Com eixo=(1,0,0), u é radial (espessura da cinta) e v é X (largura); offset pi/4 faz seção retangular.
    angulos_cinta = (180.0, 135.0, 90.0, 45.0, 0.0)
    raiz2 = math.sqrt(2.0)
    for x_cinta, largura_x in ((-0.432, 0.044), (-0.28, 0.056), (0.28, 0.056), (0.432, 0.044)):
        pts_cinta = []
        for deg in angulos_cinta:
            rad = math.radians(deg)
            cz = z_c + (rz + 0.008) * math.cos(rad)
            cy = y_c + (ry + 0.009) * math.sin(rad)
            if deg in (180.0, 0.0):
                cy = 0.006
            pts_cinta.append((x_cinta, cy, cz))
        adicionar_tubo(
            m, pts_cinta, [(0.012 * raiz2, largura_x * 0.5 * raiz2)] * len(pts_cinta),
            lambda p, t=0.0, a=0.0: cor_fer(p),
            lados=4, eixo=(1, 0, 0), fechar_polos=False, offset_ang=math.pi / 4.0,
        )

    # Lingueta dourada frontal que desce para o fecho da base (12 tri)
    adicionar_caixa(m, (0.0, -0.022, 0.572), (0.068, 0.095, 0.024), cor_fixa("ouro_fecho"))

    # 2 pinos de dobradiça exatamente no eixo (z = 0, y = 0; 24 tri)
    for sx in (-0.28, 0.28):
        adicionar_caixa(m, (sx, 0.0, -0.012), (0.085, 0.042, 0.042), cor_fixa("ferro_esc"))

    return m


# ==================== 18-20. Ferramentas e Fruta (Pa, Tocha, FrutaSeca) ====================


def pa():
    """Pá de madeira e metal; cabo passa por (0,0,0) seguindo +Y como Gancho/Lanca (284 tri)."""
    m = MalhaSavana("Pa", suavizar=True, angulo_vivo=38.0)

    def cor_cabo(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "cabo_madeira", "cabo_luz", "cabo_escuro",
            y_ao_max=0.35, y_luz_ref=1.10,
            forca_ao=0.38, forca_luz=0.34, variacao=0.04, y_base=-0.45,
        )

    def cor_metal(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=0.14, y_luz_ref=0.42,
            forca_ao=0.45, forca_luz=0.50, variacao=0.03, y_base=0.53,
        )

    # Cabo vertical passando exatamente na origem XZ=(0,0) (5 anéis × 8 lados = 80 tri)
    pts_cabo = [
        (0.0, -0.34, 0.0),
        (0.0, -0.10, 0.0),
        (0.0, 0.14, 0.0),
        (0.0, 0.40, 0.004),
        (0.0, 0.62, 0.010),
    ]
    adicionar_tubo(m, pts_cabo, [0.021, 0.023, 0.023, 0.022, 0.019], cor_cabo, lados=8)

    # Empunhadura em D na base (y = -0.34..-0.45; 36 + 24 = 60 tri)
    adicionar_tubo(
        m, [(-0.068, -0.44, 0.0), (0.0, -0.445, 0.0), (0.068, -0.44, 0.0)],
        [0.015, 0.017, 0.015], cor_cabo, lados=6, eixo=(0, 1, 0),
    )
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.038, -0.388, 0.0), (0.022, 0.11, 0.024), cor_fixa("cabo_escuro"), (0.0, 0.0, sx * 0.42))

    # Virola metálica de reforço ligando o cabo à lâmina (3 anéis × 8 lados = 48 tri)
    adicionar_tubo(
        m, [(0.0, 0.53, 0.008), (0.0, 0.59, 0.011), (0.0, 0.65, 0.014)],
        [0.026, 0.025, 0.021], cor_metal, lados=8,
    )

    # Lâmina metálica fechada em grade 5×5 (côncava voltada para +Z, ponta de cavar; 96 tri)
    linhas_y = (
        # (y, meia_largura_x, z_centro, curv_borda_z, espessura)
        (0.61, 0.108, -0.004, 0.020, 0.011),
        (0.68, 0.114, 0.002, 0.028, 0.010),
        (0.77, 0.106, 0.010, 0.028, 0.009),
        (0.86, 0.072, 0.020, 0.022, 0.007),
        (0.94, 0.020, 0.030, 0.006, 0.005),
    )
    cols = (-1.0, -0.5, 0.0, 0.5, 1.0)
    r_n, c_n = len(linhas_y), len(cols)
    verts_frente = []
    verts_tras = []
    for y, larg, zc, curv, esp in linhas_y:
        for u in cols:
            x = u * larg
            z_sup = zc + curv * (u * u)
            verts_frente.append((x, y, z_sup + esp * 0.5))
            verts_tras.append((x, y, z_sup - esp * 0.5))

    vertices = verts_frente + verts_tras
    off = r_n * c_n
    faces = []
    # Face frontal (+Z) e traseira (-Z)
    for r in range(r_n - 1):
        for c in range(c_n - 1):
            a = r * c_n + c
            b = a + 1
            d = (r + 1) * c_n + c
            e = d + 1
            faces.append((a, b, e, d))
            faces.append((off + a, off + d, off + e, off + b))
    # Bordas fechando todo o perímetro
    for c in range(c_n - 1):
        faces.append((c, off + c, off + c + 1, c + 1))  # ombro inferior
        t0 = (r_n - 1) * c_n + c
        faces.append((t0, t0 + 1, off + t0 + 1, off + t0))  # ponta superior
    for r in range(r_n - 1):
        e0 = r * c_n
        e1 = (r + 1) * c_n
        faces.append((e0, e1, off + e1, off + e0))  # borda esquerda
        d0 = r * c_n + (c_n - 1)
        d1 = (r + 1) * c_n + (c_n - 1)
        faces.append((d0, off + d0, off + d1, d1))  # borda direita

    m.juntar_cores_vertice(vertices, faces, [cor_metal(p) for p in vertices])
    return m


def tocha():
    """Tocha com cabo de madeira (passa pela origem +Y), corda e pano enrolado no topo (248 tri)."""
    m = MalhaSavana("Tocha", suavizar=True, angulo_vivo=42.0)

    def cor_cabo(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "cabo_madeira", "cabo_luz", "cabo_escuro",
            y_ao_max=0.22, y_luz_ref=0.68,
            forca_ao=0.42, forca_luz=0.35, variacao=0.05, y_base=-0.22,
        )

    def cor_corda(p, t=0.0, ang=0.0):
        rgb = misturar_rgb("corda_esc", "corda_luz", 0.5 + 0.35 * math.sin(ang))
        return quantizar_cor(rgb)

    def cor_pano(p, t=0.0, ang=0.0):
        # Base do pano mais sombreada, meio creme, topo levemente chamuscado pronto pro fogo.
        if t < 0.28:
            rgb = misturar_rgb("pano_esc", "pano_base", t / 0.28)
        elif t < 0.72:
            rgb = misturar_rgb("pano_base", "pano_luz", (t - 0.28) / 0.44 * 0.65)
        else:
            rgb = misturar_rgb("pano_base", "pano_topo", (t - 0.72) / 0.28 * 0.92)
        delta = ruido_vertice(p, 0.055)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Cabo rústico de madeira em XZ=(0,0) (5 anéis × 8 lados = 80 tri)
    pts_cabo = [
        (0.0, -0.22, 0.0),
        (0.0, -0.04, 0.0),
        (0.0, 0.12, 0.0),
        (0.004, 0.28, 0.002),
        (0.002, 0.44, 0.0),
    ]
    adicionar_tubo(m, pts_cabo, [0.020, 0.024, 0.025, 0.029, 0.032], cor_cabo, lados=8)

    # Amarração de corda em espiral segurando o pano (9 pontos × 4 lados = 72 tri)
    pts_corda = []
    passos_corda = 8
    for i in range(passos_corda + 1):
        frac = i / passos_corda
        ang = frac * 2.2 * math.tau
        r = 0.034 + 0.004 * frac
        pts_corda.append((r * math.cos(ang), 0.245 + 0.075 * frac, r * math.sin(ang)))
    adicionar_tubo(m, pts_corda, [0.010] * len(pts_corda), cor_corda, lados=4)

    # Pano grosso enrolado no topo em bulbo irregular (6 anéis × 8 lados = 96 tri)
    pts_pano = [
        (0.0, 0.285, 0.0),
        (0.003, 0.335, 0.002),
        (0.005, 0.390, -0.002),
        (0.002, 0.445, 0.003),
        (0.0, 0.492, 0.0),
        (0.0, 0.520, 0.0),
    ]
    raios_pano = [0.040, 0.058, 0.066, 0.062, 0.046, 0.024]

    def dobras_pano(t_curva, ang):
        return 1.0 + 0.07 * math.sin(2.0 * ang + t_curva * 5.0) + 0.04 * math.cos(3.0 * ang - t_curva * 4.0)

    adicionar_tubo(m, pts_pano, raios_pano, cor_pano, lados=8, ondulacao_fn=dobras_pano)
    return m


def fruta_seca():
    """Fruta seca da savana (estilo fruto de baobá/figo seco, ~0.12 × 0.17 m; 120 tri)."""
    m = MalhaSavana("FrutaSeca", suavizar=True, angulo_vivo=45.0)

    def cor_fruta(p):
        t_y = max(0.0, min(1.0, (p[1] + 0.075) / 0.155))
        if t_y < 0.45:
            rgb = misturar_rgb("fruta_sombra", "fruta_base", t_y / 0.45)
        else:
            rgb = misturar_rgb("fruta_base", "fruta_luz", (t_y - 0.45) / 0.55 * 0.72)
        delta = ruido_vertice(p, 0.05)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Corpo oval alongado com 6 gomos suaves (12 lados × 5 faixas = 96 tri)
    def gomos(lx, ly, lz):
        ang = math.atan2(lz, lx)
        fator = 1.0 + 0.08 * math.cos(6.0 * ang)
        # Formato de gota/figo: mais gordinho embaixo, afinando suavemente perto do talo.
        afinar = 1.0 - 0.22 * max(0.0, ly)
        return lx * fator * afinar, ly, lz * fator * afinar

    adicionar_esfera(m, (0.0, -0.008, 0.0), (0.058, 0.074, 0.056), cor_fruta,
                     lados=12, faixas=5, deform_fn=gomos)

    # Cabinho seco tortinho no topo (3 anéis × 4 lados = 24 tri)
    adicionar_tubo(
        m, [(0.0, 0.058, 0.0), (0.008, 0.080, 0.004), (0.020, 0.098, 0.010)],
        [0.009, 0.006, 0.004], lambda p, t=0.0, a=0.0: cor_fixa("fruta_talo"), lados=4,
    )
    return m


# ==================== Validação, Exportação e Conferência FBX ====================


def validar(obj):
    dados = obj.data
    dados.calc_loop_triangles()
    n = len(dados.loop_triangles)
    minimo, maximo = LIMITES[obj.name]
    assert minimo <= n <= maximo, f"{obj.name}: {n} tri fora do limite [{minimo}, {maximo}]"
    assert not obj.modifiers, obj.name + ": modificador pendente"
    assert obj.location.length == 0 and tuple(obj.scale) == (1.0, 1.0, 1.0), obj.name + ": transformada não aplicada"
    assert all(p.area > 1e-11 for p in dados.polygons), obj.name + ": face degenerada"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co), obj.name + ": coordenada não finita"
    assert len(dados.materials) == 1 and dados.materials[0].name == NOME_MATERIAL, obj.name + ": material inválido"
    assert dados.color_attributes.active_color is not None, obj.name + ": sem atributo de cor"

    # No Blender, Z corresponde ao Y (vertical) do Unity.
    if obj.name in OBJETOS_CHAO:
        min_y_unity = min(v.co.z for v in dados.vertices)
        assert abs(min_y_unity) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y_unity:.4f})"

    dimensoes_unity = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    print(
        f"VALIDADO {obj.name}: {n} tri; dimensões Unity XYZ={tuple(round(v, 3) for v in dimensoes_unity)}",
        flush=True,
    )
    return n


def exportar_conferir(obj):
    destino = MODELOS / (obj.name + ".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(destino), use_selection=True, object_types={"MESH"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True, use_tspace=False,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False, embed_textures=False,
        use_custom_props=False,
    )

    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=str(destino), colors_type="LINEAR")
    novos = list(set(bpy.data.objects) - anteriores)
    assert len(novos) == 1 and novos[0].type == "MESH", obj.name + ": reimportação inválida"
    novo = novos[0]

    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in obj.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in (novo.matrix_basis @ v.co)) for v in novo.data.vertices)
    assert len(esperados) == len(recebidos), obj.name + ": número de vértices alterado no FBX"
    assert all(
        abs(a - b) < 0.00003 for v, w in zip(esperados, recebidos) for a, b in zip(v, w)
    ), obj.name + ": escala ou eixos alterados no FBX"
    assert novo.location.length < 0.00001, obj.name + ": origem alterada no FBX"
    assert len(novo.data.polygons) == len(obj.data.polygons), obj.name + ": triângulos alterados no FBX"
    assert len(novo.data.materials) == 1, obj.name + ": slots de material alterados"

    cores = novo.data.color_attributes.active_color
    orig_cores = obj.data.color_attributes.active_color
    assert cores and len(cores.data) == len(orig_cores.data), obj.name + ": atributo de cor alterado"

    def contar(atributo):
        return Counter(tuple(round(c, 3) for c in d.color) for d in atributo.data)

    assert contar(cores) == contar(orig_cores), obj.name + ": cores de vértice alteradas no FBX"

    dados = novo.data
    bpy.data.objects.remove(novo, do_unlink=True)
    bpy.data.meshes.remove(dados)
    for mat in set(bpy.data.materials) - materiais_anteriores:
        if mat.users == 0:
            bpy.data.materials.remove(mat)

    print(f"FBX CONFERIDO: {obj.name} — escala, eixos, origem, triângulos e cores", flush=True)


# ==================== Prévias Workbench ====================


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


def renderizar(objetos):
    por_nome = {obj.name: obj for obj in objetos}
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
    cena.world.color = (0.56, 0.76, 0.87)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_Savana")
    camera = bpy.data.objects.new(dados_cam.name, dados_cam)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados_cam.type = "ORTHO"

    def esconder_todos():
        for obj in objetos:
            obj.hide_render = True
            obj.location = (0.0, 0.0, 0.0)
            obj.rotation_euler = (0.0, 0.0, 0.0)
            obj.scale = (1.0, 1.0, 1.0)

    def posicionar(nome, pos, rot=(0.0, 0.0, 0.0), esc=1.0):
        obj = por_nome[nome]
        obj.hide_render = False
        obj.location = pos
        obj.rotation_euler = rot
        obj.scale = (esc, esc, esc)

    # 1) savana_vegetacao.png — baobás, árvores secas, rochas e tufos de capim em escala relativa
    esconder_todos()
    posicionar("Baoba_A", (-6.2, 2.2, 0.0), (0.0, 0.0, 0.25))
    posicionar("Baoba_B", (-0.4, 2.5, 0.0), (0.0, 0.0, -0.35))
    posicionar("ArvoreSeca_A", (4.8, 1.8, 0.0), (0.0, 0.0, 0.20))
    posicionar("ArvoreSeca_B", (8.2, 1.4, 0.0), (0.0, 0.0, -0.30))
    posicionar("Rocha_A", (-5.8, -3.2, 0.0), (0.0, 0.0, 0.3))
    posicionar("Rocha_B", (-2.2, -3.0, 0.0), (0.0, 0.0, -0.2))
    posicionar("Rocha_C", (1.6, -3.2, 0.0), (0.0, 0.0, 0.4))
    posicionar("CapimSeco_A", (4.6, -3.4, 0.0), (0.0, 0.0, 0.0), 1.6)
    posicionar("CapimSeco_B", (6.8, -3.4, 0.0), (0.0, 0.0, 0.5), 1.6)
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (1.2, -22.0, 8.6)
    apontar(camera, (0.8, 0.0, 2.8))
    dados_cam.ortho_scale = 19.5
    cena.render.filepath = str(PREVIAS / "savana_vegetacao.png")
    print("Renderizando savana_vegetacao.png", flush=True)
    bpy.ops.render.render(write_still=True)

    # 2) savana_puzzles.png — Totem vazio, PinturaRupestre, 3 Pedras-Símbolo e Totem com pedra encaixada
    esconder_todos()
    posicionar("Totem", (-2.65, 0.2, 0.0), (0.0, 0.0, 0.20))
    posicionar("PinturaRupestre", (0.0, 0.4, 0.0), (0.0, 0.0, 0.0))
    # 3 pedras-símbolo em destaque na frente (ampliadas 2.0x só no catálogo)
    posicionar("PedraSimbolo_Sol", (-1.15, -1.55, 0.48), (0.0, 0.0, 0.0), 2.0)
    posicionar("PedraSimbolo_Lua", (0.00, -1.55, 0.48), (0.0, 0.0, 0.0), 2.0)
    posicionar("PedraSimbolo_Onda", (1.15, -1.55, 0.48), (0.0, 0.0, 0.0), 2.0)
    # Cópia do Totem à direita com PedraSimbolo_Sol encaixada na posição real Unity (0, 1.15, 0.23)
    copias = [
        _clonar_para_render(por_nome["Totem"], "Totem_ComPedra", (2.65, 0.2, 0.0), (0.0, 0.0, -0.22)),
        _clonar_para_render(
            por_nome["PedraSimbolo_Sol"], "Pedra_Encaixada",
            (2.65 - math.sin(-0.22) * (-0.23), 0.2 + math.cos(-0.22) * (-0.23), 1.15),
            (0.0, 0.0, -0.22),
        ),
    ]
    cena.render.resolution_x = 1900
    cena.render.resolution_y = 1050
    camera.location = (0.0, -11.0, 2.3)
    apontar(camera, (0.0, 0.0, 1.05))
    dados_cam.ortho_scale = 7.4
    cena.render.filepath = str(PREVIAS / "savana_puzzles.png")
    print("Renderizando savana_puzzles.png", flush=True)
    bpy.ops.render.render(write_still=True)
    for c in copias:
        bpy.data.objects.remove(c, do_unlink=True)

    # 3) savana_tesouro_itens.png — MonteDeTerra, Baú fechado, Baú aberto na dobradiça, Pá, Tocha, Fruta
    esconder_todos()
    posicionar("MonteDeTerra", (-2.35, 0.1, 0.0), (0.0, 0.0, 0.25))
    # Baú fechado no centro-esquerda
    posicionar("Bau_Base", (-0.65, 0.0, 0.0), (0.0, 0.0, 0.30))
    # Tampa montada na dobradiça Unity (0, 0.42, -0.28) -> Blender local (0, +0.28, +0.42)
    rot_fechado = 0.30
    posicionar(
        "Bau_Tampa",
        (-0.65 - math.sin(rot_fechado) * 0.28, math.cos(rot_fechado) * 0.28, 0.42),
        (0.0, 0.0, rot_fechado),
    )
    # Cópia do baú aberto (tampa girada -75° em X no pivô da dobradiça!)
    rot_aberto = -0.35
    copias = [
        _clonar_para_render(por_nome["Bau_Base"], "Bau_Base_Aberto", (0.85, 0.0, 0.0), (0.0, 0.0, rot_aberto)),
        _clonar_para_render(
            por_nome["Bau_Tampa"], "Bau_Tampa_Aberta",
            (0.85 - math.sin(rot_aberto) * 0.28, math.cos(rot_aberto) * 0.28, 0.42),
            (math.radians(-75.0), 0.0, rot_aberto),
        ),
    ]
    posicionar("Pa", (1.95, 0.0, 0.48), (0.0, 0.0, 0.35))
    posicionar("Tocha", (2.55, 0.0, 0.32), (0.0, 0.0, -0.25))
    posicionar("FrutaSeca", (2.55, -0.65, 0.24), (0.15, 0.25, 0.4), 2.8)
    cena.render.resolution_x = 1900
    cena.render.resolution_y = 1000
    camera.location = (0.3, -10.5, 4.4)
    apontar(camera, (0.2, 0.0, 0.45))
    dados_cam.ortho_scale = 6.6
    cena.render.filepath = str(PREVIAS / "savana_tesouro_itens.png")
    print("Renderizando savana_tesouro_itens.png", flush=True)
    bpy.ops.render.render(write_still=True)
    for c in copias:
        bpy.data.objects.remove(c, do_unlink=True)

    # 4) savana_ferramentas.png — Detalhe próximo de Pá, Tocha e FrutaSeca (cabo + lâmina + pano)
    esconder_todos()
    posicionar("Pa", (-0.52, 0.0, 0.28), (0.0, 0.0, 0.42))
    posicionar("Tocha", (0.22, 0.0, 0.14), (0.0, 0.0, -0.30))
    posicionar("FrutaSeca", (0.76, -0.10, 0.16), (0.15, 0.2, 0.35), 2.5)
    cena.render.resolution_x = 1500
    cena.render.resolution_y = 1050
    camera.location = (0.15, -5.2, 1.35)
    apontar(camera, (0.10, 0.0, 0.38))
    dados_cam.ortho_scale = 2.05
    cena.render.filepath = str(PREVIAS / "savana_ferramentas.png")
    print("Renderizando savana_ferramentas.png", flush=True)
    bpy.ops.render.render(write_still=True)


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
    bsdf.inputs["Roughness"].default_value = 0.88
    bsdf.inputs["Specular IOR Level"].default_value = 0.15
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

    construtores = (
        baoba_a, baoba_b,
        arvore_seca_a, arvore_seca_b,
        capim_seco_a, capim_seco_b,
        rocha_a, rocha_b, rocha_c,
        totem,
        pedra_simbolo_sol, pedra_simbolo_lua, pedra_simbolo_onda,
        pintura_rupestre,
        monte_de_terra,
        bau_base, bau_tampa,
        pa, tocha, fruta_seca,
    )
    objetos = [fn().objeto(material) for fn in construtores]
    bpy.context.view_layer.update()

    contagens = {}
    for obj in objetos:
        contagens[obj.name] = validar(obj)

    tri_bau = contagens["Bau_Base"] + contagens["Bau_Tampa"]
    assert tri_bau <= 600, f"Bau_Base + Bau_Tampa ultrapassou 600 tri ({tri_bau})"
    print(f"VALIDADO Bau completo (Base + Tampa): {tri_bau} tri (<= 600)", flush=True)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar_conferir(obj)

    renderizar(objetos)
    print(
        f"Concluído: {len(objetos)} FBX conferidos em {MODELOS.relative_to(RAIZ)} e 4 prévias Workbench.",
        flush=True,
    )


if __name__ == "__main__":
    executar()
