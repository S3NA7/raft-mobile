"""Fase E12 (Ilha Vulcão + Final): 28 modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  .\\ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_vulcao.py

Convenções:
- Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
- 1 unidade = 1 metro; pivô na base (y = 0) para objetos de chão e para o BoteResgate
  (linha d'água de referência do bote em y = 0.24 m).
- Materiais:
  * "CorDeVertice" (atributo "Cor" em espaço LINEAR) — remapear para Jogo/Toon.
  * "Emissivo" (UVMap incluído para ruído/rolagem animada e cor de vértice em "Cor")
    — remapear para Jogo/Emissivo.
  * Objetos 100% emissivos (LavaCratera, RioLava_A, RioLava_B) têm apenas 1 slot: "Emissivo".
  * Objetos mistos (Cratera, RochaVulcanica_A/B/C, Selo_A/B/C, PortaSelos_*, NucleoFarol,
    FarolLampada) têm 2 slots: 0 = "CorDeVertice", 1 = "Emissivo".
- Posições locais de encaixe (coordenadas locais Unity em metros):
  * LavaCratera na Cratera:              ( 0.00, 16.50,  0.00)
  * Valvula_Rosca na Valvula:            ( 0.00,  0.86,  0.22)  — gira em Z local (recuo -0.05 em Z ao fechar)
  * SaidaVapor (bocal de partículas):    ( 0.00,  0.96,  0.08)
  * Selo_A / Selo_B / Selo_C (artefato): ( 0.00,  1.32,  0.00)
  * PortaSelos_FolhaEsq na Moldura:      (-1.50,  0.00,  0.00)  — gira em Y local (0° fechada -> +95° aberta)
  * PortaSelos_FolhaDir na Moldura:      (+1.50,  0.00,  0.00)  — gira em Y local (0° fechada -> -95° aberta)
  * FarolLampada no FarolResgate:        ( 0.00,  3.04,  0.00)  — gira continuamente em Y local
- Kit modular de vapor: eixo horizontal em y = 0.55 m, raio externo 0.14 m, flange raio 0.21 m.
  * CanoVapor_Reto: pontas em (-1.00, 0.55, 0.00) e (+1.00, 0.55, 0.00).
  * CanoVapor_Curva: curva 90° ligando (-0.80, 0.55, 0.00) [-X] a (0.00, 0.55, +0.80) [+Z].
  * Valvula: pontas em (-0.60, 0.55, 0.00) e (+0.60, 0.55, 0.00).
  * SaidaVapor: flange traseira em (0.00, 0.55, -0.32).
- Só grava os 28 FBX em Jogo/Assets/_Projeto/Modelos/Vulcao e 5 prévias em Arte/Fontes/Previas.
"""

from collections import Counter
import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Vulcao"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 261211
NOME_MATERIAL = "CorDeVertice"
NOME_EMISSIVO = "Emissivo"

# Constantes de encaixe (coordenadas locais Unity em metros)
ENCAIXE_LAVA_CRATERA = (0.00, 16.50, 0.00)
ENCAIXE_VALVULA_ROSCA = (0.00, 0.86, 0.22)
PONTO_SAIDA_VAPOR = (0.00, 0.96, 0.08)

ENCAIXE_SELO_A = (0.00, 1.32, 0.00)
ENCAIXE_SELO_B = (0.00, 1.32, 0.00)
ENCAIXE_SELO_C = (0.00, 1.32, 0.00)

ENCAIXE_PORTA_FOLHA_ESQ = (-1.50, 0.00, 0.00)
ENCAIXE_PORTA_FOLHA_DIR = (1.50, 0.00, 0.00)

ENCAIXE_FAROL_LAMPADA = (0.00, 3.04, 0.00)

Y_EIXO_CANO = 0.55
R_CANO = 0.14
R_FLANGE = 0.21

PALETA = {
    # Basalto vulcânico (quase preto e cinza-azulado) e cinzas claras
    "basalto_abismo": "13151B",
    "basalto_esc": "1E222B",
    "basalto_base": "2D3340",
    "basalto_medio": "404959",
    "basalto_luz": "596478",
    "cinza_esc": "6B7078",
    "cinza_base": "9A9FA6",
    "cinza_clara": "C7CBCF",
    # Reflexo quente de lava na rocha (não emissivo)
    "rocha_calor": "6E2D1E",
    # Lava e veios incandescentes (canal Emissivo)
    "lava_crosta": "6E180B",
    "lava_vermelha": "C92A14",
    "lava_laranja": "FF6814",
    "lava_ouro": "FFB82E",
    "lava_nucleo": "FFF099",
    # Obsidiana (vidro vulcânico negro brilhante)
    "obs_abismo": "0C0E14",
    "obs_base": "171C29",
    "obs_azul": "2B3652",
    "obs_brilho": "687CA8",
    # Titânio metálico frio
    "tit_esc": "5B6675",
    "tit_base": "98A6B8",
    "tit_luz": "D6E2F0",
    "tit_reflexo": "EEF6FF",
    # Ferro escuro enferrujado e roda da válvula
    "ferro_esc": "23272D",
    "ferro_base": "3E454F",
    "ferro_luz": "626C78",
    "ferrugem_esc": "542614",
    "ferrugem_base": "853F22",
    "ferrugem_luz": "B35E34",
    "valvula_verm_esc": "6E2119",
    "valvula_verm": "A83326",
    "valvula_verm_luz": "D14C3B",
    "cobre_velho": "9A6438",
    # Pedra antiga clara dos selos e porta + detalhes dourados
    "antiga_sombra": "736B5E",
    "antiga_media": "9E9584",
    "antiga_base": "BEB5A2",
    "antiga_luz": "DAD2C0",
    "antiga_fenda": "474139",
    "ouro_esc": "87631E",
    "ouro_base": "C99B36",
    "ouro_luz": "F2CA66",
    # Emissivos dos selos, núcleo do farol e lâmpada
    "runa_ouro": "FFBF3B",
    "runa_clara": "FFF2B2",
    "runa_ciano": "4CE0FF",
    "runa_ambar": "FF8C26",
    "farol_brilho": "FFF5CC",
    "farol_nucleo": "FFD25A",
    # Farol de Resgate (branco, vermelho, madeira de jangada, metal escuro)
    "farol_branco_esc": "B5BCC2",
    "farol_branco": "E6EAEF",
    "farol_branco_luz": "FAFBFD",
    "farol_verm_esc": "821E18",
    "farol_verm": "C43126",
    "farol_verm_luz": "E34F42",
    "mad_farol_esc": "593C24",
    "mad_farol_base": "875E3B",
    "mad_farol_luz": "AE7F52",
    # Bote salva-vidas laranja com faixa branca e remos
    "bote_lar_esc": "9E3711",
    "bote_lar_base": "E0581D",
    "bote_lar_luz": "FA7F38",
    "bote_branco": "EDF1F5",
    "bote_branco_esc": "B9C2CC",
    "bote_borracha": "292E36",
    "bote_piso": "9E764B",
    "bote_piso_esc": "6B4D2E",
    "remo_mad": "B88754",
    "remo_mad_esc": "7C5732",
    # Arbusto queimado e caveira animal
    "carvao_esc": "141518",
    "carvao_base": "27292E",
    "carvao_cinza": "787C82",
    "osso_esc": "6E6659",
    "osso_sombra": "9E9484",
    "osso_base": "CFC5B2",
    "osso_luz": "EAE3D3",
    "chifre_esc": "38322C",
    "chifre_base": "61584E",
}

# Limites (mínimo, máximo) de triângulos por modelo.
LIMITES = {
    "Cratera": (1200, 4000),
    "LavaCratera": (80, 300),
    "RioLava_A": (80, 300),
    "RioLava_B": (80, 300),
    "RochaVulcanica_A": (160, 600),
    "RochaVulcanica_B": (160, 600),
    "RochaVulcanica_C": (160, 600),
    "Obsidiana_A": (90, 250),
    "Obsidiana_B": (90, 250),
    "MinerioTitanio": (100, 300),
    "Valvula": (120, 320),
    "Valvula_Rosca": (60, 200),
    "CanoVapor_Reto": (100, 400),
    "CanoVapor_Curva": (120, 400),
    "SaidaVapor": (80, 200),
    "Selo_A": (200, 600),
    "Selo_B": (200, 600),
    "Selo_C": (200, 600),
    "PortaSelos_Moldura": (240, 700),
    "PortaSelos_FolhaEsq": (120, 420),
    "PortaSelos_FolhaDir": (120, 420),
    "NucleoFarol": (110, 300),
    "FarolResgate": (600, 1300),
    "FarolLampada": (100, 350),
    "BoteResgate": (450, 1200),
    "ArbustoQueimado": (70, 200),
    "CaveiraAnimal": (60, 150),
    "PonteBasalto": (200, 600),
}

OBJETOS_BASE_ZERO = {
    "Cratera", "LavaCratera", "RioLava_A", "RioLava_B",
    "RochaVulcanica_A", "RochaVulcanica_B", "RochaVulcanica_C",
    "Obsidiana_A", "Obsidiana_B", "MinerioTitanio",
    "Valvula", "CanoVapor_Reto", "CanoVapor_Curva", "SaidaVapor",
    "Selo_A", "Selo_B", "Selo_C",
    "PortaSelos_Moldura", "PortaSelos_FolhaEsq", "PortaSelos_FolhaDir",
    "NucleoFarol", "FarolResgate", "BoteResgate",
    "ArbustoQueimado", "CaveiraAnimal", "PonteBasalto",
}

OBJETOS_SO_EMISSIVOS = {
    "LavaCratera", "RioLava_A", "RioLava_B",
}

OBJETOS_MISTOS = {
    "Cratera",
    "RochaVulcanica_A", "RochaVulcanica_B", "RochaVulcanica_C",
    "Selo_A", "Selo_B", "Selo_C",
    "PortaSelos_Moldura", "PortaSelos_FolhaEsq", "PortaSelos_FolhaDir",
    "NucleoFarol", "FarolLampada",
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


def mancha_espacial(p, freq=1.6, fase=0.0):
    """Retorna fator suave em [0, 1] para manchas de cinza, ferrugem ou fuligem."""
    v = (
        math.sin(p[0] * freq + fase) * math.cos(p[2] * freq * 0.9 - fase)
        + 0.5 * math.sin((p[0] + p[1] + p[2]) * freq * 1.3 + fase * 1.7)
    )
    return max(0.0, min(1.0, 0.5 + 0.42 * v))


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


class MalhaVulcao:
    """Acumula sub-peças fechadas (manifold) com cor por vértice, slot Emissivo e UV opcional."""

    def __init__(self, nome, suavizar=False, angulo_vivo=38.0):
        self.nome = nome
        self.suavizar = suavizar
        self.angulo_vivo = angulo_vivo
        self.vertices = []
        self.faces = []
        self.cores_faces = []  # lista de tuplas RGBA por canto da face
        self.mats_faces = []   # 0 = CorDeVertice, 1 = Emissivo
        self.uvs_faces = []    # None (triplanar) ou tupla de (u, v) por canto

    def juntar_cores_vertice(self, vertices, faces, cores_vertices, mat_idx=0, uvs_vertices=None):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        for face in faces:
            self.faces.append(tuple(inicio + i for i in face))
            self.cores_faces.append(tuple(cores_vertices[i] for i in face))
            self.mats_faces.append(mat_idx)
            if uvs_vertices is not None:
                self.uvs_faces.append(tuple(uvs_vertices[i] for i in face))
            else:
                self.uvs_faces.append(None)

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
            self.uvs_faces.append(None)

    def assentar_base(self):
        """Translada a malha em Y para apoiar exatamente em y = 0."""
        min_y = min(v[1] for v in self.vertices)
        if abs(min_y) > 1e-6:
            self.vertices = [(x, y - min_y, z) for x, y, z in self.vertices]

    def objeto(self, material_base, material_emissivo):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)

        tem_base = any(idx == 0 for idx in self.mats_faces)
        tem_emissivo = any(idx == 1 for idx in self.mats_faces)
        if tem_base and tem_emissivo:
            dados.materials.append(material_base)
            dados.materials.append(material_emissivo)
            for poly, m_idx in zip(dados.polygons, self.mats_faces):
                poly.material_index = m_idx
        elif tem_emissivo:
            dados.materials.append(material_emissivo)
            for poly in dados.polygons:
                poly.material_index = 0
        else:
            dados.materials.append(material_base)
            for poly in dados.polygons:
                poly.material_index = 0

        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face, cores_canto in zip(dados.polygons, self.cores_faces):
            for loop_idx, rgba in zip(face.loop_indices, cores_canto):
                atributo.data[loop_idx].color = rgba
        dados.color_attributes.active_color = atributo

        # Atualiza normais antes de gravar o UVMap para triplanar correto e preserva UVs de fluxo no bmesh.
        dados.update()
        uv_layer = dados.uv_layers.new(name="UVMap")
        uv_data = uv_layer.data
        verts = dados.vertices
        loops = dados.loops
        for poly, uvs_canto in zip(dados.polygons, self.uvs_faces):
            if uvs_canto is not None:
                for li, uv in zip(poly.loop_indices, uvs_canto):
                    uv_data[li].uv = uv
            else:
                nx, ny, nz = abs(poly.normal.x), abs(poly.normal.y), abs(poly.normal.z)
                for li in poly.loop_indices:
                    co = verts[loops[li].vertex_index].co
                    if nz >= nx and nz >= ny:
                        uv_data[li].uv = (co.x, co.y)
                    elif nx >= ny:
                        uv_data[li].uv = (co.y, co.z)
                    else:
                        uv_data[li].uv = (co.x, co.z)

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
        polo_ini = tuple(vecs[0] - t0 * max(0.004, min(0.03, r0 * 0.24)))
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
        polo_fim = tuple(vecs[-1] + t1 * max(0.004, min(0.03, r1 * 0.24)))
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
    """Esfera ou rocha fechada (manifold) com deformação opcional."""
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


def adicionar_bloco_8(m, face_a, face_b, cor_ou_fn, mat_idx=0):
    """Hexaedro fechado (12 tri) ligando dois quadriláteros (a0..a3) e (b0..b3)."""
    vertices = list(face_a) + list(face_b)
    faces = (
        (0, 3, 2, 1), (4, 5, 6, 7),
        (0, 1, 5, 4), (1, 2, 6, 5),
        (2, 3, 7, 6), (3, 0, 4, 7),
    )
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices], mat_idx=mat_idx)
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn, mat_idx=mat_idx)


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_ou_fn, escala_topo=1.0,
                       centro_topo=None, rot_euler=(0.0, 0.0, 0.0), origem=(0.0, 0.0, 0.0), mat_idx=0):
    """Extruda um polígono convexo no plano XZ de y0 até y1."""
    k = len(contorno_xz)
    cx = sum(p[0] for p in contorno_xz) / k
    cz = sum(p[1] for p in contorno_xz) / k
    tx, tz = centro_topo if centro_topo is not None else (cx, cz)
    locais = [(x, y0, z) for x, z in contorno_xz] + [
        (tx + (x - cx) * escala_topo, y1, tz + (z - cz) * escala_topo)
        for x, z in contorno_xz
    ]
    if rot_euler != (0.0, 0.0, 0.0) or origem != (0.0, 0.0, 0.0):
        rot = Euler(rot_euler, "XYZ").to_matrix()
        orig = Vector(origem)
        vertices = [tuple(rot @ Vector(p) + orig) for p in locais]
    else:
        vertices = locais
    faces = [tuple(reversed(range(k)))]
    for j in range(k):
        nxt = (j + 1) % k
        faces.append((j, nxt, k + nxt, k + j))
    faces.append(tuple(k + j for j in range(k)))
    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices], mat_idx=mat_idx)
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn, mat_idx=mat_idx)


