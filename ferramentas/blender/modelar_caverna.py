"""Fase E8 (Ilha Caverna): 21 modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_caverna.py

Convenções:
- Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
- 1 unidade = 1 metro; pivô na base (y = 0) para objetos de chão;
  pivô no topo (y = 0, descendo em -Y) para Estalactite;
  pivô no centro do furo (eixo Z) para Engrenagem_Grande e Engrenagem_Pequena;
  pivô na dobradiça (0, 0, 0) estendendo-se em +Z para PonteLevadica;
  pivô na placa de parede (z = 0, projetando-se em +Z) para TochaParede.
- Materiais:
  - Slot 0: "CorDeVertice" (atributo de cor "Cor" em espaço LINEAR) — remapear para Jogo/Toon.
  - Slot 1 (somente Cristal_A, Cristal_B, Cogumelo_A, Cogumelo_B e TochaParede): "Emissivo"
    — remapear para Jogo/Emissivo (UVMap incluído para o ruído animado do shader e cor de vértice
    no atributo "Cor" pronta para multiplicar _CorBase/_CorBrilho).
- Encaixes exatos para montagem no Unity:
  - Braseiro: encaixe da chama em localPosition = (0.0, 0.90, 0.0).
  - Mecanismo: eixo da Engrenagem_Grande em (-0.28, 0.86, 0.24) e da Engrenagem_Pequena em
    (+0.32, 0.86, 0.24) — distância 0.60 m = R1(0.36) + R2(0.24) para engrenamento exato.
  - Portao e Portao_Moldura: montar ambos na mesma origem (0, 0, 0); Portao sobe em +Y.
  - PonteLevadica: abaixada em rotation = (0, 0, 0); girar em X negativo (ex.: -70°) para erguer.
- Só grava os 21 FBX em Jogo/Assets/_Projeto/Modelos/Caverna e 5 prévias em Arte/Fontes/Previas.
"""

from collections import Counter
import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Caverna"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 260823
NOME_MATERIAL = "CorDeVertice"
NOME_EMISSIVO = "Emissivo"

PALETA = {
    # Rocha cinza-azulada fria de caverna
    "rocha_luz": "6E7F91",
    "rocha_base": "4C5C6E",
    "rocha_media": "3B4959",
    "rocha_sombra": "26303D",
    "rocha_abismo": "181F28",
    # Musgo verde-escuro discreto
    "musgo_luz": "4D6B48",
    "musgo_base": "344D34",
    "musgo_sombra": "213323",
    # Ferro escuro forjado e bronze velho de detalhe
    "ferro_luz": "697480",
    "ferro_base": "444C56",
    "ferro_esc": "282E35",
    "bronze_luz": "A68458",
    "bronze_base": "8C6D46",
    "bronze_esc": "5C452B",
    # Madeira velha úmida
    "madeira_luz": "8D7257",
    "madeira_base": "6B543E",
    "madeira_sombra": "433326",
    # Cristais ciano (slot Emissivo)
    "cristal_ciano_base": "1CA8C9",
    "cristal_ciano_meio": "4CE6FF",
    "cristal_ciano_ponta": "C6FAFF",
    # Cristais lilás (slot Emissivo)
    "cristal_lilas_base": "7844BA",
    "cristal_lilas_meio": "B874FF",
    "cristal_lilas_ponta": "EFD4FF",
    # Cogumelos de caverna (caule opaco + chapéu verde-água emissivo)
    "caule_luz": "B8C2BC",
    "caule_base": "8C9994",
    "caule_sombra": "525E5C",
    "cogu_base": "22B89A",
    "cogu_meio": "52F0C8",
    "cogu_topo": "BAFFEE",
    # Minérios e salitre
    "ferro_min_luz": "A8B5C2",
    "ferro_min_base": "7B8896",
    "ferro_ferrugem": "8A4E32",
    "cobre_luz": "E68A4C",
    "cobre_base": "C4622D",
    "cobre_azinhavre": "478C7A",
    "salitre_luz": "F0EEDB",
    "salitre_base": "D4CFAF",
    "salitre_sombra": "9E9879",
    # Carvão do braseiro e chama da tocha de parede (slot Emissivo)
    "carvao_esc": "1F2126",
    "carvao_brasa": "6B2E1E",
    "chama_base": "FF5E1A",
    "chama_meio": "FFA226",
    "chama_ponta": "FFF099",
}

# Limites (mínimo, máximo) de triângulos por modelo.
LIMITES = {
    "RochaCaverna_A": (160, 800),
    "RochaCaverna_B": (160, 800),
    "RochaCaverna_C": (160, 800),
    "Estalactite": (60, 200),
    "Estalagmite": (60, 200),
    "EntradaCaverna": (600, 2000),
    "Cristal_A": (100, 300),
    "Cristal_B": (100, 300),
    "Cogumelo_A": (100, 250),
    "Cogumelo_B": (100, 250),
    "MinerioFerro": (100, 300),
    "MinerioCobre": (100, 300),
    "PedraSalitre": (80, 200),
    "Braseiro": (220, 600),
    "Engrenagem_Grande": (220, 500),
    "Engrenagem_Pequena": (180, 500),
    "Mecanismo": (280, 800),
    "Portao": (200, 600),
    "Portao_Moldura": (180, 500),
    "PonteLevadica": (420, 1000),
    "TochaParede": (120, 300),
}

OBJETOS_CHAO = {
    "RochaCaverna_A", "RochaCaverna_B", "RochaCaverna_C",
    "Estalagmite", "EntradaCaverna",
    "Cristal_A", "Cristal_B",
    "Cogumelo_A", "Cogumelo_B",
    "MinerioFerro", "MinerioCobre", "PedraSalitre",
    "Braseiro", "Mecanismo", "Portao", "Portao_Moldura",
}

OBJETOS_EMISSIVOS = {
    "Cristal_A", "Cristal_B", "Cogumelo_A", "Cogumelo_B", "TochaParede",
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


class MalhaCaverna:
    """Acumula sub-peças fechadas (manifold) com cor por vértice e slot opcional Emissivo."""

    def __init__(self, nome, suavizar=False, angulo_vivo=40.0):
        self.nome = nome
        self.suavizar = suavizar
        self.angulo_vivo = angulo_vivo
        self.vertices = []
        self.faces = []
        self.cores_faces = []  # lista de tuplas de RGBA, uma por vértice de cada face
        self.mats_faces = []   # índice de material por face (0 = CorDeVertice, 1 = Emissivo)

    def juntar_cores_vertice(self, vertices, faces, cores_vertices, mat_idx=0):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        for face in faces:
            self.faces.append(tuple(inicio + i for i in face))
            self.cores_faces.append(tuple(cores_vertices[i] for i in face))
            self.mats_faces.append(mat_idx)

    def juntar_cor_face(self, vertices, faces, cor_ou_lista, mat_idx=0):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        eh_unica = (
            isinstance(cor_ou_lista, tuple)
            and len(cor_ou_lista) == 4
            and isinstance(cor_ou_lista[0], float)
        )
        for idx, face in enumerate(faces):
            rgba = cor_ou_lista if eh_unica else cor_ou_lista[idx]
            self.faces.append(tuple(inicio + i for i in face))
            self.cores_faces.append(tuple(rgba for _ in face))
            self.mats_faces.append(mat_idx)

    def assentar_base(self):
        """Translada a malha em Y para apoiar exatamente em y = 0 sem colapsar faces."""
        min_y = min(v[1] for v in self.vertices)
        if abs(min_y) > 1e-6:
            self.vertices = [(x, y - min_y, z) for x, y, z in self.vertices]

    def assentar_topo(self):
        """Translada a malha em Y para fixar o topo exatamente em y = 0 (estalactites)."""
        max_y = max(v[1] for v in self.vertices)
        if abs(max_y) > 1e-6:
            self.vertices = [(x, y - max_y, z) for x, y, z in self.vertices]

    def objeto(self, material_base, material_emissivo=None):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)

        tem_emissivo = any(idx == 1 for idx in self.mats_faces)
        dados.materials.append(material_base)
        if tem_emissivo:
            assert material_emissivo is not None, self.nome + ": falta material Emissivo"
            dados.materials.append(material_emissivo)

        for poly, m_idx in zip(dados.polygons, self.mats_faces):
            poly.material_index = m_idx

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

        # UVMap triplanar limpo para o shader Jogo/Emissivo (ruído animado sem esticar).
        uv_layer = dados.uv_layers.new(name="UVMap")
        uv_data = uv_layer.data
        verts = dados.vertices
        loops = dados.loops
        for poly in dados.polygons:
            nx, ny, nz = abs(poly.normal.x), abs(poly.normal.y), abs(poly.normal.z)
            for li in poly.loop_indices:
                co = verts[loops[li].vertex_index].co
                if nz >= nx and nz >= ny:
                    uv_data[li].uv = (co.x, co.y)
                elif nx >= ny:
                    uv_data[li].uv = (co.y, co.z)
                else:
                    uv_data[li].uv = (co.x, co.z)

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
                   fechar_polos=True, ondulacao_fn=None, offset_ang=0.0, mat_idx=0):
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

    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=mat_idx)


def adicionar_esfera(m, centro, escala, cor_fn, lados=8, faixas=4,
                     deform_fn=None, rot_euler=(0.0, 0.0, 0.0), mat_idx=0):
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

    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=mat_idx)


def adicionar_caixa(m, centro, tamanho, cor_ou_fn, rot_euler=(0.0, 0.0, 0.0), mat_idx=0):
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
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices], mat_idx=mat_idx)
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn, mat_idx=mat_idx)


def adicionar_prisma_z(m, contorno_xy, z0, z1, cor_ou_fn, mat_idx=0):
    """Extruda um polígono 2D convexo em Z=[z0, z1]."""
    k = len(contorno_xy)
    assert k >= 3
    vertices = [(x, y, z0) for x, y in contorno_xy] + [(x, y, z1) for x, y in contorno_xy]
    faces = [tuple(reversed(range(k)))]
    for j in range(k):
        nxt = (j + 1) % k
        faces.append((j, nxt, k + nxt, k + j))
    faces.append(tuple(k + j for j in range(k)))
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices], mat_idx=mat_idx)
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn, mat_idx=mat_idx)


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_fn, escala_topo=1.0, mat_idx=0):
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
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


def adicionar_anel_z(m, centro, r_in, r_out, z0, z1, lados, cor_fn, offset_ang=0.0, mat_idx=0):
    """Anel vazado 100% manifold com furo central real ao longo de Z (8 * lados tri)."""
    cx, cy, cz = centro
    assert 0.0 < r_in < r_out and z1 > z0 and lados >= 3
    ext0, ext1, int0, int1 = [], [], [], []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        ext0.append((cx + r_out * ca, cy + r_out * sa, cz + z0))
        ext1.append((cx + r_out * ca, cy + r_out * sa, cz + z1))
        int0.append((cx + r_in * ca, cy + r_in * sa, cz + z0))
        int1.append((cx + r_in * ca, cy + r_in * sa, cz + z1))
    vertices = ext0 + ext1 + int0 + int1
    n = lados
    faces = []
    for j in range(n):
        k = (j + 1) % n
        faces.append((j, k, n + k, n + j))                  # parede externa
        faces.append((2 * n + k, 2 * n + j, 3 * n + j, 3 * n + k))  # parede interna
        faces.append((j, 2 * n + j, 2 * n + k, k))          # face traseira z0
        faces.append((n + j, n + k, 3 * n + k, 3 * n + j))  # face frontal z1
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


