"""Fase E9 (Navio pirata tier 1): 18 modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  .\\ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_navio.py

Convenções:
- Coordenadas de construção em eixos Unity: X direita (estibordo), Y cima, Z frente (proa em +Z).
- 1 unidade = 1 metro.
- Pivôs:
  * NavioPequeno_Casco: na linha d'água (0, 0, 0) no centro; convés plano em y = 1.60 m.
  * NavioPequeno_Mastro: na base (0, 0, 0); encaixa em (0.00, 1.60, 0.00) do Casco.
  * NavioPequeno_Vela / VelaRasgada: no centro da verga (0, 0, 0); encaixa em (0.00, 6.00, 0.28) do Mastro.
  * BandeiraPirata / BandeiraBranca: na borda da haste (0, 0, 0), pano estende em -Z;
    encaixa em (0.00, 8.40, -0.09) do Mastro.
  * NavioPequeno_Leme / LemeQuebrado: no eixo vertical na linha d'água (0, 0, 0);
    encaixa em (0.00, 0.00, -6.22) do Casco.
  * CanhaoNavio / CanhaoNavioQuebrado: na base da carreta (0, 0, 0), cano em +Z;
    encaixa em (±1.68, 1.60, ±2.00) do Casco (rot Y = +90° estibordo, -90° bombordo).
  * EscadaCorda: no topo central (0, 0, 0), desce até y = -2.50 m, frente +Z;
    encaixa em (±2.54, 2.48, 0.00) do Casco (rot Y = +90° estibordo, -90° bombordo).
  * Prancha: na base central (0, 0, 0), 6.0 m ao longo de Z [-3.0, +3.0].
  * BauNavio_Base: na base (0, 0, 0); BauNavio_Tampa: na dobradiça (0, 0, 0),
    montar em (0.00, 0.44, -0.30) do BauNavio_Base.
  * BarrilNavio / CaixoteNavio / AnelImpacto: na base (0, 0, 0).
  * BalaCanhao: no centro (0, 0, 0).
- Material único "CorDeVertice" usando atributo de cor "Cor" (LINEAR).
- Só grava os 18 FBX em Jogo/Assets/_Projeto/Modelos/Navio e prévias em Arte/Fontes/Previas.
"""

from collections import Counter
import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Navio"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 260911
NOME_MATERIAL = "CorDeVertice"

# Constantes de encaixe (coordenadas locais Unity em metros)
Y_CONVES = 1.60
ENCAIXE_MASTRO = (0.00, Y_CONVES, 0.00)
ENCAIXE_VELA_NO_MASTRO = (0.00, 6.00, 0.28)
ENCAIXE_BANDEIRA_NO_MASTRO = (0.00, 8.40, -0.09)
ENCAIXE_LEME = (0.00, 0.00, -6.22)
ENCAIXES_CANHOES = (
    # (x, y, z, rot_y_graus)
    (1.68, Y_CONVES, 2.00, 90.0),    # Estibordo proa (+X)
    (1.68, Y_CONVES, -2.00, 90.0),   # Estibordo popa (+X)
    (-1.68, Y_CONVES, 2.00, -90.0),  # Bombordo proa (-X)
    (-1.68, Y_CONVES, -2.00, -90.0), # Bombordo popa (-X)
)
ENCAIXE_ESCADA_ESTIBORDO = (2.54, 2.48, 0.00, 90.0)
ENCAIXE_ESCADA_BOMBORDO = (-2.54, 2.48, 0.00, -90.0)
ENCAIXE_TAMPA_BAU = (0.00, 0.44, -0.30)

PALETA = {
    # Madeira escura envelhecida (casco, amurada, mastro, leme)
    "mad_casco_luz": "6E4E39",
    "mad_casco_base": "4F3627",
    "mad_casco_esc": "2E1F17",
    "mad_molhada": "221712",
    "mad_borda_luz": "856146",
    # Madeira do convés (ligeiramente mais clara/quente para leitura do piso)
    "conves_luz": "9B7552",
    "conves_base": "7D5B3E",
    "conves_esc": "563D29",
    # Madeira de props e carreta
    "mad_prop_luz": "8C5F3B",
    "mad_prop_base": "694429",
    "mad_prop_esc": "412918",
    "mad_carreta_luz": "7D5031",
    "mad_carreta_base": "5C3922",
    "mad_carreta_esc": "382113",
    "lasca_clara": "A88057",
    # Ferro grafite (canhão, cintas, bala, ferragens)
    "ferro_luz": "6B7580",
    "ferro_base": "414850",
    "ferro_esc": "22262B",
    # Lona bege suja (vela) e lona branca (bandeira branca)
    "lona_luz": "DFD2B8",
    "lona_base": "C2B294",
    "lona_sombra": "8B7B61",
    "lona_chamusco": "4B3E33",
    "branca_luz": "F2EEE3",
    "branca_base": "DCD6C8",
    "branca_sombra": "AAA293",
    # Vermelho desbotado (faixa pirata, detalhes das portinholas e vela)
    "vermelho_luz": "B84B3F",
    "vermelho_base": "8F352C",
    "vermelho_esc": "5C1F1A",
    # Latão envelhecido (fecho, molduras de popa, lanternas, anéis)
    "latao_luz": "DFB962",
    "latao_base": "B88E3D",
    "latao_esc": "785921",
    # Corda (escada e amarrações)
    "corda_luz": "D6BC8D",
    "corda_base": "B29768",
    "corda_esc": "786240",
    # Bandeira pirata e caveira
    "pirata_pano_luz": "343840",
    "pirata_pano_base": "212329",
    "pirata_pano_esc": "13151A",
    "caveira_luz": "F0E9D8",
    "caveira_base": "D5CBB7",
    # Janelas da cabine de popa
    "vidro_popa": "D6A24C",
    "vidro_popa_esc": "364752",
    # Branco puro (AnelImpacto para tingir no material)
    "branco": "FFFFFF",
}

# Limites (mínimo, máximo) de triângulos por modelo.
LIMITES = {
    "NavioPequeno_Casco": (1200, 6000),
    "NavioPequeno_Mastro": (400, 1500),
    "NavioPequeno_Vela": (120, 600),
    "NavioPequeno_VelaRasgada": (120, 600),
    "NavioPequeno_Leme": (150, 600),
    "NavioPequeno_LemeQuebrado": (140, 600),
    "CanhaoNavio": (280, 700),
    "CanhaoNavioQuebrado": (240, 700),
    "BandeiraPirata": (120, 300),
    "BandeiraBranca": (80, 300),
    "EscadaCorda": (160, 400),
    "Prancha": (60, 200),
    "BauNavio_Base": (140, 350),
    "BauNavio_Tampa": (120, 300),
    "BarrilNavio": (120, 300),
    "CaixoteNavio": (100, 250),
    "BalaCanhao": (32, 80),
    "AnelImpacto": (48, 120),
}

OBJETOS_BASE_ZERO = {
    "NavioPequeno_Mastro",
    "CanhaoNavio",
    "CanhaoNavioQuebrado",
    "Prancha",
    "BauNavio_Base",
    "BarrilNavio",
    "CaixoteNavio",
    "AnelImpacto",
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
        """Translada a malha em Y para apoiar exatamente em y = 0."""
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
    """Esfera fechada (manifold) com deformação opcional."""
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


def adicionar_bloco_8(m, face_a, face_b, cor_ou_fn):
    """Hexaedro fechado (12 tri) ligando dois quadriláteros (a0..a3) e (b0..b3)."""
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


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_ou_fn, escala_topo=1.0):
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
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices])
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn)


def adicionar_prisma_x(m, contorno_zy, dx0, dx1, cor_frente, cor_lado=None, onda_x_fn=None):
    """Extruda um polígono convexo 2D no plano ZY ao longo de X (opcionalmente seguindo onda_x_fn(z))."""
    k = len(contorno_zy)
    assert k >= 3
    vertices = []
    for z, y in contorno_zy:
        ox = onda_x_fn(z) if onda_x_fn else 0.0
        vertices.append((ox + dx0, y, z))
    for z, y in contorno_zy:
        ox = onda_x_fn(z) if onda_x_fn else 0.0
        vertices.append((ox + dx1, y, z))
    c_lado = cor_lado if cor_lado is not None else cor_frente
    faces = [tuple(reversed(range(k)))]
    cores = [cor_frente]
    for j in range(k):
        nxt = (j + 1) % k
        faces.append((j, nxt, k + nxt, k + j))
        cores.append(c_lado)
    faces.append(tuple(k + j for j in range(k)))
    cores.append(cor_frente)
    m.juntar_cor_face(vertices, faces, cores)


def adicionar_revolucao(m, perfis_r_eixo, lados, cor_fn, eixo_z=False,
                        origem=(0.0, 0.0, 0.0), rot_euler=(0.0, 0.0, 0.0), offset_ang=0.0):
    """Sólido de revolução fechado (manifold) sem transporte paralelo — suporta rebaixos internos."""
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
    """Toro poligonal fechado (manifold) girando seção (r, y) ao redor do eixo Y."""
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


def adicionar_grade_espessa(m, grade_frente, grade_tras, cor_fn):
    """Superfície fechada (manifold) de espessura fina a partir de duas grades r_n × c_n."""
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


def _rotacionar_ponto(p, origem, rot_euler):
    rot = Euler(rot_euler, "XYZ").to_matrix()
    o = Vector(origem)
    return tuple(rot @ (Vector(p) - o) + o)


# ==================== Helpers de cor compartilhados ====================


def _cor_madeira_casco(p, t=0.0, ang=0.0):
    # Abaixo da linha d'água (y < 0.05) escurece para madeira molhada.
    if p[1] < 0.08:
        t_molh = max(0.0, min(1.0, (p[1] + 1.35) / 1.43))
        rgb = misturar_rgb("mad_molhada", "mad_casco_esc", t_molh)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))
    return cor_gradiente(
        p, "mad_casco_base", "mad_casco_luz", "mad_casco_esc",
        y_ao_max=1.10, y_luz_ref=2.95,
        forca_ao=0.55, forca_luz=0.48, variacao=0.045, y_base=0.0,
    )


def _cor_conves(p):
    # Faixas sutis de tábuas longitudinais ao longo de X + sombra perto das amuradas.
    faixa = math.sin(p[0] * 11.5) * 0.06
    borda_esc = max(0.0, min(1.0, (abs(p[0]) - 1.55) / 1.0)) * 0.30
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
            y_ao_max=max(0.20, y_ref * 0.25), y_luz_ref=max(0.40, y_ref),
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


def _cor_madeira_carreta(y_base=0.0, y_ref=0.65):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "mad_carreta_base", "mad_carreta_luz", "mad_carreta_esc",
            y_ao_max=0.14, y_luz_ref=y_ref,
            forca_ao=0.52, forca_luz=0.42, variacao=0.04, y_base=y_base,
        )
    return fn


def _cor_corda(p, t=0.0, ang=0.0):
    rgb = misturar_rgb("corda_esc", "corda_luz", 0.50 + 0.34 * math.sin(ang + p[1] * 4.0))
    delta = ruido_vertice(p, 0.04)
    return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))


# ==================== 1. NavioPequeno_Casco ====================