def adicionar_prisma_z(m, contorno_xy, z0, z1, cor_frente, cor_lado=None, mat_idx=0):
    """Extruda um polígono convexo 2D no plano XY em Z=[z0, z1]."""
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
    m.juntar_cor_face(vertices, faces, cores, mat_idx=mat_idx)


def adicionar_revolucao(m, perfis_r_eixo, lados, cor_fn, eixo_z=False,
                        origem=(0.0, 0.0, 0.0), rot_euler=(0.0, 0.0, 0.0),
                        offset_ang=0.0, fechar_topo_polo=False, mat_idx=0):
    """Sólido de revolução fechado (manifold)."""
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
    if fechar_topo_polo:
        r_ult, e_ult = perfis_r_eixo[-1]
        direcao = 1.0 if e_ult >= perfis_r_eixo[-2][1] else -1.0
        e_polo = e_ult + direcao * max(0.01, r_ult * 0.45)
        local_polo = Vector((0.0, 0.0, e_polo)) if eixo_z else Vector((0.0, e_polo, 0.0))
        p_polo = tuple(rot @ local_polo + orig)
        idx_polo = len(vertices)
        vertices.append(p_polo)
        cores.append(cor_fn(p_polo, 1.0, 0.0))
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((ult + j, ult + k, idx_polo))
    else:
        faces.append(tuple(ult + j for j in range(lados)))
    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=mat_idx)


def adicionar_anel_fechado(m, secao_ry, lados, cor_ou_fn, centro=(0.0, 0.0, 0.0),
                           rot_euler=(0.0, 0.0, 0.0), offset_ang=0.0, mat_idx=0):
    """Toro poligonal fechado (manifold) girando seção (r, y) ao redor do eixo Y local."""
    k = len(secao_ry)
    assert k >= 3 and lados >= 3
    rot = Euler(rot_euler, "XYZ").to_matrix()
    orig = Vector(centro)
    vertices = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        for r, sy in secao_ry:
            local = Vector((r * ca, sy, r * sa))
            vertices.append(tuple(rot @ local + orig))

    faces = []
    for j in range(lados):
        jn = (j + 1) % lados
        a0, a1 = j * k, jn * k
        for s in range(k):
            sn = (s + 1) % k
            faces.append((a0 + s, a0 + sn, a1 + sn, a1 + s))

    if callable(cor_ou_fn):
        m.juntar_cores_vertice(vertices, faces, [cor_ou_fn(p) for p in vertices], mat_idx=mat_idx)
    else:
        m.juntar_cor_face(vertices, faces, cor_ou_fn, mat_idx=mat_idx)


def adicionar_prisma_pontiagudo(m, centro_base, raio_x, raio_z, altura, lados,
                                inclinacao_xz, cor_fn, offset_ang=0.0, mat_idx=0):
    """Cristal ou ponta basáltica fechada: base poligonal -> ombro -> vértice único no topo."""
    cx, cy, cz = centro_base
    ix, iz = inclinacao_xz
    y_ombro = cy + altura * 0.72
    vertices = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        vertices.append((cx + raio_x * ca, cy, cz + raio_z * sa))
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        ca, sa = math.cos(ang), math.sin(ang)
        vertices.append((
            cx + ix * 0.72 + raio_x * 0.80 * ca,
            y_ombro,
            cz + iz * 0.72 + raio_z * 0.80 * sa,
        ))
    idx_ponta = len(vertices)
    vertices.append((cx + ix, cy + altura, cz + iz))

    faces = [tuple(reversed(range(lados)))]
    for j in range(lados):
        nxt = (j + 1) % lados
        faces.append((j, nxt, lados + nxt, lados + j))
        faces.append((lados + j, lados + nxt, idx_ponta))
    cores = [cor_fn(p) for p in vertices]
    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=mat_idx)


def poligono_regular_xz(cx, cz, raio, lados, offset_ang=0.0, irreq=0.0):
    pts = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        r = raio * (1.0 + irreq * math.sin(j * 2.7 + offset_ang))
        pts.append((cx + r * math.cos(ang), cz + r * math.sin(ang)))
    return pts


def adicionar_faixa_lava(m, centros_xz, larguras, espessura=0.08, escala_v=3.2):
    """Faixa plana e sinuosa de lava (manifold) com 3 colunas no topo e UV alinhado ao fluxo."""
    n = len(centros_xz)
    assert n >= 2
    vertices = []
    cores = []
    uvs = []
    dist_acum = 0.0

    for i, ((px, pz), larg) in enumerate(zip(centros_xz, larguras)):
        if i > 0:
            dist_acum += math.hypot(px - centros_xz[i - 1][0], pz - centros_xz[i - 1][1])
        p_ant = centros_xz[max(0, i - 1)]
        p_pos = centros_xz[min(n - 1, i + 1)]
        tx, tz = p_pos[0] - p_ant[0], p_pos[1] - p_ant[1]
        comp = max(1e-5, math.hypot(tx, tz))
        tx, tz = tx / comp, tz / comp
        nx, nz = -tz, tx  # perpendicular no plano XZ

        meia_b = larg * 0.50
        meia_t = larg * 0.44
        v_uv = dist_acum / escala_v

        # 6 vértices por estação em laço fechado:
        # 0: esq_base, 1: esq_topo, 2: cen_topo, 3: dir_topo, 4: dir_base, 5: cen_base
        est_pts = [
            (px - nx * meia_b, 0.0, pz - nz * meia_b),
            (px - nx * meia_t, espessura, pz - nz * meia_t),
            (px, espessura + 0.015, pz),
            (px + nx * meia_t, espessura, pz + nz * meia_t),
            (px + nx * meia_b, 0.0, pz + nz * meia_b),
            (px, 0.0, pz),
        ]
        est_uvs = [
            (0.00, v_uv), (0.08, v_uv), (0.50, v_uv),
            (0.92, v_uv), (1.00, v_uv), (0.50, v_uv),
        ]
        onda = 0.5 + 0.5 * math.sin(dist_acum * 1.15)
        cor_borda = quantizar_cor(misturar_rgb("lava_crosta", "lava_vermelha", 0.35 + 0.30 * onda))
        cor_meio = quantizar_cor(misturar_rgb("lava_laranja", "lava_ouro", 0.45 + 0.35 * onda))
        cor_cen = quantizar_cor(misturar_rgb("lava_ouro", "lava_nucleo", 0.35 + 0.40 * onda))
        est_cores = [cor_borda, cor_meio, cor_cen, cor_meio, cor_borda, cor_borda]

        vertices.extend(est_pts)
        cores.extend(est_cores)
        uvs.extend(est_uvs)

    faces = []
    # Tampa inicial (4 triângulos formando hexágono convexo plano)
    faces.extend([(0, 5, 1), (1, 5, 2), (2, 5, 3), (3, 5, 4)])
    for i in range(n - 1):
        a0 = i * 6
        a1 = (i + 1) * 6
        for j in range(6):
            k = (j + 1) % 6
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    u = (n - 1) * 6
    faces.extend([(u + 0, u + 1, u + 5), (u + 1, u + 2, u + 5),
                  (u + 2, u + 3, u + 5), (u + 3, u + 4, u + 5)])

    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=1, uvs_vertices=uvs)


# ==================== Helpers de cor compartilhados ====================


def _cor_basalto(y_ref=4.0, y_base=0.0, qtd_cinza=0.22, calor_base=0.0, fase=0.3):
    def fn(p, t=0.0, ang=0.0):
        c = cor_gradiente(
            p, "basalto_base", "basalto_luz", "basalto_abismo",
            y_ao_max=max(0.35, y_ref * 0.28), y_luz_ref=max(0.6, y_ref),
            forca_ao=0.58, forca_luz=0.44, variacao=0.055, y_base=y_base,
        )[:3]
        if qtd_cinza > 0.0:
            cinza = max(0.0, mancha_espacial(p, 0.85, fase) - 0.54) / 0.46 * qtd_cinza
            if cinza > 0.01:
                cc = RGB["cinza_base"]
                c = tuple(a * (1.0 - cinza) + b * cinza for a, b in zip(c, cc))
        if calor_base > 0.0:
            t_cal = max(0.0, 1.0 - (p[1] - y_base) / max(0.4, y_ref * 0.35)) * calor_base
            if t_cal > 0.01:
                ch = RGB["rocha_calor"]
                c = tuple(a * (1.0 - t_cal) + b * t_cal for a, b in zip(c, ch))
        return quantizar_cor(c)
    return fn


def _cor_ferro_enferrujado(y_base=0.0, y_ref=1.1, qtd_ferrugem=0.55, fase=0.6):
    def fn(p, t=0.0, ang=0.0):
        c_fer = cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=max(0.15, y_ref * 0.25), y_luz_ref=max(0.30, y_ref),
            forca_ao=0.48, forca_luz=0.40, variacao=0.04, y_base=y_base,
        )[:3]
        f = max(0.0, mancha_espacial(p, 3.0, fase) - 0.38) / 0.62 * qtd_ferrugem
        c_rust = misturar_rgb(
            "ferrugem_esc", "ferrugem_luz",
            0.35 + 0.45 * max(0.0, min(1.0, (p[1] - y_base) / max(0.25, y_ref))),
        )
        c = tuple(a * (1.0 - f) + b * f for a, b in zip(c_fer, c_rust))
        return quantizar_cor(c)
    return fn


def _cor_pedra_antiga(y_ref=2.0, y_base=0.0, fase=0.2):
    def fn(p, t=0.0, ang=0.0):
        c = cor_gradiente(
            p, "antiga_base", "antiga_luz", "antiga_sombra",
            y_ao_max=max(0.25, y_ref * 0.25), y_luz_ref=max(0.5, y_ref),
            forca_ao=0.50, forca_luz=0.42, variacao=0.045, y_base=y_base,
        )[:3]
        fuligem = max(0.0, mancha_espacial(p, 1.4, fase) - 0.62) / 0.38 * 0.24
        if fuligem > 0.01:
            cf = RGB["antiga_fenda"]
            c = tuple(a * (1.0 - fuligem) + b * fuligem for a, b in zip(c, cf))
        return quantizar_cor(c)
    return fn


def _cor_ouro(y_ref=1.5, y_base=0.0):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "ouro_base", "ouro_luz", "ouro_esc",
            y_ao_max=max(0.15, y_ref * 0.20), y_luz_ref=max(0.35, y_ref),
            forca_ao=0.38, forca_luz=0.52, variacao=0.035, y_base=y_base,
        )
    return fn


def _cor_lava_veio(p, t=0.5, ang=0.0):
    onda = 0.5 + 0.5 * math.sin(p[0] * 1.9 + p[1] * 2.4 + p[2] * 1.7)
    rgb = misturar_rgb("lava_vermelha", "lava_ouro", 0.35 + 0.55 * onda)
    return quantizar_cor(rgb)


# ==================== 1. Cratera ====================