def adicionar_anel_y(m, centro, r_in, r_out, y0, y1, lados, cor_fn, rot_euler=(0.0, 0.0, 0.0), mat_idx=0):
    """Anel vazado 100% manifold com furo ao longo de Y (8 * lados tri)."""
    cx, cy, cz = centro
    rot = Euler(rot_euler, "XYZ").to_matrix()
    ext0, ext1, int0, int1 = [], [], [], []
    for j in range(lados):
        ang = math.tau * j / lados
        ca, sa = math.cos(ang), math.sin(ang)
        for lst, r, y in ((ext0, r_out, y0), (ext1, r_out, y1), (int0, r_in, y0), (int1, r_in, y1)):
            v = rot @ Vector((r * ca, y, r * sa)) + Vector((cx, cy, cz))
            lst.append(tuple(v))
    vertices = ext0 + ext1 + int0 + int1
    n = lados
    faces = []
    for j in range(n):
        k = (j + 1) % n
        faces.append((j, k, n + k, n + j))
        faces.append((2 * n + k, 2 * n + j, 3 * n + j, 3 * n + k))
        faces.append((j, 2 * n + j, 2 * n + k, k))
        faces.append((n + j, n + k, 3 * n + k, 3 * n + j))
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


def adicionar_elo_corrente(m, centro, eixo_long, eixo_larg, comp, larg, esp, cor_fn, mat_idx=0):
    """Elo de corrente retangular vazado (furo real, 100% manifold, 32 tri)."""
    u = Vector(eixo_long).normalized()
    v = Vector(eixo_larg).normalized()
    w = u.cross(v).normalized()
    v = w.cross(u).normalized()
    c = Vector(centro)

    a_out, b_out = comp * 0.5, larg * 0.5
    borda = min(comp, larg) * 0.26
    a_in = max(0.008, a_out - borda)
    b_in = max(0.008, b_out - borda)
    hw = esp * 0.5

    cantos_ext = ((-a_out, -b_out), (a_out, -b_out), (a_out, b_out), (-a_out, b_out))
    cantos_int = ((-a_in, -b_in), (a_in, -b_in), (a_in, b_in), (-a_in, b_in))

    def pt(px, py, pz):
        return tuple(c + u * px + v * py + w * pz)

    ext0 = [pt(x, y, -hw) for x, y in cantos_ext]
    ext1 = [pt(x, y, hw) for x, y in cantos_ext]
    int0 = [pt(x, y, -hw) for x, y in cantos_int]
    int1 = [pt(x, y, hw) for x, y in cantos_int]
    vertices = ext0 + ext1 + int0 + int1
    n = 4
    faces = []
    for j in range(n):
        k = (j + 1) % n
        faces.append((j, k, n + k, n + j))
        faces.append((2 * n + k, 2 * n + j, 3 * n + j, 3 * n + k))
        faces.append((j, 2 * n + j, 2 * n + k, k))
        faces.append((n + j, n + k, 3 * n + k, 3 * n + j))
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


def adicionar_cristal(m, base, direcao, comp, r_base, r_ombro, lados, cor_fn,
                      frac_ombro=0.70, mat_idx=1):
    """Prisma pontudo facetado de cristal (4 * lados - 2 tri, 100% manifold)."""
    p0 = Vector(base)
    t = Vector(direcao).normalized()
    guia = Vector((0, 0, 1)) if abs(t.z) < 0.85 else Vector((1, 0, 0))
    u = t.cross(guia).normalized()
    v = t.cross(u).normalized()

    p_ombro = p0 + t * (comp * frac_ombro)
    p_ponta = p0 + t * comp

    vertices = []
    cores = []
    for j in range(lados):
        ang = math.tau * j / lados
        # Leve assimetria natural entre faces do cristal.
        assim = 1.0 + 0.08 * math.sin(2.0 * ang + 0.7)
        p = tuple(p0 + (u * math.cos(ang) + v * math.sin(ang)) * (r_base * assim))
        vertices.append(p)
        cores.append(cor_fn(p, 0.0))
    for j in range(lados):
        ang = math.tau * j / lados
        assim = 1.0 + 0.08 * math.sin(2.0 * ang + 0.7)
        p = tuple(p_ombro + (u * math.cos(ang) + v * math.sin(ang)) * (r_ombro * assim))
        vertices.append(p)
        cores.append(cor_fn(p, frac_ombro))
    idx_ponta = len(vertices)
    pt_ponta = tuple(p_ponta)
    vertices.append(pt_ponta)
    cores.append(cor_fn(pt_ponta, 1.0))

    faces = [tuple(reversed(range(lados)))]
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((j, k, lados + k, lados + j))
        faces.append((lados + j, lados + k, idx_ponta))
    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=mat_idx)


def adicionar_piramide_quad(m, centro_base, hx, hz, y_ponta, cor_fn, mat_idx=0):
    """Pirâmide fechada de base quadrada (6 tri, 100% manifold)."""
    cx, cy, cz = centro_base
    vertices = [
        (cx - hx, cy, cz - hz),
        (cx + hx, cy, cz - hz),
        (cx + hx, cy, cz + hz),
        (cx - hx, cy, cz + hz),
        (cx, y_ponta, cz),
    ]
    faces = [
        (0, 3, 2, 1),
        (0, 1, 4),
        (1, 2, 4),
        (2, 3, 4),
        (3, 0, 4),
    ]
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


def adicionar_tigela(m, centro_xz, y_polo_ext, perfil_raios_y, y_polo_int, lados, cor_fn, mat_idx=0):
    """Tigela oca de revolução 100% manifold (2 * lados * len(perfil) tri)."""
    cx, cz = centro_xz
    vertices = [(cx, y_polo_ext, cz)]
    for raio, y in perfil_raios_y:
        for j in range(lados):
            ang = math.tau * j / lados
            vertices.append((cx + raio * math.cos(ang), y, cz + raio * math.sin(ang)))
    idx_int = len(vertices)
    vertices.append((cx, y_polo_int, cz))

    n_aneis = len(perfil_raios_y)
    faces = []
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + k, 1 + j))
        for i in range(n_aneis - 1):
            a0 = 1 + i * lados
            faces.append((a0 + j, a0 + k, a0 + lados + k, a0 + lados + j))
        ultimo = 1 + (n_aneis - 1) * lados
        faces.append((ultimo + j, ultimo + k, idx_int))
    m.juntar_cores_vertice(vertices, faces, [cor_fn(p) for p in vertices], mat_idx=mat_idx)


# ==================== Helpers de cor da Caverna ====================


def _cor_rocha(altura_ref, mais_escura=False, y_base=0.0):
    base = "rocha_media" if mais_escura else "rocha_base"
    luz = "rocha_base" if mais_escura else "rocha_luz"
    sombra = "rocha_abismo" if mais_escura else "rocha_sombra"

    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, base, luz, sombra,
            y_ao_max=max(0.40, altura_ref * 0.34),
            y_luz_ref=max(0.80, altura_ref * 0.95),
            forca_ao=0.66, forca_luz=0.48, variacao=0.065, y_base=y_base,
        )
    return fn


def _cor_musgo(y_base=0.0, altura_ref=0.5):
    def fn(p):
        return cor_gradiente(
            p, "musgo_base", "musgo_luz", "musgo_sombra",
            y_ao_max=max(0.12, altura_ref * 0.4),
            y_luz_ref=max(0.25, altura_ref),
            forca_ao=0.52, forca_luz=0.45, variacao=0.06, y_base=y_base,
        )
    return fn


def _cor_ferro(y_ref=1.0, y_base=0.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=max(0.15, y_ref * 0.25),
            y_luz_ref=max(0.40, y_ref),
            forca_ao=0.50, forca_luz=0.44, variacao=0.04, y_base=y_base,
        )
    return fn


def _cor_bronze(y_ref=0.6, y_base=0.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "bronze_base", "bronze_luz", "bronze_esc",
            y_ao_max=max(0.10, y_ref * 0.25),
            y_luz_ref=max(0.30, y_ref),
            forca_ao=0.45, forca_luz=0.45, variacao=0.035, y_base=y_base,
        )
    return fn


def _cor_madeira(y_ref=1.2, y_base=0.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "madeira_base", "madeira_luz", "madeira_sombra",
            y_ao_max=max(0.20, y_ref * 0.28),
            y_luz_ref=max(0.50, y_ref),
            forca_ao=0.56, forca_luz=0.42, variacao=0.05, y_base=y_base,
        )
    return fn


def _bloco_rocha(m, centro, escala, lados, faixas, semente_local, altura_ref,
                 achatar_topo=0.20, achatar_base=0.65, rot_euler=(0.0, 0.0, 0.0),
                 mais_escura=False, cor_fn_custom=None):
    """Massa rochosa angular facetada de caverna (cinza-azulada fria)."""
    rng = random.Random(SEMENTE + semente_local)
    f1 = rng.uniform(0.0, math.tau)
    f2 = rng.uniform(0.0, math.tau)
    inc_x = rng.uniform(-0.14, 0.14)
    inc_z = rng.uniform(-0.14, 0.14)

    def deform(lx, ly, lz):
        ang = math.atan2(lz, lx)
        # Quebras angulosas e camadas frias de basalto/calcário de caverna.
        facet = (
            1.0
            + 0.17 * math.sin(3.0 * ang + f1)
            + 0.11 * math.cos(5.0 * ang - 2.3 * ly + f2)
            + 0.08 * math.sin(4.0 * ly + f2)
        )
        nx = lx * facet + ly * inc_x
        nz = lz * facet + ly * inc_z
        ny = ly
        if ny > 0.52 and achatar_topo > 0.0:
            ny = 0.52 + (ny - 0.52) * (1.0 - achatar_topo)
        if ny < -0.50 and achatar_base > 0.0:
            ny = -0.50 + (ny + 0.50) * (1.0 - achatar_base)
        return nx, ny, nz

    cor_fn = cor_fn_custom or _cor_rocha(altura_ref, mais_escura=mais_escura)
    adicionar_esfera(m, centro, escala, cor_fn, lados=lados, faixas=faixas,
                     deform_fn=deform, rot_euler=rot_euler)


def _placa_musgo(m, centro, escala, semente_local, rot_euler=(0.0, 0.0, 0.0)):
    """Mancha discreta de musgo verde-escuro encostada na rocha (24 tri)."""
    rng = random.Random(SEMENTE + semente_local)
    fase = rng.uniform(0.0, math.tau)

    def deform(lx, ly, lz):
        ang = math.atan2(lz, lx)
        onda = 1.0 + 0.16 * math.sin(3.0 * ang + fase) + 0.08 * math.cos(4.0 * ang - fase)
        return lx * onda, ly * 0.75, lz * onda

    adicionar_esfera(
        m, centro, escala, _cor_musgo(centro[1] - escala[1], escala[1] * 2.0),
        lados=6, faixas=3, deform_fn=deform, rot_euler=rot_euler,
    )


def _octogono_chanfrado(hx, hz, chanfro):
    return [
        (-hx + chanfro, -hz), (hx - chanfro, -hz),
        (hx, -hz + chanfro), (hx, hz - chanfro),
        (hx - chanfro, hz), (-hx + chanfro, hz),
        (-hx, hz - chanfro), (-hx, -hz + chanfro),
    ]


# ==================== 1-3. Rochas de Parede (RochaCaverna_A, _B, _C) ====================