def navio_pequeno_casco():
    """Casco pirata tier 1 (~14.0 m × 5.0 m, borda livre 1.60 m, convés plano, 4 portinholas)."""
    m = MalhaNavio("NavioPequeno_Casco", suavizar=True, angulo_vivo=38.0)

    # Estações longitudinais (popa i=0 até proa i=10):
    # (z_conves, z_agua, z_fundo, mb_conves, mb_agua, mb_fundo, y_fundo, y_amurada)
    estacoes = (
        (-6.12, -5.98, -5.78, 1.72, 1.54, 0.86, -0.95, 2.98),  # 0: espelho de popa
        (-5.00, -4.96, -4.92, 2.08, 1.96, 1.16, -1.18, 2.74),  # 1: popa
        (-3.60, -3.60, -3.60, 2.34, 2.28, 1.40, -1.32, 2.54),  # 2: transição popa
        (-2.45, -2.45, -2.45, 2.46, 2.44, 1.52, -1.35, 2.52),  # 3: portinhola traseira (início)
        (-1.55, -1.55, -1.55, 2.50, 2.49, 1.56, -1.35, 2.52),  # 4: portinhola traseira (fim)
        (0.00, 0.00, 0.00, 2.52, 2.52, 1.58, -1.35, 2.52),     # 5: centro (mastro e escada)
        (1.55, 1.55, 1.55, 2.48, 2.47, 1.52, -1.35, 2.52),     # 6: portinhola dianteira (início)
        (2.45, 2.45, 2.45, 2.40, 2.36, 1.42, -1.32, 2.52),     # 7: portinhola dianteira (fim)
        (3.80, 3.74, 3.66, 2.02, 1.90, 1.04, -1.20, 2.64),     # 8: proa larga
        (5.20, 5.04, 4.82, 1.24, 1.06, 0.46, -0.96, 2.78),     # 9: proa afilando
        (6.55, 6.12, 5.55, 0.16, 0.10, 0.05, -0.58, 2.92),     # 10: bico da proa
    )

    # ---- 1.1 Corpo fechado principal do casco (obra viva + costado + convés PLANO em y=1.60) ----
    # Cada anel tem 14 vértices: 0=quilha, 1..5=bombordo até borda do convés,
    # 6..8=interior plano do convés (y=1.60), 9..13=estibordo descendo até quilha.
    n_est = len(estacoes)
    n_anel = 14
    verts = []
    cores = []
    for zc, za, zf, mbc, mba, mbf, yf, _ya in estacoes:
        zm = 0.5 * (za + zc)
        anel = (
            (0.0, yf, zf),                        # 0: fundo central
            (-mbf, yf + 0.16, zf),                # 1: bojo inf bombordo
            (-mba * 0.94, -0.45, za),             # 2: obra viva bombordo
            (-mba, 0.00, za),                     # 3: linha d'água bombordo
            (-mbc * 1.02, 0.85, zm),              # 4: costado bojo bombordo
            (-mbc, Y_CONVES, zc),                 # 5: borda convés bombordo
            (-mbc * 0.50, Y_CONVES, zc),          # 6: convés plano (-50%)
            (0.0, Y_CONVES, zc),                  # 7: convés plano (centro)
            (mbc * 0.50, Y_CONVES, zc),           # 8: convés plano (+50%)
            (mbc, Y_CONVES, zc),                  # 9: borda convés estibordo
            (mbc * 1.02, 0.85, zm),               # 10: costado bojo estibordo
            (mba, 0.00, za),                      # 11: linha d'água estibordo
            (mba * 0.94, -0.45, za),              # 12: obra viva estibordo
            (mbf, yf + 0.16, zf),                 # 13: bojo inf estibordo
        )
        for idx_v, p in enumerate(anel):
            verts.append(p)
            if 5 <= idx_v <= 9:
                cores.append(_cor_conves(p))
            else:
                cores.append(_cor_madeira_casco(p))

    # Centros para fechar popa (i=0) e proa (i=10) em triângulos planos limpos
    idx_centro_popa = len(verts)
    p_popa = (0.0, 0.45, -6.02)
    verts.append(p_popa)
    cores.append(_cor_madeira_casco(p_popa))

    idx_centro_proa = len(verts)
    p_proa = (0.0, 0.60, 6.22)
    verts.append(p_proa)
    cores.append(_cor_madeira_casco(p_proa))

    faces = []
    # Tampo popa
    for j in range(n_anel):
        k = (j + 1) % n_anel
        faces.append((idx_centro_popa, k, j))
    # Tubo longitudinal
    for i in range(n_est - 1):
        a0 = i * n_anel
        a1 = (i + 1) * n_anel
        for j in range(n_anel):
            k = (j + 1) % n_anel
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    # Tampo proa
    ult = (n_est - 1) * n_anel
    for j in range(n_anel):
        k = (j + 1) % n_anel
        faces.append((ult + j, ult + k, idx_centro_proa))

    m.juntar_cores_vertice(verts, faces, cores)

    # ---- 1.2 Amuradas laterais com 4 PORTINHOLAS REAIS (trechos i=3 e i=6) ----
    esp_amurada = 0.20
    cor_borda = lambda p: cor_gradiente(
        p, "mad_borda_luz", "conves_luz", "mad_casco_esc",
        y_ao_max=1.90, y_luz_ref=3.00, forca_ao=0.35, forca_luz=0.45, variacao=0.04, y_base=1.50,
    )
    cor_fer = _cor_ferro(0.0, 3.0)
    cor_lat = _cor_latao(0.0, 3.0)
    cor_verm = _cor_vermelho(0.5, 2.8)

    def _secao_amurada(i, lado, y0, y1, recuo_ext=0.0, esp=esp_amurada):
        zc, _za, _zf, mbc, _mba, _mbf, _yf, _ya = estacoes[i]
        # Inclina levemente para fora na ponta da proa/popa para estilo pirata
        abert = 0.04 * (y1 - Y_CONVES)
        x_ext = lado * (mbc + abert + recuo_ext)
        x_int = lado * max(0.02, mbc - esp + abert * 0.5)
        return (
            (x_ext, y0, zc),
            (x_ext, y1, zc),
            (x_int, y1, zc),
            (x_int, y0, zc),
        )

    for lado in (-1.0, 1.0):
        for i in range(n_est - 1):
            ya0 = estacoes[i][7]
            ya1 = estacoes[i + 1][7]
            if i in (3, 6):
                # Portinhola aberta: peitoril (1.56..1.80) + verga superior (2.46..2.54)
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, Y_CONVES - 0.04, 1.80),
                    _secao_amurada(i + 1, lado, Y_CONVES - 0.04, 1.80),
                    _cor_madeira_casco,
                )
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, 2.46, ya0),
                    _secao_amurada(i + 1, lado, 2.46, ya1),
                    _cor_madeira_casco,
                )
                # Moldura vermelha desbotada e tampa da portinhola aberta para cima
                zc0 = estacoes[i][0]
                zc1 = estacoes[i + 1][0]
                z_mid = 0.5 * (zc0 + zc1)
                mb_mid = 0.5 * (estacoes[i][3] + estacoes[i + 1][3])
                x_ext = lado * (mb_mid + 0.04)
                # 2 ombreiras verticais
                for zp in (zc0 + 0.03, zc1 - 0.03):
                    adicionar_caixa(m, (x_ext - lado * 0.08, 2.13, zp), (0.24, 0.68, 0.07), cor_verm)
                # Tampa aberta para cima/fora (~108° da posição fechada, 18° acima da horizontal)
                tampa_ang_z = -lado * math.radians(72.0)
                tampa_c = (x_ext + lado * 0.295, 2.58, z_mid)
                adicionar_caixa(m, tampa_c, (0.06, 0.62, 0.86), _cor_madeira_casco, (0.0, 0.0, tampa_ang_z))
                # 2 dobradiças/cintas de ferro sobre a tampa
                for dz in (-0.24, 0.24):
                    adicionar_caixa(
                        m,
                        (tampa_c[0] + lado * 0.012, tampa_c[1] + 0.025, z_mid + dz),
                        (0.08, 0.58, 0.06), cor_fer, (0.0, 0.0, tampa_ang_z),
                    )
            else:
                adicionar_bloco_8(
                    m,
                    _secao_amurada(i, lado, Y_CONVES - 0.04, ya0),
                    _secao_amurada(i + 1, lado, Y_CONVES - 0.04, ya1),
                    _cor_madeira_casco,
                )

            # Corrimão / borda superior mais larga e clara percorrendo toda a crista
            adicionar_bloco_8(
                m,
                _secao_amurada(i, lado, ya0 - 0.02, ya0 + 0.09, recuo_ext=0.05, esp=esp_amurada + 0.07),
                _secao_amurada(i + 1, lado, ya1 - 0.02, ya1 + 0.09, recuo_ext=0.05, esp=esp_amurada + 0.07),
                cor_borda,
            )

        # Balizas (costelas internas de reforço no convés)
        for i in (1, 2, 3, 4, 5, 6, 7, 8):
            zc, _za, _zf, mbc, _mba, _mbf, _yf, ya = estacoes[i]
            x_bal = lado * (mbc - esp_amurada - 0.04)
            h_bal = (ya - Y_CONVES) - 0.04
            adicionar_caixa(m, (x_bal, Y_CONVES + h_bal * 0.5, zc), (0.12, h_bal, 0.14), cor_borda)

    # ---- 1.3 Amurada da popa (espelho de popa elevado com coroamento em arco) ----
    z_popa = estacoes[0][0]
    mb_popa = estacoes[0][3]
    ya_popa = estacoes[0][7]
    adicionar_caixa(m, (0.0, (Y_CONVES + ya_popa) * 0.5, z_popa + 0.08), (mb_popa * 2.06, ya_popa - Y_CONVES + 0.06, 0.24), _cor_madeira_casco)
    # Coroamento superior em arco suave + friso de latão
    adicionar_caixa(m, (0.0, ya_popa + 0.10, z_popa + 0.06), (mb_popa * 2.18, 0.14, 0.30), cor_borda)
    adicionar_caixa(m, (0.0, ya_popa + 0.20, z_popa + 0.04), (mb_popa * 1.40, 0.12, 0.24), cor_verm)
    adicionar_caixa(m, (0.0, ya_popa + 0.26, z_popa + 0.02), (mb_popa * 1.46, 0.05, 0.28), cor_lat)

    # ---- 1.4 Espelho de popa trabalhado: 3 janelas da cabine + 2 lanternas de latão + gonzos do leme ----
    for jx in (-0.78, 0.0, 0.78):
        # Moldura de madeira/latão + vidro âmbar escuro
        adicionar_caixa(m, (jx, 2.24, z_popa - 0.06), (0.50, 0.58, 0.09), cor_lat)
        adicionar_caixa(m, (jx, 2.24, z_popa - 0.09), (0.36, 0.44, 0.06), cor_fixa("vidro_popa"))
        # Gradeado em cruz na janela
        adicionar_caixa(m, (jx, 2.24, z_popa - 0.115), (0.38, 0.045, 0.03), cor_fixa("mad_casco_esc"))
        adicionar_caixa(m, (jx, 2.24, z_popa - 0.115), (0.045, 0.46, 0.03), cor_fixa("mad_casco_esc"))

    # 2 lanternas estilizadas nos cantos superiores da popa
    for sx in (-1.0, 1.0):
        lx = sx * (mb_popa + 0.06)
        lz = z_popa - 0.12
        # Suporte de ferro
        adicionar_caixa(m, (lx, ya_popa + 0.06, lz + 0.10), (0.08, 0.08, 0.24), cor_fer)
        # Corpo hexagonal da lanterna em vidro + tampa/base em latão
        cont_lan = [(lx + 0.12 * math.cos(math.tau * j / 6), lz + 0.12 * math.sin(math.tau * j / 6)) for j in range(6)]
        adicionar_prisma_y(m, cont_lan, ya_popa + 0.10, ya_popa + 0.18, cor_lat, escala_topo=1.10)
        adicionar_prisma_y(m, cont_lan, ya_popa + 0.18, ya_popa + 0.48, cor_fixa("vidro_popa"), escala_topo=1.12)
        adicionar_prisma_y(m, cont_lan, ya_popa + 0.48, ya_popa + 0.64, cor_lat, escala_topo=0.35)

    # 2 gonzos/suportes de ferro no cadaste para receber o NavioPequeno_Leme em z = -6.22
    for gy in (-0.45, 0.65, 1.55):
        adicionar_caixa(m, (0.0, gy, -6.08), (0.20, 0.10, 0.28), cor_fer)

    # ---- 1.5 Cintas externas (verdugos) e faixa vermelha desbotada ao longo do costado ----
    for lado in (-1.0, 1.0):
        for i in range(n_est - 1):
            zc0, za0, _zf0, mbc0, mba0, _mbf0, _yf0, _ya0 = estacoes[i]
            zc1, za1, _zf1, mbc1, mba1, _mbf1, _yf1, _ya1 = estacoes[i + 1]
            zm0 = 0.5 * (za0 + zc0)
            zm1 = 0.5 * (za1 + zc1)
            # Faixa vermelha desbotada logo abaixo do nível do convés (y = 1.24..1.58)
            fa0 = (
                (lado * (mbc0 * 1.01 + 0.045), 1.24, 0.45 * zm0 + 0.55 * zc0),
                (lado * (mbc0 * 1.00 + 0.045), 1.58, zc0),
                (lado * (mbc0 * 0.95), 1.58, zc0),
                (lado * (mbc0 * 0.95), 1.24, 0.45 * zm0 + 0.55 * zc0),
            )
            fa1 = (
                (lado * (mbc1 * 1.01 + 0.045), 1.24, 0.45 * zm1 + 0.55 * zc1),
                (lado * (mbc1 * 1.00 + 0.045), 1.58, zc1),
                (lado * (mbc1 * 0.95), 1.58, zc1),
                (lado * (mbc1 * 0.95), 1.24, 0.45 * zm1 + 0.55 * zc1),
            )
            adicionar_bloco_8(m, fa0, fa1, cor_verm)

            # Cinta escura saliente (verdugo) na altura y = 0.55..0.72
            vb0 = (
                (lado * (mba0 * 1.02 + 0.05), 0.55, zm0),
                (lado * (mbc0 * 1.02 + 0.05), 0.72, zm0),
                (lado * (mbc0 * 0.95), 0.72, zm0),
                (lado * (mba0 * 0.95), 0.55, zm0),
            )
            vb1 = (
                (lado * (mba1 * 1.02 + 0.05), 0.55, zm1),
                (lado * (mbc1 * 1.02 + 0.05), 0.72, zm1),
                (lado * (mbc1 * 0.95), 0.72, zm1),
                (lado * (mba1 * 0.95), 0.55, zm1),
            )
            adicionar_bloco_8(m, vb0, vb1, cor_fixa("mad_casco_esc"))

    # ---- 1.6 Quilha, cadaste, roda de proa e gurupés (silhueta forte de 30–200 m!) ----
    # Quilha correndo por baixo do casco de popa à proa
    pts_quilha = [
        (0.0, -1.05, -5.88),
        (0.0, -1.36, -3.50),
        (0.0, -1.42, 0.00),
        (0.0, -1.34, 3.50),
        (0.0, -0.82, 5.42),
        (0.0, 0.45, 6.26),
        (0.0, 1.72, 6.66),
        (0.0, 2.98, 6.90),
    ]
    raios_quilha = [
        (0.14, 0.16), (0.15, 0.18), (0.15, 0.18), (0.15, 0.18),
        (0.14, 0.18), (0.13, 0.17), (0.13, 0.16), (0.10, 0.14),
    ]
    adicionar_tubo(m, pts_quilha, raios_quilha, _cor_madeira_casco, lados=6, eixo=(1, 0, 0))

    # Cadaste vertical traseiro (liga a quilha ao espelho de popa)
    adicionar_caixa(m, (0.0, 0.30, -5.94), (0.24, 2.55, 0.28), cor_fixa("mad_casco_esc"))

    # Ornamento de proa em latão + ferro (embaixo do gurupés)
    adicionar_caixa(m, (0.0, 2.48, 6.82), (0.24, 0.55, 0.30), cor_lat, (-0.28, 0.0, 0.0))

    # Gurupés (pau-de-bujarrona) saindo da proa até z = +7.82 (comprimento total ~14.0 m)
    pts_gurupes = [
        (0.0, 2.28, 5.10),
        (0.0, 2.74, 6.08),
        (0.0, 3.18, 7.02),
        (0.0, 3.56, 7.82),
    ]
    adicionar_tubo(m, pts_gurupes, [0.15, 0.13, 0.10, 0.06], _cor_madeira_casco, lados=8)
    # 2 cintas de ferro no gurupés
    for gp in ((0.0, 2.86, 6.32), (0.0, 3.24, 7.14)):
        adicionar_caixa(m, gp, (0.27, 0.27, 0.12), cor_fer, (-0.42, 0.0, 0.0))
    # Pequena verga de proa (cevadera) cruzada no gurupés — ótima silhueta de frente e de lado!
    adicionar_tubo(
        m,
        [(-0.92, 3.16, 7.04), (0.0, 3.18, 7.04), (0.92, 3.16, 7.04)],
        [0.035, 0.058, 0.035], _cor_madeira_casco, lados=6, eixo=(0, 1, 0),
    )

    # 2 escovéns (olhos de âncora em latão) nos flancos da proa
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.48, 1.98, 4.90), (0.14, 0.26, 0.26), cor_lat, (0.0, sx * 0.45, 0.0))
        adicionar_caixa(m, (sx * 1.51, 1.98, 4.90), (0.12, 0.12, 0.12), cor_fixa("ferro_esc"), (0.0, sx * 0.45, 0.0))

    # ---- 1.7 Detalhes sutis do convés (mantendo piso PLANO e caminhável em y=1.60) ----
    # Carlinga/anel baixo no centro (0, 1.60, 0) onde encaixa o NavioPequeno_Mastro
    cont_carl = [(0.36 * math.cos(math.tau * j / 8), 0.36 * math.sin(math.tau * j / 8)) for j in range(8)]
    adicionar_prisma_y(m, cont_carl, Y_CONVES - 0.02, Y_CONVES + 0.08, cor_fer, escala_topo=0.92)

    # Escotilha de carga rasa na proa (altura 0.05 m: não impede caminhada)
    adicionar_caixa(m, (0.0, Y_CONVES + 0.025, 3.55), (1.28, 0.05, 1.18), cor_fixa("mad_casco_esc"))
    adicionar_caixa(m, (0.0, Y_CONVES + 0.035, 3.55), (1.06, 0.04, 0.96), cor_fixa("mad_molhada"))
    for dz in (-0.28, 0.0, 0.28):
        adicionar_caixa(m, (0.0, Y_CONVES + 0.052, 3.55 + dz), (1.08, 0.022, 0.06), cor_borda)

    # 4 cabeços de amarração de ferro encostados na borda interna da amurada
    for sx in (-1.0, 1.0):
        for cz in (-3.60, 3.40):
            mb = 2.02 if cz > 0 else 2.04
            adicionar_caixa(m, (sx * mb, Y_CONVES + 0.14, cz), (0.14, 0.28, 0.14), cor_fer)
            adicionar_caixa(m, (sx * mb, Y_CONVES + 0.29, cz), (0.18, 0.06, 0.24), cor_fer)

    return m