def cratera():
    """Cone vulcânico (~29.5 m de altura) com cratera interna, abertura/rampa em +Z e veios."""
    m = MalhaVulcao("Cratera", suavizar=False, angulo_vivo=35.0)
    lados = 36

    # Perfis nominais (raio, altura) da base externa -> borda -> fundo interno da cratera.
    # Raio estritamente decrescente para garantir 100% manifold sem auto-interseção.
    perfis_base = [
        (36.5, 0.00),   # 0: pé da montanha
        (32.8, 3.80),   # 1
        (29.2, 8.20),   # 2
        (26.0, 12.80),  # 3
        (23.2, 17.40),  # 4
        (20.9, 21.80),  # 5
        (19.2, 25.40),  # 6
        (18.0, 27.60),  # 7: borda externa
        (16.8, 27.10),  # 8: topo da crista
        (15.8, 23.60),  # 9: parede interna alta
        (15.2, 19.80),  # 10: parede interna média
        (14.6, 16.50),  # 11: nível de encaixe da LavaCratera
        (12.2, 15.10),  # 12: fundo interno
    ]

    def peso_abertura(ang):
        # Abertura e rampa centradas em +Z (ang = +pi/2 no plano XZ: x=r*cos, z=r*sin).
        d = math.atan2(math.sin(ang - math.pi / 2.0), math.cos(ang - math.pi / 2.0))
        larg = 0.36
        if abs(d) >= larg:
            return 0.0
        u = abs(d) / larg
        return 0.5 * (1.0 + math.cos(math.pi * u))

    def cor_vulcao(p, i_anel, ang, p_ab):
        y = p[1]
        # Encosta interna baixa recebe reflexo avermelhado da lava; crista tem cinzas claras.
        if i_anel >= 9:
            t_cal = max(0.0, min(1.0, (22.0 - y) / 7.0))
            c = misturar_rgb("basalto_esc", "rocha_calor", t_cal * 0.72)
            delta = ruido_vertice(p, 0.05)
            return quantizar_cor((c[0] * (1.0 + delta), c[1] * (1.0 + delta), c[2] * (1.0 + delta)))

        c = cor_gradiente(
            p, "basalto_base", "basalto_luz", "basalto_abismo",
            y_ao_max=6.0, y_luz_ref=28.0,
            forca_ao=0.55, forca_luz=0.45, variacao=0.055,
        )[:3]
        # Faixa da rampa de subida recebe tom cinza-poeira para guiar o olhar do jogador.
        if p_ab > 0.30 and i_anel <= 8:
            t_trilha = min(0.58, (p_ab - 0.30) * 0.85)
            cc = RGB["cinza_esc"]
            c = tuple(a * (1.0 - t_trilha) + b * t_trilha for a, b in zip(c, cc))
        # Cinzas mais claras espalhadas no terço superior e na base
        cinza = max(0.0, mancha_espacial(p, 0.14, 0.9) - 0.56) / 0.44 * (0.28 if y > 18.0 else 0.18)
        if cinza > 0.01:
            cl = RGB["cinza_base"]
            c = tuple(a * (1.0 - cinza) + b * cinza for a, b in zip(c, cl))
        return quantizar_cor(c)

    vertices = [(0.0, 0.0, 0.0)]  # 0: polo inferior da base
    cores = [cor_fixa("basalto_abismo")]

    for i_anel, (r_nom, y_nom) in enumerate(perfis_base):
        for j in range(lados):
            ang = math.tau * j / lados
            p_ab = peso_abertura(ang)

            # Nervuras e picos naturais do vulcão (suavizados na área da rampa)
            nervura = (
                1.0
                + 0.065 * math.cos(5.0 * ang + 0.4)
                + 0.042 * math.sin(9.0 * ang - i_anel * 0.35)
                + 0.025 * math.cos(13.0 * ang + i_anel * 0.6)
            )
            f_ext = 1.0 if i_anel <= 8 else 0.35
            r = r_nom * (1.0 + (nervura - 1.0) * f_ext * (1.0 - 0.65 * p_ab))

            # Na abertura da rampa (+Z), o leito se estende um pouco para fora para suavizar a inclinação
            if i_anel <= 7 and p_ab > 0.0:
                t_sub = i_anel / 7.0
                r += p_ab * (3.2 * (1.0 - t_sub) + 1.2 * t_sub)

            if i_anel == 0:
                y = 0.0
            elif i_anel <= 8:
                pico = (1.6 * math.sin(3.0 * ang + 0.6) + 1.1 * math.cos(7.0 * ang - 0.3)) * (i_anel / 8.0)
                y_raw = y_nom + pico * (1.0 - p_ab)
                # Na abertura/rampa: desce suavemente até a plataforma de acesso (y = 18.2 m)
                t_rampa = min(1.0, i_anel / 7.0)
                y_rampa = 18.2 * t_rampa if i_anel <= 7 else 17.9
                y = y_raw * (1.0 - p_ab) + y_rampa * p_ab
            else:
                # Parede interna: converge suavemente para o nível da lava (16.5 m)
                y_ab = 17.5 - (i_anel - 9) * 0.72
                y = y_nom * (1.0 - p_ab * 0.85) + y_ab * (p_ab * 0.85)
                y += 0.35 * math.sin(6.0 * ang + i_anel) * (1.0 - p_ab)

            p = (r * math.cos(ang), y, r * math.sin(ang))
            vertices.append(p)
            cores.append(cor_vulcao(p, i_anel, ang, p_ab))

    idx_polo_int = len(vertices)
    vertices.append((0.0, 14.5, 0.0))
    cores.append(cor_fixa("rocha_calor"))

    faces = []
    # Calota inferior (y = 0)
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + k, 1 + j))
    # Faixas entre anéis
    n_aneis = len(perfis_base)
    for i in range(n_aneis - 1):
        a0 = 1 + i * lados
        a1 = 1 + (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    # Calota do fundo interno
    ult = 1 + (n_aneis - 1) * lados
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((ult + j, ult + k, idx_polo_int))

    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=0)

    cor_b = _cor_basalto(y_ref=28.0, qtd_cinza=0.22, fase=0.8)

    # Contrafortes basálticos monumentais cravados ao redor da encosta (exceto na rampa +Z)
    angulos_contra = (0.15, 0.88, 2.26, 2.95, 3.68, 4.42, 5.15, 5.75)
    for idx, ang in enumerate(angulos_contra):
        ca, sa = math.cos(ang), math.sin(ang)
        r_c = 27.5 + 1.8 * math.sin(idx * 1.9)
        h_c = 15.5 + 3.0 * math.cos(idx * 2.3)
        cont = poligono_regular_xz(r_c * ca, r_c * sa, 3.2, 6, offset_ang=ang, irreq=0.14)
        centro_topo = ((r_c - 6.8) * ca, (r_c - 6.8) * sa)
        adicionar_prisma_y(m, cont, 0.0, h_c, cor_b, escala_topo=0.45, centro_topo=centro_topo)

    # Rochas de coroa na borda recortada da cratera (dando silhueta vulcânica agressiva)
    angulos_coroa = (0.05, 0.62, 2.52, 3.12, 3.85, 4.60, 5.38, 5.95)
    for idx, ang in enumerate(angulos_coroa):
        ca, sa = math.cos(ang), math.sin(ang)
        r_cr = 17.8
        y_cr = 26.2 + 1.2 * math.sin(idx * 2.1)
        adicionar_esfera(
            m, (r_cr * ca, y_cr + 1.2, r_cr * sa),
            (2.8, 2.4 + 0.5 * (idx % 2), 2.5), cor_b, lados=6, faixas=4,
            rot_euler=(0.15, ang, -0.10),
        )

    # Pórticos/paredões de basalto flanqueando a entrada inferior e a boca superior da rampa (+Z)
    for sinal in (-1.0, 1.0):
        # Entrada inferior da rampa
        cont_inf = poligono_regular_xz(sinal * 5.6, 36.2, 2.6, 6, offset_ang=0.3 * sinal, irreq=0.14)
        adicionar_prisma_y(
            m, cont_inf, 0.0, 6.8, cor_b, escala_topo=0.58,
            centro_topo=(sinal * 5.2, 35.4),
        )
        # Pórtico superior na abertura da cratera
        cont_sup = poligono_regular_xz(sinal * 5.0, 18.8, 2.3, 6, offset_ang=-0.2 * sinal, irreq=0.15)
        adicionar_prisma_y(
            m, cont_sup, 14.5, 24.5, cor_b, escala_topo=0.52,
            centro_topo=(sinal * 5.4, 18.4),
        )

    # Lajes/degraus largos de basalto marcando a trilha de subida da rampa frontal (+Z)
    cor_laje = _cor_basalto(y_ref=20.0, qtd_cinza=0.45, fase=1.9)
    n_lajes = 13
    for k in range(n_lajes):
        t = k / (n_lajes - 1)
        z_l = 38.6 - t * 19.6
        y_l = 0.25 + t * 17.85
        x_l = math.sin(t * math.pi * 2.0) * 1.05
        larg = 4.6 - 0.6 * t
        adicionar_caixa(
            m, (x_l, y_l, z_l), (larg, 0.55, 1.85), cor_laje,
            rot_euler=(math.radians(-16.0), math.radians(6.0 * math.cos(t * math.pi * 2.0)), 0.0),
        )

    # 3 veios incandescentes de lava (canal Emissivo) escorrendo em fissuras da encosta externa
    angulos_veios = (0.52, 2.65, 4.95)
    for ang_v in angulos_veios:
        pts_v = []
        rs_v = []
        for s in range(7):
            frac = s / 6.0
            a_local = ang_v + 0.08 * math.sin(frac * math.pi * 2.2)
            r_v = 18.6 + frac * 17.2
            y_v = 25.4 * (1.0 - frac) + 1.0 * frac
            pts_v.append((r_v * math.cos(a_local), y_v, r_v * math.sin(a_local)))
            rs_v.append((0.45 + 0.25 * math.sin(frac * math.pi), 0.18))
        adicionar_tubo(m, pts_v, rs_v, _cor_lava_veio, lados=5, fechar_polos=True, mat_idx=1)

    m.assentar_base()
    return m


# ==================== 2. LavaCratera ====================


def lava_cratera():
    """Lago plano de lava (peça separada, slot Emissivo) para encaixar em Cratera em (0, 16.5, 0)."""
    m = MalhaVulcao("LavaCratera", suavizar=True, angulo_vivo=45.0)
    lados = 18
    aneis = (4.6, 10.2, 15.6)
    y_topo = 0.14

    def cor_lago(p, r_norm):
        onda = 0.5 + 0.5 * math.sin(p[0] * 0.45 + p[2] * 0.55)
        if r_norm < 0.35:
            rgb = misturar_rgb("lava_ouro", "lava_nucleo", 0.45 + 0.40 * onda)
        elif r_norm < 0.72:
            rgb = misturar_rgb("lava_laranja", "lava_ouro", 0.35 + 0.45 * onda)
        else:
            rgb = misturar_rgb("lava_crosta", "lava_vermelha", 0.40 + 0.45 * onda)
        return quantizar_cor(rgb)

    vertices = [(0.0, y_topo, 0.0)]  # 0: centro superior
    cores = [cor_fixa("lava_nucleo")]
    uvs = [(0.0, 0.0)]

    # 3 anéis superiores
    for r in aneis:
        r_norm = r / aneis[-1]
        for j in range(lados):
            ang = math.tau * j / lados
            r_j = r * (1.0 + 0.025 * math.sin(3.0 * ang) + 0.015 * math.cos(5.0 * ang))
            p = (r_j * math.cos(ang), y_topo, r_j * math.sin(ang))
            vertices.append(p)
            cores.append(cor_lago(p, r_norm))
            uvs.append((p[0] / 8.0, p[2] / 8.0))

    # Anel inferior na borda externa (y = 0)
    base_inf = len(vertices)
    for j in range(lados):
        ang = math.tau * j / lados
        r_j = aneis[-1] * (1.0 + 0.025 * math.sin(3.0 * ang) + 0.015 * math.cos(5.0 * ang))
        p = (r_j * math.cos(ang), 0.0, r_j * math.sin(ang))
        vertices.append(p)
        cores.append(cor_fixa("lava_crosta"))
        uvs.append((p[0] / 8.0, p[2] / 8.0))

    idx_polo_inf = len(vertices)
    vertices.append((0.0, 0.0, 0.0))
    cores.append(cor_fixa("lava_crosta"))
    uvs.append((0.0, 0.0))

    faces = []
    # Centro topo -> anel 0
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + j, 1 + k))
    # Anéis topo 0->1 e 1->2
    for a in range(len(aneis) - 1):
        a0 = 1 + a * lados
        a1 = 1 + (a + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a1 + j, a1 + k, a0 + k))
    # Borda lateral (anel externo topo -> anel externo base)
    ext_topo = 1 + (len(aneis) - 1) * lados
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((ext_topo + j, base_inf + j, base_inf + k, ext_topo + k))
    # Fundo plano (anel base -> polo inferior)
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((base_inf + j, idx_polo_inf, base_inf + k))

    m.juntar_cores_vertice(vertices, faces, cores, mat_idx=1, uvs_vertices=uvs)
    m.assentar_base()
    return m


# ==================== 3-4. RioLava_A e RioLava_B ====================


def rio_lava_a():
    """Faixa de lava plana e sinuosa em S suave (~12 m), slot Emissivo com UV de fluxo."""
    m = MalhaVulcao("RioLava_A", suavizar=True, angulo_vivo=45.0)
    n = 17
    centros = []
    larguras = []
    for i in range(n):
        t = i / (n - 1)
        z = -6.0 + t * 12.0
        x = 1.55 * math.sin(t * math.pi * 1.85 - 0.35)
        larg = 2.15 + 0.55 * math.sin(t * math.pi * 2.4 + 0.5)
        # Afina levemente nas extremidades
        if i == 0 or i == n - 1:
            larg *= 0.72
        centros.append((x, z))
        larguras.append(larg)
    adicionar_faixa_lava(m, centros, larguras, espessura=0.08, escala_v=3.0)
    m.assentar_base()
    return m


def rio_lava_b():
    """Faixa de lava plana sinuosa com curva acentuada em J/C (~14 m), slot Emissivo."""
    m = MalhaVulcao("RioLava_B", suavizar=True, angulo_vivo=45.0)
    n = 19
    centros = []
    larguras = []
    for i in range(n):
        t = i / (n - 1)
        ang = -0.35 + t * 1.95
        x = 4.6 * math.cos(ang) - 2.4 + 0.55 * math.sin(t * math.pi * 3.0)
        z = 6.2 * math.sin(ang) - 2.8
        larg = 1.85 + 0.65 * math.sin(t * math.pi * 1.9 + 0.9)
        if i == 0 or i == n - 1:
            larg *= 0.68
        centros.append((x, z))
        larguras.append(larg)
    adicionar_faixa_lava(m, centros, larguras, espessura=0.08, escala_v=3.0)
    m.assentar_base()
    return m


# ==================== 5-7. RochaVulcanica_A/B/C ====================


def _adicionar_coluna_basalto(m, cx, cz, raio, altura, lados, cor_fn,
                              inclin=(0.0, 0.0), escala_topo=0.86, offset_ang=0.0):
    cont = poligono_regular_xz(cx, cz, raio, lados, offset_ang=offset_ang, irreq=0.12)
    adicionar_prisma_y(
        m, cont, 0.0, altura, cor_fn, escala_topo=escala_topo,
        centro_topo=(cx + inclin[0], cz + inclin[1]),
    )


def rocha_vulcanica_a():
    """Afloramento largo de colunas de basalto facetado com veios de lava incandescentes."""
    m = MalhaVulcao("RochaVulcanica_A", suavizar=False, angulo_vivo=30.0)
    cor = _cor_basalto(y_ref=2.7, qtd_cinza=0.25, calor_base=0.40, fase=0.5)

    colunas = [
        (0.00, 0.00, 1.05, 2.55, 6, (0.12, -0.08), 0.78, 0.2),
        (-1.12, 0.35, 0.85, 1.95, 6, (-0.18, 0.12), 0.82, 0.6),
        (1.08, -0.28, 0.88, 1.78, 6, (0.22, -0.14), 0.80, 1.1),
        (-0.42, -0.98, 0.76, 1.42, 5, (-0.08, -0.20), 0.84, 0.4),
        (0.48, 0.96, 0.72, 1.28, 5, (0.10, 0.18), 0.86, 0.9),
        (-1.58, -0.52, 0.64, 0.96, 5, (-0.15, -0.10), 0.85, 1.3),
        (1.52, 0.56, 0.60, 0.88, 5, (0.14, 0.12), 0.88, 0.1),
    ]
    for cx, cz, r, h, lad, inc, esc, off in colunas:
        _adicionar_coluna_basalto(m, cx, cz, r, h, lad, cor, inc, esc, off)

    # Massa de base unificando as colunas
    adicionar_esfera(m, (0.0, 0.55, 0.0), (1.75, 0.62, 1.45), cor, lados=8, faixas=4)

    # 2 veios avermelhados brilhantes (slot Emissivo) saindo das fendas entre as colunas
    adicionar_tubo(
        m,
        [(-0.72, 0.18, 0.52), (-0.34, 0.68, 0.72), (0.08, 1.18, 0.66), (0.44, 0.85, 0.94)],
        [0.09, 0.11, 0.08, 0.06], _cor_lava_veio, lados=5, mat_idx=1,
    )
    adicionar_tubo(
        m,
        [(0.65, 0.18, -0.55), (0.30, 0.72, -0.78), (-0.15, 1.05, -0.74)],
        [0.08, 0.10, 0.06], _cor_lava_veio, lados=5, mat_idx=1,
    )

    m.assentar_base()
    return m


def rocha_vulcanica_b():
    """Monolito vertical de basalto hexagonal quebrado (~3.7 m) com fissura de magma."""
    m = MalhaVulcao("RochaVulcanica_B", suavizar=False, angulo_vivo=28.0)
    cor = _cor_basalto(y_ref=3.6, qtd_cinza=0.22, calor_base=0.38, fase=1.7)

    colunas = [
        (0.00, 0.00, 0.92, 3.65, 6, (0.28, -0.15), 0.58, 0.3),
        (-0.82, -0.25, 0.74, 2.75, 6, (-0.22, -0.12), 0.68, 0.8),
        (0.78, 0.38, 0.70, 2.30, 6, (0.26, 0.18), 0.72, 1.4),
        (0.18, -0.82, 0.64, 1.65, 5, (0.05, -0.24), 0.76, 0.5),
        (-0.52, 0.76, 0.62, 1.38, 5, (-0.16, 0.22), 0.80, 1.0),
        (0.95, -0.45, 0.52, 1.12, 5, (0.20, -0.12), 0.82, 0.2),
    ]
    for cx, cz, r, h, lad, inc, esc, off in colunas:
        _adicionar_coluna_basalto(m, cx, cz, r, h, lad, cor, inc, esc, off)

    # Coroa lascada no topo do monolito
    adicionar_prisma_pontiagudo(m, (0.12, 2.40, -0.05), 0.55, 0.52, 1.45, 5, (0.18, -0.10), cor, 0.4)

    # Veio vertical de lava cortando a fenda frontal
    adicionar_tubo(
        m,
        [(-0.35, 0.20, 0.62), (-0.12, 0.95, 0.68), (0.18, 1.72, 0.62), (0.36, 2.38, 0.42)],
        [0.10, 0.11, 0.08, 0.05], _cor_lava_veio, lados=5, mat_idx=1,
    )
    adicionar_tubo(
        m,
        [(0.45, 0.22, -0.60), (0.22, 0.88, -0.68), (-0.08, 1.45, -0.60)],
        [0.09, 0.08, 0.05], _cor_lava_veio, lados=5, mat_idx=1,
    )

    m.assentar_base()
    return m