def rocha_caverna_a():
    """Bloco grande de parede reta encaixável (~4.3 × 3.7 × 2.3 m; 340 tri)."""
    m = MalhaCaverna("RochaCaverna_A", suavizar=False)
    _bloco_rocha(m, (0.0, 1.80, 0.0), (1.72, 1.92, 1.08), 10, 6, 101, 3.7, achatar_topo=0.24)
    _bloco_rocha(m, (-1.45, 1.48, 0.12), (1.06, 1.62, 0.94), 9, 5, 102, 3.7, achatar_topo=0.20, rot_euler=(0.0, 0.35, 0.0))
    _bloco_rocha(m, (1.42, 1.54, -0.08), (1.08, 1.68, 0.92), 9, 5, 103, 3.7, achatar_topo=0.22, rot_euler=(0.0, -0.42, 0.0))
    _bloco_rocha(m, (0.22, 0.68, 0.72), (0.98, 0.76, 0.64), 8, 4, 104, 3.7, achatar_topo=0.35, rot_euler=(0.0, 0.25, 0.0))
    _placa_musgo(m, (-0.75, 0.42, 0.88), (0.58, 0.22, 0.28), 105, (0.18, 0.20, 0.0))
    _placa_musgo(m, (0.85, 2.55, 0.76), (0.52, 0.24, 0.24), 106, (-0.12, -0.25, 0.15))
    m.assentar_base()
    return m


def rocha_caverna_b():
    """Bloco alto angular/canto para paredes e pilares (~3.6 × 4.6 × 2.7 m; 352 tri)."""
    m = MalhaCaverna("RochaCaverna_B", suavizar=False)
    _bloco_rocha(m, (-0.18, 2.28, -0.08), (1.28, 2.38, 1.18), 10, 7, 111, 4.6, achatar_topo=0.16)
    _bloco_rocha(m, (1.12, 1.62, 0.46), (1.02, 1.72, 1.02), 9, 5, 112, 4.6, achatar_topo=0.24, rot_euler=(0.0, 0.65, 0.0))
    _bloco_rocha(m, (-0.82, 3.18, 0.36), (0.94, 1.18, 0.88), 8, 5, 113, 4.6, achatar_topo=0.26, rot_euler=(0.10, -0.30, 0.08))
    _bloco_rocha(m, (-0.98, 0.72, 0.68), (0.82, 0.80, 0.72), 8, 4, 114, 4.6, achatar_topo=0.32)
    _placa_musgo(m, (0.48, 0.56, 1.12), (0.56, 0.22, 0.26), 115, (0.15, -0.35, 0.0))
    _placa_musgo(m, (-0.95, 2.15, 0.92), (0.44, 0.26, 0.22), 116, (0.0, 0.40, -0.15))
    m.assentar_base()
    return m


def rocha_caverna_c():
    """Bloco largo escalonado para parede baixa, degrau ou teto (~4.7 × 2.9 × 2.5 m; 340 tri)."""
    m = MalhaCaverna("RochaCaverna_C", suavizar=False)
    _bloco_rocha(m, (-0.25, 1.38, 0.0), (1.68, 1.48, 1.18), 10, 6, 121, 2.9, achatar_topo=0.34)
    _bloco_rocha(m, (1.42, 1.10, 0.14), (1.14, 1.18, 1.02), 8, 6, 122, 2.9, achatar_topo=0.30, rot_euler=(0.0, -0.50, 0.0))
    _bloco_rocha(m, (-1.62, 0.92, -0.18), (0.98, 1.02, 0.92), 8, 5, 123, 2.9, achatar_topo=0.26, rot_euler=(0.0, 0.45, 0.0))
    _bloco_rocha(m, (0.45, 0.56, -0.82), (0.96, 0.64, 0.66), 8, 4, 124, 2.9, achatar_topo=0.38)
    _placa_musgo(m, (-0.25, 2.38, 0.35), (0.72, 0.18, 0.42), 125, (0.12, 0.15, 0.0))
    _placa_musgo(m, (1.28, 1.88, 0.48), (0.52, 0.18, 0.34), 126, (0.10, -0.25, -0.08))
    m.assentar_base()
    return m


# ==================== 4-5. Estalactite e Estalagmite ====================


def estalactite():
    """Formação cônica facetada pendente do teto; pivô no topo y = 0, desce em -Y (154 tri)."""
    m = MalhaCaverna("Estalactite", suavizar=False)

    def cor_teto(p, t=0.0, ang=0.0):
        # Mais escura perto do teto (y = 0) e levemente mais fria/clara na ponta úmida.
        y_rel = max(0.0, min(1.0, -p[1] / 1.75))
        rgb = misturar_rgb("rocha_sombra", "rocha_luz", 0.22 + 0.52 * y_rel)
        delta = ruido_vertice(p, 0.06)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Ponta principal (6 anéis × 7 lados = 84 tri)
    pts_main = [
        (0.00, -0.02, 0.00),
        (0.02, -0.34, -0.01),
        (-0.01, -0.72, 0.02),
        (0.02, -1.10, 0.00),
        (-0.01, -1.46, -0.01),
        (0.00, -1.72, 0.00),
    ]
    rs_main = [0.28, 0.21, 0.15, 0.10, 0.055, 0.016]
    adicionar_tubo(
        m, pts_main, rs_main, cor_teto, lados=7,
        ondulacao_fn=lambda t, a: 1.0 + 0.12 * math.sin(3.0 * a + t * 2.5),
    )

    # Segunda ponta colada à base (4 anéis × 5 lados = 40 tri)
    pts_s1 = [(0.16, -0.02, 0.10), (0.18, -0.28, 0.11), (0.16, -0.62, 0.10), (0.15, -0.92, 0.09)]
    adicionar_tubo(m, pts_s1, [0.14, 0.10, 0.058, 0.014], cor_teto, lados=5)

    # Terceira ponta menor (3 anéis × 5 lados = 30 tri)
    pts_s2 = [(-0.15, -0.02, -0.11), (-0.17, -0.28, -0.12), (-0.16, -0.58, -0.10)]
    adicionar_tubo(m, pts_s2, [0.12, 0.072, 0.014], cor_teto, lados=5)

    m.assentar_topo()
    return m


def estalagmite():
    """Formação cônica facetada saindo do chão; pivô na base y = 0, sobe em +Y (154 tri)."""
    m = MalhaCaverna("Estalagmite", suavizar=False)
    cor = _cor_rocha(1.55)

    # Coluna principal robusta (6 anéis × 7 lados = 84 tri)
    pts_main = [
        (0.00, 0.03, 0.00),
        (0.02, 0.30, 0.01),
        (-0.01, 0.62, -0.02),
        (0.02, 0.96, 0.01),
        (0.00, 1.28, 0.00),
        (0.01, 1.52, -0.01),
    ]
    rs_main = [0.34, 0.27, 0.21, 0.145, 0.088, 0.036]
    adicionar_tubo(
        m, pts_main, rs_main, cor, lados=7,
        ondulacao_fn=lambda t, a: 1.0 + 0.13 * math.cos(3.0 * a - t * 2.0),
    )

    # Formação lateral média (4 anéis × 5 lados = 40 tri)
    pts_s1 = [(0.22, 0.02, 0.14), (0.24, 0.28, 0.15), (0.22, 0.58, 0.13), (0.21, 0.84, 0.12)]
    adicionar_tubo(m, pts_s1, [0.18, 0.13, 0.082, 0.028], cor, lados=5)

    # Formação lateral baixa (3 anéis × 5 lados = 30 tri)
    pts_s2 = [(-0.22, 0.02, -0.12), (-0.23, 0.26, -0.13), (-0.21, 0.54, -0.11)]
    adicionar_tubo(m, pts_s2, [0.15, 0.096, 0.030], cor, lados=5)

    m.assentar_base()
    return m


# ==================== 6. Entrada da Caverna ====================


def entrada_caverna():
    """Arco de rocha escuro, boca da caverna (~8.8 × 6.0 × 4.2 m; vão livre ~3.8 × 3.4 m; 1.160 tri)."""
    m = MalhaCaverna("EntradaCaverna", suavizar=False)

    def cor_arco(p):
        # Escurece fortemente para dentro da boca (centro X próximo de 0 e Z atrás) dando profundidade.
        dist_centro = math.hypot(p[0] * 0.42, max(0.0, 2.8 - p[1]) * 0.55)
        fator_boca = max(0.0, min(1.0, 1.0 - dist_centro / 2.2)) * max(0.0, min(1.0, (0.9 - p[2]) / 2.4))
        base = cor_gradiente(
            p, "rocha_media", "rocha_luz", "rocha_abismo",
            y_ao_max=1.20, y_luz_ref=5.60,
            forca_ao=0.68, forca_luz=0.42, variacao=0.06,
        )
        abismo = RGB["rocha_abismo"]
        t = fator_boca * 0.72
        return quantizar_cor((
            base[0] * (1.0 - t) + abismo[0] * t,
            base[1] * (1.0 - t) + abismo[1] * t,
            base[2] * (1.0 - t) + abismo[2] * t,
        ))

    # Pilar esquerdo (3 blocos empilhados inclinando-se para o arco; 100 + 80 + 72 = 252 tri)
    _bloco_rocha(m, (-3.15, 1.25, 0.05), (1.38, 1.42, 1.78), 10, 6, 201, 5.8,
                 achatar_topo=0.22, cor_fn_custom=cor_arco)
    _bloco_rocha(m, (-2.88, 2.75, -0.06), (1.26, 1.32, 1.66), 8, 6, 202, 5.8,
                 achatar_topo=0.18, rot_euler=(0.0, 0.25, -0.18), cor_fn_custom=cor_arco)
    _bloco_rocha(m, (-2.12, 4.02, 0.08), (1.28, 1.18, 1.56), 9, 5, 203, 5.8,
                 achatar_topo=0.22, rot_euler=(0.0, -0.20, -0.35), cor_fn_custom=cor_arco)

    # Pilar direito assimétrico (100 + 80 + 72 = 252 tri)
    _bloco_rocha(m, (3.18, 1.22, -0.08), (1.42, 1.38, 1.74), 10, 6, 204, 5.8,
                 achatar_topo=0.24, cor_fn_custom=cor_arco)
    _bloco_rocha(m, (2.86, 2.68, 0.10), (1.28, 1.34, 1.64), 8, 6, 205, 5.8,
                 achatar_topo=0.20, rot_euler=(0.0, -0.32, 0.16), cor_fn_custom=cor_arco)
    _bloco_rocha(m, (2.06, 3.96, -0.05), (1.26, 1.20, 1.58), 9, 5, 206, 5.8,
                 achatar_topo=0.20, rot_euler=(0.0, 0.22, 0.34), cor_fn_custom=cor_arco)

    # Abóbada superior fechando o arco com folga acima de y = 3.45 m (4 × 80 = 320 tri)
    _bloco_rocha(m, (-1.05, 4.78, 0.18), (1.48, 1.16, 1.62), 8, 6, 207, 5.8,
                 achatar_topo=0.26, achatar_base=0.35, rot_euler=(0.05, 0.15, -0.16), cor_fn_custom=cor_arco)
    _bloco_rocha(m, (0.98, 4.82, -0.14), (1.52, 1.18, 1.66), 8, 6, 208, 5.8,
                 achatar_topo=0.28, achatar_base=0.35, rot_euler=(-0.06, -0.18, 0.15), cor_fn_custom=cor_arco)
    _bloco_rocha(m, (0.04, 5.02, 0.04), (1.55, 1.12, 1.72), 8, 6, 209, 5.8,
                 achatar_topo=0.32, achatar_base=0.40, cor_fn_custom=cor_arco)
    _bloco_rocha(m, (0.00, 4.56, -1.10), (2.25, 1.02, 1.05), 8, 6, 210, 5.8,
                 achatar_topo=0.24, achatar_base=0.30, cor_fn_custom=cor_arco)

    # 2 contrafortes externos que prendem o arco nas encostas (2 × 48 = 96 tri)
    _bloco_rocha(m, (-3.85, 0.88, 0.85), (1.02, 0.98, 0.94), 8, 4, 211, 5.8,
                 achatar_topo=0.32, cor_fn_custom=cor_arco)
    _bloco_rocha(m, (3.82, 0.84, 0.78), (1.06, 0.94, 0.96), 8, 4, 212, 5.8,
                 achatar_topo=0.30, cor_fn_custom=cor_arco)

    # 4 estalactites rochosas pendendo dos dentes da boca da caverna (4 × 24 = 96 tri)
    dentes_teto = (
        (-1.12, 3.86, 1.18, 0.62, 0.18),
        (-0.34, 4.02, 1.28, 0.52, 0.15),
        (0.46, 3.98, 1.22, 0.58, 0.16),
        (1.18, 3.82, 1.12, 0.66, 0.19),
    )
    for dx, dy, dz, comp, r0 in dentes_teto:
        adicionar_tubo(
            m, [(dx, dy + 0.12, dz), (dx, dy - comp * 0.48, dz), (dx, dy - comp, dz)],
            [r0, r0 * 0.58, 0.02], lambda p, t=0.0, a=0.0: cor_arco(p), lados=4,
        )

    # 4 placas discretas de musgo úmido nas ombreiras e no topo do arco (4 × 24 = 96 tri)
    _placa_musgo(m, (-2.65, 1.75, 1.48), (0.66, 0.34, 0.28), 213, (0.12, 0.30, 0.0))
    _placa_musgo(m, (2.72, 1.52, 1.42), (0.62, 0.32, 0.26), 214, (0.10, -0.28, 0.0))
    _placa_musgo(m, (-0.95, 5.45, 0.85), (0.84, 0.24, 0.44), 215, (0.20, 0.10, -0.12))
    _placa_musgo(m, (1.12, 5.38, 0.72), (0.76, 0.22, 0.40), 216, (0.18, -0.15, 0.10))

    # 2 pedras menores junto aos pés da entrada (2 × 24 = 48 tri)
    _bloco_rocha(m, (-2.28, 0.36, 1.48), (0.58, 0.42, 0.52), 6, 3, 217, 5.8, cor_fn_custom=cor_arco)
    _bloco_rocha(m, (2.34, 0.38, 1.42), (0.54, 0.44, 0.48), 6, 3, 218, 5.8, cor_fn_custom=cor_arco)

    m.assentar_base()
    return m