# ==================== 2. NavioPequeno_Mastro ====================


def navio_pequeno_mastro():
    """Mastro principal + verga + cesto da gávea; pivô na base (0,0,0); encaixa em (0, 1.60, 0)."""
    m = MalhaNavio("NavioPequeno_Mastro", suavizar=True, angulo_vivo=38.0)

    def cor_mad(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "mad_casco_base", "mad_borda_luz", "mad_casco_esc",
            y_ao_max=0.90, y_luz_ref=8.80,
            forca_ao=0.55, forca_luz=0.45, variacao=0.045, y_base=0.0,
        )

    cor_fer = _cor_ferro(0.0, 9.0)
    cor_lat = _cor_latao(0.0, 9.2)

    # 1. Tronco principal do mastro (y = 0.00..9.05; 8 anéis × 8 lados = 128 tri)
    pts_mastro = [
        (0.0, 0.00, 0.0),
        (0.0, 1.20, 0.0),
        (0.0, 2.80, 0.0),
        (0.0, 4.50, 0.0),
        (0.0, 6.00, 0.0),
        (0.0, 6.80, 0.0),
        (0.0, 8.00, 0.0),
        (0.0, 9.05, 0.0),
    ]
    raios_mastro = [0.24, 0.22, 0.20, 0.18, 0.16, 0.15, 0.12, 0.075]
    adicionar_tubo(m, pts_mastro, raios_mastro, cor_mad, lados=8, fechar_polos=False)

    # 4 cintas/aros de ferro grafite ao longo do tronco (4 × 48 = 192 tri)
    for cy, cr in ((0.45, 0.245), (2.40, 0.215), (4.60, 0.190), (7.65, 0.138)):
        secao = ((cr - 0.02, -0.06), (cr + 0.025, 0.0), (cr - 0.02, 0.06))
        adicionar_anel_fechado(m, secao, 8, cor_fer, centro=(0.0, cy, 0.0))

    # 2. Verga principal horizontal (em y = 6.00, z = +0.28, largura 6.20 m; 7×8 = 112 tri)
    y_verga = ENCAIXE_VELA_NO_MASTRO[1]
    z_verga = ENCAIXE_VELA_NO_MASTRO[2]
    pts_verga = [
        (-3.10, y_verga - 0.04, z_verga),
        (-2.20, y_verga - 0.01, z_verga),
        (-1.10, y_verga, z_verga),
        (0.00, y_verga, z_verga),
        (1.10, y_verga, z_verga),
        (2.20, y_verga - 0.01, z_verga),
        (3.10, y_verga - 0.04, z_verga),
    ]
    raios_verga = [0.055, 0.090, 0.115, 0.130, 0.115, 0.090, 0.055]
    adicionar_tubo(m, pts_verga, raios_verga, cor_mad, lados=8, eixo=(0, 1, 0), fechar_polos=True)

    # Amarração central da verga ao mastro (bloco de ferro + corda cruzada)
    adicionar_caixa(m, (0.0, y_verga, z_verga * 0.55), (0.34, 0.30, 0.42), cor_fer)
    for ang_z in (-0.52, 0.52):
        adicionar_caixa(m, (0.0, y_verga, z_verga * 0.52), (0.42, 0.09, 0.46), _cor_corda, (0.0, 0.0, ang_z))
    # 2 ponteiras de ferro nas extremidades da verga
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 2.92, y_verga - 0.03, z_verga), (0.16, 0.15, 0.15), cor_fer)

    # 3. Cesto da gávea (y = 6.55..7.35, octogonal robusto com guarda-corpo)
    y_cesto = 6.58
    # 2 travessas em cruz (vaus) sustentando o cesto
    adicionar_caixa(m, (0.0, y_cesto - 0.09, 0.0), (1.36, 0.14, 0.16), cor_mad)
    adicionar_caixa(m, (0.0, y_cesto - 0.09, 0.0), (0.16, 0.14, 1.36), cor_mad)
    # Plataforma octogonal do cesto (28 tri)
    r_cesto = 0.78
    cont_cesto = [(r_cesto * math.cos(math.tau * j / 8 + math.pi / 8),
                   r_cesto * math.sin(math.tau * j / 8 + math.pi / 8)) for j in range(8)]
    adicionar_prisma_y(m, cont_cesto, y_cesto - 0.02, y_cesto + 0.08, _cor_conves, escala_topo=1.02)

    # 8 postes inclinados do guarda-corpo + anel intermediário + anel superior
    for j in range(8):
        ang = math.tau * j / 8 + math.pi / 8
        ca, sa = math.cos(ang), math.sin(ang)
        px, pz = (r_cesto - 0.04) * ca, (r_cesto - 0.04) * sa
        adicionar_caixa(
            m, (px * 1.05, y_cesto + 0.44, pz * 1.05), (0.09, 0.74, 0.09),
            cor_mad, (0.0, -ang, 0.0),
        )
    # 2 anéis horizontais do guarda-corpo do cesto (madeira + aro de ferro no topo)
    secao_meio = ((r_cesto - 0.01, -0.09), (r_cesto + 0.07, -0.09), (r_cesto + 0.07, 0.09), (r_cesto - 0.01, 0.09))
    adicionar_anel_fechado(m, secao_meio, 8, cor_mad, centro=(0.0, y_cesto + 0.36, 0.0), offset_ang=math.pi / 8)
    secao_topo = ((r_cesto + 0.01, -0.06), (r_cesto + 0.12, -0.06), (r_cesto + 0.12, 0.06), (r_cesto + 0.01, 0.06))
    adicionar_anel_fechado(m, secao_topo, 8, cor_fer, centro=(0.0, y_cesto + 0.76, 0.0), offset_ang=math.pi / 8)

    # 4. Cabos de apoio (amantilhos ligando o topo do mastro às pontas da verga)
    for sx in (-1.0, 1.0):
        adicionar_tubo(
            m,
            [(sx * 0.11, 7.62, 0.04), (sx * 1.38, 6.84, 0.16), (sx * 2.65, y_verga + 0.04, z_verga)],
            [0.024, 0.022, 0.024], _cor_corda, lados=4, fechar_polos=False,
        )

    # 5. Bola / ponteira de latão no tope do mastro (y = 9.12) + suporte da bandeira
    adicionar_esfera(m, (0.0, 9.14, 0.0), (0.12, 0.12, 0.12), cor_lat, lados=8, faixas=4)
    # 2 argolas pequenas em z = -0.09 para a haste da bandeira (y = 8.40 ± 0.40)
    for by in (ENCAIXE_BANDEIRA_NO_MASTRO[1] - 0.40, ENCAIXE_BANDEIRA_NO_MASTRO[1] + 0.40):
        adicionar_caixa(m, (0.0, by, -0.09), (0.06, 0.05, 0.12), cor_fer)

    m.assentar_base()
    return m