def rocha_vulcanica_c():
    """Formação baixa em degraus de basalto com bolsa incandescente no centro."""
    m = MalhaVulcao("RochaVulcanica_C", suavizar=False, angulo_vivo=30.0)
    cor = _cor_basalto(y_ref=1.7, qtd_cinza=0.30, calor_base=0.45, fase=2.4)

    blocos = [
        (-0.85, 0.15, 0.96, 1.48, 6, (-0.12, 0.08), 0.84, 0.1),
        (0.88, -0.12, 0.92, 1.32, 6, (0.14, -0.06), 0.86, 0.7),
        (0.05, 0.82, 0.82, 1.12, 6, (0.04, 0.12), 0.85, 1.2),
        (-0.08, -0.84, 0.84, 0.98, 5, (-0.06, -0.12), 0.88, 0.4),
        (1.42, 0.58, 0.62, 0.76, 5, (0.12, 0.08), 0.88, 0.9),
        (-1.42, -0.56, 0.64, 0.72, 5, (-0.10, -0.10), 0.86, 1.5),
    ]
    for cx, cz, r, h, lad, inc, esc, off in blocos:
        _adicionar_coluna_basalto(m, cx, cz, r, h, lad, cor, inc, esc, off)

    # Bolsa de lava no miolo + dois filetes escorrendo pelas laterais (slot Emissivo)
    adicionar_esfera(m, (0.0, 0.62, 0.0), (0.58, 0.24, 0.52), _cor_lava_veio, lados=6, faixas=3, mat_idx=1)
    adicionar_tubo(
        m,
        [(0.0, 0.68, 0.22), (0.28, 0.52, 0.78), (0.48, 0.18, 1.24)],
        [0.10, 0.08, 0.05], _cor_lava_veio, lados=5, mat_idx=1,
    )
    adicionar_tubo(
        m,
        [(0.0, 0.66, -0.22), (-0.34, 0.46, -0.78), (-0.58, 0.18, -1.20)],
        [0.09, 0.07, 0.05], _cor_lava_veio, lados=5, mat_idx=1,
    )

    m.assentar_base()
    return m


# ==================== 8-9. Obsidiana_A e Obsidiana_B ====================


def _cor_obsidiana(y_ref=1.35):
    def fn(p):
        t = max(0.0, min(1.0, p[1] / max(0.2, y_ref)))
        # Contraste afiado de vidro vulcânico negro com reflexo azul-ardósia nas arestas superiores
        if t < 0.40:
            rgb = misturar_rgb("obs_abismo", "obs_base", t / 0.40)
        elif t < 0.78:
            rgb = misturar_rgb("obs_base", "obs_azul", (t - 0.40) / 0.38)
        else:
            rgb = misturar_rgb("obs_azul", "obs_brilho", (t - 0.78) / 0.22)
        delta = ruido_vertice(p, 0.06)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))
    return fn


def obsidiana_a():
    """Aglomerado alto de 5 lâminas/cristais negros brilhantes de obsidiana."""
    m = MalhaVulcao("Obsidiana_A", suavizar=False, angulo_vivo=20.0)
    cor_b = _cor_basalto(y_ref=0.45, qtd_cinza=0.15)
    cor_o = _cor_obsidiana(1.38)

    # Pequena matriz de basalto escuro na base (24 tri)
    cont_base = poligono_regular_xz(0.0, 0.0, 0.56, 7, offset_ang=0.2, irreq=0.14)
    adicionar_prisma_y(m, cont_base, 0.0, 0.24, cor_b, escala_topo=0.78)

    # 5 lâminas cortantes multifacetadas (cada uma 5 lados -> 26 tri; 5 × 26 = 130 tri; +1 de 6 = 32)
    laminas = [
        ((0.00, 0.12, 0.00), 0.22, 0.16, 1.28, 6, (0.08, -0.06), 0.2),
        ((-0.22, 0.10, 0.12), 0.17, 0.12, 0.98, 5, (-0.30, 0.18), 0.9),
        ((0.24, 0.10, 0.08), 0.16, 0.12, 0.92, 5, (0.34, 0.16), 1.5),
        ((0.06, 0.10, -0.22), 0.16, 0.11, 0.84, 5, (0.12, -0.32), 2.1),
        ((-0.18, 0.10, -0.16), 0.14, 0.10, 0.68, 5, (-0.28, -0.24), 0.6),
    ]
    for base, rx, rz, h, lad, inc, off in laminas:
        adicionar_prisma_pontiagudo(m, base, rx, rz, h, lad, inc, cor_o, off)

    m.assentar_base()
    return m


def obsidiana_b():
    """Aglomerado largo e inclinado de 6 pontas cortantes de obsidiana."""
    m = MalhaVulcao("Obsidiana_B", suavizar=False, angulo_vivo=20.0)
    cor_b = _cor_basalto(y_ref=0.40, qtd_cinza=0.18)
    cor_o = _cor_obsidiana(1.02)

    cont_base = poligono_regular_xz(0.0, 0.0, 0.66, 7, offset_ang=0.5, irreq=0.15)
    adicionar_prisma_y(m, cont_base, 0.0, 0.22, cor_b, escala_topo=0.80)

    laminas = [
        ((-0.14, 0.10, 0.02), 0.21, 0.15, 0.96, 5, (-0.26, 0.08), 0.3),
        ((0.20, 0.10, -0.04), 0.19, 0.14, 0.88, 5, (0.34, -0.10), 1.1),
        ((0.02, 0.10, 0.24), 0.16, 0.12, 0.78, 5, (0.08, 0.34), 1.8),
        ((-0.26, 0.10, -0.20), 0.15, 0.11, 0.72, 5, (-0.36, -0.26), 2.4),
        ((0.32, 0.10, 0.20), 0.14, 0.10, 0.64, 5, (0.38, 0.28), 0.7),
        ((-0.02, 0.10, -0.26), 0.14, 0.10, 0.60, 5, (-0.08, -0.32), 1.5),
    ]
    for base, rx, rz, h, lad, inc, off in laminas:
        adicionar_prisma_pontiagudo(m, base, rx, rz, h, lad, inc, cor_o, off)

    m.assentar_base()
    return m


# ==================== 10. MinerioTitanio ====================


def minerio_titanio():
    """Bloco de basalto escuro com veios e placas metálicas brilhantes de titânio."""
    m = MalhaVulcao("MinerioTitanio", suavizar=False, angulo_vivo=25.0)
    cor_b = _cor_basalto(y_ref=0.95, qtd_cinza=0.20, fase=1.1)

    def cor_tit(p):
        t = max(0.0, min(1.0, p[1] / 0.95))
        if t < 0.55:
            rgb = misturar_rgb("tit_esc", "tit_base", t / 0.55)
        else:
            rgb = misturar_rgb("tit_base", "tit_reflexo", (t - 0.55) / 0.45)
        delta = ruido_vertice(p, 0.05)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Rocha-mãe de basalto facetado (2 blocos sobrepostos = 48 tri + 36 tri)
    cont1 = poligono_regular_xz(0.0, 0.0, 0.62, 7, offset_ang=0.25, irreq=0.14)
    adicionar_prisma_y(m, cont1, 0.0, 0.68, cor_b, escala_topo=0.70, centro_topo=(0.06, -0.04))
    cont2 = poligono_regular_xz(-0.28, 0.22, 0.42, 6, offset_ang=0.8, irreq=0.15)
    adicionar_prisma_y(m, cont2, 0.0, 0.50, cor_b, escala_topo=0.66, centro_topo=(-0.34, 0.28))

    # 6 placas / cubos cristalinos metálicos de titânio emergindo em ângulos marcantes
    placas = [
        ((0.08, 0.66, 0.02), (0.28, 0.34, 0.24), (0.22, 0.45, -0.28)),
        ((-0.24, 0.52, 0.18), (0.24, 0.26, 0.20), (-0.30, 0.85, 0.25)),
        ((0.34, 0.38, 0.24), (0.22, 0.24, 0.18), (0.38, -0.40, 0.32)),
        ((0.26, 0.42, -0.26), (0.24, 0.28, 0.20), (-0.28, 0.62, -0.35)),
        ((-0.34, 0.30, -0.24), (0.22, 0.22, 0.18), (0.25, -0.70, -0.30)),
        ((0.02, 0.36, 0.42), (0.20, 0.20, 0.18), (0.45, 0.20, 0.15)),
    ]
    for pos, tam, rot in placas:
        adicionar_caixa(m, pos, tam, cor_tit, rot_euler=rot)

    # 2 pontas hexagonais de titânio puro no topo (2 × 26 = 52 tri)
    adicionar_prisma_pontiagudo(m, (-0.04, 0.56, -0.06), 0.14, 0.12, 0.42, 5, (-0.12, -0.08), cor_tit, 0.3)
    adicionar_prisma_pontiagudo(m, (0.20, 0.48, 0.10), 0.12, 0.10, 0.36, 5, (0.16, 0.10), cor_tit, 1.1)

    m.assentar_base()
    return m


# ==================== 11-15. Valvula, Valvula_Rosca, Canos e SaidaVapor ====================


def _adicionar_flange_x(m, x_pos, y_pos, z_pos, cor_fn, lados=10):
    """Flange circular perpendicular ao eixo X (2 anéis = 36 tri para lados=10)."""
    adicionar_revolucao(
        m,
        [(R_FLANGE, -0.03), (R_FLANGE, 0.03)],
        lados=lados, cor_fn=cor_fn, eixo_z=False,
        origem=(x_pos, y_pos, z_pos),
        rot_euler=(0.0, 0.0, math.pi / 2.0),
    )


def _adicionar_flange_z(m, x_pos, y_pos, z_pos, cor_fn, lados=10):
    """Flange circular perpendicular ao eixo Z."""
    adicionar_revolucao(
        m,
        [(R_FLANGE, -0.03), (R_FLANGE, 0.03)],
        lados=lados, cor_fn=cor_fn, eixo_z=True,
        origem=(x_pos, y_pos, z_pos),
    )


def _adicionar_suporte_cano(m, x_pos, z_pos, cor_fn, rot_y=0.0):
    """Pé metálico apoiando o cano (y = 0.55) até o chão (y = 0)."""
    rot = Euler((0.0, rot_y, 0.0), "XYZ").to_matrix()
    orig = Vector((x_pos, 0.0, z_pos))
    # Sapata na base + haste vertical
    adicionar_caixa(m, tuple(rot @ Vector((0.0, 0.04, 0.0)) + orig), (0.18, 0.08, 0.36), cor_fn, (0.0, rot_y, 0.0))
    adicionar_caixa(m, tuple(rot @ Vector((0.0, 0.28, 0.0)) + orig), (0.10, 0.46, 0.16), cor_fn, (0.0, rot_y, 0.0))


def valvula():
    """Corpo da válvula de ferro no trecho de cano (-0.6..+0.6 m); Valvula_Rosca encaixa em (0, 0.86, 0.22)."""
    m = MalhaVulcao("Valvula", suavizar=True, angulo_vivo=38.0)
    cor_f = _cor_ferro_enferrujado(y_base=0.0, y_ref=1.15, qtd_ferrugem=0.58, fase=0.4)
    cor_cobre = lambda p, t=0.0, a=0.0: cor_fixa("cobre_velho", ruido_vertice(p, 0.05))

    # Trecho de cano horizontal ao longo de X (-0.60 a +0.60, y = 0.55)
    adicionar_tubo(
        m, [(-0.58, Y_EIXO_CANO, 0.0), (0.58, Y_EIXO_CANO, 0.0)],
        [R_CANO, R_CANO], cor_f, lados=8, eixo=(0, 1, 0), fechar_polos=False,
    )
    _adicionar_flange_x(m, -0.57, Y_EIXO_CANO, 0.0, cor_f, lados=8)
    _adicionar_flange_x(m, 0.57, Y_EIXO_CANO, 0.0, cor_f, lados=8)

    # Pedestal robusto sob o corpo central apoiando em y = 0
    adicionar_caixa(m, (0.0, 0.05, 0.0), (0.52, 0.10, 0.46), cor_f)
    adicionar_caixa(m, (0.0, 0.28, 0.0), (0.34, 0.44, 0.30), cor_f)

    # Câmara central da válvula subindo até y = 1.04 (forma hexagonal industrial)
    adicionar_revolucao(
        m,
        [(0.22, 0.42), (0.23, 0.92), (0.17, 1.04)],
        lados=6, cor_fn=cor_f, eixo_z=False,
    )

    # Pescoço / bucha frontal onde entra a Valvula_Rosca em (0.0, 0.86, 0.22)
    adicionar_revolucao(
        m,
        [(0.11, 0.12), (0.11, 0.23)],
        lados=6, cor_fn=cor_cobre, eixo_z=True,
        origem=(0.0, ENCAIXE_VALVULA_ROSCA[1], 0.0),
    )

    # Pequeno medidor de pressão no topo da válvula (silhueta industrial legível)
    adicionar_tubo(
        m, [(0.0, 1.02, -0.02), (0.0, 1.18, -0.02)],
        [0.032, 0.032], cor_cobre, lados=4, fechar_polos=False,
    )
    adicionar_revolucao(
        m, [(0.095, -0.035), (0.095, 0.035)],
        lados=6, cor_fn=cor_cobre, eixo_z=True,
        origem=(0.0, 1.24, -0.02),
    )

    m.assentar_base()
    return m


def valvula_rosca():
    """Roda de válvula + haste roscada separada. Pivô em (0, 0, 0); gira em Z local."""
    m = MalhaVulcao("Valvula_Rosca", suavizar=True, angulo_vivo=38.0)
    cor_f = _cor_ferro_enferrujado(y_base=-0.26, y_ref=0.52, qtd_ferrugem=0.42, fase=1.3)

    def cor_roda(p, t=0.0, ang=0.0):
        c = cor_gradiente(
            p, "valvula_verm", "valvula_verm_luz", "valvula_verm_esc",
            y_ao_max=0.25, y_luz_ref=0.52, forca_ao=0.45, forca_luz=0.45,
            variacao=0.04, y_base=-0.26,
        )[:3]
        f = max(0.0, mancha_espacial(p, 5.5, 0.8) - 0.58) / 0.42 * 0.40
        if f > 0.01:
            cr = RGB["ferrugem_esc"]
            c = tuple(a * (1.0 - f) + b * f for a, b in zip(c, cr))
        return quantizar_cor(c)

    # Haste roscada entrando na bucha (z = -0.14 até z = +0.16) com filetes salientes de rosca
    perfis_rosca = [
        (0.036, -0.14),
        (0.054, -0.09), (0.034, -0.05),
        (0.054, 0.00),
        (0.070, 0.10), (0.070, 0.16),
    ]
    adicionar_revolucao(m, perfis_rosca, lados=6, cor_fn=cor_f, eixo_z=True)

    # Aro toroidal da roda de válvula em z = +0.12 (raio médio 0.26 m, normal em Z)
    secao_aro = [
        (0.225, 0.00), (0.260, 0.032), (0.295, 0.00), (0.260, -0.032),
    ]
    adicionar_anel_fechado(
        m, secao_aro, lados=8, cor_ou_fn=cor_roda,
        centro=(0.0, 0.0, 0.12), rot_euler=(math.pi / 2.0, 0.0, 0.0),
    )

    # 4 raios ligando o cubo central ao aro (4 × 12 = 48 tri)
    for k in range(4):
        ang = k * math.pi / 2.0 + math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(
            m, (0.145 * ca, 0.145 * sa, 0.12), (0.21, 0.042, 0.036),
            cor_roda, rot_euler=(0.0, 0.0, ang),
        )

    return m