# ==================== 7-8. Cristais Emissivos (Cristal_A, Cristal_B) ====================


def _cor_cristal(nome_base, nome_meio, nome_ponta):
    def fn(p, frac):
        if frac < 0.62:
            rgb = misturar_rgb(nome_base, nome_meio, frac / 0.62)
        else:
            rgb = misturar_rgb(nome_meio, nome_ponta, (frac - 0.62) / 0.38)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))
    return fn


def cristal_a():
    """Aglomerado de cristais ciano pontudos sobre base rochosa (slot 0 rocha, slot 1 Emissivo; 192 tri)."""
    m = MalhaCaverna("Cristal_A", suavizar=False)
    cor_c = _cor_cristal("cristal_ciano_base", "cristal_ciano_meio", "cristal_ciano_ponta")

    # Base rochosa escura (slot 0: 48 + 24 = 72 tri)
    _bloco_rocha(m, (0.0, 0.18, 0.0), (0.46, 0.24, 0.42), 8, 4, 301, 0.55, mais_escura=True)
    _bloco_rocha(m, (0.28, 0.12, 0.20), (0.24, 0.16, 0.22), 6, 3, 302, 0.55, mais_escura=True)

    # 6 cristais pontudos ciano (slot 1: 3×22 + 3×18 = 120 tri)
    pontas = (
        ((0.00, 0.14, 0.00), (0.06, 1.00, -0.04), 1.02, 0.145, 0.130, 6),
        ((-0.14, 0.14, 0.08), (-0.34, 0.92, 0.22), 0.78, 0.115, 0.102, 6),
        ((0.15, 0.13, -0.08), (0.36, 0.90, -0.26), 0.72, 0.108, 0.095, 6),
        ((0.10, 0.12, 0.16), (0.30, 0.80, 0.52), 0.52, 0.088, 0.078, 5),
        ((-0.16, 0.12, -0.14), (-0.42, 0.78, -0.44), 0.48, 0.084, 0.072, 5),
        ((-0.02, 0.12, -0.20), (-0.06, 0.68, -0.72), 0.40, 0.074, 0.064, 5),
    )
    for base, direcao, comp, rb, ro, lados in pontas:
        adicionar_cristal(m, base, direcao, comp, rb, ro, lados, cor_c, mat_idx=1)

    m.assentar_base()
    return m


def cristal_b():
    """Aglomerado aberto de cristais lilás sobre base rochosa (slot 0 rocha, slot 1 Emissivo; 222 tri)."""
    m = MalhaCaverna("Cristal_B", suavizar=False)
    cor_c = _cor_cristal("cristal_lilas_base", "cristal_lilas_meio", "cristal_lilas_ponta")

    # Base rochosa larga (slot 0: 48 + 36 = 84 tri)
    _bloco_rocha(m, (-0.06, 0.16, 0.02), (0.54, 0.22, 0.48), 8, 4, 311, 0.50, mais_escura=True)
    _bloco_rocha(m, (0.32, 0.14, -0.16), (0.30, 0.18, 0.28), 6, 4, 312, 0.50, mais_escura=True)

    # 7 cristais lilás em leque largo (slot 1: 3×22 + 4×18 = 138 tri)
    pontas = (
        ((-0.04, 0.14, 0.00), (-0.12, 0.98, 0.08), 0.82, 0.138, 0.122, 6),
        ((0.18, 0.13, -0.06), (0.48, 0.85, -0.18), 0.72, 0.115, 0.102, 6),
        ((-0.24, 0.12, 0.12), (-0.54, 0.80, 0.26), 0.64, 0.105, 0.092, 6),
        ((0.04, 0.12, 0.22), (0.14, 0.72, 0.68), 0.54, 0.090, 0.078, 5),
        ((-0.18, 0.11, -0.20), (-0.44, 0.70, -0.56), 0.50, 0.084, 0.074, 5),
        ((0.30, 0.12, 0.14), (0.64, 0.66, 0.38), 0.44, 0.076, 0.066, 5),
        ((0.10, 0.11, -0.26), (0.28, 0.64, -0.70), 0.40, 0.072, 0.062, 5),
    )
    for base, direcao, comp, rb, ro, lados in pontas:
        adicionar_cristal(m, base, direcao, comp, rb, ro, lados, cor_c, mat_idx=1)

    m.assentar_base()
    return m


# ==================== 9-10. Cogumelos Luminosos (Cogumelo_A, Cogumelo_B) ====================


def _cor_caule(altura_ref):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "caule_base", "caule_luz", "caule_sombra",
            y_ao_max=altura_ref * 0.42, y_luz_ref=altura_ref * 0.95,
            forca_ao=0.58, forca_luz=0.42, variacao=0.04,
        )
    return fn


def _adicionar_chapeu_cogumelo(m, centro, raio_xz, altura, lados, faixas,
                               inclin=(0.0, 0.0, 0.0), campanulado=False):
    """Chapéu luminoso de cogumelo (slot 1 Emissivo, verde-água claro)."""
    y_base = centro[1] - altura * 0.25

    def deform(lx, ly, lz):
        ang = math.atan2(lz, lx)
        borda = 1.0 + 0.07 * math.sin(3.0 * ang + 0.5)
        if ly < 0.0:
            # Parte de baixo achatada e ligeiramente côncava sob as lamelas.
            return lx * borda * 0.94, ly * 0.26, lz * borda * 0.94
        if campanulado:
            afinar = 1.0 - 0.34 * (ly ** 1.3)
            return lx * borda * afinar, ly * 1.08, lz * borda * afinar
        # Chapéu largo e arredondado
        return lx * borda, ly * 0.82, lz * borda

    def cor_chapeu(p):
        t = max(0.0, min(1.0, (p[1] - y_base) / max(0.02, altura * 1.15)))
        if t < 0.48:
            rgb = misturar_rgb("cogu_base", "cogu_meio", t / 0.48)
        else:
            rgb = misturar_rgb("cogu_meio", "cogu_topo", (t - 0.48) / 0.52)
        delta = ruido_vertice(p, 0.035)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    adicionar_esfera(
        m, centro, (raio_xz, altura, raio_xz * 0.96), cor_chapeu,
        lados=lados, faixas=faixas, deform_fn=deform, rot_euler=inclin, mat_idx=1,
    )


def cogumelo_a():
    """Trio de cogumelos esguios com chapéus campanulados verde-água (slot 0 caule, slot 1 Emissivo; 220 tri)."""
    m = MalhaCaverna("Cogumelo_A", suavizar=True, angulo_vivo=36.0)
    cor_st = _cor_caule(0.65)

    # 3 caules curvos (slot 0: 40 + 30 + 24 = 94 tri)
    adicionar_tubo(
        m, [(0.00, 0.02, 0.00), (0.03, 0.20, 0.02), (0.05, 0.40, 0.01), (0.02, 0.56, -0.02)],
        [0.068, 0.054, 0.044, 0.038], cor_st, lados=5, mat_idx=0,
    )
    adicionar_tubo(
        m, [(-0.14, 0.02, 0.08), (-0.19, 0.18, 0.12), (-0.22, 0.36, 0.14)],
        [0.052, 0.042, 0.032], cor_st, lados=5, mat_idx=0,
    )
    adicionar_tubo(
        m, [(0.13, 0.02, -0.08), (0.17, 0.13, -0.11), (0.19, 0.24, -0.12)],
        [0.042, 0.034, 0.025], cor_st, lados=4, mat_idx=0,
    )

    # 3 chapéus brilhantes (slot 1: 48 + 42 + 36 = 126 tri)
    _adicionar_chapeu_cogumelo(m, (0.02, 0.56, -0.02), 0.23, 0.18, 8, 4, (0.08, 0.0, -0.08), campanulado=True)
    _adicionar_chapeu_cogumelo(m, (-0.22, 0.36, 0.14), 0.16, 0.13, 7, 4, (0.14, 0.2, 0.16), campanulado=True)
    _adicionar_chapeu_cogumelo(m, (0.19, 0.24, -0.12), 0.12, 0.10, 6, 4, (-0.12, -0.2, -0.14), campanulado=True)

    m.assentar_base()
    return m