# ==================== 3. NavioPequeno_Vela ====================


def navio_pequeno_vela():
    """Vela inteira de lona bege suja (pivô na verga y=0; desce até y=-4.05); pronta p/ shader."""
    m = MalhaNavio("NavioPequeno_Vela", suavizar=True, angulo_vivo=48.0)

    r_n, c_n = 8, 11
    altura = 4.05
    larg_topo = 5.65
    esp = 0.042

    def cor_vela(p):
        # u = 0 na verga, 1 na borda inferior
        u = max(0.0, min(1.0, -p[1] / altura))
        # Faixa decorativa vermelha desbotada horizontal no terço inferior da vela
        if 0.62 <= u <= 0.77:
            rgb = misturar_rgb("vermelho_base", "vermelho_esc", 0.25 + 0.25 * abs(p[0]) / 2.9)
        else:
            # Sombra perto da verga e nas costuras verticais das lonas
            if u < 0.20:
                rgb = misturar_rgb("lona_sombra", "lona_base", u / 0.20)
            else:
                rgb = misturar_rgb("lona_base", "lona_luz", math.sin(u * math.pi) * 0.55)
            costura = 0.045 * math.cos(p[0] * 4.5)
            rgb = (rgb[0] * (1.0 + costura), rgb[1] * (1.0 + costura), rgb[2] * (1.0 + costura))
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    grade_f = []
    grade_t = []
    for r in range(r_n):
        v = r / (r_n - 1)  # 0=topo (verga), 1=baixo
        y = -v * altura
        # Ligeiro abaulamento lateral no meio e pequeno recorte arqueado embaixo
        larg = larg_topo * (1.0 + 0.05 * math.sin(v * math.pi) - 0.04 * v)
        grade_f_l = []
        grade_t_l = []
        for c in range(c_n):
            u = (c / (c_n - 1)) * 2.0 - 1.0  # -1..+1
            x = u * (larg * 0.5)
            # Borda inferior levemente arqueada no centro (permite ver o horizonte!)
            y_curv = y + (0.28 * (1.0 - u * u) if v > 0.6 else 0.0) * max(0.0, (v - 0.6) / 0.4)
            # Enfunamento clássico de vela cheia de vento para +Z
            enfun = 0.78 * math.sin(v * math.pi) * (1.0 - 0.28 * u * u) + 0.22 * v
            grade_f_l.append((x, y_curv, enfun + esp * 0.5))
            grade_t_l.append((x, y_curv, enfun - esp * 0.5))
        grade_f.append(grade_f_l)
        grade_t.append(grade_t_l)

    adicionar_grade_espessa(m, grade_f, grade_t, cor_vela)

    # 4 amarrações curtas de corda prendendo a vela na verga (4 × 12 = 48 tri)
    for ax in (-2.45, -0.85, 0.85, 2.45):
        adicionar_caixa(m, (ax, 0.01, -0.02), (0.09, 0.14, 0.16), _cor_corda)

    return m


# ==================== 4. NavioPequeno_VelaRasgada ====================


def navio_pequeno_vela_rasgada():
    """Vela rasgada em farrapos pendurados da verga (pivô na verga y=0; para mastro destruído)."""
    m = MalhaNavio("NavioPequeno_VelaRasgada", suavizar=True, angulo_vivo=45.0)

    esp = 0.038

    def cor_farrapo(p, comp_tira):
        u = max(0.0, min(1.0, -p[1] / max(0.2, comp_tira)))
        if u > 0.76:
            rgb = misturar_rgb("lona_sombra", "lona_chamusco", (u - 0.76) / 0.24)
        elif 0.52 <= u <= 0.66 and comp_tira > 2.2:
            rgb = misturar_rgb("vermelho_base", "vermelho_esc", 0.50)
        else:
            rgb = misturar_rgb("lona_sombra", "lona_base", 0.65 - 0.35 * u)
        delta = ruido_vertice(p, 0.055)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # 1. Faixa rasgada presa ao longo da verga (r=3 × c=8 -> 92 tri)
    r_n, c_n = 3, 8
    gf, gt = [], []
    alt_borda = (0.48, 0.32, 0.56, 0.28, 0.44, 0.60, 0.34, 0.50)
    for r in range(r_n):
        v = r / (r_n - 1)
        l_f, l_t = [], []
        for c in range(c_n):
            u = c / (c_n - 1)
            x = -2.80 + 5.60 * u
            y = -v * alt_borda[c]
            z = 0.06 * v + 0.04 * math.sin(u * 9.0) * v
            l_f.append((x, y, z + esp * 0.5))
            l_t.append((x, y, z - esp * 0.5))
        gf.append(l_f)
        gt.append(l_t)
    adicionar_grade_espessa(m, gf, gt, lambda p: cor_farrapo(p, 0.60))

    # 2. 5 tiras / farrapos rasgados de comprimentos irregulares (5 × 56 = 280 tri)
    # (x_centro, largura_topo, comprimento, desvio_x_ponta, z_balanco)
    farrapos = (
        (-2.22, 0.92, 2.75, -0.18, 0.26),
        (-1.12, 0.86, 1.55, 0.14, 0.18),
        (0.05, 1.04, 3.15, -0.10, 0.34),
        (1.22, 0.78, 1.85, 0.20, 0.22),
        (2.26, 0.88, 2.50, 0.16, 0.28),
    )
    for xc, larg0, comp, dx_ponta, zb in farrapos:
        tr, tc = 5, 3
        tf, tt = [], []
        for r in range(tr):
            v = r / (tr - 1)
            y = -0.18 - v * (comp - 0.18)
            # Afina de forma irregular até uma ponta estreita (nunca zero -> sem face degenerada)
            larg = max(0.07, larg0 * (1.0 - 0.88 * (v ** 1.25)))
            cx_v = xc + dx_ponta * (v ** 1.4) + 0.06 * math.sin(v * 5.0 + xc)
            z_v = zb * math.sin(v * math.pi * 0.85) + 0.08 * v
            lf, lt = [], []
            for c in range(tc):
                s = c - 1.0  # -1, 0, +1
                x = cx_v + s * (larg * 0.5)
                lf.append((x, y, z_v + esp * 0.5))
                lt.append((x, y, z_v - esp * 0.5))
            tf.append(lf)
            tt.append(lt)
        adicionar_grade_espessa(m, tf, tt, lambda p, cp=comp: cor_farrapo(p, cp))

    # 4 amarrações curtas na verga (48 tri)
    for ax in (-2.45, -0.85, 0.85, 2.45):
        adicionar_caixa(m, (ax, 0.01, -0.02), (0.09, 0.14, 0.16), _cor_corda)

    return m


# ==================== 5. NavioPequeno_Leme ====================