def cano_vapor_reto():
    """Segmento reto modular de 2.0 m em X (-1.0..+1.0, eixo y = 0.55) com flanges e suportes."""
    m = MalhaVulcao("CanoVapor_Reto", suavizar=True, angulo_vivo=38.0)
    cor_f = _cor_ferro_enferrujado(y_base=0.0, y_ref=0.80, qtd_ferrugem=0.60, fase=0.9)

    # Corpo cilíndrico de -0.98 a +0.98
    adicionar_tubo(
        m, [(-0.98, Y_EIXO_CANO, 0.0), (0.0, Y_EIXO_CANO, 0.0), (0.98, Y_EIXO_CANO, 0.0)],
        [R_CANO, R_CANO, R_CANO], cor_f, lados=10, eixo=(0, 1, 0), fechar_polos=False,
    )
    # Flanges nas pontas (-0.97 e +0.97) e abraçadeira central
    _adicionar_flange_x(m, -0.97, Y_EIXO_CANO, 0.0, cor_f, lados=10)
    _adicionar_flange_x(m, 0.97, Y_EIXO_CANO, 0.0, cor_f, lados=10)
    adicionar_revolucao(
        m, [(R_CANO + 0.032, -0.05), (R_CANO + 0.032, 0.05)],
        lados=10, cor_fn=cor_f, eixo_z=False,
        origem=(0.0, Y_EIXO_CANO, 0.0), rot_euler=(0.0, 0.0, math.pi / 2.0),
    )

    # 2 suportes de ferro até y = 0
    _adicionar_suporte_cano(m, -0.62, 0.0, cor_f)
    _adicionar_suporte_cano(m, 0.62, 0.0, cor_f)

    m.assentar_base()
    return m