def cogumelo_b():
    """Trio de cogumelos baixos de chapéu largo verde-água (slot 0 caule, slot 1 Emissivo; 216 tri)."""
    m = MalhaCaverna("Cogumelo_B", suavizar=True, angulo_vivo=36.0)
    cor_st = _cor_caule(0.42)

    # 3 caules curtos e robustos (slot 0: 3 × 30 = 90 tri)
    adicionar_tubo(
        m, [(0.00, 0.02, 0.00), (0.01, 0.16, 0.01), (0.00, 0.31, 0.00)],
        [0.085, 0.068, 0.058], cor_st, lados=5, mat_idx=0,
    )
    adicionar_tubo(
        m, [(0.20, 0.02, 0.10), (0.24, 0.12, 0.13), (0.27, 0.23, 0.15)],
        [0.064, 0.052, 0.044], cor_st, lados=5, mat_idx=0,
    )
    adicionar_tubo(
        m, [(-0.18, 0.02, -0.12), (-0.22, 0.10, -0.15), (-0.25, 0.18, -0.17)],
        [0.054, 0.044, 0.036], cor_st, lados=5, mat_idx=0,
    )

    # 3 chapéus largos achatados (slot 1: 48 + 42 + 36 = 126 tri)
    _adicionar_chapeu_cogumelo(m, (0.00, 0.31, 0.00), 0.30, 0.14, 8, 4, (0.06, 0.1, 0.05), campanulado=False)
    _adicionar_chapeu_cogumelo(m, (0.27, 0.23, 0.15), 0.21, 0.10, 7, 4, (0.14, -0.2, -0.12), campanulado=False)
    _adicionar_chapeu_cogumelo(m, (-0.25, 0.18, -0.17), 0.17, 0.085, 6, 4, (-0.12, 0.3, 0.14), campanulado=False)

    m.assentar_base()
    return m


# ==================== 11-13. Minérios e Salitre ====================


def minerio_ferro():
    """Rocha facetada com veios/pepitas de minério de ferro (234 tri)."""
    m = MalhaCaverna("MinerioFerro", suavizar=False)

    def cor_veio_ferro(p):
        return cor_gradiente(
            p, "ferro_min_base", "ferro_min_luz", "ferro_ferrugem",
            y_ao_max=0.35, y_luz_ref=0.90,
            forca_ao=0.42, forca_luz=0.52, variacao=0.05,
        )

    # Rocha de base (72 + 42 = 114 tri)
    _bloco_rocha(m, (0.0, 0.44, 0.0), (0.62, 0.50, 0.56), 9, 5, 401, 0.95, achatar_topo=0.26)
    _bloco_rocha(m, (-0.38, 0.26, 0.24), (0.34, 0.30, 0.32), 7, 4, 402, 0.95, achatar_topo=0.22)

    # 4 nódulos angulosos + 2 veios retos de ferro cravados na rocha (96 + 24 = 120 tri)
    nodulos = (
        (0.32, 0.54, 0.26, (0.19, 0.16, 0.15), (0.2, 0.4, -0.3)),
        (-0.18, 0.64, -0.24, (0.20, 0.15, 0.16), (-0.3, 0.8, 0.2)),
        (0.16, 0.72, -0.02, (0.18, 0.15, 0.14), (0.1, -0.5, 0.4)),
        (-0.34, 0.40, 0.36, (0.15, 0.13, 0.14), (0.4, 0.2, 0.3)),
    )
    for idx, (cx, cy, cz, esc, rot) in enumerate(nodulos):
        _bloco_rocha(m, (cx, cy, cz), esc, 6, 3, 403 + idx, 0.95,
                     achatar_topo=0.0, achatar_base=0.0, rot_euler=rot, cor_fn_custom=cor_veio_ferro)

    adicionar_caixa(m, (0.04, 0.48, 0.44), (0.34, 0.11, 0.14), cor_veio_ferro, (0.12, 0.25, 0.38))
    adicionar_caixa(m, (-0.32, 0.52, -0.18), (0.28, 0.10, 0.12), cor_veio_ferro, (-0.18, -0.35, -0.45))

    m.assentar_base()
    return m


def minerio_cobre():
    """Rocha facetada com veios/pepitas de cobre alaranjado e azinhavre (258 tri)."""
    m = MalhaCaverna("MinerioCobre", suavizar=False)

    def cor_cobre(p):
        return cor_gradiente(
            p, "cobre_base", "cobre_luz", "cobre_azinhavre",
            y_ao_max=0.28, y_luz_ref=0.85,
            forca_ao=0.40, forca_luz=0.55, variacao=0.05,
        )

    # Rocha de base (72 + 42 = 114 tri)
    _bloco_rocha(m, (0.0, 0.42, 0.0), (0.58, 0.48, 0.54), 9, 5, 411, 0.90, achatar_topo=0.24)
    _bloco_rocha(m, (0.36, 0.25, -0.22), (0.32, 0.28, 0.30), 7, 4, 412, 0.90, achatar_topo=0.28)

    # 5 pepitas facetadas + 2 veios de cobre (120 + 24 = 144 tri)
    nodulos = (
        (-0.28, 0.52, 0.26, (0.18, 0.15, 0.15), (0.25, -0.4, 0.35)),
        (0.24, 0.60, 0.22, (0.17, 0.16, 0.14), (-0.2, 0.6, -0.25)),
        (0.02, 0.72, -0.12, (0.20, 0.14, 0.15), (0.15, 0.3, 0.2)),
        (0.40, 0.38, -0.28, (0.15, 0.13, 0.13), (-0.3, -0.5, 0.4)),
        (-0.22, 0.44, -0.34, (0.16, 0.14, 0.14), (0.35, 0.9, -0.2)),
    )
    for idx, (cx, cy, cz, esc, rot) in enumerate(nodulos):
        _bloco_rocha(m, (cx, cy, cz), esc, 6, 3, 413 + idx, 0.90,
                     achatar_topo=0.0, achatar_base=0.0, rot_euler=rot, cor_fn_custom=cor_cobre)

    adicionar_caixa(m, (-0.02, 0.46, 0.42), (0.32, 0.095, 0.12), cor_cobre, (0.15, -0.22, -0.42))
    adicionar_caixa(m, (0.30, 0.44, 0.12), (0.26, 0.09, 0.11), cor_fixa("cobre_azinhavre"), (-0.12, 0.42, 0.34))

    m.assentar_base()
    return m


def pedra_salitre():
    """Pedra escura com depósitos cristalinos creme-amarelados de salitre (174 tri)."""
    m = MalhaCaverna("PedraSalitre", suavizar=False)

    def cor_salitre(p, frac=0.5):
        if frac < 0.5:
            rgb = misturar_rgb("salitre_sombra", "salitre_base", frac * 2.0)
        else:
            rgb = misturar_rgb("salitre_base", "salitre_luz", (frac - 0.5) * 2.0)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Base rochosa (48 + 24 = 72 tri)
    _bloco_rocha(m, (0.0, 0.28, 0.0), (0.48, 0.34, 0.44), 8, 4, 421, 0.65, mais_escura=True)
    _bloco_rocha(m, (0.30, 0.16, 0.18), (0.24, 0.20, 0.22), 6, 3, 422, 0.65, mais_escura=True)

    # 2 crostas de salitre (48 tri) + 3 agulhas/depósitos pontudos (54 tri) = 102 tri
    _bloco_rocha(m, (-0.12, 0.46, 0.12), (0.24, 0.16, 0.22), 6, 3, 423, 0.65,
                 achatar_topo=0.15, cor_fn_custom=lambda p: cor_salitre(p, 0.65))
    _bloco_rocha(m, (0.18, 0.38, -0.14), (0.22, 0.15, 0.20), 6, 3, 424, 0.65,
                 achatar_topo=0.15, cor_fn_custom=lambda p: cor_salitre(p, 0.55))

    adicionar_cristal(m, (0.02, 0.36, 0.02), (0.14, 0.96, 0.10), 0.34, 0.095, 0.078, 5, cor_salitre, mat_idx=0)
    adicionar_cristal(m, (-0.18, 0.32, -0.06), (-0.42, 0.88, -0.18), 0.28, 0.080, 0.065, 5, cor_salitre, mat_idx=0)
    adicionar_cristal(m, (0.22, 0.24, 0.14), (0.45, 0.82, 0.34), 0.24, 0.072, 0.058, 5, cor_salitre, mat_idx=0)

    m.assentar_base()
    return m


# ==================== 14. Braseiro (puzzle dos 4 braseiros) ====================


def braseiro():
    """Tigela de ferro sobre pedestal robusto; encaixe da chama em (0, 0.90, 0) (484 tri)."""
    m = MalhaCaverna("Braseiro", suavizar=False)
    cor_f = _cor_ferro(1.05)
    cor_b = _cor_bronze(1.05)

    # 1. Base octogonal em dois degraus (28 + 28 = 56 tri)
    adicionar_prisma_y(m, _octogono_chanfrado(0.36, 0.36, 0.09), 0.00, 0.09, cor_f, escala_topo=0.92)
    adicionar_prisma_y(m, _octogono_chanfrado(0.28, 0.28, 0.07), 0.08, 0.18, cor_f, escala_topo=0.88)

    # 2. Coluna central torneada (4 anéis × 8 lados, polos=False = 60 tri)
    adicionar_tubo(
        m, [(0.0, 0.16, 0.0), (0.0, 0.36, 0.0), (0.0, 0.56, 0.0), (0.0, 0.72, 0.0)],
        [0.14, 0.105, 0.125, 0.16], cor_f, lados=8, fechar_polos=False,
    )

    # 3. 4 pés/contrafortes de ferro forjado dando presença medieval (4 × 20 = 80 tri)
    for i in range(4):
        ang = math.pi / 4.0 + i * math.pi / 2.0
        ca, sa = math.cos(ang), math.sin(ang)
        pts_pe = [
            (ca * 0.33, 0.06, sa * 0.33),
            (ca * 0.21, 0.38, sa * 0.21),
            (ca * 0.35, 0.78, sa * 0.35),
        ]
        adicionar_tubo(m, pts_pe, [0.044, 0.036, 0.042], cor_f, lados=4, fechar_polos=False, offset_ang=math.pi / 4.0)

    # 4. Tigela funda oca no topo (6 anéis × 10 lados = 120 tri; boca em y = 0.99, fundo interno em y = 0.80)
    perfil_tigela = (
        (0.22, 0.69),   # base externa
        (0.39, 0.80),   # bojo externo
        (0.46, 0.97),   # borda externa
        (0.41, 0.99),   # topo da borda
        (0.34, 0.86),   # parede interna
        (0.18, 0.81),   # fundo interno
    )
    adicionar_tigela(m, (0.0, 0.0), 0.65, perfil_tigela, 0.79, 10, cor_f)

    # 5. 4 alças/orelhas + 4 rebites de bronze na cintura da tigela (48 + 48 = 96 tri)
    for i in range(4):
        ang = i * math.pi / 2.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(m, (ca * 0.47, 0.94, sa * 0.47), (0.06, 0.09, 0.14), cor_f, (0.0, -ang, 0.0))
        ang_r = ang + math.pi / 4.0
        adicionar_caixa(m, (math.cos(ang_r) * 0.42, 0.88, math.sin(ang_r) * 0.42),
                        (0.055, 0.055, 0.055), cor_b, (0.0, -ang_r, 0.0))

    # 6. Cama de 6 toras/carvões cruzados deixando o centro (0, 0.90, 0) como encaixe da chama (72 tri)
    carvoes = (
        (-0.11, 0.85, 0.04, (0.28, 0.075, 0.085), (0.18, 0.35, 0.22), "carvao_esc"),
        (0.12, 0.86, -0.05, (0.26, 0.070, 0.080), (-0.15, -0.45, -0.24), "carvao_esc"),
        (0.02, 0.87, 0.12, (0.24, 0.068, 0.076), (0.22, 1.15, 0.16), "carvao_brasa"),
        (-0.04, 0.86, -0.13, (0.25, 0.072, 0.078), (-0.20, -1.25, -0.18), "carvao_esc"),
        (0.08, 0.89, 0.07, (0.16, 0.060, 0.068), (0.25, 0.70, -0.32), "carvao_brasa"),
        (-0.08, 0.89, -0.06, (0.15, 0.058, 0.064), (-0.28, -0.80, 0.28), "carvao_brasa"),
    )
    for cx, cy, cz, tam, rot, c_nome in carvoes:
        adicionar_caixa(m, (cx, cy, cz), tam, cor_fixa(c_nome), rot)

    return m