def navio_pequeno_leme():
    """Leme robusto na popa com pivô no eixo vertical (0,0,0) na linha d'água (gira em Y)."""
    m = MalhaNavio("NavioPequeno_Leme", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro(-1.1, 2.6)
    cor_lat = _cor_latao(1.5, 2.8)
    cor_verm = _cor_vermelho(0.5, 2.4)

    # 1. Eixo principal vertical (madre do leme) exatamente em x=0, z=0 (6 anéis × 8 lados = 96 tri)
    pts_eixo = [
        (0.0, -1.08, 0.0),
        (0.0, -0.40, 0.0),
        (0.0, 0.40, 0.0),
        (0.0, 1.30, 0.0),
        (0.0, 2.15, 0.0),
        (0.0, 2.55, 0.0),
    ]
    adicionar_tubo(m, pts_eixo, [0.11, 0.12, 0.12, 0.115, 0.11, 0.095], _cor_madeira_casco, lados=8, fechar_polos=False)

    # 2. Pá do leme estendendo-se para -Z (perfil clássico largo embaixo, afinando em cima)
    # Construída em 3 faixas fechadas (bloco_8) para perfil curvo elegante e 100% manifold (36 tri)
    faixas_pa = (
        # (y, z_tras, meia_esp)
        (-1.02, -1.28, 0.095),
        (-0.20, -1.36, 0.105),
        (0.90, -1.05, 0.095),
        (2.05, -0.58, 0.085),
    )
    for i in range(len(faixas_pa) - 1):
        y0, z0, e0 = faixas_pa[i]
        y1, z1, e1 = faixas_pa[i + 1]
        face_a = ((-e0, y0, -0.04), (e0, y0, -0.04), (e0 * 0.65, y0, z0), (-e0 * 0.65, y0, z0))
        face_b = ((-e1, y1, -0.04), (e1, y1, -0.04), (e1 * 0.65, y1, z1), (-e1 * 0.65, y1, z1))
        adicionar_bloco_8(m, face_a, face_b, _cor_madeira_casco)

    # Faixa vermelha desbotada na parte emersa da pá (leitura como ponto fraco a 40 m!)
    adicionar_caixa(m, (0.0, 1.38, -0.46), (0.21, 0.34, 0.72), cor_verm)

    # 3. Três cintas/dobradiças de ferro grafite abraçando o eixo e a pá (3 × 36 = 108 tri)
    cintas = (
        (-0.45, 1.18),
        (0.65, 1.00),
        (1.55, 0.72),
    )
    for cy, comp_z in cintas:
        # Abraçadeira lateral nos dois lados da pá + anel no eixo
        adicionar_caixa(m, (0.0, cy, -comp_z * 0.50), (0.24, 0.11, comp_z), cor_fer)
        adicionar_caixa(m, (0.0, cy, 0.02), (0.26, 0.12, 0.24), cor_fer)

    # 4. Cabeçote em latão no topo + cana do leme apontando para +Z sobre a popa
    adicionar_esfera(m, (0.0, 2.60, 0.0), (0.14, 0.12, 0.14), cor_lat, lados=8, faixas=4)
    adicionar_tubo(
        m,
        [(0.0, 2.38, 0.04), (0.0, 2.46, 0.55), (0.0, 2.48, 1.05)],
        [0.068, 0.056, 0.044], _cor_madeira_prop(1.8, 2.6), lados=6, eixo=(1, 0, 0),
    )
    # Ponteira de latão na cana do leme
    adicionar_esfera(m, (0.0, 2.48, 1.08), (0.055, 0.055, 0.055), cor_lat, lados=6, faixas=3)

    return m


# ==================== 6. NavioPequeno_LemeQuebrado ====================


def navio_pequeno_leme_quebrado():
    """Leme destruído/estilhaçado na popa (mesmo pivô e encaixe do NavioPequeno_Leme)."""
    m = MalhaNavio("NavioPequeno_LemeQuebrado", suavizar=True, angulo_vivo=34.0)
    cor_fer = _cor_ferro(-1.1, 2.6)
    cor_lasca = cor_fixa("lasca_clara")

    # 1. Eixo rachado e inclinado (parte superior quebrada e torta)
    pts_eixo = [
        (0.0, -0.95, 0.0),
        (0.0, -0.25, 0.0),
        (0.02, 0.55, -0.02),
        (0.08, 1.35, -0.06),
        (0.16, 1.92, -0.14),
    ]
    adicionar_tubo(m, pts_eixo, [0.11, 0.12, 0.115, 0.105, 0.065], _cor_madeira_casco, lados=8, fechar_polos=False)

    # 2. Resto superior e inferior da pá partida (com grande rombo aberto no meio!)
    # Pedaço superior preso torto
    adicionar_caixa(m, (0.04, 1.36, -0.34), (0.19, 0.52, 0.54), _cor_madeira_casco, (0.14, 0.10, -0.12))
    # Resto da faixa vermelha lascada
    adicionar_caixa(m, (0.06, 1.30, -0.36), (0.20, 0.22, 0.42), _cor_vermelho(0.5, 2.2), (0.18, 0.10, -0.12))
    # Pedaço inferior pendurado torto embaixo
    adicionar_caixa(m, (-0.06, -0.58, -0.42), (0.18, 0.64, 0.68), _cor_madeira_casco, (-0.28, -0.16, 0.22))

    # 5 lascas pontudas de madeira quebrada (tom mais claro no miolo rasgado)
    lascas = (
        ((0.05, 1.02, -0.44), (0.09, 0.34, 0.14), (0.42, 0.15, -0.20)),
        ((-0.04, 0.85, -0.22), (0.08, 0.28, 0.16), (-0.35, -0.20, 0.25)),
        ((0.02, -0.15, -0.38), (0.09, 0.36, 0.15), (0.55, -0.12, 0.18)),
        ((-0.08, -0.22, -0.62), (0.08, 0.30, 0.14), (-0.48, 0.22, -0.15)),
        ((0.18, 2.02, -0.16), (0.07, 0.28, 0.09), (0.30, 0.10, -0.35)),
    )
    for pos, tam, rot in lascas:
        adicionar_caixa(m, pos, tam, cor_lasca, rot)

    # 3. Duas cintas de ferro tortas e uma pendurada
    adicionar_caixa(m, (0.0, -0.45, -0.22), (0.24, 0.11, 0.62), cor_fer, (-0.18, 0.10, 0.12))
    adicionar_caixa(m, (0.0, 0.65, -0.18), (0.24, 0.11, 0.48), cor_fer, (0.35, -0.22, -0.16))
    adicionar_caixa(m, (0.05, 1.55, -0.24), (0.24, 0.11, 0.56), cor_fer, (0.14, 0.12, -0.10))

    # 4. Resto da cana do leme quebrada e caída para o lado
    adicionar_tubo(
        m,
        [(0.12, 1.88, -0.06), (0.28, 1.82, 0.32), (0.42, 1.66, 0.58)],
        [0.062, 0.052, 0.036], _cor_madeira_prop(1.4, 2.2), lados=6, eixo=(1, 0, 0),
    )

    return m


# ==================== 7. CanhaoNavio ====================


def canhao_navio():
    """Canhão naval de ferro em carreta de madeira (cano em +Z, pivô na base da carreta)."""
    m = MalhaNavio("CanhaoNavio", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro(0.15, 0.90)
    cor_mad = _cor_madeira_carreta(0.0, 0.65)
    cor_lat = _cor_latao(0.30, 0.85)

    y_cano = 0.56

    # 1. Cano de ferro grafite apontando em +Z (10 perfis × 10 lados = 196 tri, com rebaixo real na boca)
    perfis_cano = (
        (0.165, -0.58),
        (0.185, -0.42),
        (0.168, -0.22),
        (0.158, 0.05),
        (0.138, 0.42),
        (0.126, 0.78),
        (0.165, 0.92),
        (0.155, 0.96),
        (0.095, 0.96),
        (0.088, 0.78),  # fundo interno escuro da boca do cano
    )

    def cor_cano(p, t=0.0, ang=0.0):
        # Miolo interno da boca bem escuro
        if t > 0.84:
            return cor_fixa("ferro_esc", -0.30)
        # Anel de latão discreto perto da culatra
        if 0.08 <= t <= 0.14:
            return cor_lat(p)
        return cor_fer(p)

    adicionar_revolucao(
        m, perfis_cano, 10, cor_cano, eixo_z=True, origem=(0.0, y_cano, 0.0),
    )

    # Bola da culatra atrás do cano (esfera 6×4 = 36 tri)
    adicionar_esfera(m, (0.0, y_cano, -0.66), (0.085, 0.085, 0.085), cor_fer, lados=6, faixas=4)

    # Munhões (eixo lateral de ferro apoiado na carreta; 20 tri)
    adicionar_tubo(
        m, [(-0.37, y_cano - 0.02, 0.02), (0.37, y_cano - 0.02, 0.02)],
        [0.055, 0.055], cor_fer, lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )

    # 2. Carreta naval de madeira escura (flancos escalonados + travessas + cunha)
    # Piso da carreta
    adicionar_caixa(m, (0.0, 0.20, -0.06), (0.56, 0.10, 0.96), cor_mad)
    # Dois flancos escalonados (2 blocos por flanco = 48 tri)
    for sx in (-1.0, 1.0):
        # Degrau dianteiro mais alto (segura o munhão)
        adicionar_caixa(m, (sx * 0.28, 0.39, 0.08), (0.11, 0.34, 0.56), cor_mad)
        # Degrau traseiro mais baixo (clássico de carreta naval)
        adicionar_caixa(m, (sx * 0.28, 0.31, -0.34), (0.11, 0.20, 0.42), cor_mad)
        # Braçadeira de ferro prendendo o munhão no topo do flanco
        adicionar_caixa(m, (sx * 0.28, 0.57, 0.02), (0.13, 0.06, 0.18), cor_fer)

    # Travessa frontal + cunha de elevação embaixo da culatra
    adicionar_caixa(m, (0.0, 0.31, 0.34), (0.48, 0.18, 0.12), cor_mad)
    adicionar_caixa(m, (0.0, 0.33, -0.36), (0.24, 0.16, 0.28), _cor_madeira_prop(0.1, 0.5), (0.18, 0.0, 0.0))

    # 3. 2 eixos + 4 rodinhas grossas de madeira/ferro apoiadas exatamente em y = 0.00
    r_roda = 0.14
    for ez in (-0.34, 0.26):
        adicionar_tubo(
            m, [(-0.42, r_roda, ez), (0.42, r_roda, ez)],
            [0.048, 0.048], cor_mad, lados=6, eixo=(0, 1, 0), fechar_polos=False,
        )
        for sx in (-1.0, 1.0):
            adicionar_tubo(
                m, [(sx * 0.33, r_roda, ez), (sx * 0.41, r_roda, ez)],
                [r_roda, r_roda], cor_fer, lados=8, eixo=(0, 1, 0), fechar_polos=False,
            )

    # 2 argolas traseiras de latão para a corda de recuo
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.28, 0.28, -0.57), (0.06, 0.09, 0.07), cor_lat)

    m.assentar_base()
    return m


# ==================== 8. CanhaoNavioQuebrado ====================