def cano_vapor_curva():
    """Curva modular 90° em XZ ligando (-0.80, 0.55, 0.0) [-X] a (0.0, 0.55, +0.80) [+Z]."""
    m = MalhaVulcao("CanoVapor_Curva", suavizar=True, angulo_vivo=38.0)
    cor_f = _cor_ferro_enferrujado(y_base=0.0, y_ref=0.80, qtd_ferrugem=0.62, fase=1.5)

    r_arco = 0.80
    cx_arco, cz_arco = -r_arco, r_arco
    n_pts = 7
    centros = []
    for i in range(n_pts):
        ang = -math.pi / 2.0 + (math.pi / 2.0) * (i / (n_pts - 1))
        centros.append((cx_arco + r_arco * math.cos(ang), Y_EIXO_CANO, cz_arco + r_arco * math.sin(ang)))

    adicionar_tubo(
        m, centros, [R_CANO] * n_pts, cor_f,
        lados=10, eixo=(0, 1, 0), fechar_polos=False,
    )

    # Flanges nas duas pontas exatas
    _adicionar_flange_x(m, -0.77, Y_EIXO_CANO, 0.0, cor_f, lados=10)
    _adicionar_flange_z(m, 0.0, Y_EIXO_CANO, 0.77, cor_f, lados=10)

    # Colar de reforço no meio da curva e suporte central no chão
    meio = centros[n_pts // 2]
    _adicionar_suporte_cano(m, meio[0], meio[2], cor_f, rot_y=math.radians(45.0))

    m.assentar_base()
    return m


def saida_vapor():
    """Bocal de descarga de vapor acoplável em z = -0.32 (y = 0.55), boca em (0, 0.96, 0.08)."""
    m = MalhaVulcao("SaidaVapor", suavizar=True, angulo_vivo=36.0)
    cor_f = _cor_ferro_enferrujado(y_base=0.0, y_ref=0.98, qtd_ferrugem=0.64, fase=2.2)

    # Base de chumbamento na rocha (y = 0)
    cont_base = poligono_regular_xz(0.0, 0.0, 0.34, 6, offset_ang=0.25)
    adicionar_prisma_y(m, cont_base, 0.0, 0.12, cor_f, escala_topo=0.86)
    adicionar_caixa(m, (0.0, 0.32, -0.04), (0.24, 0.44, 0.24), cor_f)

    # Tubo de entrada vindo de z = -0.32 curvando para o bocal superior
    pts = [
        (0.0, Y_EIXO_CANO, -0.30),
        (0.0, Y_EIXO_CANO + 0.04, -0.06),
        (0.0, 0.74, 0.04),
        (0.0, 0.94, 0.08),
    ]
    raios = [R_CANO, 0.15, 0.17, 0.22]
    adicionar_tubo(m, pts, raios, cor_f, lados=8, eixo=(1, 0, 0), fechar_polos=False)

    # Flange traseira de entrada em z = -0.29
    _adicionar_flange_z(m, 0.0, Y_EIXO_CANO, -0.29, cor_f, lados=8)

    # 4 aletas de proteção no bocal (4 × 12 = 48 tri)
    for k in range(4):
        ang = k * math.pi / 2.0 + math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(
            m, (0.19 * ca, 0.88, 0.08 + 0.19 * sa), (0.05, 0.16, 0.09),
            cor_f, rot_euler=(0.0, -ang, 0.0),
        )

    m.assentar_base()
    return m


# ==================== 16-18. Selo_A, Selo_B, Selo_C ====================


def _base_pedestal_selo(m, lados_coluna, cor_pedra, cor_ouro, cor_emissivo):
    """Constrói a estrutura comum dos 3 altares com encaixe exato no topo em (0, 1.32, 0)."""
    # 2 degraus largos na base (y = 0..0.32)
    c_deg1 = poligono_regular_xz(0.0, 0.0, 0.72, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_deg1, 0.0, 0.16, cor_pedra, escala_topo=0.94)
    c_deg2 = poligono_regular_xz(0.0, 0.0, 0.58, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_deg2, 0.16, 0.32, cor_pedra, escala_topo=0.92)

    # Corpo/coluna principal (y = 0.32..1.14)
    c_col = poligono_regular_xz(0.0, 0.0, 0.44, lados_coluna, offset_ang=math.pi / lados_coluna)
    adicionar_prisma_y(m, c_col, 0.32, 1.14, cor_pedra, escala_topo=0.88)

    # Capitel / mesa superior (y = 1.14..1.32)
    c_cap = poligono_regular_xz(0.0, 0.0, 0.50, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_cap, 1.14, 1.32, cor_pedra, escala_topo=1.08)

    # Moldura dourada de encaixe do artefato no topo (y = 1.32..1.40, centro aberto em y = 1.32)
    secao_aro = [(0.24, 0.0), (0.31, 0.0), (0.31, 0.08), (0.25, 0.08)]
    adicionar_anel_fechado(m, secao_aro, lados=8, cor_ou_fn=cor_ouro, centro=(0.0, 1.32, 0.0), offset_ang=math.pi / 8.0)

    # Anel rúnico emissivo interno ao encaixe (sinaliza o selo aceso!)
    secao_runa = [(0.16, 0.0), (0.23, 0.0), (0.23, 0.03), (0.16, 0.03)]
    adicionar_anel_fechado(m, secao_runa, lados=8, cor_ou_fn=cor_emissivo, centro=(0.0, 1.31, 0.0),
                           offset_ang=math.pi / 8.0, mat_idx=1)

    # 4 frisos dourados nos cantos da coluna
    for k in range(4):
        ang = k * math.pi / 2.0 + math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(m, (0.39 * ca, 0.74, 0.39 * sa), (0.06, 0.72, 0.06), cor_ouro, (0.0, -ang, 0.0))


def selo_a():
    """Pedestal/altar da Ilha Savana (emblema solar dourado + encaixe em (0, 1.32, 0))."""
    m = MalhaVulcao("Selo_A", suavizar=False, angulo_vivo=32.0)
    cor_p = _cor_pedra_antiga(y_ref=1.45, fase=0.3)
    cor_o = _cor_ouro(y_ref=1.45)
    cor_e = lambda p, t=0.0, a=0.0: cor_fixa("runa_ouro", ruido_vertice(p, 0.04))

    _base_pedestal_selo(m, 4, cor_p, cor_o, cor_e)

    # Placa frontal + relevo de Sol (disco + 6 raios) em +Z
    adicionar_caixa(m, (0.0, 0.74, 0.34), (0.44, 0.46, 0.06), cor_p)
    adicionar_revolucao(
        m, [(0.11, 0.36), (0.09, 0.42)], lados=8,
        cor_fn=cor_e, eixo_z=True, origem=(0.0, 0.74, 0.0), mat_idx=1,
    )
    for k in range(6):
        ang = k * math.tau / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(
            m, (0.16 * ca, 0.74 + 0.16 * sa, 0.39), (0.09, 0.036, 0.04),
            cor_o, rot_euler=(0.0, 0.0, ang),
        )

    m.assentar_base()
    return m


def selo_b():
    """Pedestal/altar da Ilha Caverna (emblema de cristal + encaixe em (0, 1.32, 0))."""
    m = MalhaVulcao("Selo_B", suavizar=False, angulo_vivo=30.0)
    cor_p = _cor_pedra_antiga(y_ref=1.45, fase=1.2)
    cor_o = _cor_ouro(y_ref=1.45)
    cor_e = lambda p, t=0.0, a=0.0: cor_fixa("runa_ciano", ruido_vertice(p, 0.04))

    _base_pedestal_selo(m, 6, cor_p, cor_o, cor_e)

    # Moldura frontal + relevo de 3 pontas de cristal (emissivo ciano remetendo à Caverna)
    adicionar_caixa(m, (0.0, 0.74, 0.36), (0.42, 0.48, 0.06), cor_p)
    losango_cen = [(0.0, 0.94), (-0.075, 0.74), (0.0, 0.56), (0.075, 0.74)]
    adicionar_prisma_z(m, losango_cen, 0.38, 0.43, cor_fixa("runa_ciano"), cor_fixa("ouro_base"), mat_idx=1)
    for sinal in (-1.0, 1.0):
        losango_lat = [
            (sinal * 0.12, 0.84), (sinal * 0.07, 0.70),
            (sinal * 0.13, 0.58), (sinal * 0.18, 0.72),
        ]
        adicionar_prisma_z(m, losango_lat, 0.37, 0.41, cor_fixa("ouro_luz"), cor_fixa("ouro_esc"))

    m.assentar_base()
    return m


def selo_c():
    """Pedestal/altar da Ilha Pirata (emblema de rosa dos ventos + encaixe em (0, 1.32, 0))."""
    m = MalhaVulcao("Selo_C", suavizar=False, angulo_vivo=32.0)
    cor_p = _cor_pedra_antiga(y_ref=1.45, fase=2.1)
    cor_o = _cor_ouro(y_ref=1.45)
    cor_e = lambda p, t=0.0, a=0.0: cor_fixa("runa_ambar", ruido_vertice(p, 0.04))

    _base_pedestal_selo(m, 8, cor_p, cor_o, cor_e)

    # Placa frontal + Rosa dos Ventos (4 pontas cardeais douradas + núcleo emissivo)
    adicionar_caixa(m, (0.0, 0.74, 0.38), (0.44, 0.46, 0.06), cor_p)
    adicionar_revolucao(
        m, [(0.08, 0.40), (0.06, 0.45)], lados=6,
        cor_fn=cor_e, eixo_z=True, origem=(0.0, 0.74, 0.0), mat_idx=1,
    )
    for k in range(4):
        ang = k * math.pi / 2.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(
            m, (0.12 * ca, 0.74 + 0.12 * sa, 0.42), (0.14, 0.048, 0.04),
            cor_o, rot_euler=(0.0, 0.0, ang),
        )
    # 2 barras diagonais menores da rosa dos ventos
    for ang in (math.pi / 4.0, -math.pi / 4.0):
        adicionar_caixa(
            m, (0.0, 0.74, 0.41), (0.24, 0.032, 0.03),
            cor_o, rot_euler=(0.0, 0.0, ang),
        )

    m.assentar_base()
    return m


# ==================== 19-21. PortaSelos (Moldura + FolhaEsq + FolhaDir) ====================


def porta_selos_moldura():
    """Portal de pedra antiga (vão livre 3.0 × 3.2 m) com 3 medalhões de selos no lintel."""
    m = MalhaVulcao("PortaSelos_Moldura", suavizar=False, angulo_vivo=32.0)
    cor_p = _cor_pedra_antiga(y_ref=4.4, fase=0.7)
    cor_o = _cor_ouro(y_ref=4.4)

    # Pilares esquerdo e direito (x = -1.98 e +1.98, vão livre exato de -1.50 a +1.50)
    for sinal in (-1.0, 1.0):
        # Base escalonada
        adicionar_caixa(m, (sinal * 2.02, 0.24, 0.0), (1.18, 0.48, 1.18), cor_p)
        # Coluna principal em 3 blocos de cantaria levemente variados
        adicionar_caixa(m, (sinal * 1.98, 1.05, 0.0), (0.96, 1.16, 0.96), cor_p)
        adicionar_caixa(m, (sinal * 1.98, 2.18, 0.0), (0.92, 1.12, 0.92), cor_p)
        adicionar_caixa(m, (sinal * 2.00, 3.02, 0.0), (1.02, 0.58, 1.02), cor_p)
        # Friso vertical dourado na face interna frontal
        adicionar_caixa(m, (sinal * 1.56, 1.62, 0.46), (0.10, 2.95, 0.08), cor_o)
        # Dobradiça maciça de ferro/ouro visível
        for y_dob in (0.75, 2.45):
            adicionar_caixa(m, (sinal * 1.50, y_dob, 0.24), (0.14, 0.24, 0.16), cor_o)

    # Lintel monumental acima do vão (y = 3.20..4.15)
    adicionar_caixa(m, (0.0, 3.68, 0.0), (5.20, 0.96, 1.08), cor_p)
    # Frontão escalonado no topo (y = 4.15..4.52)
    adicionar_caixa(m, (0.0, 4.34, 0.0), (3.80, 0.38, 0.86), cor_p)
    # Faixa dourada horizontal no lintel
    adicionar_caixa(m, (0.0, 3.28, 0.53), (4.65, 0.10, 0.06), cor_o)

    # 3 medalhões de selos no lintel (Savana, Caverna, Pirata) com núcleo Emissivo
    cores_selos = ("runa_ouro", "runa_ciano", "runa_ambar")
    for sx, nome_cor in zip((-1.15, 0.0, 1.15), cores_selos):
        # Aro dourado
        secao_m = [(0.22, 0.0), (0.30, 0.0), (0.30, 0.09), (0.22, 0.09)]
        adicionar_anel_fechado(
            m, secao_m, lados=8, cor_ou_fn=cor_o,
            centro=(sx, 3.74, 0.50), rot_euler=(math.pi / 2.0, 0.0, 0.0),
        )
        # Núcleo emissivo
        adicionar_revolucao(
            m, [(0.19, 0.50), (0.16, 0.58)], lados=8,
            cor_fn=lambda p, t=0.0, a=0.0, nc=nome_cor: cor_fixa(nc),
            eixo_z=True, origem=(sx, 3.74, 0.0), mat_idx=1,
        )

    m.assentar_base()
    return m


def _construir_folha_porta(nome, lado_dir=False):
    """Folha de porta de pedra (1.49 × 3.20 × 0.34 m) com pivô na dobradiça (0, 0, 0)."""
    m = MalhaVulcao(nome, suavizar=False, angulo_vivo=32.0)
    s = -1.0 if lado_dir else 1.0  # FolhaEsq cresce em +X; FolhaDir cresce em -X
    cor_p = _cor_pedra_antiga(y_ref=3.2, fase=1.5 if lado_dir else 0.4)
    cor_o = _cor_ouro(y_ref=3.2)
    cor_e = lambda p, t=0.0, a=0.0: cor_fixa("runa_ouro", ruido_vertice(p, 0.04))

    # Corpo maciço principal (folga de 0.01 m no encontro central em x = ±1.50)
    adicionar_caixa(m, (s * 0.745, 1.60, 0.0), (1.49, 3.20, 0.34), cor_p)

    # 3 painéis em relevo e moldura de cantaria nas duas faces (frente +Z e verso -Z)
    for fz in (-1.0, 1.0):
        # Moldura superior, média e inferior
        adicionar_caixa(m, (s * 0.745, 0.24, fz * 0.19), (1.40, 0.26, 0.06), cor_p)
        adicionar_caixa(m, (s * 0.745, 1.60, fz * 0.19), (1.40, 0.18, 0.06), cor_o)
        adicionar_caixa(m, (s * 0.745, 2.96, fz * 0.19), (1.40, 0.26, 0.06), cor_p)
        # Travessa vertical perto da borda central
        adicionar_caixa(m, (s * 1.38, 1.60, fz * 0.19), (0.14, 2.90, 0.06), cor_o)

    # Meia-mandala / meio emblema solar emissivo no encontro central (x = s * 1.49)
    # Quando fechadas, as duas folhas formam um grande símbolo circular brilhante!
    for fz in (-1.0, 1.0):
        adicionar_caixa(m, (s * 1.30, 1.60, fz * 0.21), (0.36, 0.62, 0.05), cor_e, mat_idx=1)
        # Canal rúnico emissivo subindo e descendo do centro
        adicionar_caixa(m, (s * 0.78, 2.28, fz * 0.20), (0.84, 0.07, 0.04), cor_e, mat_idx=1)
        adicionar_caixa(m, (s * 0.78, 0.92, fz * 0.20), (0.84, 0.07, 0.04), cor_e, mat_idx=1)
        # Detalhes geométricos dourados nos quadros superior e inferior
        adicionar_caixa(m, (s * 0.68, 2.28, fz * 0.185), (0.98, 0.18, 0.03), cor_o)
        adicionar_caixa(m, (s * 0.68, 0.92, fz * 0.185), (0.98, 0.18, 0.03), cor_o)

    # Dobradiças na borda x = 0
    for y_dob in (0.75, 2.45):
        adicionar_revolucao(
            m, [(0.075, y_dob - 0.11), (0.075, y_dob + 0.11)],
            lados=6, cor_fn=cor_o, eixo_z=False, origem=(0.0, 0.0, 0.18),
        )

    m.assentar_base()
    return m


def porta_selos_folha_esq():
    return _construir_folha_porta("PortaSelos_FolhaEsq", lado_dir=False)


def porta_selos_folha_dir():
    return _construir_folha_porta("PortaSelos_FolhaDir", lado_dir=True)


# ==================== 22. NucleoFarol ====================


def nucleo_farol():
    """O 'Núcleo do Farol': lanterna/relicário dourado envolvendo um cristal solar brilhante."""
    m = MalhaVulcao("NucleoFarol", suavizar=False, angulo_vivo=30.0)
    cor_o = _cor_ouro(y_ref=0.58)
    cor_f = _cor_ferro_enferrujado(y_base=0.0, y_ref=0.58, qtd_ferrugem=0.22)

    def cor_cristal(p):
        t = max(0.0, min(1.0, (p[1] - 0.10) / 0.34))
        dist_meio = abs(t - 0.5) * 2.0
        rgb = misturar_rgb("farol_brilho", "farol_nucleo", dist_meio * 0.78)
        return quantizar_cor(rgb)

    # Base octogonal de metal escuro + aro dourado (y = 0..0.11)
    c_base = poligono_regular_xz(0.0, 0.0, 0.18, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_base, 0.0, 0.07, cor_f, escala_topo=0.90)
    c_aro = poligono_regular_xz(0.0, 0.0, 0.15, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_aro, 0.07, 0.11, cor_o, escala_topo=0.88)

    # Cristal central multifacetado em forma de octaedro alongado (slot Emissivo, 48 tri)
    adicionar_esfera(m, (0.0, 0.29, 0.0), (0.11, 0.19, 0.11), cor_cristal, lados=6, faixas=4, mat_idx=1)

    # 4 hastes douradas curvas formando a gaiola da lanterna (4 × 12 = 48 tri)
    for k in range(4):
        ang = k * math.pi / 2.0 + math.pi / 4.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(m, (0.155 * ca, 0.29, 0.155 * sa), (0.032, 0.36, 0.032), cor_o, (0.0, -ang, 0.0))

    # Coroa superior dourada + cúpula + argola de transporte (y = 0.46..0.60)
    c_topo = poligono_regular_xz(0.0, 0.0, 0.16, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_topo, 0.45, 0.51, cor_o, escala_topo=0.72)
    c_cup = poligono_regular_xz(0.0, 0.0, 0.11, 6, offset_ang=0.0)
    adicionar_prisma_y(m, c_cup, 0.51, 0.56, cor_f, escala_topo=0.45)

    # Argola superior (toro vertical em Z)
    secao_arg = [(0.042, 0.0), (0.056, 0.012), (0.070, 0.0), (0.056, -0.012)]
    adicionar_anel_fechado(
        m, secao_arg, lados=8, cor_ou_fn=cor_o,
        centro=(0.0, 0.60, 0.0), rot_euler=(math.pi / 2.0, 0.0, 0.0),
    )

    m.assentar_base()
    return m


# ==================== 23-24. FarolResgate e FarolLampada ====================


def farol_resgate():
    """Estação Farol de Resgate para 1 célula da jangada (~1.42 × 3.88 × 1.42 m); FarolLampada em (0, 3.04, 0)."""
    m = MalhaVulcao("FarolResgate", suavizar=True, angulo_vivo=36.0)
    cor_mad = lambda p, t=0.0, a=0.0: cor_gradiente(
        p, "mad_farol_base", "mad_farol_luz", "mad_farol_esc",
        y_ao_max=0.14, y_luz_ref=0.40, forca_ao=0.48, forca_luz=0.40, variacao=0.045,
    )
    cor_met = _cor_ferro_enferrujado(y_base=0.0, y_ref=3.8, qtd_ferrugem=0.22, fase=0.5)
    cor_bra = lambda p, t=0.0, a=0.0: cor_gradiente(
        p, "farol_branco", "farol_branco_luz", "farol_branco_esc",
        y_ao_max=0.5, y_luz_ref=3.2, forca_ao=0.35, forca_luz=0.38, variacao=0.025,
    )
    cor_ver = lambda p, t=0.0, a=0.0: cor_gradiente(
        p, "farol_verm", "farol_verm_luz", "farol_verm_esc",
        y_ao_max=0.5, y_luz_ref=3.6, forca_ao=0.40, forca_luz=0.42, variacao=0.03,
    )

    # 1) Base quadrada de madeira (1.42 × 1.42 m — cabe na célula de 1.50 m da jangada)
    # 5 tábuas longitudinais (5 × 12 = 60 tri)
    for k in range(5):
        tx = -0.56 + k * 0.28
        adicionar_caixa(m, (tx, 0.08, 0.0), (0.255, 0.16, 1.40), cor_mad)
    # 2 travessas e 4 cantoneiras de metal escuro reforçando a estação (6 × 12 = 72 tri)
    adicionar_caixa(m, (0.0, 0.08, -0.64), (1.42, 0.18, 0.10), cor_met)
    adicionar_caixa(m, (0.0, 0.08, 0.64), (1.42, 0.18, 0.10), cor_met)
    for sx in (-0.64, 0.64):
        for sz in (-0.64, 0.64):
            adicionar_caixa(m, (sx, 0.15, sz), (0.16, 0.26, 0.16), cor_met)

    # 2) Pedestal octogonal de metal escuro (y = 0.16..0.48)
    c_ped = poligono_regular_xz(0.0, 0.0, 0.60, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_ped, 0.16, 0.48, cor_met, escala_topo=0.92)

    # 3) Torre cônica octogonal em 4 faixas alternadas (Vermelho / Branco / Vermelho / Branco)
    # Cada faixa separada garante troca nítida de cor entre faixas sem borrar o gradiente!
    faixas_torre = (
        (0.48, 1.02, 0.54, 0.50, cor_ver),
        (1.02, 1.56, 0.50, 0.46, cor_bra),
        (1.56, 2.10, 0.46, 0.42, cor_ver),
        (2.10, 2.62, 0.42, 0.38, cor_bra),
    )
    for y0, y1, r0, r1, c_fn in faixas_torre:
        c_f = poligono_regular_xz(0.0, 0.0, r0, 8, offset_ang=math.pi / 8.0)
        adicionar_prisma_y(m, c_f, y0, y1, c_fn, escala_topo=r1 / r0)

    # 4) Porta metálica frontal (+Z) + janela/vigia redonda acima
    adicionar_caixa(m, (0.0, 0.90, 0.48), (0.34, 0.72, 0.10), cor_met)
    adicionar_caixa(m, (0.0, 0.90, 0.52), (0.24, 0.62, 0.05), lambda p: cor_fixa("ferro_esc"))
    adicionar_caixa(m, (0.08, 0.88, 0.55), (0.04, 0.09, 0.04), lambda p: cor_fixa("ouro_base"))
    # Vigia metálica na faixa branca superior
    adicionar_revolucao(
        m, [(0.11, 0.38), (0.11, 0.44)], lados=8, cor_fn=cor_met, eixo_z=True, origem=(0.0, 2.34, 0.0),
    )

    # 5) Escadinha de serviço metálica subindo na lateral +X (2 trilhos + 6 degraus = 96 tri)
    adicionar_caixa(m, (0.50, 1.52, -0.11), (0.04, 2.26, 0.04), cor_met, (0.0, 0.0, math.radians(4.0)))
    adicionar_caixa(m, (0.50, 1.52, 0.11), (0.04, 2.26, 0.04), cor_met, (0.0, 0.0, math.radians(4.0)))
    for d in range(6):
        yd = 0.66 + d * 0.34
        xd = 0.54 - d * 0.024
        adicionar_caixa(m, (xd, yd, 0.0), (0.035, 0.035, 0.24), cor_met)

    # 6) Plataforma / varanda circular de metal escuro (y = 2.62..2.74) + guarda-corpo
    c_var = poligono_regular_xz(0.0, 0.0, 0.60, 10, offset_ang=0.0)
    adicionar_prisma_y(m, c_var, 2.62, 2.74, cor_met, escala_topo=1.02)
    # 6 postes do guarda-corpo + aro do corrimão em y = 3.00
    for k in range(6):
        ang = k * math.tau / 6.0 + math.pi / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(m, (0.55 * ca, 2.88, 0.55 * sa), (0.04, 0.28, 0.04), cor_met)
    secao_corrimao = [(0.53, -0.02), (0.57, -0.02), (0.57, 0.02), (0.53, 0.02)]
    adicionar_anel_fechado(m, secao_corrimao, lados=10, cor_ou_fn=cor_met, centro=(0.0, 3.01, 0.0))

    # 7) Base da lanterna + 6 hastes finas (espaço central 100% livre para FarolLampada!)
    c_lan_b = poligono_regular_xz(0.0, 0.0, 0.38, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_lan_b, 2.74, 2.82, cor_met, escala_topo=0.96)
    for k in range(6):
        ang = k * math.tau / 6.0
        ca, sa = math.cos(ang), math.sin(ang)
        adicionar_caixa(m, (0.35 * ca, 3.07, 0.35 * sa), (0.036, 0.52, 0.036), cor_met, (0.0, -ang, 0.0))

    # Anel superior metálico + cúpula vermelha + para-raios (y = 3.30..3.88)
    c_lan_t = poligono_regular_xz(0.0, 0.0, 0.42, 8, offset_ang=math.pi / 8.0)
    adicionar_prisma_y(m, c_lan_t, 3.30, 3.38, cor_met, escala_topo=0.96)
    adicionar_revolucao(
        m,
        [(0.39, 3.38), (0.32, 3.52), (0.16, 3.65), (0.04, 3.72)],
        lados=10, cor_fn=cor_ver, eixo_z=False, fechar_topo_polo=True,
    )
    # Ponta / para-raios metálico no cume
    adicionar_revolucao(
        m, [(0.045, 3.70), (0.022, 3.84), (0.010, 3.90)],
        lados=6, cor_fn=cor_met, eixo_z=False,
    )

    m.assentar_base()
    return m


def farol_lampada():
    """Lente/lâmpada giratória separada. Pivô em (0, 0, 0); montar em (0, 3.04, 0) e girar em Y."""
    m = MalhaVulcao("FarolLampada", suavizar=True, angulo_vivo=36.0)
    cor_met = _cor_ferro_enferrujado(y_base=-0.22, y_ref=0.44, qtd_ferrugem=0.18)
    cor_ouro = _cor_ouro(y_ref=0.44, y_base=-0.22)

    def cor_luz_nucleo(p, t=0.0, ang=0.0):
        t_y = abs(p[1]) / 0.20
        rgb = misturar_rgb("farol_brilho", "farol_nucleo", min(1.0, t_y * 0.85))
        return quantizar_cor(rgb)

    # Eixo + prato giratório inferior e coroa superior (metal escuro/dourado)
    adicionar_revolucao(
        m, [(0.045, -0.22), (0.045, -0.14), (0.19, -0.14), (0.19, -0.10)],
        lados=6, cor_fn=cor_met, eixo_z=False,
    )
    adicionar_revolucao(
        m, [(0.16, 0.11), (0.16, 0.15), (0.045, 0.15), (0.045, 0.22)],
        lados=6, cor_fn=cor_ouro, eixo_z=False,
    )

    # Núcleo brilhante central (slot Emissivo)
    adicionar_revolucao(
        m, [(0.13, -0.10), (0.15, 0.0), (0.13, 0.11)],
        lados=8, cor_fn=cor_luz_nucleo, eixo_z=False, mat_idx=1,
    )

    # Duas grandes lentes Fresnel / refletores apontados em +Z e -Z (para o feixe giratório!)
    for sinal in (-1.0, 1.0):
        # Aro dourado da lente
        secao_aro = [(0.105, -0.02), (0.145, -0.02), (0.145, 0.025), (0.105, 0.025)]
        adicionar_anel_fechado(
            m, secao_aro, lados=6, cor_ou_fn=cor_ouro,
            centro=(0.0, 0.0, sinal * 0.15), rot_euler=(math.pi / 2.0, 0.0, 0.0),
        )
        # Domo brilhante da lente (slot Emissivo)
        adicionar_revolucao(
            m, [(0.11, sinal * 0.14), (0.080, sinal * 0.20)],
            lados=6, cor_fn=lambda p, t=0.0, a=0.0: cor_fixa("farol_brilho"),
            eixo_z=True, fechar_topo_polo=True, mat_idx=1,
        )

    return m


# ==================== 25. BoteResgate ====================


def bote_resgate():
    """Bote salva-vidas laranja com faixa branca, borda preta e 2 remos (~3.8 m, frente +Z)."""
    m = MalhaVulcao("BoteResgate", suavizar=True, angulo_vivo=38.0)

    def cor_casco(p, t=0.0, ang=0.0):
        # Faixa branca de resgate perto do topo do costado; laranja vibrante no restante
        if 0.42 <= p[1] <= 0.54 and abs(p[2]) < 1.38:
            return cor_gradiente(
                p, "bote_branco", "bote_branco", "bote_branco_esc",
                y_ao_max=0.45, y_luz_ref=0.58, forca_ao=0.35, forca_luz=0.15, variacao=0.02,
            )
        return cor_gradiente(
            p, "bote_lar_base", "bote_lar_luz", "bote_lar_esc",
            y_ao_max=0.22, y_luz_ref=0.66, forca_ao=0.55, forca_luz=0.42, variacao=0.03,
        )

    cor_borr = lambda p, t=0.0, a=0.0: cor_fixa("bote_borracha", ruido_vertice(p, 0.04))
    cor_piso = lambda p, t=0.0, a=0.0: cor_gradiente(
        p, "bote_piso", "remo_mad", "bote_piso_esc",
        y_ao_max=0.20, y_luz_ref=0.48, forca_ao=0.40, forca_luz=0.35, variacao=0.04,
    )
    cor_remo = lambda p, t=0.0, a=0.0: cor_gradiente(
        p, "remo_mad", "remo_mad", "remo_mad_esc",
        y_ao_max=0.45, y_luz_ref=0.72, forca_ao=0.35, forca_luz=0.20, variacao=0.03,
    )

    # Perfil longitudinal do bote (z de -1.75 popa até +1.95 proa)
    # Cada estação: (z, meia_largura_borda, meia_largura_fundo, y_fundo, y_borda)
    estacoes = [
        (-1.72, 0.52, 0.36, 0.14, 0.62),
        (-1.20, 0.72, 0.52, 0.04, 0.60),
        (-0.45, 0.80, 0.58, 0.00, 0.58),
        (0.35, 0.78, 0.56, 0.00, 0.60),
        (1.05, 0.64, 0.42, 0.06, 0.65),
        (1.58, 0.36, 0.20, 0.18, 0.72),
        (1.92, 0.11, 0.05, 0.34, 0.78),
    ]

    # 1) Quilha / fundo maciço fechado (seções convexas da quilha até o piso interno y = 0.22)
    # 7 estações × 6 vértices no perímetro -> 72 + 8 = 80 tri
    verts_q = []
    cores_q = []
    for z, lb, lf, yf, yb in estacoes:
        y_top = max(yf + 0.10, 0.22 if z < 1.3 else yf + 0.14)
        anel = [
            (-lf * 0.55, yf, z),
            (lf * 0.55, yf, z),
            (lf * 1.02, (yf + y_top) * 0.5, z),
            (lf * 0.96, y_top, z),
            (-lf * 0.96, y_top, z),
            (-lf * 1.02, (yf + y_top) * 0.5, z),
        ]
        verts_q.extend(anel)
        cores_q.extend([cor_casco(p) if idx in (0, 1, 2, 5) else cor_piso(p) for idx, p in enumerate(anel)])

    faces_q = [(0, 5, 4, 3, 2, 1)]
    for i in range(len(estacoes) - 1):
        a0, a1 = i * 6, (i + 1) * 6
        for j in range(6):
            k = (j + 1) % 6
            faces_q.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult_q = (len(estacoes) - 1) * 6
    faces_q.append((ult_q + 0, ult_q + 1, ult_q + 2, ult_q + 3, ult_q + 4, ult_q + 5))
    m.juntar_cores_vertice(verts_q, faces_q, cores_q)

    # 2) Costados esquerdo e direito (paredes curvas fechadas com espessura real!)
    esp = 0.12
    for sinal in (-1.0, 1.0):
        verts_c = []
        cores_c = []
        for z, lb, lf, yf, yb in estacoes:
            y_bot = max(yf + 0.04, 0.14 if z < 1.3 else yf + 0.06)
            x_bf = sinal * lf
            x_bt = sinal * lb
            x_if = sinal * max(0.02, lf - esp)
            x_it = sinal * max(0.02, lb - esp)
            anel = [
                (x_bf, y_bot, z),
                (x_bt, yb, z),
                (x_it, yb, z),
                (x_if, y_bot + 0.04, z),
            ]
            verts_c.extend(anel)
            cores_c.extend([cor_casco(p) for p in anel])

        faces_c = [(0, 3, 2, 1)]
        for i in range(len(estacoes) - 1):
            a0, a1 = i * 4, (i + 1) * 4
            for j in range(4):
                k = (j + 1) % 4
                faces_c.append((a0 + j, a0 + k, a1 + k, a1 + j))
        ult_c = (len(estacoes) - 1) * 4
        faces_c.append((ult_c + 0, ult_c + 1, ult_c + 2, ult_c + 3))
        m.juntar_cores_vertice(verts_c, faces_c, cores_c)

    # 3) Espelho de popa e bico de proa fechando o casco
    adicionar_caixa(m, (0.0, 0.39, -1.70), (1.06, 0.48, 0.14), cor_casco)
    adicionar_caixa(m, (0.0, 0.56, 1.88), (0.24, 0.46, 0.18), cor_casco)

    # 4) Verdugo / borda protetora preta contornando ambos os bordos
    for sinal in (-1.0, 1.0):
        pts_v = [(sinal * (lb + 0.03), yb + 0.01, z) for z, lb, lf, yf, yb in estacoes]
        adicionar_tubo(m, pts_v, [0.052] * len(pts_v), cor_borr, lados=6, eixo=(0, 1, 0), fechar_polos=True)

    # 5) 3 bancos transversais + piso estrado de madeira + alças brancas laterais
    adicionar_caixa(m, (0.0, 0.42, -1.10), (1.28, 0.06, 0.32), cor_piso)
    adicionar_caixa(m, (0.0, 0.42, 0.00), (1.42, 0.06, 0.34), cor_piso)
    adicionar_caixa(m, (0.0, 0.45, 1.02), (1.08, 0.06, 0.32), cor_piso)

    # Estrado de 3 ripas no piso
    for rx in (-0.28, 0.0, 0.28):
        adicionar_caixa(m, (rx, 0.24, -0.10), (0.18, 0.04, 2.25), cor_piso)

    # Corda salva-vidas branca ao redor do casco externo (alças festonadas nos dois lados)
    cor_corda_b = lambda p, t=0.0, a=0.0: cor_fixa("bote_branco", ruido_vertice(p, 0.03))
    for sinal in (-1.0, 1.0):
        pts_corda = [
            (sinal * 0.72, 0.54, -1.15),
            (sinal * 0.82, 0.44, -0.60),
            (sinal * 0.84, 0.52, 0.00),
            (sinal * 0.80, 0.44, 0.55),
            (sinal * 0.66, 0.56, 1.08),
        ]
        adicionar_tubo(m, pts_corda, [0.022] * len(pts_corda), cor_corda_b, lados=5, fechar_polos=True)

    # 6) 2 Remos (cabo de madeira + pá branca/laranja apoiados sobre as bordas/bancos)
    cor_pa_branca = lambda p: cor_fixa("bote_branco")
    cor_pa_lar = lambda p: cor_fixa("bote_lar_base")
    for sinal in (-1.0, 1.0):
        # Cabo do remo encaixado na forqueta lateral (z = -0.15) inclinado para trás/fora
        p_cabo = [
            (sinal * 0.44, 0.52, 0.58),
            (sinal * 0.64, 0.56, -0.10),
            (sinal * 0.72, 0.58, -0.95),
        ]
        adicionar_tubo(m, p_cabo, [0.026, 0.028, 0.026], cor_remo, lados=6, fechar_polos=True)
        # Pá do remo (parte branca + ponta laranja)
        adicionar_caixa(
            m, (sinal * 0.74, 0.59, -1.24), (0.16, 0.026, 0.42),
            cor_pa_branca, rot_euler=(0.0, sinal * math.radians(6.0), sinal * math.radians(14.0)),
        )
        adicionar_caixa(
            m, (sinal * 0.76, 0.59, -1.49), (0.15, 0.026, 0.14),
            cor_pa_lar, rot_euler=(0.0, sinal * math.radians(6.0), sinal * math.radians(14.0)),
        )
        # Forqueta metálica na borda
        adicionar_caixa(m, (sinal * 0.78, 0.64, -0.10), (0.06, 0.10, 0.06), cor_borr)

    m.assentar_base()
    return m


# ==================== 26. ArbustoQueimado ====================


def arbusto_queimado():
    """Pequeno monte de cinzas claras com galhos secos retorcidos e carbonizados."""
    m = MalhaVulcao("ArbustoQueimado", suavizar=False, angulo_vivo=35.0)

    def cor_cinza_monte(p):
        t = max(0.0, min(1.0, p[1] / 0.24))
        rgb = misturar_rgb("cinza_esc", "cinza_clara", t * 0.75 + 0.15)
        delta = ruido_vertice(p, 0.06)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    def cor_galho(p, t=0.0, ang=0.0):
        # Base preta-carvão, pontas cinzentas queimadas
        rgb = misturar_rgb("carvao_esc", "carvao_cinza", max(0.0, (t - 0.45) / 0.55) * 0.82)
        return quantizar_cor(rgb)

    # Monte de cinzas na base (36 tri)
    adicionar_esfera(m, (0.0, 0.06, 0.0), (0.58, 0.14, 0.52), cor_cinza_monte, lados=6, faixas=3)

    # 5 galhos retorcidos carbonizados (5 × 24 = 120 tri; 3 pontos × 4 lados = 24 tri cada)
    galhos = [
        ([(0.00, 0.06, 0.00), (0.14, 0.48, 0.10), (0.34, 0.92, 0.22)], [0.075, 0.045, 0.014]),
        ([(-0.04, 0.06, 0.04), (-0.24, 0.42, 0.16), (-0.48, 0.78, 0.30)], [0.068, 0.040, 0.013]),
        ([(0.04, 0.06, -0.05), (0.22, 0.38, -0.22), (0.44, 0.68, -0.38)], [0.064, 0.038, 0.012]),
        ([(-0.05, 0.06, -0.04), (-0.18, 0.36, -0.24), (-0.34, 0.62, -0.44)], [0.060, 0.034, 0.012]),
        ([(0.10, 0.42, 0.08), (-0.06, 0.74, -0.04), (-0.16, 1.02, -0.10)], [0.042, 0.025, 0.010]),
    ]
    for pts, rs in galhos:
        adicionar_tubo(m, pts, rs, cor_galho, lados=4, fechar_polos=True)

    m.assentar_base()
    return m


# ==================== 27. CaveiraAnimal ====================


def caveira_animal():
    """Crânio de animal chifrudo branqueado pelo calor vulcânico (≤ 150 tri)."""
    m = MalhaVulcao("CaveiraAnimal", suavizar=False, angulo_vivo=32.0)

    def cor_osso(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "osso_base", "osso_luz", "osso_sombra",
            y_ao_max=0.14, y_luz_ref=0.34, forca_ao=0.55, forca_luz=0.45, variacao=0.05,
        )

    def cor_chifre(p, t=0.0, ang=0.0):
        rgb = misturar_rgb("chifre_base", "chifre_esc", t * 0.85)
        return quantizar_cor(rgb)

    # Caixa craniana (lados=6, faixas=3 -> 24 tri)
    adicionar_esfera(m, (0.0, 0.16, -0.10), (0.17, 0.14, 0.18), cor_osso, lados=6, faixas=3)

    # Focinho alongado afinando para +Z (3 anéis × 4 lados = 24 tri)
    adicionar_tubo(
        m,
        [(0.0, 0.14, -0.02), (0.0, 0.10, 0.18), (0.0, 0.07, 0.36)],
        [(0.13, 0.10), (0.095, 0.075), (0.062, 0.048)],
        cor_osso, lados=4, eixo=(0, 1, 0), fechar_polos=True,
    )

    # 2 órbitas escuras salientes nos lados do crânio (2 × 12 = 24 tri)
    for sinal in (-1.0, 1.0):
        adicionar_caixa(
            m, (sinal * 0.14, 0.18, 0.03), (0.07, 0.08, 0.09),
            lambda p: cor_fixa("osso_esc"), rot_euler=(0.0, sinal * 0.25, 0.0),
        )

    # 2 chifres curvados para os lados e para frente (2 × 3 pontos × 4 lados = 48 tri)
    for sinal in (-1.0, 1.0):
        pts_ch = [
            (sinal * 0.13, 0.22, -0.14),
            (sinal * 0.32, 0.28, -0.10),
            (sinal * 0.42, 0.36, 0.08),
        ]
        adicionar_tubo(m, pts_ch, [0.055, 0.036, 0.012], cor_chifre, lados=4, fechar_polos=True)

    # Total = 24 + 24 + 24 + 48 = 120 tri! (≤ 150)
    m.assentar_base()
    return m


# ==================== 28. PonteBasalto ====================


def ponte_basalto():
    """Ponte em arco de pedra basáltica sobre a lava (6.0 m em Z, largura útil 2.4 m em X)."""
    m = MalhaVulcao("PonteBasalto", suavizar=False, angulo_vivo=30.0)
    cor_b = _cor_basalto(y_ref=2.2, qtd_cinza=0.25, calor_base=0.45, fase=0.9)
    cor_piso = _cor_basalto(y_ref=2.2, qtd_cinza=0.42, calor_base=0.12, fase=1.6)

    # Perfil do arco ao longo de Z (-3.0 a +3.0): 9 estações (8 segmentos de lajes)
    n_seg = 8
    z_ini, z_fim = -3.0, 3.0
    meia_larg = 1.32

    def altura_topo(z):
        t = z / 3.0
        return 0.18 + 1.32 * max(0.0, 1.0 - t * t)

    def altura_arco(z):
        t = z / 2.45
        if abs(t) >= 1.0:
            return 0.0
        return 1.15 * (1.0 - t * t)

    # Corpo estrutural do arco em 8 blocos contíguos (8 × 12 = 96 tri)
    for i in range(n_seg):
        z0 = z_ini + (z_fim - z_ini) * (i / n_seg)
        z1 = z_ini + (z_fim - z_ini) * ((i + 1) / n_seg)
        yt0, yt1 = altura_topo(z0), altura_topo(z1)
        yb0, yb1 = altura_arco(z0), altura_arco(z1)
        # Garante espessura mínima do arco no cume (>= 0.34 m)
        yb0 = min(yb0, yt0 - 0.34)
        yb1 = min(yb1, yt1 - 0.34)
        face_a = (
            (-meia_larg, yb0, z0), (meia_larg, yb0, z0),
            (meia_larg, yt0, z0), (-meia_larg, yt0, z0),
        )
        face_b = (
            (-meia_larg, yb1, z1), (meia_larg, yb1, z1),
            (meia_larg, yt1, z1), (-meia_larg, yt1, z1),
        )
        adicionar_bloco_8(m, face_a, face_b, cor_b)

    # 4 pilares/contrafortes de apoio nas duas cabeceiras (4 × 20 = 80 tri)
    for sx in (-1.35, 1.35):
        for sz in (-2.55, 2.55):
            cont = poligono_regular_xz(sx, sz, 0.56, 6, offset_ang=0.25, irreq=0.12)
            adicionar_prisma_y(m, cont, 0.0, 1.15, cor_b, escala_topo=0.74)

    # Lajes de piso ligeiramente salientes e irregulares (9 × 12 = 108 tri)
    for i in range(9):
        t = (i + 0.5) / 9.0
        z = -2.85 + t * 5.70
        y = altura_topo(z) + 0.05
        # Inclinação tangente do arco
        dz = 0.05
        ang_x = -math.atan2(altura_topo(z + dz) - altura_topo(z - dz), 2.0 * dz)
        larg_l = 2.48 + 0.14 * math.sin(i * 2.1)
        adicionar_caixa(m, (0.0, y, z), (larg_l, 0.16, 0.62), cor_piso, rot_euler=(ang_x, 0.0, 0.0))

    # Blocos laterais quebrados servindo de parapeito natural (12 × 12 = 144 tri)
    pos_parapeito = (-2.1, -1.25, -0.42, 0.42, 1.25, 2.1)
    for idx, zp in enumerate(pos_parapeito):
        for s_idx, sx in enumerate((-1.26, 1.26)):
            # Deixa algumas lacunas/variações de altura para parecer ponte antiga sobre lava
            h_bl = 0.44 + 0.18 * math.sin(idx * 1.9 + s_idx * 2.4)
            yp = altura_topo(zp) + h_bl * 0.5
            adicionar_caixa(
                m, (sx, yp, zp), (0.28, h_bl, 0.68), cor_b,
                rot_euler=(0.06 * math.sin(idx), 0.08 * math.cos(idx + s_idx), 0.0),
            )

    m.assentar_base()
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
    assert len(dados.uv_layers) >= 1, obj.name + ": sem UVMap"

    if obj.name in OBJETOS_SO_EMISSIVOS:
        esperados_mats = [NOME_EMISSIVO]
    elif obj.name in OBJETOS_MISTOS:
        esperados_mats = [NOME_MATERIAL, NOME_EMISSIVO]
    else:
        esperados_mats = [NOME_MATERIAL]

    nomes_mats = [mat.name for mat in dados.materials]
    assert nomes_mats == esperados_mats, f"{obj.name}: materiais {nomes_mats} != {esperados_mats}"

    # Verifica base em y = 0 no Unity (Z no Blender).
    if obj.name in OBJETOS_BASE_ZERO:
        min_y_unity = min(v.co.z for v in dados.vertices)
        assert abs(min_y_unity) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y_unity:.4f})"

    dimensoes_unity = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    if obj.name == "Cratera":
        assert 25.0 <= dimensoes_unity[1] <= 35.0, f"Cratera fora de 25-35 m ({dimensoes_unity[1]:.2f} m)"
    if obj.name == "FarolResgate":
        assert 3.0 <= dimensoes_unity[1] <= 4.0, f"FarolResgate fora de 3-4 m ({dimensoes_unity[1]:.2f} m)"
        assert dimensoes_unity[0] <= 1.52 and dimensoes_unity[2] <= 1.52, (
            f"FarolResgate excede célula de 1.5 m ({dimensoes_unity[0]:.2f} × {dimensoes_unity[2]:.2f} m)"
        )

    info_mat = "+".join(nomes_mats)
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