# ==================== 15-17. Engrenagens e Mecanismo ====================


def _construir_engrenagem(nome, n_dentes, lados_aro, r_furo, r_cubo, r_aro_in, r_aro_out,
                          r_ponta, esp_aro=0.080, esp_cubo=0.104):
    """Roda dentada com dentes trapezoidais nítidos, 4 raios e furo central passante em Z."""
    m = MalhaCaverna(nome, suavizar=False)
    cor_f = _cor_ferro(r_ponta * 2.0, y_base=-r_ponta)
    cor_b = _cor_bronze(r_cubo * 2.0, y_base=-r_cubo)

    # Aro externo vazado (8 * lados_aro tri)
    adicionar_anel_z(m, (0.0, 0.0, 0.0), r_aro_in, r_aro_out, -esp_aro * 0.5, esp_aro * 0.5, lados_aro, cor_f)

    # Dentes trapezoidais nítidos (n_dentes × 12 tri)
    passo = math.tau / n_dentes
    meia_base = passo * 0.27
    meia_topo = passo * 0.16
    r_raiz = r_aro_out - 0.012
    for i in range(n_dentes):
        ang = i * passo
        contorno = [
            (r_raiz * math.cos(ang - meia_base), r_raiz * math.sin(ang - meia_base)),
            (r_ponta * math.cos(ang - meia_topo), r_ponta * math.sin(ang - meia_topo)),
            (r_ponta * math.cos(ang + meia_topo), r_ponta * math.sin(ang + meia_topo)),
            (r_raiz * math.cos(ang + meia_base), r_raiz * math.sin(ang + meia_base)),
        ]
        adicionar_prisma_z(m, contorno, -esp_aro * 0.46, esp_aro * 0.46, cor_f)

    # Cubo central em bronze velho com furo real passante (8 * 10 = 80 tri)
    adicionar_anel_z(m, (0.0, 0.0, 0.0), r_furo, r_cubo, -esp_cubo * 0.5, esp_cubo * 0.5, 10, cor_b)

    # 4 raios conectando o cubo ao aro (4 × 12 = 48 tri)
    comp_raio = (r_aro_in - r_cubo) + 0.030
    r_medio = (r_cubo + r_aro_in) * 0.5
    larg_raio = max(0.048, r_aro_out * 0.18)
    for i in range(4):
        ang = i * math.pi / 2.0 + math.pi / 4.0
        adicionar_caixa(
            m, (r_medio * math.cos(ang), r_medio * math.sin(ang), 0.0),
            (comp_raio, larg_raio, esp_aro * 0.64), cor_f, (0.0, 0.0, ang),
        )

    return m


def engrenagem_grande():
    """Engrenagem de 12 dentes, raio primitivo 0.36 m, furo central 0.13 m (464 tri)."""
    return _construir_engrenagem(
        "Engrenagem_Grande",
        n_dentes=12, lados_aro=24,
        r_furo=0.065, r_cubo=0.125, r_aro_in=0.230, r_aro_out=0.326, r_ponta=0.410,
    )


def engrenagem_pequena():
    """Engrenagem de 8 dentes, raio primitivo 0.24 m, furo central 0.13 m (352 tri)."""
    return _construir_engrenagem(
        "Engrenagem_Pequena",
        n_dentes=8, lados_aro=16,
        r_furo=0.065, r_cubo=0.112, r_aro_in=0.142, r_aro_out=0.206, r_ponta=0.290,
    )