def canhao_navio_quebrado():
    """Canhão destruído: carreta partida, roda solta caída no chão e cano tombado (pivô y=0)."""
    m = MalhaNavio("CanhaoNavioQuebrado", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro(0.0, 0.85)
    cor_mad = _cor_madeira_carreta(0.0, 0.60)
    cor_lasca = cor_fixa("lasca_clara")

    # 1. Cano tombado de bico para baixo/lado sobre os destroços (10 perfis × 10 lados = 196 tri)
    perfis_cano = (
        (0.165, -0.58),
        (0.185, -0.42),
        (0.168, -0.22),
        (0.158, 0.05),
        (0.138, 0.42),
        (0.126, 0.78),
        (0.165, 0.92),
        (0.155, 0.96),
        (0.095, 0.96),
        (0.088, 0.78),
    )
    rot_e = (0.26, -0.24, 0.45)
    rot_cano = Euler(rot_e, "XYZ").to_matrix()
    desloc_cano = (0.08, 0.38, 0.02)

    def cor_cano_q(p, t=0.0, ang=0.0):
        if t > 0.84:
            return cor_fixa("ferro_esc", -0.30)
        return cor_fer(p)

    adicionar_revolucao(
        m, perfis_cano, 10, cor_cano_q, eixo_z=True, origem=desloc_cano, rot_euler=rot_e,
    )
    p_cul = tuple(rot_cano @ Vector((0.0, 0.0, -0.66)) + Vector(desloc_cano))
    adicionar_esfera(m, p_cul, (0.085, 0.085, 0.085), cor_fer, lados=6, faixas=4)

    # 2. Carreta despedaçada (piso torto, flanco esquerdo partido, flanco direito tombado)
    adicionar_caixa(m, (-0.04, 0.15, -0.06), (0.54, 0.10, 0.86), cor_mad, (0.06, 0.10, -0.14))
    adicionar_caixa(m, (-0.30, 0.28, 0.04), (0.11, 0.28, 0.50), cor_mad, (0.08, 0.12, -0.22))
    adicionar_caixa(m, (-0.32, 0.24, -0.34), (0.10, 0.18, 0.32), cor_mad, (-0.15, -0.18, 0.12))
    # Flanco direito tombado para fora no chão
    adicionar_caixa(m, (0.44, 0.10, -0.05), (0.28, 0.11, 0.64), cor_mad, (0.05, -0.32, 0.16))

    # 4 lascas de madeira clara espalhadas
    for pos, tam, rot in (
        ((-0.18, 0.07, 0.42), (0.08, 0.06, 0.36), (0.10, 0.48, 0.12)),
        ((0.26, 0.06, -0.44), (0.09, 0.05, 0.34), (-0.08, -0.62, 0.15)),
        ((-0.44, 0.05, -0.18), (0.07, 0.05, 0.28), (0.12, 0.85, -0.10)),
        ((0.04, 0.22, -0.46), (0.18, 0.08, 0.22), (0.22, 0.20, -0.30)),
    ):
        adicionar_caixa(m, pos, tam, cor_lasca, rot)

    # 3. 3 rodas ainda presas (tortas) + 1 roda solta deitada no chão ao lado
    r_roda = 0.14
    for rx, ry, rz in ((-0.37, 0.14, 0.22), (-0.39, 0.14, -0.34), (0.34, 0.14, -0.32)):
        adicionar_tubo(
            m, [(rx - 0.04, ry, rz), (rx + 0.04, ry, rz)],
            [r_roda, r_roda], cor_fer, lados=8, eixo=(0, 1, 0), fechar_polos=False,
        )
    # Roda dianteira direita solta e deitada no chão em (+0.54, 0.04, +0.34)
    adicionar_tubo(
        m, [(0.54, 0.00, 0.34), (0.54, 0.08, 0.34)],
        [r_roda, r_roda], cor_fer, lados=8, eixo=(1, 0, 0), fechar_polos=False,
    )
    # Eixo traseiro quebrado
    adicionar_tubo(
        m, [(-0.42, 0.14, -0.34), (0.36, 0.13, -0.32)],
        [0.046, 0.046], cor_mad, lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )

    m.assentar_base()
    return m


# ==================== 9. BandeiraPirata ====================


def _onda_bandeira(z):
    t = max(0.0, min(1.0, -z / 1.55))
    return 0.065 * math.sin(t * math.pi * 1.45) * (0.25 + 0.75 * t)


def bandeira_pirata():
    """Pano escuro separado do pau com caveira estilizada em cor de vértice nos 2 lados (<=300 tri)."""
    m = MalhaNavio("BandeiraPirata", suavizar=False)

    comp = 1.55
    alt = 0.90
    esp = 0.026

    # 1. Pano escuro ondulado em -Z (4 linhas × 6 colunas = 92 tri)
    r_n, c_n = 4, 6
    gf, gt = [], []
    for r in range(r_n):
        v = r / (r_n - 1)
        y = -alt * 0.5 + v * alt
        lf, lt = [], []
        for c in range(c_n):
            u = c / (c_n - 1)
            z = -u * comp
            # Ponta da bandeira cai levemente e balança em X
            y_v = y - 0.06 * (u ** 1.6)
            ox = _onda_bandeira(z)
            lf.append((ox + esp * 0.5, y_v, z))
            lt.append((ox - esp * 0.5, y_v, z))
        gf.append(lf)
        gt.append(lt)

    def cor_pano(p):
        u = max(0.0, min(1.0, -p[2] / comp))
        dobra = math.cos(u * math.pi * 1.45) * 0.5 + 0.5
        rgb = misturar_rgb("pirata_pano_esc", "pirata_pano_luz", 0.35 + 0.50 * dobra)
        return quantizar_cor(rgb)

    adicionar_grade_espessa(m, gf, gt, cor_pano)

    # 2. Caveira + ossos cruzados estilizados em AMBOS os lados (+X e -X)
    zc, yc = -0.76, 0.02
    c_osso = cor_fixa("caveira_luz")
    c_osso_lado = cor_fixa("caveira_base")
    c_olho = cor_fixa("pirata_pano_esc")

    def _retangulo_rot(cz, cy, larg, alt_r, ang_rad):
        ca, sa = math.cos(ang_rad), math.sin(ang_rad)
        hw, hh = larg * 0.5, alt_r * 0.5
        cantos = ((-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh))
        return [(cz + dz * ca - dy * sa, cy + dz * sa + dy * ca) for dz, dy in cantos]

    # Contornos convexos em ZY (para extrusão em X)
    osso1 = _retangulo_rot(zc, yc - 0.08, 0.72, 0.075, math.radians(30.0))
    osso2 = _retangulo_rot(zc, yc - 0.08, 0.72, 0.075, math.radians(-30.0))
    # Crânio (hexágono arredondado)
    cranio = [
        (zc - 0.16, yc + 0.02), (zc - 0.19, yc + 0.14), (zc - 0.10, yc + 0.24),
        (zc + 0.10, yc + 0.24), (zc + 0.19, yc + 0.14), (zc + 0.16, yc + 0.02),
    ]
    # Mandíbula
    mandibula = [
        (zc - 0.105, yc - 0.12), (zc + 0.105, yc - 0.12),
        (zc + 0.115, yc + 0.03), (zc - 0.115, yc + 0.03),
    ]
    # 2 olhos quadrados escuros + nariz triangular escuro
    olho_e = [(zc - 0.125, yc + 0.055), (zc - 0.045, yc + 0.055), (zc - 0.045, yc + 0.135), (zc - 0.125, yc + 0.135)]
    olho_d = [(zc + 0.045, yc + 0.055), (zc + 0.125, yc + 0.055), (zc + 0.125, yc + 0.135), (zc + 0.045, yc + 0.135)]
    nariz = [(zc - 0.028, yc - 0.030), (zc + 0.028, yc - 0.030), (zc, yc + 0.028)]

    for lado in (-1.0, 1.0):
        # Extrusão fina sobre cada face do pano, acompanhando a onda em X
        dx_a, dx_b = (0.008, 0.024) if lado > 0 else (-0.024, -0.008)
        dx_c, dx_d = (0.010, 0.028) if lado > 0 else (-0.028, -0.010)
        dx_o0, dx_o1 = (0.022, 0.036) if lado > 0 else (-0.036, -0.022)

        adicionar_prisma_x(m, osso1, dx_a, dx_b, c_osso, c_osso_lado, _onda_bandeira)
        adicionar_prisma_x(m, osso2, dx_a, dx_b, c_osso, c_osso_lado, _onda_bandeira)
        adicionar_prisma_x(m, cranio, dx_c, dx_d, c_osso, c_osso_lado, _onda_bandeira)
        adicionar_prisma_x(m, mandibula, dx_c, dx_d, c_osso, c_osso_lado, _onda_bandeira)
        adicionar_prisma_x(m, olho_e, dx_o0, dx_o1, c_olho, c_olho, _onda_bandeira)
        adicionar_prisma_x(m, olho_d, dx_o0, dx_o1, c_olho, c_olho, _onda_bandeira)
        adicionar_prisma_x(m, nariz, dx_o0, dx_o1, c_olho, c_olho, _onda_bandeira)

    return m


# ==================== 10. BandeiraBranca ====================


def bandeira_branca():
    """Bandeira branca de rendição separada do pau (mesmo pivô e encaixe da BandeiraPirata)."""
    m = MalhaNavio("BandeiraBranca", suavizar=True, angulo_vivo=45.0)

    comp = 1.55
    alt = 0.90
    esp = 0.026

    # Pano branco-creme ondulado em -Z (5 linhas × 8 colunas = 156 tri)
    r_n, c_n = 5, 8
    gf, gt = [], []
    for r in range(r_n):
        v = r / (r_n - 1)
        y = -alt * 0.5 + v * alt
        lf, lt = [], []
        for c in range(c_n):
            u = c / (c_n - 1)
            z = -u * comp
            y_v = y - 0.07 * (u ** 1.5)
            ox = _onda_bandeira(z)
            lf.append((ox + esp * 0.5, y_v, z))
            lt.append((ox - esp * 0.5, y_v, z))
        gf.append(lf)
        gt.append(lt)

    def cor_branca(p):
        u = max(0.0, min(1.0, -p[2] / comp))
        dobra = math.sin(u * math.pi * 1.45) * 0.5 + 0.5
        rgb = misturar_rgb("branca_sombra", "branca_luz", 0.42 + 0.52 * dobra)
        delta = ruido_vertice(p, 0.025)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    adicionar_grade_espessa(m, gf, gt, cor_branca)

    # 2 presilhas curtas de corda na borda da haste (z = 0; 2 × 12 = 24 tri)
    for ay in (-0.36, 0.36):
        adicionar_caixa(m, (0.0, ay, 0.02), (0.048, 0.06, 0.09), _cor_corda)

    return m


# ==================== 11. EscadaCorda ====================


def escada_corda():
    """Escada de corda pendurada no costado (pivô no topo central y=0, desce até y=-2.50)."""
    m = MalhaNavio("EscadaCorda", suavizar=True, angulo_vivo=40.0)
    cor_mad = _cor_madeira_prop(-2.5, 2.5)
    cor_fer = _cor_ferro(-0.3, 0.5)

    meia_larg = 0.28
    comp = 2.50

    # 1. Duas cordas laterais verticais levemente orgânicas (2 × 5 pontos × 5 lados = 100 tri)
    for sx in (-1.0, 1.0):
        pts = [
            (sx * meia_larg, 0.00, 0.02),
            (sx * (meia_larg + 0.01), -0.62, 0.04),
            (sx * (meia_larg - 0.01), -1.25, 0.03),
            (sx * (meia_larg + 0.01), -1.88, 0.05),
            (sx * meia_larg, -comp, 0.04),
        ]
        adicionar_tubo(m, pts, [0.026, 0.025, 0.025, 0.025, 0.024], _cor_corda, lados=5, fechar_polos=True)

    # 2. 6 degraus de madeira rústica (6 × 12 = 72 tri) + 12 nós de corda (12 × 12 = 144 tri)
    n_degraus = 6
    for i in range(n_degraus):
        dy = -0.30 - i * 0.38
        dz = 0.035 + 0.006 * math.sin(i * 1.9)
        inclin = 0.035 * math.sin(i * 2.3)
        adicionar_caixa(m, (0.0, dy, dz), (meia_larg * 2.32, 0.052, 0.095), cor_mad, (0.0, 0.0, inclin))
        for sx in (-1.0, 1.0):
            adicionar_caixa(m, (sx * meia_larg, dy - 0.028, dz), (0.072, 0.078, 0.108), _cor_corda)

    # 3. 2 ganchos / presilhas de ferro no topo (y = 0) para enganchar na amurada (24 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * meia_larg, 0.02, -0.06), (0.06, 0.07, 0.18), cor_fer)

    return m


# ==================== 12. Prancha ====================


def prancha():
    """Prancha de abordagem de 6.0 m (pivô na base central y=0; Z em [-3.0, +3.0]; <=200 tri)."""
    m = MalhaNavio("Prancha", suavizar=False)
    cor_mad = _cor_madeira_prop(0.0, 0.18)
    cor_ripa = lambda p: cor_gradiente(
        p, "conves_base", "conves_luz", "conves_esc",
        y_ao_max=0.04, y_luz_ref=0.14, forca_ao=0.35, forca_luz=0.45, variacao=0.04,
    )
    cor_fer = _cor_ferro(0.0, 0.16)

    # 1. 3 tábuas longitudinais de 6.0 m (3 × 12 = 36 tri)
    for tx, delta_c in ((-0.36, -0.05), (0.0, 0.03), (0.36, -0.02)):
        adicionar_caixa(
            m, (tx, 0.065, 0.0), (0.33, 0.062, 6.00),
            lambda p, dc=delta_c: quantizar_cor(
                tuple(c * (1.0 + dc) for c in cor_mad(p)[:3])
            ),
        )

    # 2. 2 vigas longitudinais de reforço por baixo apoiadas em y=0 (2 × 12 = 24 tri)
    for vx in (-0.34, 0.34):
        adicionar_caixa(m, (vx, 0.022, 0.0), (0.11, 0.044, 5.78), cor_fixa("mad_casco_esc"))

    # 3. 6 travessas antiderrapantes por cima (6 × 12 = 72 tri)
    for rz in (-2.40, -1.44, -0.48, 0.48, 1.44, 2.40):
        adicionar_caixa(m, (0.0, 0.106, rz), (1.06, 0.024, 0.095), cor_ripa)

    # 4. 2 cintas metálicas reforçadas nas extremidades (2 × 12 = 24 tri)
    for cz in (-2.88, 2.88):
        adicionar_caixa(m, (0.0, 0.068, cz), (1.09, 0.074, 0.12), cor_fer)

    m.assentar_base()
    return m


# ==================== 13-14. BauNavio_Base e BauNavio_Tampa ====================


def bau_navio_base():
    """Corpo do baú pirata (0.96 × 0.44 × 0.60 m), madeira escura, ferro e latão; pivô base."""
    m = MalhaNavio("BauNavio_Base", suavizar=False)
    cor_mad = _cor_madeira_prop(0.0, 0.48)
    cor_fer = _cor_ferro(0.0, 0.48)
    cor_lat = _cor_latao(0.0, 0.48)

    # Caixa oca por cima (fundo + 4 paredes, y = 0.00..0.44; 60 tri)
    adicionar_caixa(m, (0.0, 0.03, 0.0), (0.92, 0.06, 0.56), cor_fixa("mad_prop_esc"))
    adicionar_caixa(m, (0.0, 0.24, 0.27), (0.96, 0.40, 0.06), cor_mad)   # frente (+Z)
    adicionar_caixa(m, (0.0, 0.24, -0.27), (0.96, 0.40, 0.06), cor_mad)  # trás (-Z)
    adicionar_caixa(m, (-0.45, 0.24, 0.0), (0.06, 0.40, 0.48), cor_mad)  # esquerda
    adicionar_caixa(m, (0.45, 0.24, 0.0), (0.06, 0.40, 0.48), cor_mad)   # direita

    # 2 cintas verticais de ferro grafite abraçando frente, trás e base (72 tri)
    for sx in (-0.30, 0.30):
        adicionar_caixa(m, (sx, 0.22, 0.306), (0.062, 0.44, 0.020), cor_fer)
        adicionar_caixa(m, (sx, 0.22, -0.306), (0.062, 0.44, 0.020), cor_fer)
        adicionar_caixa(m, (sx, 0.012, 0.0), (0.062, 0.024, 0.60), cor_fer)

    # 4 pés / cantoneiras reforçadas (48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.455, 0.06, sz * 0.275), (0.085, 0.12, 0.085), cor_fer)

    # 2 frisos superiores de reforço (24 tri)
    adicionar_caixa(m, (0.0, 0.41, 0.304), (0.94, 0.048, 0.018), cor_fer)
    adicionar_caixa(m, (0.0, 0.41, -0.304), (0.94, 0.048, 0.018), cor_fer)

    # Fechadura de latão frontal + miolo escuro (24 tri)
    adicionar_caixa(m, (0.0, 0.35, 0.316), (0.125, 0.135, 0.030), cor_lat)
    adicionar_caixa(m, (0.0, 0.34, 0.333), (0.030, 0.052, 0.014), cor_fixa("ferro_esc"))

    # 2 alças laterais de ferro (24 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.495, 0.26, 0.0), (0.030, 0.045, 0.20), cor_fer)

    m.assentar_base()
    return m


def bau_navio_tampa():
    """Tampa abobadada pirata com pivô na dobradiça (0,0,0); montar em (0, 0.44, -0.30) do BauNavio_Base."""
    m = MalhaNavio("BauNavio_Tampa", suavizar=False)
    cor_mad = _cor_madeira_prop(0.0, 0.26)
    cor_fer = _cor_ferro(0.0, 0.26)
    cor_lat = _cor_latao(0.0, 0.26)

    # Perfil convexo em YZ (9 pontos: z=0..0.60, arco até y=0.23)
    z_c, y_c, rz, ry = 0.30, 0.05, 0.30, 0.18
    perfil_yz = [(0.00, 0.00), (0.00, y_c)]
    for deg in (150.0, 120.0, 90.0, 60.0, 30.0):
        rad = math.radians(deg)
        perfil_yz.append((z_c + rz * math.cos(rad), y_c + ry * math.sin(rad)))
    perfil_yz.extend([(0.60, y_c), (0.60, 0.00)])

    k = len(perfil_yz)
    xs = (-0.48, 0.00, 0.48)
    vertices = []
    cores = []
    for x in xs:
        sal_y = 0.007 if x == 0.0 else 0.0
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

    # 4 cintas metálicas arqueadas (4 × 36 = 144 tri)
    angulos_cinta = (180.0, 135.0, 90.0, 45.0, 0.0)
    raiz2 = math.sqrt(2.0)
    for x_cinta, largura_x in ((-0.460, 0.048), (-0.30, 0.062), (0.30, 0.062), (0.460, 0.048)):
        pts_cinta = []
        for deg in angulos_cinta:
            rad = math.radians(deg)
            cz = z_c + (rz + 0.009) * math.cos(rad)
            cy = y_c + (ry + 0.010) * math.sin(rad)
            if deg in (180.0, 0.0):
                cy = 0.006
            pts_cinta.append((x_cinta, cy, cz))
        adicionar_tubo(
            m, pts_cinta, [(0.013 * raiz2, largura_x * 0.5 * raiz2)] * len(pts_cinta),
            lambda p, t=0.0, a=0.0: cor_fer(p),
            lados=4, eixo=(1, 0, 0), fechar_polos=False, offset_ang=math.pi / 4.0,
        )

    # Lingueta de latão frontal (12 tri)
    adicionar_caixa(m, (0.0, -0.024, 0.614), (0.074, 0.102, 0.026), cor_lat)

    # 2 pinos de dobradiça no eixo (z=0, y=0; 24 tri)
    for sx in (-0.30, 0.30):
        adicionar_caixa(m, (sx, 0.0, -0.012), (0.092, 0.044, 0.044), cor_fixa("ferro_esc"))

    return m


# ==================== 15. BarrilNavio ====================


def barril_navio():
    """Barril de madeira bojudo com aros de ferro grafite e batoque; pivô base (<=300 tri)."""
    m = MalhaNavio("BarrilNavio", suavizar=True, angulo_vivo=34.0)
    cor_mad = _cor_madeira_prop(0.0, 0.88)
    cor_fer = _cor_ferro(0.0, 0.88)

    # 1. Corpo bojudo com borda superior rebaixada real (7 perfis × 10 lados = 136 tri)
    perfis_barril = (
        (0.245, 0.000),
        (0.295, 0.200),
        (0.315, 0.430),
        (0.295, 0.660),
        (0.252, 0.860),
        (0.215, 0.860),
        (0.212, 0.812),
    )

    def cor_aduelas(p, t=0.0, ang=0.0):
        # Ligeira diferença de tom entre aduelas verticais + topo rebaixado mais sombreado
        if t > 0.82:
            return cor_fixa("mad_prop_esc", 0.08)
        aduela = 0.045 * math.sin(ang * 5.0)
        base = cor_mad(p)
        return quantizar_cor((base[0] * (1.0 + aduela), base[1] * (1.0 + aduela), base[2] * (1.0 + aduela)))

    adicionar_revolucao(m, perfis_barril, 10, cor_aduelas, eixo_z=False)

    # 2. Dois aros grossos de ferro grafite abraçando o barril (2 × 10 × 3 × 2 = 120 tri)
    for ay, ar in ((0.21, 0.296), (0.65, 0.296)):
        secao = ((ar - 0.015, -0.042), (ar + 0.022, 0.0), (ar - 0.015, 0.042))
        adicionar_anel_fechado(m, secao, 10, cor_fer, centro=(0.0, ay, 0.0))

    # 3. Tampão / batoque de madeira clara/latão no tampo superior (12 tri)
    adicionar_caixa(m, (0.09, 0.822, 0.04), (0.065, 0.045, 0.065), _cor_latao(0.75, 0.90))

    m.assentar_base()
    return m


# ==================== 16. CaixoteNavio ====================


def caixote_navio():
    """Caixote de carga pirata (0.78 × 0.78 × 0.78 m) com molduras, diagonais e ferragens (<=250 tri)."""
    m = MalhaNavio("CaixoteNavio", suavizar=False)
    cor_miolo = lambda p: cor_gradiente(
        p, "mad_casco_base", "mad_prop_base", "mad_casco_esc",
        y_ao_max=0.22, y_luz_ref=0.78, forca_ao=0.55, forca_luz=0.35, variacao=0.05,
    )
    cor_ripa = _cor_madeira_prop(0.0, 0.80)
    cor_verm = _cor_vermelho(0.0, 0.80)

    # 1. Corpo interno de tábuas (12 tri)
    adicionar_caixa(m, (0.0, 0.39, 0.0), (0.70, 0.70, 0.70), cor_miolo)

    # 2. Moldura externa nas 12 arestas (12 × 12 = 144 tri)
    # 4 postes verticais nos cantos
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.345, 0.39, sz * 0.345), (0.09, 0.78, 0.09), cor_ripa)
    # 4 travessas horizontais inferiores e 4 superiores
    for sy in (0.045, 0.735):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (0.0, sy, sz * 0.345), (0.62, 0.09, 0.09), cor_ripa)
        for sx in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.345, sy, 0.0), (0.09, 0.09, 0.62), cor_ripa)

    # 3. 4 travessas diagonais nas 4 faces laterais (4 × 12 = 48 tri)
    adicionar_caixa(m, (0.0, 0.39, 0.355), (0.74, 0.085, 0.055), cor_ripa, (0.0, 0.0, math.radians(45.0)))
    adicionar_caixa(m, (0.0, 0.39, -0.355), (0.74, 0.085, 0.055), cor_ripa, (0.0, 0.0, math.radians(-45.0)))
    adicionar_caixa(m, (0.355, 0.39, 0.0), (0.055, 0.085, 0.74), cor_ripa, (math.radians(45.0), 0.0, 0.0))
    adicionar_caixa(m, (-0.355, 0.39, 0.0), (0.055, 0.085, 0.74), cor_ripa, (math.radians(-45.0), 0.0, 0.0))

    # 4. 2 faixas/selos vermelho desbotado em cima e na frente (identidade de carga pirata; 24 tri)
    adicionar_caixa(m, (0.0, 0.758, 0.0), (0.58, 0.028, 0.14), cor_verm)
    adicionar_caixa(m, (0.0, 0.39, 0.386), (0.20, 0.14, 0.022), cor_verm)

    m.assentar_base()
    return m