def _clonar(obj, nome_copia, pos_bl=(0.0, 0.0, 0.0), rot_bl=(0.0, 0.0, 0.0), esc=1.0, parent=None):
    copia = obj.copy()
    copia.name = nome_copia
    if parent is not None:
        copia.parent = parent
    copia.location = pos_bl
    copia.rotation_euler = rot_bl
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
    # Fundo cinza-ardósia quente vulcânico para destacar basalto, cinzas, lava e pedra clara.
    cena.world.color = (0.24, 0.22, 0.25)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_Vulcao")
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

    def limpar(copias):
        for c in reversed(copias):
            bpy.data.objects.remove(c, do_unlink=True)

    # 1) vulcao_cratera.png — Cratera com LavaCratera encaixada + Rios de Lava + PonteBasalto
    esconder_todos()
    c_vulc = _clonar(por_nome["Cratera"], "V_Cratera", (0.0, 0.0, 0.0), (0.0, 0.0, math.radians(-18.0)))
    c_lava = _clonar(por_nome["LavaCratera"], "V_LavaC", para_blender(ENCAIXE_LAVA_CRATERA), parent=c_vulc)
    copias = [
        c_vulc, c_lava,
        _clonar(por_nome["RioLava_A"], "V_RioA", (-12.5, -42.0, 0.0), (0.0, 0.0, math.radians(15.0))),
        _clonar(por_nome["PonteBasalto"], "V_Ponte", (-12.5, -42.0, 0.0), (0.0, 0.0, math.radians(105.0))),
        _clonar(por_nome["RioLava_B"], "V_RioB", (16.0, -40.0, 0.0), (0.0, 0.0, math.radians(-20.0))),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1150
    camera.location = (18.0, -98.0, 56.0)
    apontar(camera, (0.0, -8.0, 11.0))
    dados_cam.ortho_scale = 88.0
    cena.render.filepath = str(PREVIAS / "vulcao_cratera.png")
    print("Renderizando vulcao_cratera.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 2) vulcao_rochas_minerios.png — Rochas Vulcânicas, Obsidiana, Titânio, Arbusto, Caveira e Ponte
    esconder_todos()
    copias = [
        _clonar(por_nome["RochaVulcanica_A"], "R_RA", (-6.2, 2.2, 0.0), (0.0, 0.0, 0.25)),
        _clonar(por_nome["RochaVulcanica_B"], "R_RB", (-2.2, 2.4, 0.0), (0.0, 0.0, -0.20)),
        _clonar(por_nome["RochaVulcanica_C"], "R_RC", (1.8, 2.2, 0.0), (0.0, 0.0, 0.35)),
        _clonar(por_nome["PonteBasalto"], "R_Ponte", (6.4, 1.4, 0.0), (0.0, 0.0, math.radians(-62.0))),
        _clonar(por_nome["Obsidiana_A"], "R_ObsA", (-5.8, -2.4, 0.0), (0.0, 0.0, 0.20)),
        _clonar(por_nome["Obsidiana_B"], "R_ObsB", (-3.6, -2.4, 0.0), (0.0, 0.0, -0.25)),
        _clonar(por_nome["MinerioTitanio"], "R_Tit", (-1.4, -2.4, 0.0), (0.0, 0.0, 0.30), 1.35),
        _clonar(por_nome["ArbustoQueimado"], "R_Arb", (0.9, -2.4, 0.0), (0.0, 0.0, 0.15), 1.35),
        _clonar(por_nome["CaveiraAnimal"], "R_Cav", (2.8, -2.5, 0.0), (0.0, 0.0, math.radians(-28.0)), 2.2),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.4, -22.0, 8.8)
    apontar(camera, (0.4, 0.0, 1.2))
    dados_cam.ortho_scale = 18.0
    cena.render.filepath = str(PREVIAS / "vulcao_rochas_minerios.png")
    print("Renderizando vulcao_rochas_minerios.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 3) vulcao_vapor.png — Circuito modular montado + Válvula/Rosca e SaidaVapor em destaque
    esconder_todos()
    # Circuito conectado em X: CanoReto (-2.40) -> Valvula (-0.80) -> CanoCurva (+0.60) -> SaidaVapor
    c_reto = _clonar(por_nome["CanoVapor_Reto"], "VP_Reto", (-2.40, 0.6, 0.0))
    c_valv = _clonar(por_nome["Valvula"], "VP_Valv", (-0.80, 0.6, 0.0))
    c_rosc = _clonar(por_nome["Valvula_Rosca"], "VP_Rosc", para_blender(ENCAIXE_VALVULA_ROSCA), parent=c_valv)
    c_curv = _clonar(por_nome["CanoVapor_Curva"], "VP_Curv", (0.60, 0.6, 0.0))
    # SaidaVapor acoplada na ponta +Z da curva (em Blender: y = -0.80; mais -0.32 -> y = -1.12)
    c_said = _clonar(por_nome["SaidaVapor"], "VP_Said", (0.60, -0.52, 0.0))
    # Válvula extra à direita em ângulo 3/4 com a rosca girada 45° e outra rosca solta ao lado
    c_v2 = _clonar(por_nome["Valvula"], "VP_Valv2", (2.55, 0.2, 0.0), (0.0, 0.0, math.radians(-28.0)))
    c_r2 = _clonar(
        por_nome["Valvula_Rosca"], "VP_Rosc2",
        para_blender(ENCAIXE_VALVULA_ROSCA), (0.0, math.radians(-45.0), 0.0), parent=c_v2,
    )
    c_r_solta = _clonar(por_nome["Valvula_Rosca"], "VP_RoscSolta", (3.65, -0.5, 0.55), (0.0, 0.0, math.radians(-35.0)), 1.35)
    copias = [c_reto, c_valv, c_rosc, c_curv, c_said, c_v2, c_r2, c_r_solta]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1050
    camera.location = (0.4, -13.5, 4.8)
    apontar(camera, (0.4, 0.0, 0.65))
    dados_cam.ortho_scale = 8.8
    cena.render.filepath = str(PREVIAS / "vulcao_vapor.png")
    print("Renderizando vulcao_vapor.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 4) vulcao_selos_porta.png — 3 Selos (Savana, Caverna, Pirata) + PortaSelos fechada e aberta + NucleoFarol
    esconder_todos()
    # Porta fechada à esquerda
    pf_m = _clonar(por_nome["PortaSelos_Moldura"], "PF_M", (-3.1, 2.2, 0.0), (0.0, 0.0, math.radians(10.0)))
    pf_e = _clonar(por_nome["PortaSelos_FolhaEsq"], "PF_E", para_blender(ENCAIXE_PORTA_FOLHA_ESQ), parent=pf_m)
    pf_d = _clonar(por_nome["PortaSelos_FolhaDir"], "PF_D", para_blender(ENCAIXE_PORTA_FOLHA_DIR), parent=pf_m)
    # Porta aberta à direita (folhas giradas +85° e -85° em Y Unity = Z Blender)
    pa_m = _clonar(por_nome["PortaSelos_Moldura"], "PA_M", (3.1, 2.2, 0.0), (0.0, 0.0, math.radians(-10.0)))
    pa_e = _clonar(
        por_nome["PortaSelos_FolhaEsq"], "PA_E",
        para_blender(ENCAIXE_PORTA_FOLHA_ESQ), (0.0, 0.0, math.radians(85.0)), parent=pa_m,
    )
    pa_d = _clonar(
        por_nome["PortaSelos_FolhaDir"], "PA_D",
        para_blender(ENCAIXE_PORTA_FOLHA_DIR), (0.0, 0.0, math.radians(-85.0)), parent=pa_m,
    )
    copias = [
        pf_m, pf_e, pf_d, pa_m, pa_e, pa_d,
        _clonar(por_nome["Selo_A"], "S_A", (-3.2, -2.6, 0.0), (0.0, 0.0, math.radians(12.0))),
        _clonar(por_nome["Selo_B"], "S_B", (-0.8, -2.6, 0.0), (0.0, 0.0, 0.0)),
        _clonar(por_nome["Selo_C"], "S_C", (1.6, -2.6, 0.0), (0.0, 0.0, math.radians(-12.0))),
        _clonar(por_nome["NucleoFarol"], "S_Nuc", (3.8, -2.6, 0.0), (0.0, 0.0, math.radians(-18.0)), 2.0),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.0, -21.0, 7.6)
    apontar(camera, (0.0, 0.0, 2.0))
    dados_cam.ortho_scale = 14.5
    cena.render.filepath = str(PREVIAS / "vulcao_selos_porta.png")
    print("Renderizando vulcao_selos_porta.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 5) vulcao_final.png — FarolResgate (com FarolLampada montada) + FarolLampada solta + NucleoFarol + BoteResgate
    esconder_todos()
    cena.world.color = (0.28, 0.44, 0.58)  # azul-marinho crepuscular para destacar branco/vermelho/laranja
    farol = _clonar(por_nome["FarolResgate"], "F_Torre", (-2.6, 0.4, 0.0), (0.0, 0.0, math.radians(-22.0)))
    lamp = _clonar(
        por_nome["FarolLampada"], "F_Lamp",
        para_blender(ENCAIXE_FAROL_LAMPADA), (0.0, 0.0, math.radians(25.0)), parent=farol,
    )
    copias = [
        farol, lamp,
        _clonar(por_nome["FarolLampada"], "F_LampDest", (-0.85, -1.0, 0.55), (0.0, 0.0, math.radians(-30.0)), 1.9),
        _clonar(por_nome["NucleoFarol"], "F_NucDest", (0.25, -1.0, 0.0), (0.0, 0.0, math.radians(18.0)), 1.8),
        _clonar(por_nome["BoteResgate"], "F_Bote", (2.55, 0.2, 0.0), (0.0, 0.0, math.radians(-58.0))),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.1, -15.5, 5.4)
    apontar(camera, (0.1, 0.0, 1.7))
    dados_cam.ortho_scale = 10.6
    cena.render.filepath = str(PREVIAS / "vulcao_final.png")
    print("Renderizando vulcao_final.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)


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
        if "Emission Color" in bsdf.inputs:
            mat.node_tree.links.new(atrib.outputs["Color"], bsdf.inputs["Emission Color"])
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = 1.8
        bsdf.inputs["Roughness"].default_value = 0.32
    else:
        bsdf.inputs["Roughness"].default_value = 0.88
        bsdf.inputs["Specular IOR Level"].default_value = 0.16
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
        cratera,
        lava_cratera,
        rio_lava_a,
        rio_lava_b,
        rocha_vulcanica_a,
        rocha_vulcanica_b,
        rocha_vulcanica_c,
        obsidiana_a,
        obsidiana_b,
        minerio_titanio,
        valvula,
        valvula_rosca,
        cano_vapor_reto,
        cano_vapor_curva,
        saida_vapor,
        selo_a,
        selo_b,
        selo_c,
        porta_selos_moldura,
        porta_selos_folha_esq,
        porta_selos_folha_dir,
        nucleo_farol,
        farol_resgate,
        farol_lampada,
        bote_resgate,
        arbusto_queimado,
        caveira_animal,
        ponte_basalto,
    )
    objetos = [fn().objeto(material_base, material_emissivo) for fn in construtores]
    bpy.context.view_layer.update()

    contagens = {}
    for obj in objetos:
        contagens[obj.name] = validar(obj)

    # Validação dos limites compostos pedidos
    tri_valvula = contagens["Valvula"] + contagens["Valvula_Rosca"]
    assert tri_valvula <= 400, f"Valvula + Valvula_Rosca ultrapassou 400 tri ({tri_valvula})"
    print(f"VALIDADO Valvula completa (Valvula + Rosca): {tri_valvula} tri (<= 400)", flush=True)

    tri_porta = (
        contagens["PortaSelos_Moldura"]
        + contagens["PortaSelos_FolhaEsq"]
        + contagens["PortaSelos_FolhaDir"]
    )
    assert tri_porta <= 1200, f"PortaSelos completa ultrapassou 1200 tri ({tri_porta})"
    print(f"VALIDADO PortaSelos completa (Moldura + 2 Folhas): {tri_porta} tri (<= 1200)", flush=True)

    tri_farol = contagens["FarolResgate"] + contagens["FarolLampada"]
    assert tri_farol <= 1500, f"FarolResgate + FarolLampada ultrapassou 1500 tri ({tri_farol})"
    print(f"VALIDADO Farol de Resgate completo (Torre + Lâmpada): {tri_farol} tri (<= 1500)", flush=True)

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