def mecanismo():
    """Suporte de pedra/madeira/ferro com 2 eixos em (-0.28, 0.86, 0.24) e (+0.32, 0.86, 0.24) (636 tri)."""
    m = MalhaCaverna("Mecanismo", suavizar=False)
    cor_p = _cor_rocha(1.40)
    cor_mad = _cor_madeira(1.45)
    cor_f = _cor_ferro(1.45)
    cor_b = _cor_bronze(1.45)

    # 1. Pedestal de pedra talhada em 2 degraus (28 + 28 = 56 tri)
    adicionar_prisma_y(m, _octogono_chanfrado(0.80, 0.42, 0.10), 0.00, 0.16, cor_p, escala_topo=0.96)
    adicionar_prisma_y(m, _octogono_chanfrado(0.70, 0.35, 0.08), 0.15, 0.30, cor_p, escala_topo=0.95)

    # 2. Armação robusta de madeira velha (8 × 12 = 96 tri)
    adicionar_caixa(m, (-0.58, 0.84, 0.00), (0.16, 1.12, 0.34), cor_mad)   # coluna esq
    adicionar_caixa(m, (0.58, 0.84, 0.00), (0.16, 1.12, 0.34), cor_mad)    # coluna dir
    adicionar_caixa(m, (0.00, 1.38, 0.00), (1.38, 0.16, 0.38), cor_mad)    # viga topo
    adicionar_caixa(m, (0.00, 0.38, 0.00), (1.24, 0.16, 0.34), cor_mad)    # viga base
    adicionar_caixa(m, (0.00, 0.86, -0.04), (1.04, 0.90, 0.16), cor_mad)   # painel central
    adicionar_caixa(m, (-0.64, 0.48, -0.22), (0.11, 0.42, 0.12), cor_mad, (0.48, 0.0, 0.0))
    adicionar_caixa(m, (0.64, 0.48, -0.22), (0.11, 0.42, 0.12), cor_mad, (0.48, 0.0, 0.0))
    adicionar_caixa(m, (0.00, 1.48, 0.00), (1.46, 0.06, 0.42), cor_f)      # chapa topo

    # 3. Placa frontal de ferro com cantoneiras e 6 rebites (10 × 12 = 120 tri)
    adicionar_caixa(m, (0.00, 0.86, 0.08), (1.12, 0.84, 0.08), cor_f)
    adicionar_caixa(m, (0.00, 1.25, 0.125), (1.18, 0.07, 0.04), cor_f)
    adicionar_caixa(m, (0.00, 0.47, 0.125), (1.18, 0.07, 0.04), cor_f)
    adicionar_caixa(m, (-0.54, 0.86, 0.125), (0.07, 0.82, 0.04), cor_f)
    for rx, ry in ((-0.48, 1.18), (0.00, 1.18), (0.48, 1.18), (-0.48, 0.54), (0.00, 0.54), (0.48, 0.54)):
        adicionar_caixa(m, (rx, ry, 0.145), (0.055, 0.055, 0.036), cor_b)

    # 4. 2 encaixes de engrenagem em x = -0.28 (Grande) e x = +0.32 (Pequena), y = 0.86, z = 0.24
    # Mancais em bronze (2 × 64 = 128 tri) + eixos de ferro (2 × 44 = 88 tri) + chavetas (24 tri)
    for ex in (-0.28, 0.32):
        adicionar_anel_z(m, (ex, 0.86, 0.14), 0.068, 0.125, -0.02, 0.055, 8, cor_b)
        adicionar_tubo(
            m, [(ex, 0.86, -0.24), (ex, 0.86, 0.14), (ex, 0.86, 0.35)],
            [0.056, 0.058, 0.054], cor_f, lados=8, eixo=(0, 1, 0), fechar_polos=False,
        )
        adicionar_caixa(m, (ex, 0.915, 0.27), (0.024, 0.022, 0.13), cor_b)

    # 5. Tambor traseiro de enrolar corrente da ponte (44 + 56 + 24 = 124 tri)
    adicionar_tubo(
        m, [(-0.42, 0.86, -0.22), (0.00, 0.86, -0.22), (0.42, 0.86, -0.22)],
        [0.12, 0.13, 0.12], cor_mad, lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    for sx in (-0.42, 0.42):
        contorno_flange = [
            (0.18 * math.cos(math.tau * j / 8), 0.86 + 0.18 * math.sin(math.tau * j / 8))
            for j in range(8)
        ]
        # Flanges laterais do tambor orientados em X (usando caixas octogonais ou prisma em Z? Aqui eixo X!)
        # Construímos diretamente como prisma em X via tubo curto de 2 anéis (8 lados, polos=False = 28 tri cada)
        adicionar_tubo(
            m, [(sx - 0.025, 0.86, -0.22), (sx + 0.025, 0.86, -0.22)],
            [0.175, 0.175], cor_f, lados=8, eixo=(0, 1, 0), fechar_polos=False,
        )
    adicionar_caixa(m, (-0.58, 0.86, -0.22), (0.10, 0.16, 0.24), cor_f)
    adicionar_caixa(m, (0.58, 0.86, -0.22), (0.10, 0.16, 0.24), cor_f)

    return m


# ==================== 18-19. Portão e Moldura Separada ====================


def portao():
    """Folha móvel do portão de grade ferro/madeira que sobe em +Y (2.40 × 2.85 m; 414 tri)."""
    m = MalhaCaverna("Portao", suavizar=False)
    cor_f = _cor_ferro(2.85)
    cor_mad = _cor_madeira(2.85)
    cor_b = _cor_bronze(2.85)

    # Quadro perimetral de madeira velha reforçada (4 × 12 = 48 tri)
    adicionar_caixa(m, (-1.13, 1.44, 0.0), (0.14, 2.76, 0.13), cor_mad)  # montante esq
    adicionar_caixa(m, (1.13, 1.44, 0.0), (0.14, 2.76, 0.13), cor_mad)   # montante dir
    adicionar_caixa(m, (0.00, 2.76, 0.0), (2.40, 0.18, 0.14), cor_mad)   # viga superior
    adicionar_caixa(m, (0.00, 0.34, 0.0), (2.36, 0.16, 0.13), cor_mad)   # viga inferior acima das lanças

    # 2 travessas horizontais de ferro escuro (24 tri)
    adicionar_caixa(m, (0.00, 1.15, 0.0), (2.22, 0.09, 0.085), cor_f)
    adicionar_caixa(m, (0.00, 1.96, 0.0), (2.22, 0.09, 0.085), cor_f)

    # 4 chapas de canto de ferro reforçando o quadro (48 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.08, 2.74, 0.0), (0.26, 0.22, 0.165), cor_f)
        adicionar_caixa(m, (sx * 1.08, 0.34, 0.0), (0.26, 0.20, 0.155), cor_f)

    # 7 barras verticais de ferro com pontas embaixo tocando y = 0 (7×12 + 7×6 = 126 tri)
    xs_barras = (-0.84, -0.56, -0.28, 0.00, 0.28, 0.56, 0.84)
    for bx in xs_barras:
        adicionar_caixa(m, (bx, 1.46, 0.0), (0.062, 2.48, 0.062), cor_f)
        adicionar_piramide_quad(m, (bx, 0.24, 0.0), 0.044, 0.044, 0.00, cor_f)

    # 10 rebites/braçadeiras nas junções (10 × 12 = 120 tri)
    for bx in (-0.84, -0.28, 0.00, 0.28, 0.84):
        adicionar_caixa(m, (bx, 1.15, 0.0), (0.095, 0.11, 0.105), cor_b)
        adicionar_caixa(m, (bx, 1.96, 0.0), (0.095, 0.11, 0.105), cor_b)

    # Argola de ferro no topo para o cabo/corrente de içamento (8 × 6 = 48 tri)
    adicionar_anel_z(m, (0.0, 2.94, 0.0), 0.065, 0.115, -0.025, 0.025, 6, cor_f)

    m.assentar_base()
    return m


def portao_moldura():
    """Moldura fixa de pedra e ferro para o Portao (mesma origem 0,0,0; vão 2.44 × 2.86 m; 360 tri)."""
    m = MalhaCaverna("Portao_Moldura", suavizar=False)
    cor_p = _cor_rocha(3.50)
    cor_f = _cor_ferro(3.50)

    # 2 pilastras laterais em 3 blocos de pedra talhada cada + bases (72 + 24 = 96 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.48, 0.18, 0.0), (0.58, 0.36, 0.64), cor_p)
        adicionar_caixa(m, (sx * 1.46, 0.78, 0.0), (0.48, 0.88, 0.56), cor_p)
        adicionar_caixa(m, (sx * 1.47, 1.66, 0.0), (0.50, 0.90, 0.58), cor_p)
        adicionar_caixa(m, (sx * 1.46, 2.52, 0.0), (0.48, 0.84, 0.56), cor_p)

    # Verga superior pesada em 3 pedras (com pedra-chave central saliente) + viga de ferro (36 + 12 = 48 tri)
    adicionar_caixa(m, (-0.98, 3.16, 0.0), (1.36, 0.54, 0.62), cor_p)
    adicionar_caixa(m, (0.98, 3.16, 0.0), (1.36, 0.54, 0.62), cor_p)
    adicionar_caixa(m, (0.00, 3.22, 0.0), (0.72, 0.66, 0.68), cor_p)
    adicionar_caixa(m, (0.00, 2.88, 0.0), (2.74, 0.10, 0.42), cor_f)

    # 2 trilhos-guia de ferro nas ombreiras (abas frente e trás deixando canal z in [-0.08, +0.08]; 48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 1.21, 1.44, sz * 0.125), (0.08, 2.88, 0.06), cor_f)

    # 2 capitéis + 4 grampos de ferro na pedra (72 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.50, 2.94, 0.0), (0.60, 0.16, 0.66), cor_p)
        adicionar_caixa(m, (sx * 1.46, 1.22, 0.0), (0.52, 0.08, 0.60), cor_f)
        adicionar_caixa(m, (sx * 1.46, 2.10, 0.0), (0.52, 0.08, 0.60), cor_f)

    # 2 blocos rochosos acoplados nas bordas externas para emendar com as paredes (2 × 48 = 96 tri)
    _bloco_rocha(m, (-1.92, 1.05, -0.05), (0.58, 1.18, 0.56), 8, 4, 501, 3.5)
    _bloco_rocha(m, (1.92, 1.02, 0.06), (0.58, 1.14, 0.56), 8, 4, 502, 3.5)

    m.assentar_base()
    return m


# ==================== 20. Ponte Levadiça (pivô na dobradiça) ====================


def ponte_levadica():
    """Ponte de tábuas com correntes; pivô na dobradiça (0,0,0), estende-se em +Z até 4.20 m (828 tri)."""
    rng = random.Random(SEMENTE + 20)
    m = MalhaCaverna("PonteLevadica", suavizar=False)
    cor_mad = _cor_madeira(1.2, y_base=-0.25)
    cor_f = _cor_ferro(2.6, y_base=-0.25)
    cor_b = _cor_bronze(0.6, y_base=-0.25)

    # 1. 10 tábuas transversais de madeira velha (piso nominal em y = 0.0; 10 × 12 = 120 tri)
    n_tabuas = 10
    z_ini, z_fim = 0.22, 4.02
    passo_z = (z_fim - z_ini) / (n_tabuas - 1)
    for i in range(n_tabuas):
        z = z_ini + i * passo_z
        larg_x = 2.52 + rng.uniform(-0.06, 0.06)
        esp_y = 0.085 + rng.uniform(-0.008, 0.008)
        prof_z = 0.365 + rng.uniform(-0.015, 0.012)
        dy = rng.uniform(-0.006, 0.006)
        rx = rng.uniform(-0.018, 0.018)
        rz = rng.uniform(-0.012, 0.012)
        adicionar_caixa(m, (0.0, -esp_y * 0.5 + dy, z), (larg_x, esp_y, prof_z), cor_mad, (rx, 0.0, rz))

    # 2. 3 longarinas longitudinais por baixo + 2 bordas/guarda-rodas laterais (5 × 12 = 60 tri)
    for lx in (-0.98, 0.00, 0.98):
        adicionar_caixa(m, (lx, -0.15, 2.08), (0.18, 0.14, 4.12), cor_mad)
    for sx in (-1.22, 1.22):
        adicionar_caixa(m, (sx, 0.045, 2.12), (0.14, 0.11, 4.04), cor_mad)

    # 3. Eixo e abraçadeiras de dobradiça exatamente em (0, 0, 0) (28 + 36 = 64 tri)
    adicionar_tubo(
        m, [(-1.34, -0.05, 0.00), (1.34, -0.05, 0.00)],
        [0.055, 0.055], cor_f, lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    for hx in (-0.98, 0.00, 0.98):
        adicionar_caixa(m, (hx, -0.04, 0.18), (0.22, 0.13, 0.42), cor_f)

    # 4. 4 chapas de ferro de reforço nas pontas + 2 olhais de engate das correntes (6 × 12 = 72 tri)
    for sx in (-1.22, 1.22):
        adicionar_caixa(m, (sx, 0.02, 0.46), (0.17, 0.15, 0.24), cor_f)
        adicionar_caixa(m, (sx, 0.02, 3.74), (0.17, 0.15, 0.30), cor_f)
        adicionar_caixa(m, (sx, 0.14, 3.70), (0.09, 0.13, 0.13), cor_b)

    # 5. 2 correntes laterais tensionadas com 8 elos reais vazados cada (2 × 8 × 32 = 512 tri)
    n_elos = 8
    for sx in (-1.22, 1.22):
        p_ini = Vector((sx, 0.18, 3.66))
        p_fim = Vector((sx, 2.58, 0.26))
        vetor = p_fim - p_ini
        comp_total = vetor.length
        dir_c = vetor.normalized()
        lat_x = Vector((1.0, 0.0, 0.0))
        normal_c = dir_c.cross(lat_x).normalized()

        comp_elo = (comp_total / n_elos) * 1.28
        larg_elo = 0.135
        esp_elo = 0.036
        for i in range(n_elos):
            t = (i + 0.5) / n_elos
            centro_elo = tuple(p_ini + vetor * t)
            eixo_larg = lat_x if (i % 2 == 0) else normal_c
            adicionar_elo_corrente(m, centro_elo, dir_c, eixo_larg, comp_elo, larg_elo, esp_elo, cor_f)

    return m


# ==================== 21. Tocha de Parede ====================


def tocha_parede():
    """Suporte de ferro na parede com haste e chama emissiva; pivô na placa z = 0, frente +Z (244 tri)."""
    m = MalhaCaverna("TochaParede", suavizar=False)
    cor_f = _cor_ferro(0.70, y_base=-0.25)
    cor_mad = _cor_madeira(0.65, y_base=-0.20)
    cor_b = _cor_bronze(0.60, y_base=-0.20)

    def cor_chama(p):
        t = max(0.0, min(1.0, (p[1] - 0.30) / 0.28))
        if t < 0.45:
            rgb = misturar_rgb("chama_base", "chama_meio", t / 0.45)
        else:
            rgb = misturar_rgb("chama_meio", "chama_ponta", (t - 0.45) / 0.55)
        delta = ruido_vertice(p, 0.04)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Slot 0 (CorDeVertice): suporte de parede + haste de madeira (188 tri)
    # Placa hexagonal vertical colada em z = 0..0.03 (20 tri)
    placa = [
        (-0.070, -0.14), (0.00, -0.19), (0.070, -0.14),
        (0.070, 0.14), (0.00, 0.19), (-0.070, 0.14),
    ]
    adicionar_prisma_z(m, placa, 0.00, 0.032, cor_f, mat_idx=0)
    # 2 rebites na placa (24 tri)
    adicionar_caixa(m, (0.0, 0.115, 0.038), (0.030, 0.030, 0.020), cor_b, mat_idx=0)
    adicionar_caixa(m, (0.0, -0.115, 0.038), (0.030, 0.030, 0.020), cor_b, mat_idx=0)

    # Braço horizontal + mão-francesa diagonal (24 tri)
    adicionar_caixa(m, (0.0, 0.04, 0.12), (0.036, 0.036, 0.19), cor_f, mat_idx=0)
    adicionar_caixa(m, (0.0, -0.035, 0.10), (0.030, 0.030, 0.19), cor_f, (-0.64, 0.0, 0.0), mat_idx=0)

    # Argola de ferro que abraça a tocha (8 × 6 = 48 tri)
    adicionar_anel_y(m, (0.0, 0.05, 0.215), 0.038, 0.058, -0.026, 0.026, 6, cor_f,
                     rot_euler=(0.34, 0.0, 0.0), mat_idx=0)

    # Haste de madeira inclinada ~20° para +Z (3 anéis × 6 lados = 36 tri)
    adicionar_tubo(
        m, [(0.0, -0.18, 0.135), (0.0, 0.05, 0.215), (0.0, 0.25, 0.285)],
        [0.022, 0.028, 0.034], cor_mad, lados=6, mat_idx=0,
    )
    # Copo/cabeça de ferro escuro segurando o fogo (3 anéis × 6 lados = 36 tri)
    adicionar_tubo(
        m, [(0.0, 0.22, 0.274), (0.0, 0.28, 0.296), (0.0, 0.34, 0.316)],
        [0.042, 0.068, 0.058], cor_f, lados=6, mat_idx=0,
    )

    # Slot 1 (Emissivo): chama facetada em duas línguas (36 + 20 = 56 tri)
    def deform_chama(lx, ly, lz):
        afinar = max(0.08, 1.0 - max(0.0, ly) * 0.78)
        curva_z = 0.14 * max(0.0, ly) * ly
        return lx * afinar, ly, lz * afinar + curva_z

    adicionar_esfera(
        m, (0.0, 0.42, 0.320), (0.068, 0.145, 0.068), cor_chama,
        lados=6, faixas=4, deform_fn=deform_chama, mat_idx=1,
    )
    adicionar_esfera(
        m, (0.028, 0.39, 0.335), (0.040, 0.095, 0.040), cor_chama,
        lados=5, faixas=3, deform_fn=deform_chama, rot_euler=(0.12, 0.0, -0.22), mat_idx=1,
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
    assert dados.color_attributes.active_color is not None, obj.name + ": sem atributo de cor"
    assert dados.uv_layers.active is not None, obj.name + ": sem UVMap"

    esperado_emissivo = obj.name in OBJETOS_EMISSIVOS
    if esperado_emissivo:
        assert len(dados.materials) == 2, obj.name + ": esperado 2 slots de material (CorDeVertice + Emissivo)"
        assert dados.materials[0].name == NOME_MATERIAL, obj.name + ": slot 0 deve ser CorDeVertice"
        assert dados.materials[1].name == NOME_EMISSIVO, obj.name + ": slot 1 deve ser Emissivo"
        usados = {p.material_index for p in dados.polygons}
        assert usados == {0, 1}, f"{obj.name}: ambos os slots devem ter faces ({usados})"
    else:
        assert len(dados.materials) == 1 and dados.materials[0].name == NOME_MATERIAL, obj.name + ": material inválido"

    # No Blender, Z corresponde ao Y (vertical) do Unity.
    if obj.name in OBJETOS_CHAO:
        min_y_unity = min(v.co.z for v in dados.vertices)
        assert abs(min_y_unity) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y_unity:.4f})"
    elif obj.name == "Estalactite":
        max_y_unity = max(v.co.z for v in dados.vertices)
        assert abs(max_y_unity) < 0.012, f"{obj.name}: topo fora de y=0 (max_y={max_y_unity:.4f})"

    dimensoes_unity = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    info_mat = "CorDeVertice+Emissivo" if esperado_emissivo else "CorDeVertice"
    print(
        f"VALIDADO {obj.name}: {n} tri ({info_mat}); dimensões Unity XYZ={tuple(round(v, 3) for v in dimensoes_unity)}",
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
    assert len(novo.data.materials) == len(obj.data.materials), obj.name + ": slots de material alterados"
    for m_orig, m_novo in zip(obj.data.materials, novo.data.materials):
        assert m_novo.name.split(".")[0] == m_orig.name, (
            f"{obj.name}: nome de material alterado ({m_orig.name} -> {m_novo.name})"
        )
    assert Counter(p.material_index for p in novo.data.polygons) == Counter(
        p.material_index for p in obj.data.polygons
    ), obj.name + ": faces por slot de material alteradas no FBX"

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

    print(f"FBX CONFERIDO: {obj.name} — escala, eixos, origem, triângulos, materiais e cores", flush=True)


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
    sombra.curvature_ridge_factor = 0.75
    sombra.curvature_valley_factor = 0.40
    sombra.show_specular_highlight = False
    sombra.background_type = "WORLD"
    # Fundo ardósia escuro frio para destacar rocha cinza-azulada, ferro e emissivos luminosos.
    cena.world.color = (0.16, 0.21, 0.28)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_Caverna")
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

    # 1) caverna_arquitetura.png — EntradaCaverna, RochaCaverna_A/B/C (+ encaixe), Estalactite e Estalagmite
    esconder_todos()
    posicionar("EntradaCaverna", (0.0, 3.2, 0.0), (0.0, 0.0, 0.0))
    posicionar("RochaCaverna_A", (-7.6, -2.0, 0.0), (0.0, 0.0, 0.10))
    posicionar("RochaCaverna_B", (-3.8, -2.1, 0.0), (0.0, 0.0, -0.15))
    posicionar("RochaCaverna_C", (1.2, -2.4, 0.0), (0.0, 0.0, 0.08))
    # Cópia de RochaCaverna_A encaixada ao lado de RochaCaverna_C provando continuidade de parede
    copias = [
        _clonar_para_render(por_nome["RochaCaverna_A"], "Rocha_Encaixe", (5.0, -2.2, 0.0), (0.0, 0.0, -0.12)),
    ]
    posicionar("Estalactite", (7.6, -2.2, 3.8), (0.0, 0.0, 0.25))
    posicionar("Estalagmite", (7.6, -2.2, 0.0), (0.0, 0.0, -0.30))
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.2, -24.0, 8.2)
    apontar(camera, (0.2, 0.0, 2.5))
    dados_cam.ortho_scale = 20.0
    cena.render.filepath = str(PREVIAS / "caverna_arquitetura.png")
    print("Renderizando caverna_arquitetura.png", flush=True)
    bpy.ops.render.render(write_still=True)
    for c in copias:
        bpy.data.objects.remove(c, do_unlink=True)

    # 2) caverna_brilho_minerios.png — Cristais (ciano/lilás), Cogumelos (verde-água) e Minérios/Salitre
    esconder_todos()
    posicionar("Cristal_A", (-2.6, 0.8, 0.0), (0.0, 0.0, 0.25))
    posicionar("Cristal_B", (-0.9, 0.8, 0.0), (0.0, 0.0, -0.20))
    posicionar("Cogumelo_A", (1.0, 0.8, 0.0), (0.0, 0.0, 0.15), 1.35)
    posicionar("Cogumelo_B", (2.5, 0.8, 0.0), (0.0, 0.0, -0.25), 1.35)
    posicionar("MinerioFerro", (-2.0, -1.6, 0.0), (0.0, 0.0, 0.20))
    posicionar("MinerioCobre", (0.0, -1.6, 0.0), (0.0, 0.0, -0.15))
    posicionar("PedraSalitre", (2.0, -1.6, 0.0), (0.0, 0.0, 0.30))
    cena.render.resolution_x = 1900
    cena.render.resolution_y = 1050
    camera.location = (0.0, -11.5, 4.4)
    apontar(camera, (0.0, -0.3, 0.55))
    dados_cam.ortho_scale = 7.6
    cena.render.filepath = str(PREVIAS / "caverna_brilho_minerios.png")
    print("Renderizando caverna_brilho_minerios.png", flush=True)
    bpy.ops.render.render(write_still=True)

    # 3) caverna_puzzles_mecanica.png — Braseiro, TochaParede, Engrenagens soltas, Mecanismo vazio e montado
    esconder_todos()
    posicionar("Braseiro", (-3.15, 0.0, 0.0), (0.0, 0.0, 0.25))
    posicionar("TochaParede", (-1.95, 0.2, 0.72), (0.0, 0.0, 0.35), 1.35)
    posicionar("Engrenagem_Grande", (-0.85, -0.6, 0.50), (0.0, 0.0, 0.18))
    posicionar("Engrenagem_Pequena", (0.10, -0.6, 0.42), (0.0, 0.0, -0.15))
    posicionar("Mecanismo", (1.25, 0.3, 0.0), (0.0, 0.0, 0.16))
    # Montagem real do Mecanismo à direita com as 2 engrenagens encaixadas e engrenadas
    rot_m = -0.20
    mx, my = 3.15, 0.3
    cos_m, sin_m = math.cos(rot_m), math.sin(rot_m)

    def pos_encaixe(ux, uy, uz):
        lx, ly, lz = para_blender((ux, uy, uz))
        return (mx + lx * cos_m - ly * sin_m, my + lx * sin_m + ly * cos_m, lz)

    copias = [
        _clonar_para_render(por_nome["Mecanismo"], "Mecanismo_Montado", (mx, my, 0.0), (0.0, 0.0, rot_m)),
        _clonar_para_render(
            por_nome["Engrenagem_Grande"], "Eng_G_Encaixada",
            pos_encaixe(-0.28, 0.86, 0.24), (0.0, 0.0, rot_m),
        ),
        _clonar_para_render(
            por_nome["Engrenagem_Pequena"], "Eng_P_Encaixada",
            pos_encaixe(0.32, 0.86, 0.24), (0.0, math.pi / 8.0, rot_m),
        ),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1050
    camera.location = (0.1, -12.5, 3.6)
    apontar(camera, (0.1, 0.0, 0.75))
    dados_cam.ortho_scale = 8.8
    cena.render.filepath = str(PREVIAS / "caverna_puzzles_mecanica.png")
    print("Renderizando caverna_puzzles_mecanica.png", flush=True)
    bpy.ops.render.render(write_still=True)
    for c in copias:
        bpy.data.objects.remove(c, do_unlink=True)

    # 4) caverna_portao_ponte.png — Portao fechado, Portao erguido, PonteLevadica abaixada e erguida
    esconder_todos()
    posicionar("Portao_Moldura", (-4.8, 0.2, 0.0), (0.0, 0.0, 0.12))
    posicionar("Portao", (-4.8, 0.2, 0.0), (0.0, 0.0, 0.12))
    posicionar("PonteLevadica", (2.6, 1.4, 0.35), (0.0, 0.0, -0.35))
    copias = [
        # Portão semi-aberto (+1.65 m em Y Unity = +Z Blender)
        _clonar_para_render(por_nome["Portao_Moldura"], "Moldura_Aberta", (-1.1, 0.2, 0.0), (0.0, 0.0, 0.06)),
        _clonar_para_render(por_nome["Portao"], "Portao_Erguido", (-1.1, 0.2, 1.65), (0.0, 0.0, 0.06)),
        # Ponte erguida na dobradiça (-65° em X)
        _clonar_para_render(
            por_nome["PonteLevadica"], "Ponte_Erguida",
            (6.0, 1.4, 0.35), (math.radians(-65.0), 0.0, -0.35),
        ),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.5, -20.5, 7.6)
    apontar(camera, (0.5, 0.0, 1.85))
    dados_cam.ortho_scale = 15.8
    cena.render.filepath = str(PREVIAS / "caverna_portao_ponte.png")
    print("Renderizando caverna_portao_ponte.png", flush=True)
    bpy.ops.render.render(write_still=True)
    for c in copias:
        bpy.data.objects.remove(c, do_unlink=True)

    # 5) caverna_detalhes.png — Close-up de Braseiro, TochaParede, Engrenagens, Cristal_A e Cogumelo_A
    esconder_todos()
    posicionar("Braseiro", (-1.65, 0.0, 0.0), (0.0, 0.0, 0.35))
    posicionar("TochaParede", (-0.65, 0.15, 0.55), (0.0, 0.0, 0.55), 1.35)
    posicionar("Engrenagem_Grande", (0.28, -0.15, 0.50), (0.0, 0.0, 0.25))
    posicionar("Engrenagem_Pequena", (0.98, -0.15, 0.42), (0.0, 0.0, -0.25))
    posicionar("Cristal_A", (1.85, 0.15, 0.0), (0.0, 0.0, -0.20))
    posicionar("Cogumelo_A", (-1.05, -0.85, 0.0), (0.0, 0.0, 0.25))
    cena.render.resolution_x = 1800
    cena.render.resolution_y = 1000
    camera.location = (0.15, -7.8, 3.3)
    apontar(camera, (0.15, -0.1, 0.52))
    dados_cam.ortho_scale = 4.9
    cena.render.filepath = str(PREVIAS / "caverna_detalhes.png")
    print("Renderizando caverna_detalhes.png", flush=True)
    bpy.ops.render.render(write_still=True)


# ==================== Execução principal ====================


def criar_material(nome, emissivo=False):
    mat = bpy.data.materials.new(nome)
    mat.diffuse_color = (1.0, 1.0, 1.0, 1.0)
    mat.use_nodes = True
    nos = mat.node_tree.nodes
    atrib = nos.new("ShaderNodeVertexColor")
    atrib.layer_name = "Cor"
    bsdf = nos.get("Principled BSDF")
    mat.node_tree.links.new(atrib.outputs["Color"], bsdf.inputs["Base Color"])
    if emissivo:
        mat.node_tree.links.new(atrib.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.6
        bsdf.inputs["Roughness"].default_value = 0.35
    else:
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

    material_base = criar_material(NOME_MATERIAL, emissivo=False)
    material_emissivo = criar_material(NOME_EMISSIVO, emissivo=True)

    construtores = (
        rocha_caverna_a, rocha_caverna_b, rocha_caverna_c,
        estalactite, estalagmite,
        entrada_caverna,
        cristal_a, cristal_b,
        cogumelo_a, cogumelo_b,
        minerio_ferro, minerio_cobre, pedra_salitre,
        braseiro,
        engrenagem_grande, engrenagem_pequena, mecanismo,
        portao, portao_moldura,
        ponte_levadica,
        tocha_parede,
    )
    objetos = [fn().objeto(material_base, material_emissivo) for fn in construtores]
    bpy.context.view_layer.update()

    contagens = {}
    for obj in objetos:
        contagens[obj.name] = validar(obj)

    tri_portao = contagens["Portao"] + contagens["Portao_Moldura"]
    assert tri_portao <= 1000, f"Portao + Portao_Moldura ultrapassou 1000 tri ({tri_portao})"
    print(f"VALIDADO Portao completo (Portao + Portao_Moldura): {tri_portao} tri (<= 1000)", flush=True)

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