# ==================== 17. BalaCanhao ====================


def bala_canhao():
    """Esfera de ferro grafite low-poly (diâmetro 0.30 m, pivô no centro, 64 tri <= 80)."""
    m = MalhaNavio("BalaCanhao", suavizar=True, angulo_vivo=55.0)

    def cor_bala(p):
        t_y = max(0.0, min(1.0, (p[1] + 0.15) / 0.30))
        if t_y < 0.45:
            rgb = misturar_rgb("ferro_esc", "ferro_base", t_y / 0.45)
        else:
            rgb = misturar_rgb("ferro_base", "ferro_luz", (t_y - 0.45) / 0.55 * 0.75)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    def fundicao(lx, ly, lz):
        # Imperfeição bem sutil de ferro fundido artesanal
        onda = 1.0 + 0.022 * math.sin(3.0 * lx + 2.0 * ly) * math.cos(3.0 * lz)
        return lx * onda, ly * onda, lz * onda

    # 8 lados × 5 faixas = 64 triângulos
    adicionar_esfera(m, (0.0, 0.0, 0.0), (0.15, 0.15, 0.15), cor_bala, lados=8, faixas=5, deform_fn=fundicao)
    return m


# ==================== 18. AnelImpacto ====================


def anel_impacto():
    """Anel achatado branco no plano XZ para aviso vermelho de 2 s (pivô centro-base, 112 tri <= 120)."""
    m = MalhaNavio("AnelImpacto", suavizar=False)
    cor_branca = cor_fixa("branco")

    # Seção trapezoidal bem achatada (r_interno = 1.12 m, r_externo = 1.50 m, altura = 0.028 m)
    # 14 lados × 4 arestas × 2 = 112 triângulos, 100% manifold e 100% branco para tingir no material.
    secao = (
        (1.12, 0.000),
        (1.50, 0.000),
        (1.47, 0.028),
        (1.15, 0.028),
    )
    adicionar_anel_fechado(m, secao, 14, cor_branca, centro=(0.0, 0.0, 0.0))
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
    ys_unity = [v.co.z for v in dados.vertices]
    min_y, max_y = min(ys_unity), max(ys_unity)

    if obj.name in OBJETOS_BASE_ZERO:
        assert abs(min_y) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y:.4f})"

    if obj.name == "NavioPequeno_Casco":
        assert min_y < -0.9 and max_y > 2.8, f"NavioPequeno_Casco: linha d'água inválida (y=[{min_y:.2f}, {max_y:.2f}])"

    if obj.name == "BalaCanhao":
        assert abs((min_y + max_y) * 0.5) < 0.01, f"BalaCanhao: pivô fora do centro (meio_y={(min_y + max_y) * 0.5:.4f})"

    if obj.name == "AnelImpacto":
        cor_attr = dados.color_attributes.active_color
        assert all(
            abs(d.color[0] - 1.0) < 1e-3 and abs(d.color[1] - 1.0) < 1e-3 and abs(d.color[2] - 1.0) < 1e-3
            for d in cor_attr.data
        ), "AnelImpacto: cor de vértice precisa ser 100% branca para tingir"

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
    cena.world.color = (0.48, 0.72, 0.85)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_Navio")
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

    def posicionar(nome, pos_bl, rot_bl=(0.0, 0.0, 0.0), esc=1.0):
        obj = por_nome[nome]
        obj.hide_render = False
        obj.location = pos_bl
        obj.rotation_euler = rot_bl
        obj.scale = (esc, esc, esc)

    def montar_navio(danificado=False, incluir_prancha=False):
        """Monta o navio na origem usando exatamente as coordenadas locais de encaixe Unity."""
        copias = []
        posicionar("NavioPequeno_Casco", (0.0, 0.0, 0.0))
        posicionar("NavioPequeno_Mastro", para_blender(ENCAIXE_MASTRO))

        vela_pos = (
            ENCAIXE_MASTRO[0] + ENCAIXE_VELA_NO_MASTRO[0],
            ENCAIXE_MASTRO[1] + ENCAIXE_VELA_NO_MASTRO[1],
            ENCAIXE_MASTRO[2] + ENCAIXE_VELA_NO_MASTRO[2],
        )
        posicionar("NavioPequeno_VelaRasgada" if danificado else "NavioPequeno_Vela", para_blender(vela_pos))

        band_pos = (
            ENCAIXE_MASTRO[0] + ENCAIXE_BANDEIRA_NO_MASTRO[0],
            ENCAIXE_MASTRO[1] + ENCAIXE_BANDEIRA_NO_MASTRO[1],
            ENCAIXE_MASTRO[2] + ENCAIXE_BANDEIRA_NO_MASTRO[2],
        )
        posicionar("BandeiraBranca" if danificado else "BandeiraPirata", para_blender(band_pos))
        posicionar("NavioPequeno_LemeQuebrado" if danificado else "NavioPequeno_Leme", para_blender(ENCAIXE_LEME))

        nome_canhao = "CanhaoNavioQuebrado" if danificado else "CanhaoNavio"
        for idx, (cx, cy, cz, rot_y) in enumerate(ENCAIXES_CANHOES):
            copias.append(_clonar_para_render(
                por_nome[nome_canhao], f"Render_{nome_canhao}_{idx}",
                para_blender((cx, cy, cz)), (0.0, 0.0, math.radians(rot_y)),
            ))

        # Escada pendurada a estibordo
        ex, ey, ez, erot = ENCAIXE_ESCADA_ESTIBORDO
        posicionar("EscadaCorda", para_blender((ex, ey, ez)), (0.0, 0.0, math.radians(erot)))

        # Saque no convés (baú na popa, barril e caixote perto da amurada)
        pos_bau = (0.0, Y_CONVES, -4.65)
        posicionar("BauNavio_Base", para_blender(pos_bau))
        pos_tampa = (
            pos_bau[0] + ENCAIXE_TAMPA_BAU[0],
            pos_bau[1] + ENCAIXE_TAMPA_BAU[1],
            pos_bau[2] + ENCAIXE_TAMPA_BAU[2],
        )
        rot_tampa_x = math.radians(-70.0) if danificado else 0.0
        posicionar("BauNavio_Tampa", para_blender(pos_tampa), (rot_tampa_x, 0.0, 0.0))
        posicionar("BarrilNavio", para_blender((-1.35, Y_CONVES, -4.25)))
        posicionar("CaixoteNavio", para_blender((1.25, Y_CONVES, -4.15)), (0.0, 0.0, 0.28))

        if incluir_prancha:
            # Prancha apoiada sobre a borda da amurada de estibordo para fora do casco
            posicionar("Prancha", para_blender((5.10, 2.56, 0.0)), (0.0, 0.0, math.radians(90.0)))

        return copias

    def limpar_copias(copias):
        for c in copias:
            bpy.data.objects.remove(c, do_unlink=True)

    # 1) navio_montado_3q.png — Vista 3/4 proa-estibordo do navio pirata intacto
    esconder_todos()
    copias = montar_navio(danificado=False, incluir_prancha=False)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1200
    camera.location = (18.5, -15.5, 10.5)
    apontar(camera, (0.0, 0.2, 4.4))
    dados_cam.ortho_scale = 17.5
    cena.render.filepath = str(PREVIAS / "navio_montado_3q.png")
    print("Renderizando navio_montado_3q.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 2) navio_conves_topo.png — Vista 3/4 alta mostrando convés plano, 4 canhões, prancha e saque
    esconder_todos()
    copias = montar_navio(danificado=False, incluir_prancha=True)
    # Oculta a vela só nessa vista aérea para deixar o convés e os 4 canhões 100% visíveis
    por_nome["NavioPequeno_Vela"].hide_render = True
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1150
    camera.location = (12.0, -10.0, 22.0)
    apontar(camera, (1.2, 0.2, 1.8))
    dados_cam.ortho_scale = 16.5
    cena.render.filepath = str(PREVIAS / "navio_conves_topo.png")
    print("Renderizando navio_conves_topo.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 3) navio_danificado.png — Vista 3/4 popa-estibordo: vela rasgada, bandeira branca, leme e canhões quebrados
    esconder_todos()
    copias = montar_navio(danificado=True, incluir_prancha=True)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1200
    camera.location = (17.5, 16.0, 10.2)
    apontar(camera, (0.4, 0.5, 4.4))
    dados_cam.ortho_scale = 18.0
    cena.render.filepath = str(PREVIAS / "navio_danificado.png")
    print("Renderizando navio_danificado.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)

    # 4) navio_combate_pecas.png — Catálogo próximo: canhões, bala, anel, bandeiras e lemes
    esconder_todos()
    posicionar("CanhaoNavio", (-3.4, -0.4, 0.0), (0.0, 0.0, 0.55))
    posicionar("CanhaoNavioQuebrado", (-1.5, -0.4, 0.0), (0.0, 0.0, 0.45))
    posicionar("BalaCanhao", (-2.5, -1.6, 0.30), (0.0, 0.0, 0.0), 2.0)
    posicionar("AnelImpacto", (0.9, -1.2, 0.0), (0.0, 0.0, 0.0), 0.72)
    # Bandeiras viradas de lado (rot Z = +90° estende para -X e mostra a face -X da caveira para a câmera)
    posicionar("BandeiraPirata", (-1.1, 1.5, 2.0), (0.0, 0.0, math.radians(90.0)))
    posicionar("BandeiraBranca", (1.1, 1.5, 2.0), (0.0, 0.0, math.radians(90.0)))
    # Lemes de perfil (eixo virado para ver a pá completa)
    posicionar("NavioPequeno_Leme", (2.8, 0.4, 1.15), (0.0, 0.0, math.radians(75.0)), 0.72)
    posicionar("NavioPequeno_LemeQuebrado", (4.4, 0.4, 1.15), (0.0, 0.0, math.radians(75.0)), 0.72)
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1080
    camera.location = (0.4, -14.0, 4.8)
    apontar(camera, (0.4, 0.0, 1.15))
    dados_cam.ortho_scale = 10.2
    cena.render.filepath = str(PREVIAS / "navio_combate_pecas.png")
    print("Renderizando navio_combate_pecas.png", flush=True)
    bpy.ops.render.render(write_still=True)

    # 5) navio_abordagem_saque.png — Catálogo próximo: prancha, escada, baú fechado/aberto, barril, caixote
    esconder_todos()
    posicionar("Prancha", (0.0, -1.5, 0.0), (0.0, 0.0, math.radians(90.0)))
    posicionar("EscadaCorda", (-2.9, 0.4, 2.55), (0.0, 0.0, 0.20))
    # Baú fechado
    rot_f = 0.28
    posicionar("BauNavio_Base", (-1.45, 0.3, 0.0), (0.0, 0.0, rot_f))
    posicionar(
        "BauNavio_Tampa",
        (-1.45 - math.sin(rot_f) * 0.30, 0.3 + math.cos(rot_f) * 0.30, 0.44),
        (0.0, 0.0, rot_f),
    )
    # Baú aberto a -75° na dobradiça
    rot_a = -0.32
    copias = [
        _clonar_para_render(por_nome["BauNavio_Base"], "BauNavio_Base_Aberto", (0.15, 0.3, 0.0), (0.0, 0.0, rot_a)),
        _clonar_para_render(
            por_nome["BauNavio_Tampa"], "BauNavio_Tampa_Aberta",
            (0.15 - math.sin(rot_a) * 0.30, 0.3 + math.cos(rot_a) * 0.30, 0.44),
            (math.radians(-75.0), 0.0, rot_a),
        ),
    ]
    posicionar("BarrilNavio", (1.65, 0.3, 0.0))
    posicionar("CaixoteNavio", (2.85, 0.3, 0.0), (0.0, 0.0, 0.35))
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1080
    camera.location = (0.0, -13.0, 4.8)
    apontar(camera, (0.0, -0.2, 0.95))
    dados_cam.ortho_scale = 7.6
    cena.render.filepath = str(PREVIAS / "navio_abordagem_saque.png")
    print("Renderizando navio_abordagem_saque.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar_copias(copias)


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

    construtores = (
        navio_pequeno_casco,
        navio_pequeno_mastro,
        navio_pequeno_vela,
        navio_pequeno_vela_rasgada,
        navio_pequeno_leme,
        navio_pequeno_leme_quebrado,
        canhao_navio,
        canhao_navio_quebrado,
        bandeira_pirata,
        bandeira_branca,
        escada_corda,
        prancha,
        bau_navio_base,
        bau_navio_tampa,
        barril_navio,
        caixote_navio,
        bala_canhao,
        anel_impacto,
    )
    objetos = [fn().objeto(material) for fn in construtores]
    bpy.context.view_layer.update()

    contagens = {}
    for obj in objetos:
        contagens[obj.name] = validar(obj)

    tri_bau = contagens["BauNavio_Base"] + contagens["BauNavio_Tampa"]
    assert tri_bau <= 600, f"BauNavio_Base + BauNavio_Tampa ultrapassou 600 tri ({tri_bau})"
    print(f"VALIDADO BauNavio completo (Base + Tampa): {tri_bau} tri (<= 600)", flush=True)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar_conferir(obj)

    renderizar(objetos)
    print(
        f"Concluído: {len(objetos)} FBX conferidos em {MODELOS.relative_to(RAIZ)} e 5 prévias Workbench.",
        flush=True,
    )


if __name__ == "__main__":
    executar()
