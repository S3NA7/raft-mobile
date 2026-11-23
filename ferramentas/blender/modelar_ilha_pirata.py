"""Fase E10 (Ilha Pirata): 34 modelos autorais low-poly, sem texturas, Blender 4.5 LTS.

Executar na raiz C:\\RAFT-MOBILE:
  .\\ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python-exit-code 1 --python ferramentas\\blender\\modelar_ilha_pirata.py

Convenções:
- Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
- 1 unidade = 1 metro; material único "CorDeVertice" com atributo "Cor" (LINEAR).
- Pivôs:
  * Objetos de chão / encalhados / submersos: base em y = 0.
  * RuinaMuro_A, RuinaMuro_B, RuinaArco: largura exata de 4.0 m em X [-2.0, +2.0],
    espessura ~0.90 m em Z, encaixáveis lado a lado a cada 4.0 m.
  * Cofre_Corpo: base em y = 0; frente em +Z.
  * Cofre_Porta: pivô na dobradiça esquerda (0, 0, 0); montar em (-0.40, 0.52, 0.365)
    do Cofre_Corpo; girar em Y local (0° fechada -> -105° aberta para fora).
  * Cofre_Disco_1 / _2 / _3: pivô no centro do disco (0, 0, 0); girar em Z local.
    Montar como filhos da Cofre_Porta em:
      - Cofre_Disco_1 (superior): (0.31,  0.23, 0.048)
      - Cofre_Disco_2 (meio):     (0.31,  0.00, 0.048)
      - Cofre_Disco_3 (inferior): (0.31, -0.23, 0.048)
  * Alavanca_Base: base em y = 0.
  * Alavanca_Haste: pivô no eixo de rotação (0, 0, 0); montar em (0.0, 0.24, 0.0)
    da Alavanca_Base; girar em X local (-35° desligada <-> +35° ligada).
  * MesaMapa: base em y = 0; tampo interno da moldura em y = 0.855.
  * PedacoMapa_A / _B / _C: pivô na base central (y = 0); montar na MesaMapa em:
      - PedacoMapa_A (esquerda): (-0.32, 0.855, 0.0)
      - PedacoMapa_B (centro):   ( 0.00, 0.855, 0.0)
      - PedacoMapa_C (direita):  ( 0.32, 0.855, 0.0)
  * BauSubmerso_Base: base em y = 0.
  * BauSubmerso_Tampa: pivô na dobradiça traseira (0, 0, 0); montar em (0.0, 0.42, -0.28)
    do BauSubmerso_Base; girar em X local (0° fechada -> -75° aberta).
- Só grava os 34 FBX em Jogo/Assets/_Projeto/Modelos/IlhaPirata e prévias em Arte/Fontes/Previas.
"""

from collections import Counter
import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Euler, Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/IlhaPirata"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
SEMENTE = 261011
NOME_MATERIAL = "CorDeVertice"

# Constantes de encaixe (coordenadas locais Unity em metros)
ENCAIXE_COFRE_PORTA = (-0.40, 0.52, 0.365)
ENCAIXE_COFRE_DISCO_1 = (0.31, 0.23, 0.048)
ENCAIXE_COFRE_DISCO_2 = (0.31, 0.00, 0.048)
ENCAIXE_COFRE_DISCO_3 = (0.31, -0.23, 0.048)

ENCAIXE_ALAVANCA_HASTE = (0.00, 0.24, 0.00)

Y_TAMPO_MAPA = 0.855
ENCAIXE_MAPA_A = (-0.32, Y_TAMPO_MAPA, 0.00)
ENCAIXE_MAPA_B = (0.00, Y_TAMPO_MAPA, 0.00)
ENCAIXE_MAPA_C = (0.32, Y_TAMPO_MAPA, 0.00)

ENCAIXE_BAU_SUB_TAMPA = (0.00, 0.42, -0.28)

PALETA = {
    # Areia clara quente, osso e concha
    "areia_luz": "EDE0C2",
    "areia_base": "DCC89E",
    "areia_sombra": "B39B70",
    "osso_luz": "EAE0CB",
    "osso_base": "D3C5AB",
    "osso_sombra": "9E8E74",
    "osso_esc": "3A3027",
    "concha_luz": "F0DFC8",
    "concha_base": "D9BFA6",
    "concha_rosa": "CFA392",
    "concha_sombra": "9A7F6E",
    # Pedra creme / cinza-quente de forte costeiro + musgo
    "pedra_luz": "DDD3BE",
    "pedra_base": "C2B69E",
    "pedra_media": "A59982",
    "pedra_sombra": "776D5B",
    "pedra_fenda": "4E473B",
    "musgo_luz": "7E8C4D",
    "musgo_base": "5C6B38",
    "musgo_sombra": "3C4825",
    # Madeira escura úmida (naufrágio, destroços, mesa, baú, barril, carreta)
    "mad_umida_luz": "5C4333",
    "mad_umida_base": "412E22",
    "mad_umida_esc": "261A13",
    "mad_encharcada": "1B1410",
    "conves_velho_luz": "7B5E45",
    "conves_velho_base": "5D4532",
    "conves_velho_esc": "3A2A1E",
    "mad_mesa_luz": "8C6340",
    "mad_mesa_base": "6B492D",
    "mad_mesa_esc": "432C1A",
    "lasca_velha": "8F7152",
    "vermelho_gasto_luz": "9A433B",
    "vermelho_gasto": "762F29",
    "vermelho_gasto_esc": "4B1C18",
    # Ferro enferrujado e latão oxidado
    "ferro_luz": "686F75",
    "ferro_base": "464C52",
    "ferro_esc": "25292E",
    "ferrugem_luz": "A85B35",
    "ferrugem_base": "824024",
    "ferrugem_esc": "522615",
    "latao_velho_luz": "C9A354",
    "latao_velho": "9E7B37",
    "latao_velho_esc": "634B20",
    "cobre_oxidado": "5C8678",
    # Pergaminho e tinta do mapa
    "mapa_luz": "E7D5AE",
    "mapa_base": "D4BD8E",
    "mapa_borda": "A68B5C",
    "mapa_tinta": "543B26",
    "mapa_x": "9C3328",
    "mapa_mar": "7C9694",
    # Cracas calcárias
    "craca_luz": "DED8C8",
    "craca_base": "BDB5A2",
    "craca_esc": "7E786A",
    # Corais (coral, lilás, amarelo quente — sem néon) e algas verde-oliva
    "coral_salmao_luz": "E3846B",
    "coral_salmao": "CA634E",
    "coral_salmao_esc": "8C3C30",
    "coral_lilas_luz": "B996BA",
    "coral_lilas": "946F99",
    "coral_lilas_esc": "624569",
    "coral_amarelo_luz": "E6BE63",
    "coral_amarelo": "C89A3F",
    "coral_amarelo_esc": "876224",
    "alga_luz": "7E8E4A",
    "alga_base": "5C6D36",
    "alga_esc": "394622",
    # Palmeira torta, corda e bandeira pirata
    "tronco_palm_luz": "9C7C59",
    "tronco_palm": "7A5E42",
    "tronco_palm_esc": "4F3B28",
    "folha_palm_luz": "86994D",
    "folha_palm": "617636",
    "folha_palm_esc": "3E4F22",
    "coco_base": "6B472B",
    "coco_esc": "422A18",
    "corda_luz": "D2BA8E",
    "corda_base": "AD9468",
    "corda_esc": "746142",
    "pano_pirata_luz": "3A3D44",
    "pano_pirata": "25282E",
    "pano_pirata_esc": "15171B",
}

# Limites (mínimo, máximo) de triângulos por modelo.
LIMITES = {
    "NavioNaufragado_Proa": (600, 2000),
    "NavioNaufragado_Popa": (600, 2000),
    "RuinaMuro_A": (120, 600),
    "RuinaMuro_B": (120, 600),
    "RuinaArco": (160, 600),
    "TorreForte": (450, 1500),
    "CanhaoVelho": (180, 500),
    "Cofre_Corpo": (120, 380),
    "Cofre_Porta": (80, 220),
    "Cofre_Disco_1": (36, 110),
    "Cofre_Disco_2": (36, 110),
    "Cofre_Disco_3": (36, 110),
    "Alavanca_Base": (50, 150),
    "Alavanca_Haste": (40, 120),
    "PedacoMapa_A": (20, 60),
    "PedacoMapa_B": (20, 60),
    "PedacoMapa_C": (20, 60),
    "MesaMapa": (160, 500),
    "DestrocoSubmerso_A": (160, 600),
    "DestrocoSubmerso_B": (160, 600),
    "BauSubmerso_Base": (90, 250),
    "BauSubmerso_Tampa": (60, 190),
    "Ancora": (100, 300),
    "Coral_A": (90, 300),
    "Coral_B": (90, 300),
    "Coral_C": (90, 300),
    "Alga_A": (48, 150),
    "Alga_B": (48, 150),
    "Concha": (24, 80),
    "PalmeiraTorta": (220, 600),
    "Caveira": (48, 120),
    "BandeiraRasgada": (100, 300),
    "BarrilQuebrado": (70, 200),
    "CordaEnrolada": (60, 150),
}

OBJETOS_BASE_ZERO = {
    "NavioNaufragado_Proa",
    "NavioNaufragado_Popa",
    "RuinaMuro_A",
    "RuinaMuro_B",
    "RuinaArco",
    "TorreForte",
    "CanhaoVelho",
    "Cofre_Corpo",
    "Alavanca_Base",
    "PedacoMapa_A",
    "PedacoMapa_B",
    "PedacoMapa_C",
    "MesaMapa",
    "DestrocoSubmerso_A",
    "DestrocoSubmerso_B",
    "BauSubmerso_Base",
    "Ancora",
    "Coral_A",
    "Coral_B",
    "Coral_C",
    "Alga_A",
    "Alga_B",
    "Concha",
    "PalmeiraTorta",
    "Caveira",
    "BandeiraRasgada",
    "BarrilQuebrado",
    "CordaEnrolada",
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
    """Retorna fator suave em [0, 1] para manchas de musgo, limo ou ferrugem."""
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


class MalhaIlhaPirata:
    """Acumula sub-peças fechadas (manifold) com cor por vértice/canto em espaço linear."""

    def __init__(self, nome, suavizar=True, angulo_vivo=38.0):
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

    def transformar(self, rot_euler=(0.0, 0.0, 0.0), desloc=(0.0, 0.0, 0.0)):
        """Aplica rotação rígida e translação em coordenadas Unity (preserva manifold)."""
        rot = Euler(rot_euler, "XYZ").to_matrix()
        d = Vector(desloc)
        self.vertices = [tuple(rot @ Vector(p) + d) for p in self.vertices]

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


def adicionar_prisma_y(m, contorno_xz, y0, y1, cor_ou_fn, escala_topo=1.0, centro_topo=None):
    """Extruda um polígono convexo no plano XZ de y0 até y1."""
    k = len(contorno_xz)
    cx = sum(p[0] for p in contorno_xz) / k
    cz = sum(p[1] for p in contorno_xz) / k
    tx, tz = centro_topo if centro_topo is not None else (cx, cz)
    vertices = [(x, y0, z) for x, z in contorno_xz] + [
        (tx + (x - cx) * escala_topo, y1, tz + (z - cz) * escala_topo)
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
    """Extruda um polígono convexo 2D no plano ZY ao longo de X."""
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
    """Sólido de revolução fechado (manifold) sem transporte paralelo."""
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


def adicionar_anel_fechado(m, secao_ry, lados, cor_ou_fn, centro=(0.0, 0.0, 0.0),
                           rot_euler=(0.0, 0.0, 0.0), offset_ang=0.0):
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


def adicionar_craca(m, centro, raio, altura, rot_euler=(0.0, 0.0, 0.0), lados=5):
    """Pequeno cone calcário fechado (16 tri para lados=5) representando uma craca."""
    rot = Euler(rot_euler, "XYZ").to_matrix()
    orig = Vector(centro)
    base_pts = []
    topo_pts = []
    for j in range(lados):
        ang = math.tau * j / lados + 0.3
        r_b = raio * (0.90 + 0.16 * math.sin(j * 2.1))
        r_t = r_b * 0.44
        base_pts.append(tuple(rot @ Vector((r_b * math.cos(ang), 0.0, r_b * math.sin(ang))) + orig))
        topo_pts.append(tuple(rot @ Vector((r_t * math.cos(ang), altura, r_t * math.sin(ang))) + orig))
    vertices = base_pts + topo_pts
    faces = [tuple(reversed(range(lados)))]
    for j in range(lados):
        nxt = (j + 1) % lados
        faces.append((j, nxt, lados + nxt, lados + j))
    faces.append(tuple(lados + j for j in range(lados)))
    cores = [
        cor_fixa("craca_esc" if i < lados else "craca_luz", ruido_vertice(vertices[i], 0.05))
        for i in range(len(vertices))
    ]
    m.juntar_cores_vertice(vertices, faces, cores)


def poligono_regular_xz(cx, cz, raio, lados, offset_ang=0.0, irreq=0.0):
    pts = []
    for j in range(lados):
        ang = math.tau * j / lados + offset_ang
        r = raio * (1.0 + irreq * math.sin(j * 2.7 + offset_ang))
        pts.append((cx + r * math.cos(ang), cz + r * math.sin(ang)))
    return pts


# ==================== Helpers de cor compartilhados ====================


def _cor_pedra_forte(y_ref=3.2, fase_musgo=0.0, forca_musgo=0.42):
    def fn(p, t=0.0, ang=0.0):
        c_base = cor_gradiente(
            p, "pedra_base", "pedra_luz", "pedra_sombra",
            y_ao_max=0.95, y_luz_ref=y_ref,
            forca_ao=0.52, forca_luz=0.45, variacao=0.055,
        )[:3]
        # Musgo se concentra perto da base e em manchas orgânicas
        peso_y = max(0.0, 1.0 - p[1] / max(0.8, y_ref * 0.65)) * 0.65 + 0.35
        m_f = max(0.0, mancha_espacial(p, 1.15, fase_musgo) - 0.52) / 0.48
        t_musgo = min(0.75, m_f * peso_y * forca_musgo)
        if t_musgo > 0.02:
            cm = RGB["musgo_base"]
            c_base = tuple(a * (1.0 - t_musgo) + b * t_musgo for a, b in zip(c_base, cm))
        return quantizar_cor(c_base)
    return fn


def _cor_musgo(y_base=0.0, y_ref=1.2):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "musgo_base", "musgo_luz", "musgo_sombra",
            y_ao_max=0.35, y_luz_ref=y_ref,
            forca_ao=0.50, forca_luz=0.45, variacao=0.06, y_base=y_base,
        )
    return fn


def _cor_madeira_naufragio(p, t=0.0, ang=0.0):
    # Madeira escura úmida com limo sutil perto da quilha/base
    c = cor_gradiente(
        p, "mad_umida_base", "mad_umida_luz", "mad_encharcada",
        y_ao_max=1.20, y_luz_ref=3.60,
        forca_ao=0.62, forca_luz=0.42, variacao=0.05, y_base=0.0,
    )[:3]
    if p[1] < 1.35:
        limo = max(0.0, mancha_espacial(p, 1.4, 1.2) - 0.56) * (1.0 - p[1] / 1.35) * 0.55
        if limo > 0.02:
            cm = RGB["alga_esc"]
            c = tuple(a * (1.0 - limo) + b * limo for a, b in zip(c, cm))
    return quantizar_cor(c)


def _cor_conves_naufragio(p, t=0.0, ang=0.0):
    faixa = math.sin(p[0] * 10.5) * 0.055
    c = cor_gradiente(
        p, "conves_velho_base", "conves_velho_luz", "conves_velho_esc",
        y_ao_max=0.45, y_luz_ref=2.0,
        forca_ao=0.45, forca_luz=0.38, variacao=0.045, y_base=0.0,
    )[:3]
    return quantizar_cor(tuple(v * (1.0 + faixa) for v in c))


def _cor_ferro_enferrujado(y_base=0.0, y_ref=1.0, qtd_ferrugem=0.62, fase=0.4):
    def fn(p, t=0.0, ang=0.0):
        c_fer = cor_gradiente(
            p, "ferro_base", "ferro_luz", "ferro_esc",
            y_ao_max=max(0.15, y_ref * 0.25), y_luz_ref=max(0.30, y_ref),
            forca_ao=0.48, forca_luz=0.38, variacao=0.04, y_base=y_base,
        )[:3]
        f = max(0.0, mancha_espacial(p, 3.2, fase) - 0.35) / 0.65 * qtd_ferrugem
        c_rust = misturar_rgb("ferrugem_esc", "ferrugem_luz", 0.35 + 0.50 * max(0.0, min(1.0, (p[1] - y_base) / max(0.2, y_ref))))
        c = tuple(a * (1.0 - f) + b * f for a, b in zip(c_fer, c_rust))
        return quantizar_cor(c)
    return fn


def _cor_latao_velho(y_base=0.0, y_ref=0.8):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "latao_velho", "latao_velho_luz", "latao_velho_esc",
            y_ao_max=max(0.10, y_ref * 0.25), y_luz_ref=max(0.25, y_ref),
            forca_ao=0.42, forca_luz=0.46, variacao=0.04, y_base=y_base,
        )
    return fn


def _cor_madeira_mesa(y_base=0.0, y_ref=0.90):
    def fn(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "mad_mesa_base", "mad_mesa_luz", "mad_mesa_esc",
            y_ao_max=0.22, y_luz_ref=y_ref,
            forca_ao=0.52, forca_luz=0.42, variacao=0.045, y_base=y_base,
        )
    return fn


def _cor_vermelho_gasto(p, t=0.0, ang=0.0):
    return cor_gradiente(
        p, "vermelho_gasto", "vermelho_gasto_luz", "vermelho_gasto_esc",
        y_ao_max=0.6, y_luz_ref=3.0, forca_ao=0.42, forca_luz=0.35, variacao=0.05,
    )


def _cor_corda(p, t=0.0, ang=0.0):
    rgb = misturar_rgb("corda_esc", "corda_luz", 0.48 + 0.34 * math.sin(ang + p[1] * 5.0 + p[0] * 4.0))
    delta = ruido_vertice(p, 0.04)
    return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))


# ==================== 1-2. NavioNaufragado_Proa e Popa ====================


def _construir_costado_oco(m, estacoes, rombos_inf, rombos_sup, esp_casco=0.26):
    """Constrói piso interno + costados ocos com espessura real e costelas internas.

    Cada estação: (z, mb_piso, mb_meio, mb_topo, y_piso, y_meio, y_topo)
    """
    n = len(estacoes)

    # 1. Piso interno do porão (duas faixas largas por trecho para leitura de tábuas)
    for i in range(n - 1):
        z0, mbp0, _, _, yp0, _, _ = estacoes[i]
        z1, mbp1, _, _, yp1, _, _ = estacoes[i + 1]
        esp_p = 0.28
        for lado in (-1.0, 1.0):
            x0a, x0b = (0.0, lado * mbp0) if lado > 0 else (lado * mbp0, 0.0)
            x1a, x1b = (0.0, lado * mbp1) if lado > 0 else (lado * mbp1, 0.0)
            face_a = ((x0a, yp0 - esp_p, z0), (x0b, yp0 - esp_p, z0), (x0b, yp0, z0), (x0a, yp0, z0))
            face_b = ((x1a, yp1 - esp_p, z1), (x1b, yp1 - esp_p, z1), (x1b, yp1, z1), (x1a, yp1, z1))
            adicionar_bloco_8(m, face_a, face_b, _cor_conves_naufragio)

    # 2. Costado inferior e superior (com rombos reais nos trechos indicados)
    for lado in (-1.0, 1.0):
        for i in range(n - 1):
            z0, mbp0, mbm0, mbt0, yp0, ym0, yt0 = estacoes[i]
            z1, mbp1, mbm1, mbt1, yp1, ym1, yt1 = estacoes[i + 1]

            if (lado, i) not in rombos_inf:
                e0 = min(esp_casco, mbp0 * 0.45)
                e1 = min(esp_casco, mbp1 * 0.45)
                face_a = (
                    (lado * max(0.05, mbp0 - e0), yp0 - 0.14, z0),
                    (lado * mbp0, yp0 - 0.18, z0),
                    (lado * mbm0, ym0, z0),
                    (lado * max(0.05, mbm0 - e0), ym0, z0),
                )
                face_b = (
                    (lado * max(0.05, mbp1 - e1), yp1 - 0.14, z1),
                    (lado * mbp1, yp1 - 0.18, z1),
                    (lado * mbm1, ym1, z1),
                    (lado * max(0.05, mbm1 - e1), ym1, z1),
                )
                adicionar_bloco_8(m, face_a, face_b, _cor_madeira_naufragio)

            if (lado, i) not in rombos_sup:
                e0 = min(esp_casco * 0.88, mbm0 * 0.45)
                e1 = min(esp_casco * 0.88, mbm1 * 0.45)
                face_a = (
                    (lado * max(0.05, mbm0 - e0), ym0 - 0.04, z0),
                    (lado * mbm0, ym0 - 0.04, z0),
                    (lado * mbt0, yt0, z0),
                    (lado * max(0.05, mbt0 - e0), yt0, z0),
                )
                face_b = (
                    (lado * max(0.05, mbm1 - e1), ym1 - 0.04, z1),
                    (lado * mbm1, ym1 - 0.04, z1),
                    (lado * mbt1, yt1, z1),
                    (lado * max(0.05, mbt1 - e1), yt1, z1),
                )
                adicionar_bloco_8(m, face_a, face_b, _cor_madeira_naufragio)

    # 3. Costelas / cavernas internas nas estações intermediárias (visíveis de dentro e nos rombos!)
    for idx_c in (1, 2, 3, 4):
        zc, mbp, mbm, mbt, yp, ym, yt = estacoes[idx_c]
        dz = 0.095
        esp_c = 0.22
        for lado in (-1.0, 1.0):
            # Trecho inferior da costela
            p0_ext = lado * (mbp - 0.10)
            p0_int = lado * max(0.08, mbp - 0.10 - esp_c)
            p1_ext = lado * (mbm - 0.10)
            p1_int = lado * max(0.08, mbm - 0.10 - esp_c)
            p2_ext = lado * (mbt - 0.10)
            p2_int = lado * max(0.08, mbt - 0.10 - esp_c)

            fa_inf = ((p0_int, yp, zc - dz), (p0_ext, yp, zc - dz), (p1_ext, ym, zc - dz), (p1_int, ym, zc - dz))
            fb_inf = ((p0_int, yp, zc + dz), (p0_ext, yp, zc + dz), (p1_ext, ym, zc + dz), (p1_int, ym, zc + dz))
            adicionar_bloco_8(m, fa_inf, fb_inf, _cor_madeira_naufragio)

            fa_sup = ((p1_int, ym - 0.04, zc - dz), (p1_ext, ym - 0.04, zc - dz), (p2_ext, yt - 0.05, zc - dz), (p2_int, yt - 0.05, zc - dz))
            fb_sup = ((p1_int, ym - 0.04, zc + dz), (p1_ext, ym - 0.04, zc + dz), (p2_ext, yt - 0.05, zc + dz), (p2_int, yt - 0.05, zc + dz))
            adicionar_bloco_8(m, fa_sup, fb_sup, _cor_madeira_naufragio)


def navio_naufragado_proa():
    """Metade dianteira de galeão naufragado tombado (~9.8 m), oco e caminhável com rombos."""
    m = MalhaIlhaPirata("NavioNaufragado_Proa", suavizar=True, angulo_vivo=36.0)

    # Estações da seção partida (z=0.0) até o bico da proa (z=+9.2)
    # (z, mb_piso, mb_meio, mb_topo, y_piso, y_meio, y_topo)
    estacoes = (
        (0.00, 2.35, 3.05, 3.18, 0.35, 1.75, 3.15),  # 0: seção partida (aberta p/ entrar!)
        (1.65, 2.32, 3.02, 3.14, 0.35, 1.76, 3.18),  # 1
        (3.35, 2.18, 2.86, 2.98, 0.38, 1.82, 3.28),  # 2
        (5.05, 1.88, 2.52, 2.66, 0.46, 1.92, 3.44),  # 3
        (6.65, 1.38, 1.92, 2.08, 0.58, 2.08, 3.64),  # 4
        (8.05, 0.72, 1.12, 1.28, 0.76, 2.28, 3.88),  # 5
        (9.15, 0.18, 0.28, 0.34, 1.02, 2.55, 4.15),  # 6: bico da proa
    )

    # Rombos reais: grande abertura a estibordo (+1, i=1) e abertura alta a bombordo (-1, i=2)
    rombos_inf = {(1.0, 1)}
    rombos_sup = {(1.0, 1), (-1.0, 2)}
    _construir_costado_oco(m, estacoes, rombos_inf, rombos_sup, esp_casco=0.26)

    # Fechamento do bico da proa + roda de proa pesada
    adicionar_caixa(m, (0.0, 2.55, 9.22), (0.58, 3.25, 0.42), _cor_madeira_naufragio, (-0.16, 0.0, 0.0))
    # Quilha externa correndo por baixo do casco
    for i in range(len(estacoes) - 1):
        z0, _, _, _, yp0, _, _ = estacoes[i]
        z1, _, _, _, yp1, _, _ = estacoes[i + 1]
        zm = 0.5 * (z0 + z1)
        ym = 0.5 * (yp0 + yp1) - 0.42
        comp = math.hypot(z1 - z0, yp1 - yp0)
        ang_x = -math.atan2(yp1 - yp0, z1 - z0)
        adicionar_caixa(m, (0.0, ym, zm), (0.34, 0.36, comp + 0.06), _cor_madeira_naufragio, (ang_x, 0.0, 0.0))

    # Castelo de proa parcial (convés superior só na ponta z=6.4..9.0, deixando o porão aberto!)
    adicionar_bloco_8(
        m,
        ((-1.90, 2.95, 6.55), (1.90, 2.95, 6.55), (1.90, 3.16, 6.55), (-1.90, 3.16, 6.55)),
        ((-1.10, 3.15, 8.05), (1.10, 3.15, 8.05), (1.10, 3.36, 8.05), (-1.10, 3.36, 8.05)),
        _cor_conves_naufragio,
    )
    adicionar_bloco_8(
        m,
        ((-1.10, 3.15, 8.05), (1.10, 3.15, 8.05), (1.10, 3.36, 8.05), (-1.10, 3.36, 8.05)),
        ((-0.24, 3.38, 9.10), (0.24, 3.38, 9.10), (0.24, 3.58, 9.10), (-0.24, 3.58, 9.10)),
        _cor_conves_naufragio,
    )

    # Vigas quebradas do convés principal atravessando o alto (criam teto parcialmente aberto!)
    for vz, vlarg, vrot in ((2.55, 5.50, 0.04), (4.85, 4.70, -0.05)):
        adicionar_caixa(m, (0.0, 2.75, vz), (vlarg, 0.22, 0.24), _cor_madeira_naufragio, (0.0, 0.0, vrot))
    # Meia viga quebrada caindo em diagonal dentro do porão
    adicionar_caixa(m, (-1.15, 2.38, 0.95), (2.40, 0.20, 0.24), _cor_madeira_naufragio, (0.08, 0.14, -0.34))

    # Faixas laterais de cintado + faixa vermelha desbotada nas áreas sem rombo
    for lado in (-1.0, 1.0):
        for i in (0, 3, 4):
            z0, _, mbm0, mbt0, _, ym0, yt0 = estacoes[i]
            z1, _, mbm1, mbt1, _, ym1, yt1 = estacoes[i + 1]
            zm = 0.5 * (z0 + z1)
            xm = lado * (0.5 * (mbm0 + mbm1) + 0.06)
            ym = 0.5 * (ym0 + ym1) + 0.58
            comp = math.hypot(z1 - z0, (mbm1 - mbm0))
            ang_y = math.atan2(lado * (mbm1 - mbm0), z1 - z0)
            adicionar_caixa(m, (xm, ym, zm), (0.14, 0.34, comp), _cor_vermelho_gasto, (0.0, ang_y, 0.0))

    # Toco do mastro dianteiro quebrado dentro da proa (z = 4.2) + 3 lascas no topo
    pts_mastro = [(0.0, 0.35, 4.15), (0.04, 1.85, 4.22), (0.10, 3.45, 4.30), (0.16, 4.65, 4.38)]
    adicionar_tubo(m, pts_mastro, [0.34, 0.31, 0.27, 0.20], _cor_madeira_naufragio, lados=8, fechar_polos=False)
    for pos, tam, rot in (
        ((0.06, 4.95, 4.30), (0.12, 0.68, 0.14), (0.15, 0.10, -0.22)),
        ((0.26, 4.86, 4.46), (0.11, 0.56, 0.13), (-0.18, 0.25, 0.28)),
        ((0.15, 4.80, 4.54), (0.10, 0.48, 0.12), (0.28, -0.15, 0.12)),
    ):
        adicionar_caixa(m, pos, tam, cor_fixa("lasca_velha"), rot)

    # Gurupés quebrado saindo do bico da proa (+Z) com amarração de ferro enferrujado
    pts_guru = [(0.0, 3.42, 8.35), (0.02, 3.92, 9.65), (0.06, 4.35, 10.75)]
    adicionar_tubo(m, pts_guru, [0.22, 0.17, 0.11], _cor_madeira_naufragio, lados=6, fechar_polos=False)
    adicionar_caixa(m, (0.02, 3.74, 9.20), (0.46, 0.42, 0.18), _cor_ferro_enferrujado(3.0, 4.5), (-0.34, 0.0, 0.0))
    adicionar_caixa(m, (0.08, 4.46, 11.02), (0.10, 0.12, 0.55), cor_fixa("lasca_velha"), (-0.32, 0.15, 0.10))

    # Lascas e tábuas partidas na seção aberta (z = 0.0) e ao redor dos rombos
    lascas_quebra = (
        ((-3.02, 2.75, -0.45), (0.18, 0.34, 0.95), (0.06, -0.14, 0.08)),
        ((-3.08, 1.95, -0.32), (0.18, 0.28, 0.72), (-0.08, 0.10, -0.12)),
        ((-2.62, 0.95, -0.42), (0.20, 0.32, 0.88), (0.10, -0.12, 0.14)),
        ((3.04, 2.82, -0.38), (0.18, 0.30, 0.82), (-0.05, 0.16, -0.10)),
        ((2.98, 1.55, -0.48), (0.20, 0.34, 1.02), (0.09, -0.10, 0.12)),
        ((2.50, 0.82, -0.28), (0.20, 0.26, 0.65), (-0.12, 0.14, -0.08)),
        # Piso quebrado projetando-se em z=0
        ((-1.25, 0.24, -0.42), (0.72, 0.18, 0.88), (0.05, 0.08, 0.04)),
        ((1.10, 0.24, -0.36), (0.68, 0.18, 0.76), (-0.04, -0.12, -0.03)),
        # Lascas nas bordas do rombo de estibordo (z=1.65..3.35)
        ((2.95, 2.65, 1.88), (0.18, 0.26, 0.64), (0.22, -0.18, 0.15)),
        ((2.88, 1.35, 3.12), (0.18, 0.28, 0.68), (-0.25, 0.14, -0.18)),
        ((2.82, 2.45, 3.18), (0.18, 0.26, 0.58), (0.16, 0.22, 0.12)),
        # Lascas no rombo de bombordo (z=3.35..5.05)
        ((-2.86, 2.60, 3.55), (0.18, 0.28, 0.62), (-0.18, 0.16, -0.14)),
        ((-2.62, 2.48, 4.86), (0.18, 0.28, 0.64), (0.20, -0.20, 0.12)),
    )
    for pos, tam, rot in lascas_quebra:
        adicionar_caixa(m, pos, tam, cor_fixa("lasca_velha", ruido_vertice(pos, 0.08)), rot)

    # Tombar levemente a proa (+14° lateral, -4° nariz alto) e assentar na areia
    m.transformar((math.radians(-4.0), 0.0, math.radians(14.0)))
    m.assentar_base()
    return m


def navio_naufragado_popa():
    """Metade traseira de galeão naufragado tombado (~9.4 m), cabine oca com janelas quebradas."""
    m = MalhaIlhaPirata("NavioNaufragado_Popa", suavizar=True, angulo_vivo=36.0)

    # Estações da popa (z=-9.0) até a seção partida (z=0.0)
    estacoes = (
        (-8.95, 1.65, 2.22, 2.46, 0.72, 2.25, 4.35),  # 0: espelho de popa alto
        (-7.50, 1.92, 2.58, 2.82, 0.56, 2.08, 4.10),  # 1: cabine de popa
        (-5.90, 2.15, 2.82, 3.04, 0.44, 1.92, 3.85),  # 2: entrada da cabine
        (-4.35, 2.28, 2.96, 3.14, 0.38, 1.82, 3.45),  # 3: transição castelo
        (-2.85, 2.34, 3.02, 3.16, 0.36, 1.78, 3.22),  # 4
        (-1.40, 2.36, 3.05, 3.18, 0.35, 1.76, 3.16),  # 5
        (0.00, 2.35, 3.05, 3.18, 0.35, 1.75, 3.15),   # 6: seção partida (aberta p/ entrar!)
    )

    # Rombos: grande rombo a bombordo (-1, i=4) e rombo alto a estibordo (+1, i=3)
    rombos_inf = {(-1.0, 4)}
    rombos_sup = {(-1.0, 4), (1.0, 3)}
    _construir_costado_oco(m, estacoes, rombos_inf, rombos_sup, esp_casco=0.26)

    # Quilha externa por baixo
    for i in range(len(estacoes) - 1):
        z0, _, _, _, yp0, _, _ = estacoes[i]
        z1, _, _, _, yp1, _, _ = estacoes[i + 1]
        zm = 0.5 * (z0 + z1)
        ym = 0.5 * (yp0 + yp1) - 0.42
        comp = math.hypot(z1 - z0, yp1 - yp0)
        ang_x = -math.atan2(yp1 - yp0, z1 - z0)
        adicionar_caixa(m, (0.0, ym, zm), (0.34, 0.36, comp + 0.06), _cor_madeira_naufragio, (ang_x, 0.0, 0.0))

    # Espelho de popa em z = -8.95 com 3 janelas quebradas REAIS (vão aberto!)
    # Parede inferior abaixo das janelas (y = 0.55..2.35)
    adicionar_bloco_8(
        m,
        ((-1.68, 0.55, -8.82), (1.68, 0.55, -8.82), (2.22, 2.35, -8.82), (-2.22, 2.35, -8.82)),
        ((-1.68, 0.55, -9.12), (1.68, 0.55, -9.12), (2.22, 2.35, -9.12), (-2.22, 2.35, -9.12)),
        _cor_madeira_naufragio,
    )
    # 4 pilaretes verticais entre as 3 janelas (y = 2.32..3.62)
    for px in (-2.05, -0.72, 0.72, 2.05):
        adicionar_caixa(m, (px, 2.98, -8.97), (0.34, 1.32, 0.30), _cor_madeira_naufragio)
    # Verga / frontão superior acima das janelas (y = 3.60..4.42)
    adicionar_caixa(m, (0.0, 4.02, -8.98), (4.88, 0.82, 0.32), _cor_madeira_naufragio)
    # Moldura dourada oxidada + faixa vermelha desbotada na popa
    adicionar_caixa(m, (0.0, 4.44, -9.04), (4.96, 0.18, 0.24), _cor_latao_velho(3.5, 4.6))
    adicionar_caixa(m, (0.0, 2.30, -9.14), (4.42, 0.22, 0.16), _cor_latao_velho(2.0, 3.0))
    adicionar_caixa(m, (0.0, 3.74, -9.15), (4.58, 0.24, 0.12), _cor_vermelho_gasto)
    # 2 ripas quebradas atravessando as janelas da popa
    adicionar_caixa(m, (-1.35, 2.90, -8.98), (0.10, 1.15, 0.08), cor_fixa("lasca_velha"), (0.0, 0.0, 0.42))
    adicionar_caixa(m, (1.38, 3.05, -8.98), (0.10, 0.95, 0.08), cor_fixa("lasca_velha"), (0.0, 0.0, -0.55))

    # Teto parcialmente desabado do castelo de popa (deixa luz entrar na cabine!)
    adicionar_caixa(m, (-1.15, 3.88, -7.45), (2.20, 0.22, 2.95), _cor_conves_naufragio, (0.05, 0.0, -0.06))
    adicionar_caixa(m, (1.35, 3.68, -7.85), (1.85, 0.22, 2.15), _cor_conves_naufragio, (-0.08, 0.06, -0.22))
    # Vigas expostas do castelo
    for vz, vlarg in ((-5.95, 5.70), (-4.55, 5.85)):
        adicionar_caixa(m, (0.0, 3.55, vz), (vlarg, 0.22, 0.24), _cor_madeira_naufragio)

    # Faixas vermelhas gastas nas laterais intactas da popa
    for lado in (-1.0, 1.0):
        for i in (0, 1, 2):
            z0, _, mbm0, _, _, ym0, _ = estacoes[i]
            z1, _, mbm1, _, _, ym1, _ = estacoes[i + 1]
            zm = 0.5 * (z0 + z1)
            xm = lado * (0.5 * (mbm0 + mbm1) + 0.06)
            ym = 0.5 * (ym0 + ym1) + 0.72
            comp = math.hypot(z1 - z0, mbm1 - mbm0)
            ang_y = math.atan2(lado * (mbm1 - mbm0), z1 - z0)
            adicionar_caixa(m, (xm, ym, zm), (0.14, 0.34, comp), _cor_vermelho_gasto, (0.0, ang_y, 0.0))

    # Leme gigante quebrado e torto atrás do espelho de popa
    pts_leme = [(0.05, 0.45, -9.28), (0.08, 1.65, -9.32), (0.16, 2.85, -9.36)]
    adicionar_tubo(m, pts_leme, [0.16, 0.16, 0.13], _cor_madeira_naufragio, lados=6, fechar_polos=False)
    adicionar_caixa(m, (0.10, 1.42, -9.86), (0.22, 1.48, 1.05), _cor_madeira_naufragio, (0.0, 0.22, -0.08))
    adicionar_caixa(m, (0.08, 1.05, -9.58), (0.26, 0.14, 0.78), _cor_ferro_enferrujado(0.5, 2.5), (0.0, 0.22, -0.08))
    adicionar_caixa(m, (0.12, 1.92, -9.55), (0.26, 0.14, 0.68), _cor_ferro_enferrujado(0.5, 2.5), (0.0, 0.22, -0.08))

    # Lanterna de popa quebrada e torta no topo do espelho
    adicionar_caixa(m, (0.0, 4.72, -9.32), (0.14, 0.52, 0.14), _cor_ferro_enferrujado(4.0, 5.2), (0.28, 0.0, -0.18))
    adicionar_caixa(m, (-0.06, 5.05, -9.42), (0.42, 0.48, 0.42), _cor_latao_velho(4.5, 5.3), (0.22, 0.20, -0.24))

    # Lascas e tábuas rasgadas na seção aberta (z = 0.0) e nos rombos
    lascas_quebra = (
        ((-3.06, 2.80, 0.42), (0.18, 0.34, 0.92), (-0.06, 0.14, -0.08)),
        ((-3.02, 1.75, 0.36), (0.18, 0.30, 0.78), (0.09, -0.12, 0.10)),
        ((-2.58, 0.88, 0.45), (0.20, 0.30, 0.86), (-0.10, 0.15, -0.12)),
        ((3.04, 2.75, 0.44), (0.18, 0.32, 0.94), (0.08, -0.14, 0.09)),
        ((2.98, 1.62, 0.34), (0.18, 0.28, 0.74), (-0.07, 0.12, -0.10)),
        ((2.52, 0.85, 0.38), (0.20, 0.28, 0.78), (0.12, -0.10, 0.08)),
        ((-1.15, 0.24, 0.44), (0.76, 0.18, 0.92), (-0.04, -0.09, 0.04)),
        ((1.22, 0.24, 0.38), (0.72, 0.18, 0.82), (0.05, 0.11, -0.04)),
        # Bordas do rombo de bombordo (z=-2.85..-1.40)
        ((-2.98, 2.68, -2.62), (0.18, 0.28, 0.64), (0.20, 0.18, -0.14)),
        ((-2.92, 1.32, -1.62), (0.18, 0.28, 0.68), (-0.22, -0.16, 0.18)),
        # Bordas do rombo de estibordo (z=-4.35..-2.85)
        ((2.96, 2.55, -4.12), (0.18, 0.28, 0.62), (-0.18, -0.15, 0.12)),
        ((2.98, 2.48, -3.08), (0.18, 0.28, 0.62), (0.18, 0.18, -0.14)),
    )
    for pos, tam, rot in lascas_quebra:
        adicionar_caixa(m, pos, tam, cor_fixa("lasca_velha", ruido_vertice(pos, 0.08)), rot)

    # Tombar para o lado oposto (-15° lateral, +4° inclinado) e assentar na areia
    m.transformar((math.radians(4.0), 0.0, math.radians(-15.0)))
    m.assentar_base()
    return m


# ==================== 3-5. Ruínas do Forte (encaixáveis a cada 4.0 m) ====================


def ruina_muro_a():
    """Muro reto de forte costeiro desgastado (4.0 m em X [-2, +2], encaixável, <=600 tri)."""
    m = MalhaIlhaPirata("RuinaMuro_A", suavizar=False)
    cor_p = _cor_pedra_forte(3.1, fase_musgo=0.3, forca_musgo=0.45)
    cor_m = _cor_musgo(0.0, 1.4)

    # 1. Rodapé chanfrado de pedra (3 blocos cobrindo exatamente x = [-2.0, +2.0])
    adicionar_bloco_8(
        m,
        ((-2.00, 0.00, -0.54), (2.00, 0.00, -0.54), (2.00, 0.00, 0.54), (-2.00, 0.00, 0.54)),
        ((-2.00, 0.52, -0.45), (2.00, 0.52, -0.45), (2.00, 0.52, 0.45), (-2.00, 0.52, 0.45)),
        cor_p,
    )

    # 2. Corpo principal de alvenaria (2 fiadas grandes cobrindo x = [-2.0, +2.0], y = 0.50..2.38)
    adicionar_caixa(m, (0.0, 1.15, 0.0), (4.00, 1.32, 0.88), cor_p)
    adicionar_caixa(m, (0.0, 2.08, 0.0), (4.00, 0.62, 0.86), cor_p)

    # 3. Cordão/cornija superior desgastada + 3 ameias (uma lascada na direita)
    adicionar_caixa(m, (-0.30, 2.44, 0.0), (3.35, 0.16, 0.96), cor_p)
    adicionar_caixa(m, (-1.42, 2.86, 0.04), (0.98, 0.72, 0.78), cor_p)
    adicionar_caixa(m, (0.02, 2.84, 0.02), (0.96, 0.68, 0.76), cor_p, (0.0, 0.0, 0.03))
    # Terceira ameia parcialmente quebrada
    adicionar_caixa(m, (1.42, 2.68, 0.02), (0.86, 0.42, 0.74), cor_p, (0.04, 0.0, -0.10))

    # 4. Pedras de cantaria salientes nas duas faces para quebrar retas (14 blocos = 168 tri)
    pedras = (
        ((-1.52, 1.72, 0.44), (0.76, 0.42, 0.14), (0.0, 0.0, 0.02)),
        ((-0.42, 1.24, 0.45), (0.88, 0.46, 0.14), (0.0, 0.0, -0.02)),
        ((0.78, 1.76, 0.44), (0.82, 0.42, 0.13), (0.0, 0.0, 0.03)),
        ((1.54, 0.92, 0.45), (0.72, 0.44, 0.14), (0.0, 0.0, -0.03)),
        ((-1.10, 0.88, 0.45), (0.82, 0.42, 0.13), (0.0, 0.0, 0.01)),
        ((0.18, 2.10, 0.43), (0.74, 0.36, 0.12), (0.0, 0.0, -0.02)),
        ((-1.38, 1.48, -0.44), (0.84, 0.44, 0.14), (0.0, 0.0, -0.02)),
        ((-0.15, 0.94, -0.45), (0.92, 0.46, 0.14), (0.0, 0.0, 0.02)),
        ((1.12, 1.62, -0.44), (0.86, 0.44, 0.13), (0.0, 0.0, 0.03)),
        ((1.52, 0.88, -0.45), (0.70, 0.40, 0.13), (0.0, 0.0, -0.02)),
        ((-0.45, 2.08, -0.43), (0.76, 0.36, 0.12), (0.0, 0.0, 0.02)),
        # Pequenas pedras caídas encostadas na base
        ((1.32, 0.16, 0.68), (0.42, 0.32, 0.34), (0.08, 0.35, -0.12)),
        ((-1.22, 0.14, -0.66), (0.38, 0.28, 0.32), (-0.06, -0.42, 0.10)),
        ((0.45, 0.12, 0.64), (0.34, 0.24, 0.28), (0.10, 0.20, 0.08)),
    )
    for pos, tam, rot in pedras:
        adicionar_caixa(m, pos, tam, cor_p, rot)

    # 5. Tufos de musgo nas frestas e topo quebrado (4 blocos = 48 tri)
    musgos = (
        ((-1.35, 0.56, 0.47), (0.68, 0.24, 0.16), (0.05, 0.0, 0.08)),
        ((0.85, 2.48, 0.38), (0.62, 0.18, 0.26), (-0.06, 0.10, -0.08)),
        ((-0.25, 2.49, -0.34), (0.58, 0.16, 0.24), (0.04, -0.12, 0.06)),
        ((1.42, 0.54, -0.47), (0.64, 0.22, 0.16), (-0.05, 0.0, -0.07)),
    )
    for pos, tam, rot in musgos:
        adicionar_caixa(m, pos, tam, cor_m, rot)

    m.assentar_base()
    return m


def ruina_muro_b():
    """Muro de forte com brecha desabada no centro (4.0 m em X [-2, +2], encaixável, <=600 tri)."""
    m = MalhaIlhaPirata("RuinaMuro_B", suavizar=False)
    cor_p = _cor_pedra_forte(2.9, fase_musgo=1.4, forca_musgo=0.50)
    cor_m = _cor_musgo(0.0, 1.6)

    # 1. Rodapé contínuo exatamente em x = [-2.0, +2.0] para encaixar sem fresta
    adicionar_bloco_8(
        m,
        ((-2.00, 0.00, -0.54), (2.00, 0.00, -0.54), (2.00, 0.00, 0.54), (-2.00, 0.00, 0.54)),
        ((-2.00, 0.52, -0.45), (2.00, 0.52, -0.45), (2.00, 0.52, 0.45), (-2.00, 0.52, 0.45)),
        cor_p,
    )

    # 2. Alvenaria quebrada em degraus de ruína (pontas altas de encaixe + brecha central baixa)
    # Ponta esquerda (x = -2.0..-1.05, altura 2.42) + ameia inclinada
    adicionar_caixa(m, (-1.52, 1.46, 0.0), (0.96, 1.92, 0.88), cor_p)
    adicionar_caixa(m, (-1.54, 2.66, 0.02), (0.86, 0.54, 0.78), cor_p, (0.0, 0.0, -0.06))
    # Degrau esquerdo descendo para a brecha (x = -1.08..-0.42, altura 1.72)
    adicionar_caixa(m, (-0.75, 1.10, 0.0), (0.70, 1.24, 0.86), cor_p)
    # Miolo baixo da brecha (x = -0.48..+0.46, altura 1.04)
    adicionar_caixa(m, (-0.01, 0.76, 0.0), (0.98, 0.56, 0.84), cor_p)
    # Degrau direito subindo (x = +0.42..+1.12, altura 1.88)
    adicionar_caixa(m, (0.77, 1.18, 0.0), (0.74, 1.40, 0.86), cor_p)
    # Ponta direita (x = +1.08..+2.00, altura 2.38)
    adicionar_caixa(m, (1.54, 1.44, 0.0), (0.92, 1.88, 0.88), cor_p)

    # 3. Pedras de cantaria salientes + bordas quebradas inclinadas (12 blocos = 144 tri)
    pedras = (
        ((-1.56, 1.12, 0.45), (0.72, 0.44, 0.14), (0.0, 0.0, 0.02)),
        ((-1.48, 1.94, -0.45), (0.74, 0.42, 0.14), (0.0, 0.0, -0.03)),
        ((-0.72, 1.62, 0.18), (0.58, 0.34, 0.56), (0.08, 0.12, -0.18)),
        ((-0.18, 1.08, -0.14), (0.52, 0.30, 0.52), (-0.12, -0.18, 0.14)),
        ((0.68, 1.84, -0.12), (0.56, 0.36, 0.58), (-0.08, -0.14, 0.22)),
        ((1.48, 2.42, 0.04), (0.78, 0.36, 0.76), (0.06, 0.08, 0.10)),
        ((1.52, 1.24, 0.45), (0.72, 0.44, 0.14), (0.0, 0.0, -0.02)),
        ((1.50, 1.72, -0.45), (0.74, 0.42, 0.14), (0.0, 0.0, 0.03)),
        ((-0.78, 0.96, -0.44), (0.66, 0.40, 0.14), (0.0, 0.0, -0.02)),
        ((0.78, 1.02, 0.44), (0.68, 0.40, 0.14), (0.0, 0.0, 0.02)),
        ((0.12, 0.62, 0.44), (0.64, 0.34, 0.14), (0.0, 0.0, -0.03)),
        ((-0.34, 0.58, -0.44), (0.60, 0.32, 0.14), (0.0, 0.0, 0.03)),
    )
    for pos, tam, rot in pedras:
        adicionar_caixa(m, pos, tam, cor_p, rot)

    # 4. Monte de escombros / pedras desabadas na base da brecha (6 blocos = 72 tri)
    escombros = (
        ((-0.18, 0.22, 0.72), (0.54, 0.42, 0.46), (0.14, 0.42, -0.16)),
        ((0.36, 0.18, 0.66), (0.48, 0.34, 0.42), (-0.12, -0.35, 0.18)),
        ((-0.58, 0.14, 0.64), (0.38, 0.28, 0.36), (0.10, 0.65, 0.12)),
        ((0.08, 0.20, -0.70), (0.56, 0.38, 0.44), (-0.16, 0.28, 0.14)),
        ((-0.44, 0.15, -0.66), (0.42, 0.30, 0.38), (0.08, -0.48, -0.14)),
        ((0.52, 0.13, -0.62), (0.36, 0.26, 0.34), (-0.10, 0.52, -0.10)),
    )
    for pos, tam, rot in escombros:
        adicionar_caixa(m, pos, tam, cor_p, rot)

    # 5. Musgo na brecha e nos escombros (5 blocos = 60 tri)
    for pos, tam, rot in (
        ((-0.08, 1.06, 0.22), (0.62, 0.18, 0.32), (0.06, 0.15, -0.08)),
        ((-0.78, 1.72, -0.18), (0.52, 0.16, 0.28), (-0.08, -0.10, 0.12)),
        ((0.76, 1.92, 0.16), (0.54, 0.16, 0.28), (0.05, 0.12, -0.10)),
        ((0.18, 0.38, 0.68), (0.44, 0.16, 0.28), (0.12, 0.30, 0.08)),
        ((-0.24, 0.36, -0.66), (0.42, 0.16, 0.26), (-0.10, -0.25, -0.08)),
    ):
        adicionar_caixa(m, pos, tam, cor_m, rot)

    m.assentar_base()
    return m


def ruina_arco():
    """Portal em arco de forte costeiro (4.0 m em X [-2, +2], vão 2.10 × 2.55 m, <=600 tri)."""
    m = MalhaIlhaPirata("RuinaArco", suavizar=False)
    cor_p = _cor_pedra_forte(3.6, fase_musgo=2.3, forca_musgo=0.42)
    cor_m = _cor_musgo(0.0, 2.0)

    # 1. Dois pilares laterais grossos (x = [-2.00, -1.05] e [+1.05, +2.00], vão livre 2.10 m!)
    for sx in (-1.0, 1.0):
        # Rodapé chanfrado do pilar
        x_ext = sx * 2.00
        x_int = sx * 1.02
        xa, xb = (min(x_ext, x_int), max(x_ext, x_int))
        adicionar_bloco_8(
            m,
            ((xa, 0.00, -0.56), (xb, 0.00, -0.56), (xb, 0.00, 0.56), (xa, 0.00, 0.56)),
            ((xa, 0.52, -0.46), (xb, 0.52, -0.46), (xb, 0.52, 0.46), (xa, 0.52, 0.46)),
            cor_p,
        )
        # Corpo do pilar até a imposta do arco (y = 1.60)
        cx = sx * 1.525
        adicionar_caixa(m, (cx, 1.06, 0.0), (0.95, 1.12, 0.90), cor_p)
        # Capitel / imposta saliente em y = 1.62 (sem passar da junção ±2.00 m)
        adicionar_caixa(m, (sx * 1.50, 1.64, 0.0), (0.98, 0.16, 1.00), cor_p)
        # Parede lateral acima da imposta (y = 1.72..3.15)
        adicionar_caixa(m, (sx * 1.58, 2.44, 0.0), (0.84, 1.46, 0.88), cor_p)

    # 2. Arco semicircular real em 7 aduelas trapezoidais (centro em (0, 1.62), raio interno 1.05 m -> topo 2.67 m!)
    n_aduelas = 7
    r_int = 1.05
    r_ext = 1.50
    yc_arco = 1.62
    for i in range(n_aduelas):
        a0 = math.pi * (1.0 - i / n_aduelas)
        a1 = math.pi * (1.0 - (i + 1) / n_aduelas)
        # Pedra-chave central (i=3) mais alta e saliente!
        eh_chave = (i == 3)
        re = r_ext + (0.14 if eh_chave else 0.0)
        hz = 0.50 if eh_chave else 0.46
        p0_in = (r_int * math.cos(a0), yc_arco + r_int * math.sin(a0))
        p0_ex = (re * math.cos(a0), yc_arco + re * math.sin(a0))
        p1_in = (r_int * math.cos(a1), yc_arco + r_int * math.sin(a1))
        p1_ex = (re * math.cos(a1), yc_arco + re * math.sin(a1))
        face_f = ((p0_in[0], p0_in[1], hz), (p0_ex[0], p0_ex[1], hz), (p1_ex[0], p1_ex[1], hz), (p1_in[0], p1_in[1], hz))
        face_t = ((p0_in[0], p0_in[1], -hz), (p0_ex[0], p0_ex[1], -hz), (p1_ex[0], p1_ex[1], -hz), (p1_in[0], p1_in[1], -hz))
        adicionar_bloco_8(m, face_f, face_t, cor_p)

    # 3. Tímpano / parapeito desgastado acima do arco (y = 2.95..3.52)
    adicionar_caixa(m, (-1.28, 3.16, 0.0), (1.38, 0.36, 0.86), cor_p)
    adicionar_caixa(m, (1.28, 3.12, 0.0), (1.38, 0.32, 0.86), cor_p)
    adicionar_caixa(m, (-0.36, 3.24, 0.0), (1.10, 0.28, 0.84), cor_p, (0.0, 0.0, 0.03))
    adicionar_caixa(m, (0.58, 3.18, 0.0), (0.86, 0.24, 0.82), cor_p, (0.0, 0.0, -0.05))
    # 2 ameias desgastadas nas pontas
    adicionar_caixa(m, (-1.56, 3.54, 0.02), (0.82, 0.44, 0.78), cor_p)
    adicionar_caixa(m, (1.58, 3.44, -0.02), (0.76, 0.36, 0.76), cor_p, (0.0, 0.0, -0.08))

    # 4. Pedras de cantaria salientes nos pilares (8 blocos = 96 tri) + musgo (4 blocos = 48 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 1.54, 0.96, 0.46), (0.76, 0.40, 0.14), cor_p)
        adicionar_caixa(m, (sx * 1.54, 1.28, -0.46), (0.74, 0.42, 0.14), cor_p)
        adicionar_caixa(m, (sx * 1.58, 2.38, 0.45), (0.68, 0.38, 0.13), cor_p)
        adicionar_caixa(m, (sx * 1.58, 2.52, -0.45), (0.68, 0.38, 0.13), cor_p)

    for pos, tam, rot in (
        ((-1.48, 3.38, 0.32), (0.58, 0.16, 0.28), (0.06, 0.10, 0.04)),
        ((0.42, 3.30, -0.26), (0.62, 0.16, 0.28), (-0.05, -0.14, -0.08)),
        ((-1.52, 0.56, 0.48), (0.62, 0.20, 0.16), (0.05, 0.0, 0.06)),
        ((1.50, 0.56, -0.48), (0.60, 0.20, 0.16), (-0.05, 0.0, -0.06)),
    ):
        adicionar_caixa(m, pos, tam, cor_m, rot)

    m.assentar_base()
    return m


# ==================== 6. TorreForte ====================


def torre_forte():
    """Torre redonda de forte costeiro em ruína (diâm 5.0 m, alt ~6.8 m, interior oco, <=1500 tri)."""
    m = MalhaIlhaPirata("TorreForte", suavizar=False)
    cor_p = _cor_pedra_forte(6.5, fase_musgo=3.1, forca_musgo=0.45)
    cor_m = _cor_musgo(0.0, 2.5)

    n_set = 12
    # Offset para que os setores 2 e 3 fiquem simétricos em torno de +Z (ang = pi/2)
    # Em XZ: x = r*cos(ang), z = r*sin(ang); +Z é ang = pi/2 = 90°.
    # Setor s cobre [a0, a1] com a0 = s * tau/12.
    # Setores 2 (60°..90°) e 3 (90°..120°) formam exatamente a abertura da porta em +Z!
    setores_porta = {2, 3}
    setores_seteiras = {0, 6, 9}  # 3 janelas/canhoneiras no nível 2

    def adicionar_setor_parede(s, y0, y1, r_in0, r_ex0, r_in1, r_ex1, cor_fn=cor_p):
        a0 = math.tau * s / n_set
        a1 = math.tau * (s + 1) / n_set
        c0, s0 = math.cos(a0), math.sin(a0)
        c1, s1 = math.cos(a1), math.sin(a1)
        face_a = (
            (r_in0 * c0, y0, r_in0 * s0),
            (r_ex0 * c0, y0, r_ex0 * s0),
            (r_ex0 * c1, y0, r_ex0 * s1),
            (r_in0 * c1, y0, r_in0 * s1),
        )
        face_b = (
            (r_in1 * c0, y1, r_in1 * s0),
            (r_ex1 * c0, y1, r_ex1 * s0),
            (r_ex1 * c1, y1, r_ex1 * s1),
            (r_in1 * c1, y1, r_in1 * s1),
        )
        adicionar_bloco_8(m, face_a, face_b, cor_fn)

    # 1. Piso interno circular de pedra (y = 0.00..0.16; 44 tri)
    cont_piso = poligono_regular_xz(0.0, 0.0, 2.15, n_set)
    adicionar_prisma_y(m, cont_piso, 0.00, 0.16, cor_p, escala_topo=0.98)

    # 2. Rodapé externo chanfrado em talude (y = 0.00..0.85, fora da porta: 10 setores = 120 tri)
    for s in range(n_set):
        if s not in setores_porta:
            adicionar_setor_parede(s, 0.00, 0.85, 1.92, 2.66, 1.92, 2.48)

    # 3. Nível 1 (y = 0.82..2.65, fora da porta: 10 setores = 120 tri)
    for s in range(n_set):
        if s not in setores_porta:
            adicionar_setor_parede(s, 0.82, 2.65, 1.90, 2.48, 1.88, 2.40)

    # Verga / arco sobre a porta em +Z (setores 2 e 3, y = 2.55..2.98: 2 blocos + pedra-chave = 36 tri)
    for s in setores_porta:
        adicionar_setor_parede(s, 2.55, 2.98, 1.88, 2.44, 1.88, 2.40)
    adicionar_caixa(m, (0.0, 2.74, 2.38), (0.48, 0.52, 0.28), cor_p)

    # 4. Nível 2 (y = 2.62..4.85) com 3 canhoneiras/seteiras reais!
    for s in range(n_set):
        y_ini = 2.95 if s in setores_porta else 2.62
        if s in setores_seteiras:
            # Peitoril abaixo + verga acima da seteira (vão aberto de y=3.30..4.32)
            adicionar_setor_parede(s, y_ini, 3.32, 1.88, 2.40, 1.86, 2.36)
            adicionar_setor_parede(s, 4.30, 4.85, 1.86, 2.32, 1.85, 2.28)
        else:
            adicionar_setor_parede(s, y_ini, 4.85, 1.88, 2.40, 1.85, 2.28)

    # 5. Cornija / friso saliente em volta da torre (y = 4.78..5.04, 10 setores — 2 quebrados na ruína = 120 tri)
    setores_sem_topo = {10, 11}
    for s in range(n_set):
        if s not in setores_sem_topo:
            adicionar_setor_parede(s, 4.78, 5.04, 1.85, 2.44, 1.85, 2.42)

    # 6. Nível 3 — topo em ruína assimétrica (cada setor com altura diferente, lado sul/leste desabado!)
    alturas_topo = {
        0: 5.55,
        1: 6.18,
        2: 6.32,
        3: 6.26,
        4: 6.35,
        5: 6.22,
        6: 5.85,
        7: 5.42,
        8: 5.18,
        9: 5.26,
    }
    for s, y_top in alturas_topo.items():
        adicionar_setor_parede(s, 5.00, y_top, 1.85, 2.28, 1.84, 2.22)

    # 5 ameias desgastadas no trecho mais preservado do topo (setores 1..5: 60 tri)
    for s in (1, 2, 3, 4, 5):
        ang = math.tau * (s + 0.5) / n_set
        r_am = 2.04
        y_am = alturas_topo[s] + 0.32
        alt_am = 0.68 if s in (2, 4) else 0.52
        adicionar_caixa(
            m, (r_am * math.cos(ang), y_am, r_am * math.sin(ang)),
            (0.42, alt_am, 0.72), cor_p, (0.0, -ang, 0.04 * math.sin(s * 2.0)),
        )

    # 7. Pedras de cantaria salientes nas paredes + blocos caídos perto do lado desabado (20 blocos = 240 tri)
    rng = random.Random(SEMENTE + 601)
    for idx in range(14):
        s_rand = (idx * 5) % n_set
        if s_rand in setores_porta and idx < 6:
            s_rand = (s_rand + 4) % n_set
        ang = math.tau * (s_rand + rng.uniform(0.18, 0.82)) / n_set
        y_ped = rng.uniform(0.95, 4.65)
        if s_rand in setores_seteiras and 3.15 < y_ped < 4.45:
            y_ped = 2.20
        r_ped = 2.42 - (y_ped / 5.0) * 0.14
        adicionar_caixa(
            m, (r_ped * math.cos(ang), y_ped, r_ped * math.sin(ang)),
            (0.18, rng.uniform(0.36, 0.52), rng.uniform(0.58, 0.84)),
            cor_p, (0.0, -ang, rng.uniform(-0.04, 0.04)),
        )
    # 6 pedras caídas no chão do lado desabado (setores 9..11, ang ~ 270°..360° -> +X / -Z)
    for pos, tam, rot in (
        ((2.75, 0.24, -1.35), (0.68, 0.48, 0.54), (0.12, 0.45, -0.14)),
        ((2.35, 0.18, -2.05), (0.58, 0.36, 0.48), (-0.10, -0.32, 0.16)),
        ((1.65, 0.22, -2.55), (0.64, 0.44, 0.52), (0.08, 0.62, 0.12)),
        ((2.98, 0.15, -0.62), (0.48, 0.30, 0.42), (-0.14, 0.22, -0.12)),
        ((-2.58, 0.16, 1.25), (0.50, 0.32, 0.42), (0.10, -0.45, 0.14)),
        ((0.85, 0.18, -2.72), (0.52, 0.36, 0.44), (-0.08, 0.38, -0.10)),
    ):
        adicionar_caixa(m, pos, tam, cor_p, rot)

    # 8. Musgo nas bordas da ruína e base (7 blocos = 84 tri)
    for pos, tam, rot in (
        ((0.0, 2.98, 2.28), (0.92, 0.18, 0.32), (0.05, 0.0, 0.04)),
        ((1.88, 5.12, -1.05), (0.65, 0.20, 0.48), (0.08, 0.50, -0.10)),
        ((-1.95, 5.05, -0.95), (0.68, 0.18, 0.46), (-0.06, -0.45, 0.08)),
        ((-2.48, 0.86, 0.45), (0.28, 0.32, 0.72), (0.04, 0.18, -0.06)),
        ((2.46, 0.84, -0.52), (0.28, 0.30, 0.68), (-0.05, -0.22, 0.08)),
        ((2.58, 0.48, -1.42), (0.52, 0.16, 0.38), (0.12, 0.40, -0.08)),
        ((-0.95, 6.26, 1.82), (0.58, 0.18, 0.36), (-0.06, 0.42, 0.06)),
    ):
        adicionar_caixa(m, pos, tam, cor_m, rot)

    m.assentar_base()
    return m


# ==================== 7. CanhaoVelho ====================


def canhao_velho():
    """Canhão pesado de forte costeiro enferrujado (cano em +Z, pivô base, <=500 tri)."""
    m = MalhaIlhaPirata("CanhaoVelho", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro_enferrujado(0.10, 1.05, qtd_ferrugem=0.72, fase=0.8)
    cor_mad = _cor_madeira_naufragio

    y_cano = 0.62
    elev = math.radians(-6.0)  # boca ligeiramente apontada para cima (+Y em +Z)

    # 1. Cano grosso enferrujado por revolução (9 perfis × 8 lados = 140 tri)
    perfis_cano = (
        (0.185, -0.72),
        (0.215, -0.54),
        (0.192, -0.28),
        (0.178, 0.08),
        (0.155, 0.52),
        (0.144, 0.96),
        (0.188, 1.12),
        (0.112, 1.12),
        (0.104, 0.90),  # fundo escuro da boca
    )

    def cor_cano(p, t=0.0, ang=0.0):
        if t > 0.82:
            return cor_fixa("ferro_esc", -0.25)
        return cor_fer(p, t, ang)

    adicionar_revolucao(
        m, perfis_cano, 8, cor_cano, eixo_z=True,
        origem=(0.0, y_cano, 0.0), rot_euler=(elev, 0.0, 0.0),
    )

    # Bola da culatra atrás do cano (esfera 6×3 = 24 tri)
    rot_c = Euler((elev, 0.0, 0.0), "XYZ").to_matrix()
    p_cul = tuple(rot_c @ Vector((0.0, 0.0, -0.82)) + Vector((0.0, y_cano, 0.0)))
    adicionar_esfera(m, p_cul, (0.095, 0.095, 0.095), cor_fer, lados=6, faixas=3)

    # Munhões laterais de ferro enferrujado (20 tri)
    adicionar_tubo(
        m, [(-0.42, y_cano - 0.02, 0.02), (0.42, y_cano - 0.02, 0.02)],
        [0.060, 0.060], cor_fer, lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )

    # 2. Carreta pesada de forte (madeira escura úmida desgastada; 9 caixas = 108 tri)
    adicionar_caixa(m, (0.0, 0.24, -0.08), (0.64, 0.12, 1.16), cor_mad)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.31, 0.44, 0.12), (0.12, 0.36, 0.64), cor_mad)
        adicionar_caixa(m, (sx * 0.31, 0.35, -0.40), (0.12, 0.22, 0.50), cor_mad)
        adicionar_caixa(m, (sx * 0.31, 0.63, 0.02), (0.14, 0.06, 0.20), cor_fer)
    adicionar_caixa(m, (0.0, 0.35, 0.42), (0.56, 0.20, 0.14), cor_mad)
    adicionar_caixa(m, (0.0, 0.38, -0.44), (0.28, 0.18, 0.32), cor_mad, (0.20, 0.0, 0.0))

    # 3. 2 eixos + 4 rodas pesadas enferrujadas apoiadas em y=0 (2×20 + 4×20 = 120 tri)
    r_roda = 0.18
    for ez in (-0.42, 0.34):
        adicionar_tubo(
            m, [(-0.48, r_roda, ez), (0.48, r_roda, ez)],
            [0.052, 0.052], cor_mad, lados=6, eixo=(0, 1, 0), fechar_polos=False,
        )
        for sx in (-1.0, 1.0):
            adicionar_tubo(
                m, [(sx * 0.37, r_roda, ez), (sx * 0.46, r_roda, ez)],
                [r_roda, r_roda], cor_fer, lados=6, eixo=(0, 1, 0), fechar_polos=False,
            )

    # 4. Bala de canhão velha enferrujada caída no chão ao lado (esfera 6×3 = 24 tri)
    adicionar_esfera(m, (0.62, 0.11, 0.24), (0.11, 0.11, 0.11), cor_fer, lados=6, faixas=3)

    m.assentar_base()
    return m


# ==================== 8-12. Cofre do Capitão (Corpo, Porta e 3 Discos) ====================


def cofre_corpo():
    """Corpo oco de ferro rebitado/enferrujado do Cofre do Capitão (pivô base, frente +Z)."""
    m = MalhaIlhaPirata("Cofre_Corpo", suavizar=False)
    cor_fer = _cor_ferro_enferrujado(0.0, 1.08, qtd_ferrugem=0.45, fase=1.1)
    cor_int = lambda p: cor_fixa("ferro_esc", ruido_vertice(p, 0.05))
    cor_cinta = _cor_ferro_enferrujado(0.0, 1.08, qtd_ferrugem=0.72, fase=2.4)
    cor_lat = _cor_latao_velho(0.2, 1.0)

    # 1. Caixa oca (base y=0.06..0.14, teto 0.96..1.04, trás -0.36..-0.28, laterais ±0.40..±0.48, prateleira)
    # 6 caixas = 72 tri
    adicionar_caixa(m, (0.0, 0.10, 0.0), (0.96, 0.08, 0.72), cor_fer)
    adicionar_caixa(m, (0.0, 1.00, 0.0), (0.96, 0.08, 0.72), cor_fer)
    adicionar_caixa(m, (0.0, 0.55, -0.32), (0.96, 0.84, 0.08), cor_fer)
    adicionar_caixa(m, (-0.44, 0.55, 0.0), (0.08, 0.84, 0.64), cor_fer)
    adicionar_caixa(m, (0.44, 0.55, 0.0), (0.08, 0.84, 0.64), cor_fer)
    # Prateleira interna escura no meio do cofre
    adicionar_caixa(m, (0.0, 0.50, -0.02), (0.78, 0.04, 0.54), cor_int)

    # 2. 4 pés grossos de ferro nos cantos apoiados em y = 0.00 (48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.40, 0.04, sz * 0.28), (0.14, 0.08, 0.14), cor_cinta)

    # 3. Moldura frontal espessa ao redor da abertura da porta (vão interno 0.78 × 0.82 m; 48 tri)
    adicionar_caixa(m, (0.0, 0.99, 0.34), (0.98, 0.12, 0.06), cor_cinta)
    adicionar_caixa(m, (0.0, 0.11, 0.34), (0.98, 0.12, 0.06), cor_cinta)
    adicionar_caixa(m, (-0.44, 0.55, 0.34), (0.10, 0.80, 0.06), cor_cinta)
    adicionar_caixa(m, (0.44, 0.55, 0.34), (0.10, 0.80, 0.06), cor_cinta)

    # 4. Cintas/cantoneiras rebitadas nas laterais e topo (6 caixas = 72 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.49, 0.55, -0.24), (0.03, 0.92, 0.10), cor_cinta)
        adicionar_caixa(m, (sx * 0.49, 0.55, 0.24), (0.03, 0.92, 0.10), cor_cinta)
        adicionar_caixa(m, (sx * 0.49, 0.55, 0.00), (0.025, 0.10, 0.64), cor_cinta)

    # 5. 2 cilindros de dobradiça no eixo exato x = -0.40, z = +0.365 (2 × 20 = 40 tri)
    for hy in (0.28, 0.76):
        adicionar_tubo(
            m, [(-0.40, hy - 0.07, 0.365), (-0.40, hy + 0.07, 0.365)],
            [0.034, 0.034], cor_lat, lados=6, eixo=(1, 0, 0), fechar_polos=False,
        )

    m.assentar_base()
    return m


def cofre_porta():
    """Porta de ferro do cofre com pivô na dobradiça esquerda (0, 0, 0); gira em Y local."""
    m = MalhaIlhaPirata("Cofre_Porta", suavizar=False)
    cor_fer = _cor_ferro_enferrujado(-0.45, 0.95, qtd_ferrugem=0.42, fase=2.0)
    cor_cinta = _cor_ferro_enferrujado(-0.45, 0.95, qtd_ferrugem=0.70, fase=0.5)
    cor_lat = _cor_latao_velho(-0.40, 0.85)

    # A porta estende-se de x = 0.00 até x = +0.80, y = -0.42 até +0.42, z em [-0.045, +0.020]
    # 1. Folha principal pesada de ferro (12 tri)
    adicionar_caixa(m, (0.40, 0.00, -0.012), (0.80, 0.82, 0.064), cor_fer)

    # 2. Moldura frontal chanfrada + faixa central de encaixe dos 3 discos (5 caixas = 60 tri)
    adicionar_caixa(m, (0.40, 0.37, 0.026), (0.80, 0.08, 0.022), cor_cinta)
    adicionar_caixa(m, (0.40, -0.37, 0.026), (0.80, 0.08, 0.022), cor_cinta)
    adicionar_caixa(m, (0.04, 0.00, 0.026), (0.08, 0.68, 0.022), cor_cinta)
    adicionar_caixa(m, (0.76, 0.00, 0.026), (0.08, 0.68, 0.022), cor_cinta)
    # Placa vertical de suporte dos 3 discos em x = +0.31 com ponteiro fixo de leitura à direita
    adicionar_caixa(m, (0.31, 0.00, 0.026), (0.28, 0.72, 0.020), cor_fixa("ferro_esc"))

    # 3. 3 marcadores fixos de latão em 12h acima de cada disco para leitura da combinação (36 tri)
    for dy in (0.23, 0.00, -0.23):
        adicionar_caixa(m, (0.31, dy + 0.105, 0.042), (0.026, 0.026, 0.022), cor_lat)

    # 4. 2 lingüetas de dobradiça presas ao pivô x = 0.00 (24 tri)
    for hy in (-0.24, 0.24):
        adicionar_caixa(m, (0.05, hy, 0.018), (0.14, 0.065, 0.036), cor_cinta)

    # 5. Puxador / alavanca de abertura à direita (x = 0.65; 3 caixas = 36 tri)
    adicionar_caixa(m, (0.65, 0.00, 0.044), (0.065, 0.065, 0.048), cor_lat)
    adicionar_caixa(m, (0.65, 0.00, 0.078), (0.040, 0.24, 0.032), cor_lat)
    # 2 ferrolhos grossos do lado interno direito (visíveis quando abre a porta; 24 tri)
    adicionar_caixa(m, (0.78, 0.18, -0.052), (0.09, 0.042, 0.036), cor_lat)
    adicionar_caixa(m, (0.78, -0.18, -0.052), (0.09, 0.042, 0.036), cor_lat)

    return m


def _construir_cofre_disco(indice, cor_anel_nome):
    """Disco de combinação separado (pivô no centro (0,0,0), gira em torno de Z local)."""
    m = MalhaIlhaPirata(f"Cofre_Disco_{indice}", suavizar=True, angulo_vivo=34.0)
    cor_fer = _cor_ferro_enferrujado(-0.10, 0.20, qtd_ferrugem=0.48, fase=indice * 1.1)
    cor_dest = lambda p, t=0.0, a=0.0: cor_fixa(cor_anel_nome, ruido_vertice(p, 0.05))
    cor_ponteiro = _cor_latao_velho(-0.10, 0.20)

    # 1. Roda octogonal chanfrada ao redor do eixo Z (3 perfis × 8 lados = 44 tri)
    perfis = (
        (0.088, -0.012),
        (0.092, 0.010),
        (0.072, 0.024),
    )

    def cor_roda(p, t=0.0, ang=0.0):
        if t > 0.65:
            return cor_dest(p, t, ang)
        return cor_fer(p, t, ang)

    adicionar_revolucao(m, perfis, 8, cor_roda, eixo_z=True, offset_ang=math.pi / 8.0)

    # 2. Ponteiro/dente indicador principal no topo (+Y, 12h) para ler a rotação no puzzle (12 tri)
    adicionar_caixa(m, (0.0, 0.062, 0.026), (0.026, 0.056, 0.020), cor_ponteiro)

    # 3. Pega central diferenciada por disco (1, 2 ou 3 travas) para distinguir facilmente os 3 discos
    if indice == 1:
        adicionar_caixa(m, (0.0, 0.0, 0.030), (0.034, 0.034, 0.024), cor_ponteiro)
    elif indice == 2:
        adicionar_caixa(m, (-0.024, -0.026, 0.028), (0.022, 0.022, 0.020), cor_ponteiro)
        adicionar_caixa(m, (0.024, -0.026, 0.028), (0.022, 0.022, 0.020), cor_ponteiro)
    else:
        adicionar_caixa(m, (0.0, -0.036, 0.028), (0.068, 0.020, 0.020), cor_ponteiro)
        adicionar_caixa(m, (0.0, 0.000, 0.028), (0.026, 0.026, 0.022), cor_ponteiro)

    return m


def cofre_disco_1():
    return _construir_cofre_disco(1, "latao_velho")


def cofre_disco_2():
    return _construir_cofre_disco(2, "cobre_oxidado")


def cofre_disco_3():
    return _construir_cofre_disco(3, "ferrugem_luz")


# ==================== 13-14. Alavanca (Base + Haste com pivô) ====================


def alavanca_base():
    """Base de pedra e ferro enferrujado com fenda e eixo em y=0.24 (pivô base, <=150 tri)."""
    m = MalhaIlhaPirata("Alavanca_Base", suavizar=False)
    cor_p = _cor_pedra_forte(0.45, fase_musgo=0.9, forca_musgo=0.35)
    cor_fer = _cor_ferro_enferrujado(0.0, 0.36, qtd_ferrugem=0.65, fase=1.3)

    # 1. Pedestal chanfrado de pedra na base (y = 0.00..0.14; 12 tri)
    adicionar_bloco_8(
        m,
        ((-0.27, 0.00, -0.25), (0.27, 0.00, -0.25), (0.27, 0.00, 0.25), (-0.27, 0.00, 0.25)),
        ((-0.23, 0.14, -0.21), (0.23, 0.14, -0.21), (0.23, 0.14, 0.21), (-0.23, 0.14, 0.21)),
        cor_p,
    )

    # 2. Moldura de ferro com fenda central em Z para a haste correr (4 caixas = 48 tri)
    adicionar_caixa(m, (-0.11, 0.165, 0.0), (0.12, 0.05, 0.36), cor_fer)
    adicionar_caixa(m, (0.11, 0.165, 0.0), (0.12, 0.05, 0.36), cor_fer)
    adicionar_caixa(m, (0.0, 0.165, -0.15), (0.12, 0.05, 0.06), cor_fer)
    adicionar_caixa(m, (0.0, 0.165, 0.15), (0.12, 0.05, 0.06), cor_fer)

    # 3. 2 mancais laterais erguendo o eixo em y = 0.24 (24 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.095, 0.235, 0.0), (0.048, 0.12, 0.13), cor_fer)

    # 4. Pino transversal do eixo exatamente em (0, 0.24, 0) (20 tri)
    adicionar_tubo(
        m, [(-0.145, 0.24, 0.0), (0.145, 0.24, 0.0)],
        [0.026, 0.026], _cor_latao_velho(0.1, 0.35), lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )

    m.assentar_base()
    return m


def alavanca_haste():
    """Haste da alavanca com pivô exato no eixo de rotação (0, 0, 0); gira em X local."""
    m = MalhaIlhaPirata("Alavanca_Haste", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro_enferrujado(-0.05, 0.78, qtd_ferrugem=0.58, fase=0.6)
    cor_mad = _cor_madeira_mesa(0.55, 0.80)
    cor_lat = _cor_latao_velho(0.55, 0.80)

    # 1. Cubo de articulação centrado no pivô (0, 0, 0; 12 tri)
    adicionar_caixa(m, (0.0, 0.0, 0.0), (0.088, 0.096, 0.096), cor_fer)

    # 2. Haste longa de ferro subindo em +Y até y = 0.70 (3 anéis × 6 lados = 32 tri)
    adicionar_tubo(
        m, [(0.0, 0.04, 0.0), (0.0, 0.38, 0.0), (0.0, 0.70, 0.0)],
        [0.028, 0.024, 0.022], cor_fer, lados=6, eixo=(1, 0, 0), fechar_polos=False,
    )

    # 3. Punho transversal em T no topo (y = 0.72; 20 tri) + 2 pontas de latão (24 tri)
    adicionar_tubo(
        m, [(-0.14, 0.72, 0.0), (0.14, 0.72, 0.0)],
        [0.036, 0.036], cor_mad, lados=6, eixo=(0, 1, 0), fechar_polos=False,
    )
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.145, 0.72, 0.0), (0.032, 0.082, 0.082), cor_lat)

    return m


# ==================== 15-17. PedacoMapa_A, _B, _C ====================


def _construir_pedaco_mapa(nome, borda_esq_dx, borda_dir_dx, detalhe_fn):
    """Pedaço de pergaminho rasgado (0.32 × 0.66 m, pivô base y=0, <=60 tri) encaixável em X."""
    m = MalhaIlhaPirata(nome, suavizar=False)

    # 3 linhas em Z (-0.33, 0.00, +0.33) × 3 colunas em X (-0.16, 0.00, +0.16)
    zs = (-0.325, 0.000, 0.325)
    esp = 0.009
    gf, gt = [], []
    for r, z in enumerate(zs):
        x_esq = -0.158 + borda_esq_dx[r]
        x_dir = 0.158 + borda_dir_dx[r]
        x_mid = 0.5 * (x_esq + x_dir)
        lf, lt = [], []
        for c, x in enumerate((x_esq, x_mid, x_dir)):
            # Leve encurvamento orgânico nas pontas do pergaminho
            curva_y = 0.005 * (1.0 - abs(c - 1)) + 0.004 * abs(r - 1)
            lf.append((x, curva_y + esp, z))
            lt.append((x, curva_y, z))
        gf.append(lf)
        gt.append(lt)

    def cor_pergaminho(p):
        # Bordas ligeiramente mais escuras/envelhecidas, miolo creme
        borda = max(abs(p[0]) / 0.16, abs(p[2]) / 0.33)
        if borda > 0.82:
            rgb = misturar_rgb("mapa_base", "mapa_borda", (borda - 0.82) / 0.18 * 0.80)
        else:
            rgb = misturar_rgb("mapa_luz", "mapa_base", borda * 0.65)
        delta = ruido_vertice(p, 0.035)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # Folha de pergaminho: 3×3 grade espessa = 32 tri
    adicionar_grade_espessa(m, gf, gt, cor_pergaminho)

    # Desenhos em tinta / marcações finas sobre o pergaminho (12 a 24 tri)
    detalhe_fn(m)

    m.assentar_base()
    return m


def pedaco_mapa_a():
    """Terço esquerdo do mapa rasgado (borda direita casa com B; 56 tri <= 60)."""
    # Recorte de rasgo da borda direita (A <-> B)
    rasgo_ab = (0.022, -0.024, 0.018)

    def detalhe(m):
        # Desenho da costa oeste / navio naufragado + ponto de alavanca
        adicionar_caixa(m, (-0.03, 0.017, 0.06), (0.12, 0.005, 0.22), cor_fixa("mapa_tinta"), (0.0, 0.22, 0.0))
        adicionar_caixa(m, (0.04, 0.017, -0.14), (0.06, 0.005, 0.06), cor_fixa("mapa_x"), (0.0, 0.78, 0.0))

    return _construir_pedaco_mapa("PedacoMapa_A", (0.0, -0.006, 0.004), rasgo_ab, detalhe)


def pedaco_mapa_b():
    """Terço central do mapa rasgado (encaixa exatamente entre A e C; 56 tri <= 60)."""
    # Borda esquerda acompanha rasgo_ab (+4 mm de folga para leitura do rasgo)
    esq_ab = (0.026, -0.020, 0.022)
    # Recorte de rasgo da borda direita (B <-> C)
    rasgo_bc = (-0.022, 0.024, -0.018)

    def detalhe(m):
        # Trilha tracejada + silhueta do forte central
        adicionar_caixa(m, (0.00, 0.017, 0.04), (0.16, 0.005, 0.14), cor_fixa("mapa_mar"), (0.0, -0.15, 0.0))
        adicionar_caixa(m, (0.01, 0.018, -0.12), (0.20, 0.005, 0.032), cor_fixa("mapa_tinta"), (0.0, 0.26, 0.0))

    return _construir_pedaco_mapa("PedacoMapa_B", esq_ab, rasgo_bc, detalhe)


def pedaco_mapa_c():
    """Terço direito do mapa rasgado com o X vermelho do tesouro (56 tri <= 60)."""
    esq_bc = (-0.018, 0.028, -0.014)

    def detalhe(m):
        # Grande X vermelho do tesouro/cofre!
        adicionar_caixa(m, (0.02, 0.017, 0.02), (0.16, 0.005, 0.036), cor_fixa("mapa_x"), (0.0, math.radians(42.0), 0.0))
        adicionar_caixa(m, (0.02, 0.017, 0.02), (0.16, 0.005, 0.036), cor_fixa("mapa_x"), (0.0, math.radians(-42.0), 0.0))

    return _construir_pedaco_mapa("PedacoMapa_C", esq_bc, (0.004, -0.005, 0.0), detalhe)


# ==================== 18. MesaMapa ====================


def mesa_mapa():
    """Mesa náutica de madeira com moldura de encaixe para os 3 pedaços de mapa (<=500 tri)."""
    m = MalhaIlhaPirata("MesaMapa", suavizar=False)
    cor_mad = _cor_madeira_mesa(0.0, 0.90)
    cor_tampo = lambda p: cor_gradiente(
        p, "conves_velho_base", "mad_mesa_luz", "mad_mesa_esc",
        y_ao_max=0.72, y_luz_ref=0.92, forca_ao=0.35, forca_luz=0.45, variacao=0.04,
    )
    cor_fer = _cor_ferro_enferrujado(0.0, 0.92, qtd_ferrugem=0.58, fase=1.7)
    cor_lat = _cor_latao_velho(0.80, 0.96)

    # 1. 4 pernas robustas + 4 sapatas de ferro apoiadas em y = 0.00 (96 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.64, 0.42, sz * 0.39), (0.12, 0.78, 0.12), cor_mad)
            adicionar_caixa(m, (sx * 0.64, 0.05, sz * 0.39), (0.145, 0.10, 0.145), cor_fer)

    # 2. Travessas estruturais (2 laterais + 1 longitudinal + 2 mãos-francesas = 60 tri)
    for sx in (-1.0, 1.0):
        adicionar_caixa(m, (sx * 0.64, 0.24, 0.0), (0.08, 0.10, 0.68), cor_mad)
    adicionar_caixa(m, (0.0, 0.24, 0.0), (1.20, 0.10, 0.09), cor_mad)
    adicionar_caixa(m, (-0.38, 0.48, 0.0), (0.58, 0.075, 0.075), cor_mad, (0.0, 0.0, math.radians(38.0)))
    adicionar_caixa(m, (0.38, 0.48, 0.0), (0.58, 0.075, 0.075), cor_mad, (0.0, 0.0, math.radians(-38.0)))

    # 3. Tampo rústico em 3 pranchões longitudinais (topo exato em Y_TAMPO_MAPA = 0.855; 36 tri)
    for tz, dc in ((-0.33, -0.04), (0.00, 0.03), (0.33, -0.02)):
        adicionar_caixa(
            m, (0.0, Y_TAMPO_MAPA - 0.035, tz), (1.56, 0.070, 0.325),
            lambda p, d=dc: quantizar_cor(tuple(c * (1.0 + d) for c in cor_tampo(p)[:3])),
        )

    # 4. Moldura rebaixada no centro para encaixar PedacoMapa_A/B/C (vão 1.00 × 0.70 m; 48 tri)
    # Bordas sobem de y=0.855 até y=0.892
    adicionar_caixa(m, (0.0, 0.872, 0.375), (1.10, 0.036, 0.052), cor_mad)
    adicionar_caixa(m, (0.0, 0.872, -0.375), (1.10, 0.036, 0.052), cor_mad)
    adicionar_caixa(m, (-0.525, 0.872, 0.0), (0.052, 0.036, 0.70), cor_mad)
    adicionar_caixa(m, (0.525, 0.872, 0.0), (0.052, 0.036, 0.70), cor_mad)

    # 4 cantoneiras de latão oxidado nos cantos da moldura do mapa (48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.525, 0.876, sz * 0.375), (0.072, 0.042, 0.072), cor_lat)

    # 4 cantoneiras externas de ferro enferrujado nos cantos do tampo (48 tri)
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            adicionar_caixa(m, (sx * 0.765, Y_TAMPO_MAPA - 0.032, sz * 0.485), (0.08, 0.082, 0.08), cor_fer)

    # 5. Bússola náutica de latão descansando na aba direita da mesa (28 + 12 = 40 tri)
    adicionar_tubo(
        m, [(0.65, Y_TAMPO_MAPA, -0.18), (0.65, Y_TAMPO_MAPA + 0.032, -0.18)],
        [0.068, 0.064], cor_lat, lados=8, eixo=(1, 0, 0), fechar_polos=False,
    )
    adicionar_caixa(m, (0.65, Y_TAMPO_MAPA + 0.036, -0.18), (0.016, 0.010, 0.082), cor_fixa("mapa_x"), (0.0, 0.45, 0.0))

    m.assentar_base()
    return m


# ==================== 19-20. Destroços Submersos ====================


def destroco_submerso_a():
    """Fragmento curvo de casco com costelas e cracas no fundo da baía (<=600 tri)."""
    m = MalhaIlhaPirata("DestrocoSubmerso_A", suavizar=False)
    cor_mad = _cor_madeira_naufragio
    cor_fer = _cor_ferro_enferrujado(0.0, 1.2, qtd_ferrugem=0.78, fase=2.1)

    # 1. 5 tábuas longitudinais curvas em comprimentos irregulares (5 × 2 blocos = 120 tri)
    tabuas = (
        # (y0, x0, y1, x1, z_ini, z_fim)
        (0.06, -0.95, 0.28, -0.62, -2.05, 1.95),
        (0.28, -0.62, 0.56, -0.24, -1.80, 2.20),
        (0.56, -0.24, 0.88, 0.16, -2.25, 1.65),
        (0.88, 0.16, 1.18, 0.56, -1.55, 1.85),
        (1.18, 0.56, 1.42, 0.92, -1.10, 1.15),
    )
    for y0, x0, y1, x1, zi, zf in tabuas:
        zm = 0.5 * (zi + zf)
        # Espessura perpendicular aproximada (+0.11 em X, -0.11 em Y)
        dx, dy = 0.11, -0.10
        fa = ((x0, y0, zi), (x0 + dx, y0 + dy, zi), (x1 + dx, y1 + dy, zi), (x1, y1, zi))
        fm = ((x0 + 0.04, y0 + 0.03, zm), (x0 + dx + 0.04, y0 + dy + 0.03, zm), (x1 + dx + 0.04, y1 + dy + 0.03, zm), (x1 + 0.04, y1 + 0.03, zm))
        fb = ((x0, y0, zf), (x0 + dx, y0 + dy, zf), (x1 + dx, y1 + dy, zf), (x1, y1, zf))
        adicionar_bloco_8(m, fa, fm, cor_mad)
        adicionar_bloco_8(m, fm, fb, cor_mad)

    # 2. 5 costelas / cavernas internas salientes (5 × 2 blocos = 120 tri)
    for cz in (-1.55, -0.78, 0.00, 0.78, 1.48):
        dz = 0.085
        # Trecho inferior da costela
        fa0 = ((-0.92, 0.14, cz - dz), (-0.78, 0.02, cz - dz), (-0.12, 0.52, cz - dz), (-0.26, 0.68, cz - dz))
        fb0 = ((-0.92, 0.14, cz + dz), (-0.78, 0.02, cz + dz), (-0.12, 0.52, cz + dz), (-0.26, 0.68, cz + dz))
        adicionar_bloco_8(m, fa0, fb0, cor_mad)
        # Trecho superior da costela (encurtado nas pontas)
        alt_top = 1.38 if abs(cz) < 1.1 else 1.12
        x_top = 0.80 if abs(cz) < 1.1 else 0.45
        fa1 = ((-0.26, 0.68, cz - dz), (-0.12, 0.52, cz - dz), (x_top + 0.14, alt_top - 0.14, cz - dz), (x_top, alt_top, cz - dz))
        fb1 = ((-0.26, 0.68, cz + dz), (-0.12, 0.52, cz + dz), (x_top + 0.14, alt_top - 0.14, cz + dz), (x_top, alt_top, cz + dz))
        adicionar_bloco_8(m, fa1, fb1, cor_mad)

    # 3. 4 lascas rasgadas + 2 cintas enferrujadas (72 tri)
    for pos, tam, rot in (
        ((-0.42, 0.42, 2.38), (0.16, 0.14, 0.62), (0.12, 0.18, -0.35)),
        ((0.02, 0.72, -2.42), (0.16, 0.14, 0.58), (-0.15, -0.20, 0.25)),
        ((0.72, 1.32, 1.32), (0.15, 0.13, 0.52), (0.18, -0.25, -0.30)),
        ((-0.78, 0.18, -2.18), (0.16, 0.14, 0.48), (-0.10, 0.22, 0.20)),
    ):
        adicionar_caixa(m, pos, tam, cor_fixa("lasca_velha"), rot)
    adicionar_caixa(m, (-0.18, 0.52, -0.35), (1.42, 0.10, 0.16), cor_fer, (0.0, 0.0, 0.68))
    adicionar_caixa(m, (0.18, 0.84, 0.62), (1.28, 0.10, 0.16), cor_fer, (0.0, 0.0, 0.68))

    # 4. 5 cracas calcárias incrustadas (5 × 16 = 80 tri)
    for pos, r, h, rot in (
        ((-0.55, 0.44, 0.42), 0.11, 0.12, (0.15, 0.0, -0.55)),
        ((-0.38, 0.56, 0.54), 0.08, 0.09, (0.10, 0.4, -0.45)),
        ((0.28, 0.96, -0.82), 0.12, 0.13, (-0.12, 0.2, -0.58)),
        ((0.46, 1.08, -0.68), 0.09, 0.10, (-0.08, -0.3, -0.50)),
        ((-0.72, 0.26, -1.15), 0.10, 0.11, (0.12, 0.6, -0.52)),
    ):
        adicionar_craca(m, pos, r, h, rot)

    m.assentar_base()
    return m


def destroco_submerso_b():
    """Mastro partido com verga atravessada e resto do cesto da gávea no fundo (<=600 tri)."""
    m = MalhaIlhaPirata("DestrocoSubmerso_B", suavizar=True, angulo_vivo=36.0)
    cor_mad = _cor_madeira_naufragio
    cor_fer = _cor_ferro_enferrujado(0.0, 1.6, qtd_ferrugem=0.76, fase=3.0)

    # 1. Tronco do mastro caído em diagonal suave (~5.2 m; 6 anéis × 8 lados = 92 tri)
    pts_mastro = [
        (0.00, 0.26, -2.55),
        (0.06, 0.38, -1.45),
        (0.10, 0.52, -0.30),
        (0.08, 0.68, 0.85),
        (0.02, 0.86, 1.95),
        (-0.04, 1.02, 2.65),
    ]
    adicionar_tubo(m, pts_mastro, [0.26, 0.24, 0.22, 0.20, 0.18, 0.14], cor_mad, lados=8, fechar_polos=False)

    # 4 lascas pontudas nas extremidades quebradas (48 tri)
    for pos, tam, rot in (
        ((-0.08, 1.08, 2.95), (0.09, 0.11, 0.58), (-0.22, 0.18, 0.14)),
        ((0.04, 0.96, 2.88), (0.08, 0.09, 0.46), (0.16, -0.22, -0.18)),
        ((-0.06, 0.30, -2.85), (0.11, 0.12, 0.54), (0.12, -0.16, 0.22)),
        ((0.10, 0.20, -2.78), (0.10, 0.10, 0.48), (-0.15, 0.20, -0.15)),
    ):
        adicionar_caixa(m, pos, tam, cor_fixa("lasca_velha"), rot)

    # 2. Verga quebrada atravessada sobre o mastro (4 anéis × 6 lados = 44 tri)
    pts_verga = [
        (-1.85, 0.14, 0.95),
        (-0.62, 0.48, 0.72),
        (0.55, 0.88, 0.45),
        (1.65, 1.24, 0.18),
    ]
    adicionar_tubo(m, pts_verga, [0.10, 0.13, 0.12, 0.075], cor_mad, lados=6, fechar_polos=False)

    # 3. Resto quebrado do cesto da gávea preso no meio do mastro (7 caixas = 84 tri)
    rot_g = (-0.14, 0.08, 0.22)
    for gx, gcomp in ((-0.42, 0.92), (-0.14, 1.05), (0.16, 0.88), (0.44, 0.68)):
        adicionar_caixa(m, (gx + 0.08, 0.86, 0.18), (0.20, 0.07, gcomp), cor_mad, rot_g)
    # 2 vigas de apoio + 1 guarda-corpo quebrado
    adicionar_caixa(m, (0.08, 0.78, -0.14), (1.02, 0.10, 0.12), cor_mad, rot_g)
    adicionar_caixa(m, (0.08, 0.78, 0.48), (0.98, 0.10, 0.12), cor_mad, rot_g)
    adicionar_caixa(m, (-0.42, 1.12, 0.16), (0.09, 0.46, 0.86), cor_mad, (-0.14, 0.08, 0.34))

    # 4. 2 cintas de ferro enferrujado no mastro (2 × 28 = 56 tri)
    for cz, cy, r_c in ((-1.35, 0.39, 0.255), (1.55, 0.79, 0.200)):
        adicionar_tubo(
            m, [(0.05, cy - 0.02, cz - 0.08), (0.05, cy + 0.02, cz + 0.08)],
            [r_c, r_c], cor_fer, lados=8, eixo=(1, 0, 0), fechar_polos=False,
        )

    # 5. Restos de corda caída + 4 cracas calcárias (36 + 64 = 100 tri)
    for pos, tam, rot in (
        ((-0.85, 0.18, 0.45), (0.07, 0.07, 1.35), (0.14, 0.52, 0.10)),
        ((0.68, 0.22, -0.55), (0.07, 0.07, 1.20), (-0.12, -0.44, -0.08)),
        ((-0.22, 0.36, -1.65), (0.08, 0.32, 0.08), (0.35, 0.20, 0.40)),
    ):
        adicionar_caixa(m, pos, tam, _cor_corda, rot)

    for pos, r, h, rot in (
        ((0.06, 0.62, -1.52), 0.10, 0.11, (0.20, 0.0, 0.12)),
        ((0.24, 0.56, -0.35), 0.11, 0.12, (0.12, 0.3, -0.48)),
        ((-0.08, 0.84, 1.15), 0.09, 0.10, (-0.14, 0.2, 0.32)),
        ((-1.10, 0.36, 0.82), 0.08, 0.09, (0.18, -0.4, 0.22)),
    ):
        adicionar_craca(m, pos, r, h, rot)

    m.assentar_base()
    return m


# ==================== 21-22. BauSubmerso (Base + Tampa com cracas, <=400 total) ====================


def bau_submerso_base():
    """Corpo oco do baú submerso com cracas e ferro enferrujado (pivô base y=0)."""
    m = MalhaIlhaPirata("BauSubmerso_Base", suavizar=False)
    cor_mad = _cor_madeira_naufragio
    cor_fer = _cor_ferro_enferrujado(0.0, 0.46, qtd_ferrugem=0.78, fase=1.5)
    cor_lat = lambda p: cor_fixa("cobre_oxidado", ruido_vertice(p, 0.05))

    # 1. Caixa oca (0.92 × 0.42 × 0.56 m; 5 caixas = 60 tri)
    adicionar_caixa(m, (0.0, 0.03, 0.0), (0.88, 0.06, 0.52), cor_fixa("mad_encharcada"))
    adicionar_caixa(m, (0.0, 0.23, 0.25), (0.92, 0.38, 0.06), cor_mad)
    adicionar_caixa(m, (0.0, 0.23, -0.25), (0.92, 0.38, 0.06), cor_mad)
    adicionar_caixa(m, (-0.43, 0.23, 0.0), (0.06, 0.38, 0.44), cor_mad)
    adicionar_caixa(m, (0.43, 0.23, 0.0), (0.06, 0.38, 0.44), cor_mad)

    # 2. 2 cintas enferrujadas abraçando frente, trás e base (6 caixas = 72 tri)
    for sx in (-0.28, 0.28):
        adicionar_caixa(m, (sx, 0.21, 0.286), (0.058, 0.42, 0.018), cor_fer)
        adicionar_caixa(m, (sx, 0.21, -0.286), (0.058, 0.42, 0.018), cor_fer)
        adicionar_caixa(m, (sx, 0.012, 0.0), (0.058, 0.024, 0.56), cor_fer)

    # 3. Fechadura oxidada frontal (12 tri)
    adicionar_caixa(m, (0.0, 0.33, 0.296), (0.12, 0.13, 0.028), cor_lat)

    # 4. 4 cracas calcárias grudadas nas laterais e frente (4 × 16 = 64 tri)
    adicionar_craca(m, (-0.45, 0.16, 0.12), 0.068, 0.075, (0.0, 0.0, math.radians(82.0)))
    adicionar_craca(m, (-0.45, 0.28, -0.08), 0.054, 0.062, (0.15, 0.0, math.radians(85.0)))
    adicionar_craca(m, (0.45, 0.19, -0.10), 0.066, 0.072, (-0.10, 0.0, math.radians(-82.0)))
    adicionar_craca(m, (0.18, 0.10, 0.28), 0.058, 0.065, (math.radians(80.0), 0.0, 0.15))

    m.assentar_base()
    return m


def bau_submerso_tampa():
    """Tampa abobadada com cracas; pivô na dobradiça (0,0,0), montar em (0, 0.42, -0.28)."""
    m = MalhaIlhaPirata("BauSubmerso_Tampa", suavizar=False)
    cor_mad = _cor_madeira_naufragio
    cor_fer = _cor_ferro_enferrujado(0.0, 0.24, qtd_ferrugem=0.78, fase=2.3)
    cor_lat = lambda p: cor_fixa("cobre_oxidado", ruido_vertice(p, 0.05))

    # 1. Perfil convexo em YZ (7 pontos: z=0..0.56, arco até y=0.205; 38 tri)
    z_c, y_c, rz, ry = 0.28, 0.045, 0.28, 0.16
    perfil_yz = [(0.00, 0.00), (0.00, y_c)]
    for deg in (135.0, 90.0, 45.0):
        rad = math.radians(deg)
        perfil_yz.append((z_c + rz * math.cos(rad), y_c + ry * math.sin(rad)))
    perfil_yz.extend([(0.56, y_c), (0.56, 0.00)])

    k = len(perfil_yz)
    xs = (-0.46, 0.00, 0.46)
    vertices = []
    cores = []
    for x in xs:
        for z, y in perfil_yz:
            p = (x, y, z)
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

    # 2. 2 cintas enferrujadas arqueadas (2 × 28 = 56 tri)
    raiz2 = math.sqrt(2.0)
    for x_cinta in (-0.28, 0.28):
        pts_cinta = []
        for deg in (180.0, 120.0, 60.0, 0.0):
            rad = math.radians(deg)
            cz = z_c + (rz + 0.009) * math.cos(rad)
            cy = y_c + (ry + 0.010) * math.sin(rad)
            if deg in (180.0, 0.0):
                cy = 0.006
            pts_cinta.append((x_cinta, cy, cz))
        adicionar_tubo(
            m, pts_cinta, [(0.012 * raiz2, 0.028 * raiz2)] * len(pts_cinta),
            lambda p, t=0.0, a=0.0: cor_fer(p),
            lados=4, eixo=(1, 0, 0), fechar_polos=False, offset_ang=math.pi / 4.0,
        )

    # 3. Lingueta frontal + 2 pinos de dobradiça no eixo z=0, y=0 (36 tri)
    adicionar_caixa(m, (0.0, -0.022, 0.574), (0.072, 0.095, 0.024), cor_lat)
    for sx in (-0.28, 0.28):
        adicionar_caixa(m, (sx, 0.0, -0.012), (0.088, 0.040, 0.040), cor_fixa("ferro_esc"))

    # 4. 2 cracas no topo abobadado (2 × 16 = 32 tri)
    adicionar_craca(m, (-0.16, 0.195, 0.26), 0.068, 0.076, (0.08, 0.2, 0.10))
    adicionar_craca(m, (0.14, 0.182, 0.36), 0.056, 0.064, (0.28, -0.3, -0.12))

    return m


# ==================== 23. Ancora ====================


def ancora():
    """Âncora velha de ferro enferrujado com cepo de madeira úmida (pivô base, <=300 tri)."""
    m = MalhaIlhaPirata("Ancora", suavizar=True, angulo_vivo=36.0)
    cor_fer = _cor_ferro_enferrujado(0.0, 1.5, qtd_ferrugem=0.76, fase=0.9)
    cor_mad = _cor_madeira_naufragio

    # Construída em pé (Y=0..1.55) e depois inclinada de lado apoiada no cepo e num braço!
    # 1. Haste principal (4 anéis × 6 lados = 44 tri)
    adicionar_tubo(
        m, [(0.0, 0.12, 0.0), (0.0, 0.55, 0.0), (0.0, 1.02, 0.0), (0.0, 1.44, 0.0)],
        [0.088, 0.072, 0.062, 0.058], cor_fer, lados=6, eixo=(1, 0, 0), fechar_polos=False,
    )

    # 2. Braços curvos em U na base (7 anéis × 6 lados = 80 tri)
    pts_bracos = [
        (-0.62, 0.44, 0.0),
        (-0.48, 0.24, 0.0),
        (-0.26, 0.10, 0.0),
        (0.00, 0.06, 0.0),
        (0.26, 0.10, 0.0),
        (0.48, 0.24, 0.0),
        (0.62, 0.44, 0.0),
    ]
    raios_br = [0.044, 0.058, 0.068, 0.078, 0.068, 0.058, 0.044]
    adicionar_tubo(m, pts_bracos, raios_br, cor_fer, lados=6, eixo=(0, 0, 1), fechar_polos=False)

    # 3. 2 patas triangulares/losangulares nas pontas dos braços (2 × 12 = 24 tri)
    adicionar_caixa(m, (-0.64, 0.48, 0.0), (0.20, 0.26, 0.08), cor_fer, (0.0, 0.0, math.radians(-32.0)))
    adicionar_caixa(m, (0.64, 0.48, 0.0), (0.20, 0.26, 0.08), cor_fer, (0.0, 0.0, math.radians(32.0)))

    # 4. Cepo transversal de madeira úmida no topo (ao longo de Z) + 2 cintas de ferro (36 tri)
    adicionar_caixa(m, (0.0, 1.24, 0.0), (0.14, 0.16, 1.12), cor_mad)
    adicionar_caixa(m, (0.0, 1.24, -0.32), (0.16, 0.18, 0.07), cor_fer)
    adicionar_caixa(m, (0.0, 1.24, 0.32), (0.16, 0.18, 0.07), cor_fer)

    # 5. Argola superior de ferro (toro 8 lados × 3 seção = 48 tri)
    secao_arg = ((0.11, -0.026), (0.165, 0.0), (0.11, 0.026))
    adicionar_anel_fechado(
        m, secao_arg, 8, cor_fer, centro=(0.0, 1.54, 0.0),
        rot_euler=(math.radians(90.0), 0.0, 0.0),
    )

    # 6. 1 craca calcária incrustada no braço (16 tri)
    adicionar_craca(m, (0.34, 0.18, 0.05), 0.065, 0.072, (0.85, 0.0, -0.35))

    # Deitar em ângulo natural (~62° para repousar no fundo do mar apoiada no cepo e no braço)
    m.transformar((math.radians(62.0), math.radians(12.0), math.radians(-14.0)))
    m.assentar_base()
    return m


# ==================== 24-26. Corais (Coral_A, Coral_B, Coral_C) ====================


def coral_a():
    """Coral ramificado (chifre-de-veado) em tom coral-salmão quente (<=300 tri)."""
    m = MalhaIlhaPirata("Coral_A", suavizar=True, angulo_vivo=45.0)

    def cor_coral(p, t=0.0, ang=0.0):
        return cor_gradiente(
            p, "coral_salmao", "coral_salmao_luz", "coral_salmao_esc",
            y_ao_max=0.28, y_luz_ref=0.95,
            forca_ao=0.58, forca_luz=0.52, variacao=0.055,
        )

    # 5 ramos principais saindo da base em leque orgânico (5 × 4 anéis × 5 lados = 200 tri)
    ramos = (
        ([(0.00, 0.04, 0.00), (-0.08, 0.28, 0.06), (-0.22, 0.56, 0.12), (-0.34, 0.84, 0.16)], [0.11, 0.085, 0.062, 0.036]),
        ([(0.02, 0.04, 0.00), (0.12, 0.30, 0.08), (0.28, 0.58, 0.14), (0.40, 0.80, 0.18)], [0.10, 0.080, 0.058, 0.034]),
        ([(0.00, 0.04, -0.02), (0.04, 0.34, -0.12), (0.08, 0.66, -0.24), (0.12, 0.96, -0.32)], [0.10, 0.082, 0.060, 0.036]),
        ([(-0.02, 0.04, -0.02), (-0.16, 0.24, -0.14), (-0.34, 0.48, -0.26), (-0.46, 0.68, -0.32)], [0.09, 0.072, 0.054, 0.032]),
        ([(0.02, 0.04, 0.02), (0.18, 0.22, -0.12), (0.36, 0.42, -0.22), (0.48, 0.60, -0.26)], [0.085, 0.068, 0.050, 0.030]),
    )
    for pts, rs in ramos:
        adicionar_tubo(m, pts, rs, cor_coral, lados=5, fechar_polos=True)

    # 2 bifurcações curtas no topo (2 × 3 anéis × 4 lados = 48 tri)
    adicionar_tubo(
        m, [(-0.18, 0.48, 0.10), (-0.08, 0.72, 0.24), (-0.02, 0.90, 0.30)],
        [0.052, 0.040, 0.026], cor_coral, lados=4, fechar_polos=True,
    )
    adicionar_tubo(
        m, [(0.22, 0.48, 0.12), (0.14, 0.72, -0.04), (0.10, 0.92, -0.10)],
        [0.050, 0.038, 0.025], cor_coral, lados=4, fechar_polos=True,
    )

    m.assentar_base()
    return m


def coral_b():
    """Coral tubular em cálices agrupados em tom lilás oceânico (<=300 tri)."""
    m = MalhaIlhaPirata("Coral_B", suavizar=True, angulo_vivo=42.0)

    def cor_lilas(p, t=0.0, ang=0.0):
        # Interior da boca do cálice bem escuro
        if t > 0.80:
            return cor_fixa("coral_lilas_esc", -0.25)
        return cor_gradiente(
            p, "coral_lilas", "coral_lilas_luz", "coral_lilas_esc",
            y_ao_max=0.25, y_luz_ref=0.88,
            forca_ao=0.56, forca_luz=0.52, variacao=0.055,
        )

    # 5 tubos/cálices com boca rebaixada real (5 × 4 perfis × 6 lados = 5 × 44 = 220 tri)
    tubos = (
        # (origem, altura, raio, rot_euler)
        ((0.00, 0.06, 0.00), 0.82, 0.135, (0.04, 0.0, -0.05)),
        ((-0.24, 0.04, 0.14), 0.64, 0.115, (0.16, 0.0, 0.24)),
        ((0.25, 0.04, 0.10), 0.58, 0.110, (0.12, 0.0, -0.26)),
        ((-0.14, 0.04, -0.22), 0.52, 0.105, (-0.24, 0.0, 0.16)),
        ((0.18, 0.04, -0.20), 0.44, 0.095, (-0.22, 0.0, -0.22)),
    )
    for orig, alt, r, rot in tubos:
        perfis = (
            (r * 0.78, 0.00),
            (r * 0.92, alt * 0.58),
            (r * 1.15, alt),
            (r * 0.58, alt * 0.76),  # rebaixo interno da boca
        )
        adicionar_revolucao(m, perfis, 6, cor_lilas, eixo_z=False, origem=orig, rot_euler=rot)

    # Base rochosa calcária achatada unindo os tubos (esfera 6×3 = 24 tri)
    adicionar_esfera(
        m, (0.0, 0.08, 0.0), (0.42, 0.11, 0.38),
        lambda p: cor_gradiente(p, "pedra_sombra", "pedra_base", "pedra_fenda", 0.08, 0.20),
        lados=6, faixas=3,
    )

    m.assentar_base()
    return m


def coral_c():
    """Coral em pratos/camadas empilhadas em tom amarelo-ocre dourado (<=300 tri)."""
    m = MalhaIlhaPirata("Coral_C", suavizar=True, angulo_vivo=45.0)

    def cor_amarelo(p):
        return cor_gradiente(
            p, "coral_amarelo", "coral_amarelo_luz", "coral_amarelo_esc",
            y_ao_max=0.22, y_luz_ref=0.72,
            forca_ao=0.55, forca_luz=0.52, variacao=0.055,
        )

    # 6 pratos ondulados em camadas escalonadas (6 × esfera 8×3 = 6 × 32 = 192 tri)
    pratos = (
        ((0.00, 0.12, 0.00), (0.48, 0.075, 0.44), (0.05, 0.0, -0.04), 0.2),
        ((-0.24, 0.26, 0.18), (0.38, 0.065, 0.34), (0.12, 0.4, 0.14), 1.3),
        ((0.26, 0.30, -0.14), (0.36, 0.065, 0.34), (-0.10, -0.3, -0.14), 2.5),
        ((0.04, 0.44, 0.06), (0.34, 0.060, 0.32), (0.08, 0.8, -0.06), 3.7),
        ((-0.14, 0.56, -0.16), (0.26, 0.052, 0.24), (-0.12, 1.2, 0.10), 4.9),
        ((0.14, 0.64, 0.12), (0.22, 0.048, 0.20), (0.08, -0.9, -0.08), 5.8),
    )
    for centro, esc, rot, fase in pratos:
        def deform_prato(lx, ly, lz, f=fase):
            ang = math.atan2(lz, lx)
            borda = 1.0 + 0.16 * math.sin(4.0 * ang + f) + 0.08 * math.cos(3.0 * ang - f)
            onda_y = 0.22 * math.sin(3.0 * ang + f) * math.hypot(lx, lz)
            return lx * borda, ly + onda_y, lz * borda

        adicionar_esfera(m, centro, esc, cor_amarelo, lados=8, faixas=3, deform_fn=deform_prato, rot_euler=rot)

    # Pedestal central calcário (esfera 6×3 = 24 tri)
    adicionar_esfera(
        m, (0.0, 0.24, 0.0), (0.20, 0.26, 0.18),
        lambda p: cor_gradiente(p, "coral_amarelo_esc", "coral_amarelo", "pedra_fenda", 0.18, 0.45),
        lados=6, faixas=3,
    )

    m.assentar_base()
    return m


# ==================== 27-28. Algas (Alga_A, Alga_B — fitas verticais p/ shader) ====================


def _adicionar_fita_alga(m, base_xz, altura, larg_base, larg_topo, n_niveis, ang_y, curva_amp, cor_fn):
    """Fita vertical fechada (manifold) segmentada em Y para ondular no shader."""
    bx, bz = base_xz
    ca, sa = math.cos(ang_y), math.sin(ang_y)
    # Vetor largura = (ca, 0, sa), normal da espessura = (-sa, 0, ca)
    esp = 0.012
    gf, gt = [], []
    for r in range(n_niveis):
        t = r / (n_niveis - 1)
        y = t * altura
        larg = larg_base * (1.0 - t) + larg_topo * t
        # Leve curvatura em S ao longo da altura para silhueta natural
        desvio_n = curva_amp * math.sin(t * math.pi * 1.35) * (t ** 0.8)
        cx = bx - sa * desvio_n
        cz = bz + ca * desvio_n
        lf, lt = [], []
        for s_l in (-0.5, 0.5):
            px = cx + ca * (larg * s_l)
            pz = cz + sa * (larg * s_l)
            lf.append((px - sa * (esp * 0.5), y, pz + ca * (esp * 0.5)))
            lt.append((px + sa * (esp * 0.5), y, pz - ca * (esp * 0.5)))
        gf.append(lf)
        gt.append(lt)
    adicionar_grade_espessa(m, gf, gt, cor_fn)


def alga_a():
    """Tufo alto de 3 fitas verticais de kelp verde-oliva (~1.75 m, <=150 tri)."""
    m = MalhaIlhaPirata("Alga_A", suavizar=True, angulo_vivo=48.0)

    def cor_alga(p):
        return cor_gradiente(
            p, "alga_base", "alga_luz", "alga_esc",
            y_ao_max=0.45, y_luz_ref=1.75,
            forca_ao=0.62, forca_luz=0.52, variacao=0.05,
        )

    # 3 fitas altas (5 níveis × 2 col = 36 tri cada -> 108 tri)
    _adicionar_fita_alga(m, (-0.08, 0.04), 1.75, 0.16, 0.045, 5, 0.25, 0.18, cor_alga)
    _adicionar_fita_alga(m, (0.10, -0.04), 1.48, 0.15, 0.042, 5, 2.25, 0.16, cor_alga)
    _adicionar_fita_alga(m, (0.00, 0.10), 1.24, 0.14, 0.040, 5, 4.35, 0.15, cor_alga)

    # Pequena pedra de fixação na base (prisma 5 lados = 16 tri)
    cont = poligono_regular_xz(0.0, 0.02, 0.18, 5, 0.4, irreq=0.14)
    adicionar_prisma_y(
        m, cont, 0.00, 0.09,
        lambda p: cor_gradiente(p, "pedra_sombra", "pedra_media", "pedra_fenda", 0.05, 0.12),
        escala_topo=0.68,
    )

    m.assentar_base()
    return m


def alga_b():
    """Tufo médio de 4 fitas largas verde-oliva em leque (~1.12 m, <=150 tri)."""
    m = MalhaIlhaPirata("Alga_B", suavizar=True, angulo_vivo=48.0)

    def cor_alga(p):
        return cor_gradiente(
            p, "alga_base", "alga_luz", "alga_esc",
            y_ao_max=0.35, y_luz_ref=1.15,
            forca_ao=0.62, forca_luz=0.50, variacao=0.055,
        )

    # 4 fitas médias (4 níveis × 2 col = 28 tri cada -> 112 tri)
    _adicionar_fita_alga(m, (-0.12, 0.06), 1.12, 0.17, 0.050, 4, 0.40, 0.16, cor_alga)
    _adicionar_fita_alga(m, (0.12, 0.08), 0.96, 0.16, 0.048, 4, 1.95, 0.15, cor_alga)
    _adicionar_fita_alga(m, (-0.08, -0.10), 0.88, 0.16, 0.045, 4, 3.55, 0.14, cor_alga)
    _adicionar_fita_alga(m, (0.10, -0.08), 1.04, 0.15, 0.045, 4, 5.10, 0.15, cor_alga)

    # Pedra de base (16 tri)
    cont = poligono_regular_xz(0.0, 0.0, 0.20, 5, 0.9, irreq=0.12)
    adicionar_prisma_y(
        m, cont, 0.00, 0.08,
        lambda p: cor_gradiente(p, "pedra_sombra", "pedra_media", "pedra_fenda", 0.04, 0.10),
        escala_topo=0.70,
    )

    m.assentar_base()
    return m


# ==================== 29. Concha ====================


def concha():
    """Concha vieira estilizada em leque com nervuras facetadas (pivô base, <=80 tri)."""
    m = MalhaIlhaPirata("Concha", suavizar=False)

    # Leque espesso 3 linhas radiais × 5 colunas angulares (56 tri)
    raios = (0.048, 0.165, 0.290)
    angulos = (-1.05, -0.52, 0.00, 0.52, 1.05)
    gf, gt = [], []
    for r_idx, rad in enumerate(raios):
        lf, lt = [], []
        for c_idx, ang in enumerate(angulos):
            # Nervuras radiais alternadas (altas nos índices pares, fundas nos ímpares)
            nervura = 0.018 if (c_idx % 2 == 0) else -0.006
            bojo = 0.058 * math.sin((r_idx + 0.35) / 2.6 * math.pi)
            y_cima = 0.022 + bojo + nervura * (0.35 + 0.65 * (r_idx / 2.0))
            esp = 0.022 if r_idx == 0 else (0.018 if r_idx == 1 else 0.012)
            x = rad * math.sin(ang)
            z = rad * math.cos(ang) - 0.13
            lf.append((x, y_cima, z))
            lt.append((x, max(0.004, y_cima - esp), z))
        gf.append(lf)
        gt.append(lt)

    def cor_concha(p):
        t_z = max(0.0, min(1.0, (p[2] + 0.13) / 0.30))
        if t_z < 0.40:
            rgb = misturar_rgb("concha_rosa", "concha_base", t_z / 0.40)
        else:
            rgb = misturar_rgb("concha_base", "concha_luz", (t_z - 0.40) / 0.60 * 0.85)
        if p[1] < 0.024:
            rgb = misturar_rgb("concha_sombra", "concha_base", 0.45)
        delta = ruido_vertice(p, 0.03)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    adicionar_grade_espessa(m, gf, gt, cor_concha)

    # Orelhas / charneira na base da concha (12 tri -> total 68 tri <= 80)
    adicionar_caixa(m, (0.0, 0.022, -0.105), (0.145, 0.026, 0.048), cor_fixa("concha_rosa"))

    m.assentar_base()
    return m


# ==================== 30. PalmeiraTorta ====================


def _adicionar_fronde_palmeira(m, pontos_eixo, larguras, cor_fn):
    """Fronde de palmeira fechada (manifold) com dobra em V (30 tri para 5 pontos)."""
    n = len(pontos_eixo)
    assert n >= 3
    vecs = [Vector(p) for p in pontos_eixo]
    # Direção horizontal principal da fronde para calcular o eixo lateral estável
    dir_h = Vector((vecs[-1].x - vecs[0].x, 0.0, vecs[-1].z - vecs[0].z))
    if dir_h.length < 1e-4:
        dir_h = Vector((0.0, 0.0, 1.0))
    dir_h.normalize()
    lat = Vector((-dir_h.z, 0.0, dir_h.x))

    vertices = []
    cores = []
    n_sec = n - 1
    for i in range(n_sec):
        t = i / (n - 1)
        p = vecs[i]
        w = larguras[i]
        esp_c = 0.028 * (1.0 - 0.55 * t)
        esp_b = 0.022 * (1.0 - 0.55 * t)
        queda = w * 0.24  # dobra em V característica de folha de coqueiro!
        sec = (
            tuple(p + Vector((0.0, esp_c, 0.0))),
            tuple(p + lat * w + Vector((0.0, -queda, 0.0))),
            tuple(p + Vector((0.0, -esp_b, 0.0))),
            tuple(p - lat * w + Vector((0.0, -queda, 0.0))),
        )
        for v in sec:
            vertices.append(v)
            cores.append(cor_fn(v, t))

    idx_ponta = len(vertices)
    ponta = tuple(vecs[-1])
    vertices.append(ponta)
    cores.append(cor_fn(ponta, 1.0))

    faces = [(0, 3, 2, 1)]
    for i in range(n_sec - 1):
        a0 = i * 4
        a1 = (i + 1) * 4
        for j in range(4):
            k = (j + 1) % 4
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
    ult = (n_sec - 1) * 4
    for j in range(4):
        k = (j + 1) % 4
        faces.append((ult + j, ult + k, idx_ponta))

    m.juntar_cores_vertice(vertices, faces, cores)


def palmeira_torta():
    """Palmeira inclinada de praia (~6.4 m alt, arco elegante, cocos e 9 frondes, <=600 tri)."""
    m = MalhaIlhaPirata("PalmeiraTorta", suavizar=True, angulo_vivo=42.0)

    def cor_tronco(p, t=0.0, ang=0.0):
        # Anéis claros/escuros característicos de tronco de coqueiro
        anel = 0.075 * math.sin(t * math.pi * 14.0)
        c = cor_gradiente(
            p, "tronco_palm", "tronco_palm_luz", "tronco_palm_esc",
            y_ao_max=1.10, y_luz_ref=6.0,
            forca_ao=0.58, forca_luz=0.42, variacao=0.045,
        )[:3]
        return quantizar_cor(tuple(v * (1.0 + anel) for v in c))

    def cor_folha(p, t_f=0.0):
        rgb = misturar_rgb("folha_palm_esc", "folha_palm_luz", 0.25 + 0.65 * t_f)
        if p[1] < 5.3:
            rgb = misturar_rgb("folha_palm_esc", "folha_palm", 0.55)
        delta = ruido_vertice(p, 0.05)
        return quantizar_cor((rgb[0] * (1.0 + delta), rgb[1] * (1.0 + delta), rgb[2] * (1.0 + delta)))

    # 1. Tronco bem inclinado em arco natural sobre a praia (8 anéis × 7 lados = 112 tri)
    tronco_pts = [
        (0.00, 0.04, 0.00),
        (0.06, 0.85, 0.26),
        (0.16, 1.72, 0.66),
        (0.28, 2.60, 1.15),
        (0.38, 3.48, 1.65),
        (0.45, 4.34, 2.08),
        (0.49, 5.16, 2.38),
        (0.50, 5.88, 2.52),
    ]
    tronco_r = [0.34, 0.29, 0.26, 0.23, 0.20, 0.18, 0.16, 0.14]

    def aneis_tronco(t_curva, ang):
        return 1.0 + 0.055 * math.sin(t_curva * math.pi * 14.0)

    adicionar_tubo(m, tronco_pts, tronco_r, cor_tronco, lados=7, fechar_polos=True, ondulacao_fn=aneis_tronco)

    # Base alargada / raízes na areia (esfera achatada 7×3 = 28 tri)
    adicionar_esfera(m, (0.02, 0.14, 0.04), (0.48, 0.20, 0.48), lambda p: cor_tronco(p, 0.0), lados=7, faixas=3)

    # 2. 3 cocos agrupados sob o topo da palmeira (3 × esfera 6×3 = 72 tri)
    tx, ty, tz = tronco_pts[-1]
    cor_coco = lambda p: cor_gradiente(p, "coco_base", "tronco_palm_luz", "coco_esc", 0.10, 0.25, y_base=ty - 0.35)
    for dx, dy, dz in ((0.14, -0.22, 0.14), (-0.15, -0.26, 0.10), (0.02, -0.24, -0.16)):
        adicionar_esfera(m, (tx + dx, ty + dy, tz + dz), (0.125, 0.145, 0.125), cor_coco, lados=6, faixas=3)

    # 3. 9 frondes arqueadas (3 altas + 6 médias/caídas; 9 × 30 = 270 tri)
    # Total estimado: 112 + 28 + 72 + 270 = 482 tri (<= 600!)
    frondes_cfg = (
        # (ang_graus, comp, subida_max, queda_ponta, largura_max)
        (10.0, 2.55, 0.58, -0.82, 0.44),
        (68.0, 2.40, 0.52, -0.76, 0.42),
        (132.0, 2.35, 0.48, -0.78, 0.42),
        (195.0, 2.25, 0.55, -0.68, 0.40),
        (252.0, 2.45, 0.50, -0.75, 0.42),
        (312.0, 2.50, 0.56, -0.80, 0.44),
        # 3 frondes mais altas formando o cocuruto
        (38.0, 1.95, 0.92, -0.18, 0.36),
        (162.0, 1.88, 0.88, -0.22, 0.35),
        (282.0, 1.92, 0.90, -0.20, 0.36),
    )
    for ang_deg, comp, sub, queda, wmax in frondes_cfg:
        rad = math.radians(ang_deg)
        dx, dz = math.sin(rad), math.cos(rad)
        pts = [
            (tx, ty + 0.02, tz),
            (tx + dx * comp * 0.28, ty + sub * 0.85, tz + dz * comp * 0.28),
            (tx + dx * comp * 0.58, ty + sub, tz + dz * comp * 0.58),
            (tx + dx * comp * 0.84, ty + sub * 0.35 + queda * 0.45, tz + dz * comp * 0.84),
            (tx + dx * comp, ty + queda, tz + dz * comp),
        ]
        largs = (0.14, wmax * 0.85, wmax, wmax * 0.62, 0.04)
        _adicionar_fronde_palmeira(m, pts, largs, cor_folha)

    m.assentar_base()
    return m


# ==================== 31. Caveira ====================


def caveira():
    """Caveira decorativa pirata low-poly (alt ~0.27 m, frente +Z, pivô base, <=120 tri)."""
    m = MalhaIlhaPirata("Caveira", suavizar=False)

    def cor_osso(p):
        return cor_gradiente(
            p, "osso_base", "osso_luz", "osso_sombra",
            y_ao_max=0.09, y_luz_ref=0.27,
            forca_ao=0.55, forca_luz=0.48, variacao=0.04,
        )

    # 1. Calota craniana facetada (esfera 8×4 deformada = 48 tri)
    def forma_cranio(lx, ly, lz):
        # Ligeiramente mais estreita nas têmporas e mais alongada para trás
        est = 0.88 if lz > 0.2 else 1.02
        ach_base = 0.72 if ly < -0.35 else 1.0
        return lx * est * ach_base, ly, lz * (1.08 if lz < 0 else 0.96)

    adicionar_esfera(m, (0.0, 0.165, -0.015), (0.115, 0.115, 0.125), cor_osso, lados=8, faixas=4, deform_fn=forma_cranio)

    # 2. Maxilar superior + dentes salientes na frente (+Z; 12 tri)
    adicionar_caixa(m, (0.0, 0.052, 0.068), (0.112, 0.072, 0.078), cor_osso)

    # 3. 2 órbitas oculares escuras bem legíveis (2 × 12 = 24 tri)
    c_esc = cor_fixa("osso_esc")
    adicionar_caixa(m, (-0.044, 0.132, 0.096), (0.044, 0.044, 0.032), c_esc, (0.0, -0.18, 0.08))
    adicionar_caixa(m, (0.044, 0.132, 0.096), (0.044, 0.044, 0.032), c_esc, (0.0, 0.18, -0.08))

    # 4. Cavidade nasal triangular escura (prisma 3 lados em Z = 8 tri)
    nariz_xz = ((-0.018, 0.085), (0.018, 0.085), (0.000, 0.112))
    adicionar_prisma_y(m, nariz_xz, 0.074, 0.112, c_esc, escala_topo=0.25)

    # 5. Sulco escuro dos dentes na frente do maxilar (12 tri -> total 48+12+24+8+12 = 104 tri <= 120!)
    adicionar_caixa(m, (0.0, 0.044, 0.104), (0.082, 0.014, 0.014), c_esc)

    m.assentar_base()
    return m


# ==================== 32. BandeiraRasgada ====================


def bandeira_rasgada():
    """Bandeira pirata rasgada num mastro cravado em pedras (~3.7 m alt, <=300 tri)."""
    m = MalhaIlhaPirata("BandeiraRasgada", suavizar=False)
    cor_mad = _cor_madeira_naufragio
    cor_ped = _cor_pedra_forte(0.45, fase_musgo=1.9, forca_musgo=0.35)

    # 1. Mastro torto inclinado levemente para frente (+Z; 5 anéis × 6 lados = 56 tri)
    pts_mastro = [
        (0.00, 0.00, 0.00),
        (0.02, 0.95, 0.06),
        (0.04, 1.92, 0.12),
        (0.05, 2.88, 0.16),
        (0.06, 3.68, 0.19),
    ]
    adicionar_tubo(m, pts_mastro, [0.085, 0.075, 0.066, 0.058, 0.048], cor_mad, lados=6, fechar_polos=False)

    # 3 pedras segurando a base + nó de corda (4 × 12 = 48 tri)
    adicionar_caixa(m, (-0.18, 0.14, 0.12), (0.34, 0.28, 0.30), cor_ped, (0.10, 0.42, -0.12))
    adicionar_caixa(m, (0.20, 0.12, -0.10), (0.32, 0.24, 0.28), cor_ped, (-0.08, -0.35, 0.10))
    adicionar_caixa(m, (0.02, 0.11, -0.22), (0.30, 0.22, 0.26), cor_ped, (0.12, 0.22, 0.08))
    adicionar_caixa(m, (0.05, 3.38, 0.18), (0.15, 0.12, 0.15), _cor_corda)

    # 2. Pano pirata rasgado estendendo em -Z (3 × 4 grade espessa = 44 tri)
    comp = 1.48
    alt = 0.88
    y_topo = 3.52
    z_mastro = 0.14
    esp = 0.024

    def onda_x(z):
        u = max(0.0, min(1.0, (z_mastro - z) / comp))
        return 0.05 + 0.095 * math.sin(u * math.pi * 1.55) * (0.2 + 0.8 * u)

    r_n, c_n = 3, 4
    gf, gt = [], []
    for r in range(r_n):
        v = r / (r_n - 1)
        # Borda inferior mais curta/rasgada que a superior
        comp_linha = comp * (0.76 if r == 0 else (0.94 if r == 1 else 1.00))
        lf, lt = [], []
        for c in range(c_n):
            u = c / (c_n - 1)
            z = z_mastro - u * comp_linha
            y = (y_topo - alt) + v * alt - 0.10 * (u ** 1.6)
            ox = onda_x(z)
            lf.append((ox + esp * 0.5, y, z))
            lt.append((ox - esp * 0.5, y, z))
        gf.append(lf)
        gt.append(lt)

    def cor_pano(p):
        u = max(0.0, min(1.0, (z_mastro - p[2]) / comp))
        dobra = math.cos(u * math.pi * 1.55) * 0.5 + 0.5
        rgb = misturar_rgb("pano_pirata_esc", "pano_pirata_luz", 0.30 + 0.55 * dobra)
        return quantizar_cor(rgb)

    adicionar_grade_espessa(m, gf, gt, cor_pano)

    # 3 tiras rasgadas penduradas na ponta da bandeira (3 × 12 = 36 tri)
    adicionar_caixa(m, (onda_x(-1.42), y_topo - 0.18, -1.46), (0.024, 0.16, 0.44), cor_fixa("pano_pirata"), (-0.18, 0.15, 0.0))
    adicionar_caixa(m, (onda_x(-1.32), y_topo - 0.46, -1.36), (0.024, 0.14, 0.36), cor_fixa("pano_pirata_esc"), (-0.28, -0.18, 0.0))
    adicionar_caixa(m, (onda_x(-1.05), y_topo - 0.78, -1.08), (0.024, 0.15, 0.32), cor_fixa("pano_pirata"), (-0.36, 0.12, 0.0))

    # 3. Caveira + ossos cruzados estilizados em AMBOS os lados da bandeira (2 × 36 = 72 tri)
    zc, yc = z_mastro - 0.62, y_topo - 0.44
    c_osso = cor_fixa("osso_luz")
    c_osso_l = cor_fixa("osso_base")

    def _ret_zy(cz, cy, larg, alt_r, ang):
        ca, sa = math.cos(ang), math.sin(ang)
        hw, hh = larg * 0.5, alt_r * 0.5
        return [(cz + dz * ca - dy * sa, cy + dz * sa + dy * ca) for dz, dy in ((-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh))]

    osso1 = _ret_zy(zc, yc - 0.06, 0.62, 0.068, math.radians(28.0))
    osso2 = _ret_zy(zc, yc - 0.06, 0.62, 0.068, math.radians(-28.0))
    cranio = [(zc - 0.14, yc - 0.02), (zc + 0.14, yc - 0.02), (zc + 0.15, yc + 0.22), (zc - 0.15, yc + 0.22)]
    for lado in (-1.0, 1.0):
        dx0, dx1 = (0.010, 0.024) if lado > 0 else (-0.024, -0.010)
        adicionar_prisma_x(m, osso1, dx0, dx1, c_osso, c_osso_l, onda_x)
        adicionar_prisma_x(m, osso2, dx0, dx1, c_osso, c_osso_l, onda_x)
        adicionar_prisma_x(m, cranio, dx0, dx1, c_osso, c_osso_l, onda_x)

    m.assentar_base()
    return m


# ==================== 33. BarrilQuebrado ====================


def barril_quebrado():
    """Barril de madeira úmida partido/estilhaçado com aro enferrujado torto (<=200 tri)."""
    m = MalhaIlhaPirata("BarrilQuebrado", suavizar=False)
    cor_mad = _cor_madeira_naufragio
    cor_fer = _cor_ferro_enferrujado(0.0, 0.80, qtd_ferrugem=0.72, fase=0.7)

    # 1. Fundo circular de madeira escura (prisma 7 lados = 24 tri)
    cont_fundo = poligono_regular_xz(0.0, 0.0, 0.265, 7)
    adicionar_prisma_y(m, cont_fundo, 0.00, 0.065, lambda p: cor_fixa("mad_encharcada", ruido_vertice(p, 0.05)))

    # 2. 7 aduelas verticais em volta do barril — 3 inteiras, 2 quebradas no meio, 2 bem baixas! (84 tri)
    alturas_aduelas = (0.78, 0.74, 0.56, 0.34, 0.26, 0.48, 0.76)
    inclinacoes = (0.04, -0.05, 0.12, 0.24, -0.18, 0.15, -0.04)
    for i, (alt_a, incl) in enumerate(zip(alturas_aduelas, inclinacoes)):
        ang = math.tau * i / 7.0
        r_ad = 0.275
        ax = r_ad * math.cos(ang)
        az = r_ad * math.sin(ang)
        adicionar_caixa(
            m, (ax, alt_a * 0.5 + 0.02, az), (0.058, alt_a, 0.225),
            cor_mad, (0.0, -ang, incl),
        )

    # 3. 1 aro de ferro enferrujado intacto embaixo (toro 7 lados × 3 seção = 42 tri)
    secao_aro = ((0.295, -0.038), (0.332, 0.0), (0.295, 0.038))
    adicionar_anel_fechado(m, secao_aro, 7, cor_fer, centro=(0.0, 0.22, 0.0))

    # 4. 2 tábuas quebradas caídas no chão ao lado + 1 pedaço de aro torto (36 tri -> total 186 tri <= 200!)
    adicionar_caixa(m, (0.44, 0.04, 0.22), (0.18, 0.045, 0.54), cor_fixa("lasca_velha"), (0.04, 0.62, 0.08))
    adicionar_caixa(m, (0.36, 0.04, -0.26), (0.16, 0.045, 0.48), cor_mad, (-0.05, -0.45, -0.06))
    adicionar_caixa(m, (-0.08, 0.56, 0.29), (0.46, 0.055, 0.038), cor_fer, (0.12, 0.28, -0.26))

    m.assentar_base()
    return m


# ==================== 34. CordaEnrolada ====================


def corda_enrolada():
    """Rolo rústico de corda náutica enrolada em espiral de 2 camadas (pivô base, <=150 tri)."""
    m = MalhaIlhaPirata("CordaEnrolada", suavizar=True, angulo_vivo=45.0)

    # Espiral orgânica contínua de 13 pontos × 5 lados = 130 tri (<= 150!)
    # Faz ~2 voltas subindo levemente e deixa a ponta solta repousando por fora.
    pontos = []
    n_pts = 13
    for i in range(n_pts):
        t = i / (n_pts - 1)
        if i < n_pts - 2:
            ang = t * math.tau * 2.15
            raio = 0.25 - 0.065 * t + 0.012 * math.sin(ang * 2.0)
            y = 0.044 + 0.068 * t + 0.006 * math.cos(ang * 3.0)
            pontos.append((raio * math.cos(ang), y, raio * math.sin(ang)))
        elif i == n_pts - 2:
            # Ponta passando por cima da borda
            pontos.append((0.24, 0.115, 0.12))
        else:
            # Ponta solta descansando no chão
            pontos.append((0.36, 0.042, 0.22))

    raios = [0.044] * (n_pts - 1) + [0.036]
    adicionar_tubo(m, pontos, raios, _cor_corda, lados=5, fechar_polos=True)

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
    assert len(dados.materials) == 1 and dados.materials[0].name == NOME_MATERIAL, obj.name + ": material inválido"
    assert dados.color_attributes.active_color is not None, obj.name + ": sem atributo de cor"

    # No Blender, Z corresponde ao Y (vertical) do Unity.
    ys_unity = [v.co.z for v in dados.vertices]
    xs_unity = [v.co.x for v in dados.vertices]
    min_y = min(ys_unity)

    if obj.name in OBJETOS_BASE_ZERO:
        assert abs(min_y) < 0.012, f"{obj.name}: base fora de y=0 (min_y={min_y:.4f})"

    if obj.name in ("RuinaMuro_A", "RuinaMuro_B", "RuinaArco"):
        larg_x = max(xs_unity) - min(xs_unity)
        assert abs(larg_x - 4.0) < 0.06, f"{obj.name}: largura de encaixe fora de 4.0 m ({larg_x:.3f})"

    if obj.name == "Cofre_Porta":
        assert min(xs_unity) >= -0.05 and max(xs_unity) > 0.72, "Cofre_Porta: pivô fora da dobradiça esquerda"

    if obj.name.startswith("Cofre_Disco_"):
        meio_x = 0.5 * (min(xs_unity) + max(xs_unity))
        assert abs(meio_x) < 0.01, f"{obj.name}: pivô fora do centro ({meio_x:.4f})"

    if obj.name == "Alavanca_Haste":
        assert min_y < 0.0 and max(ys_unity) > 0.65, "Alavanca_Haste: pivô fora do eixo de rotação"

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
    sombra.curvature_ridge_factor = 0.7
    sombra.curvature_valley_factor = 0.35
    sombra.show_specular_highlight = False
    sombra.background_type = "WORLD"
    cena.world.color = (0.50, 0.75, 0.86)
    cena.display.render_aa = "32"

    dados_cam = bpy.data.cameras.new("Camera_Previas_IlhaPirata")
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

    # 1) ilha_pirata_naufragio.png — Proa e Popa partidas na praia + palmeira, bandeira e props
    esconder_todos()
    copias = [
        _clonar(por_nome["NavioNaufragado_Popa"], "R_Popa", (-5.2, 0.6, 0.0), (0.0, 0.0, math.radians(-78.0))),
        _clonar(por_nome["NavioNaufragado_Proa"], "R_Proa", (4.8, -0.4, 0.0), (0.0, 0.0, math.radians(-105.0))),
        _clonar(por_nome["PalmeiraTorta"], "R_Palm", (-9.6, 3.8, 0.0), (0.0, 0.0, math.radians(-50.0))),
        _clonar(por_nome["BandeiraRasgada"], "R_Band", (0.2, -3.4, 0.0), (0.0, 0.0, math.radians(65.0))),
        _clonar(por_nome["BarrilQuebrado"], "R_Barril", (-1.8, -4.0, 0.0), (0.0, 0.0, 0.4)),
        _clonar(por_nome["CordaEnrolada"], "R_Corda", (-0.6, -4.2, 0.0), (0.0, 0.0, -0.3)),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1150
    camera.location = (0.8, -26.0, 13.5)
    apontar(camera, (0.2, 0.2, 2.2))
    dados_cam.ortho_scale = 23.5
    cena.render.filepath = str(PREVIAS / "ilha_pirata_naufragio.png")
    print("Renderizando ilha_pirata_naufragio.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 2) ilha_pirata_forte.png — Muro A + Arco + Muro B encaixados (4.0 m) + TorreForte + CanhaoVelho
    esconder_todos()
    copias = [
        _clonar(por_nome["RuinaMuro_A"], "R_MuroA", (-4.0, 0.0, 0.0)),
        _clonar(por_nome["RuinaArco"], "R_Arco", (0.0, 0.0, 0.0)),
        _clonar(por_nome["RuinaMuro_B"], "R_MuroB", (4.0, 0.0, 0.0)),
        _clonar(por_nome["TorreForte"], "R_Torre", (8.6, 0.8, 0.0), (0.0, 0.0, math.radians(-18.0))),
        _clonar(por_nome["CanhaoVelho"], "R_Canhao", (-2.6, -2.8, 0.0), (0.0, 0.0, math.radians(-24.0))),
        _clonar(por_nome["BandeiraRasgada"], "R_BandF", (5.8, -2.2, 0.0), (0.0, 0.0, math.radians(78.0))),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (2.6, -22.0, 8.8)
    apontar(camera, (2.2, 0.0, 2.4))
    dados_cam.ortho_scale = 18.8
    cena.render.filepath = str(PREVIAS / "ilha_pirata_forte.png")
    print("Renderizando ilha_pirata_forte.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 3) ilha_pirata_puzzles.png — Cofre fechado e aberto (com 3 discos), Alavancas, MesaMapa com 3 pedaços
    esconder_todos()
    copias = []

    def montar_cofre(prefixo, pos_bl, rot_z_bl, ang_porta_deg, angs_discos_deg):
        corpo = _clonar(por_nome["Cofre_Corpo"], prefixo + "_Corpo", pos_bl, (0.0, 0.0, rot_z_bl))
        porta = _clonar(
            por_nome["Cofre_Porta"], prefixo + "_Porta",
            para_blender(ENCAIXE_COFRE_PORTA), (0.0, 0.0, math.radians(ang_porta_deg)), parent=corpo,
        )
        d1 = _clonar(
            por_nome["Cofre_Disco_1"], prefixo + "_D1",
            para_blender(ENCAIXE_COFRE_DISCO_1), (0.0, math.radians(angs_discos_deg[0]), 0.0), parent=porta,
        )
        d2 = _clonar(
            por_nome["Cofre_Disco_2"], prefixo + "_D2",
            para_blender(ENCAIXE_COFRE_DISCO_2), (0.0, math.radians(angs_discos_deg[1]), 0.0), parent=porta,
        )
        d3 = _clonar(
            por_nome["Cofre_Disco_3"], prefixo + "_D3",
            para_blender(ENCAIXE_COFRE_DISCO_3), (0.0, math.radians(angs_discos_deg[2]), 0.0), parent=porta,
        )
        copias.extend([corpo, porta, d1, d2, d3])

    # Cofre fechado à esquerda e aberto (-105°) ao lado
    montar_cofre("CF", (-2.45, 0.2, 0.0), math.radians(-18.0), 0.0, (0.0, 90.0, -60.0))
    montar_cofre("CA", (-0.95, 0.2, 0.0), math.radians(16.0), -105.0, (45.0, -120.0, 150.0))

    # Duas alavancas (desligada -35° e ligada +35°)
    al1_b = _clonar(por_nome["Alavanca_Base"], "Al1_B", (0.35, -0.4, 0.0), (0.0, 0.0, math.radians(-22.0)))
    al1_h = _clonar(por_nome["Alavanca_Haste"], "Al1_H", para_blender(ENCAIXE_ALAVANCA_HASTE), (math.radians(-35.0), 0.0, 0.0), parent=al1_b)
    al2_b = _clonar(por_nome["Alavanca_Base"], "Al2_B", (1.15, -0.4, 0.0), (0.0, 0.0, math.radians(-22.0)))
    al2_h = _clonar(por_nome["Alavanca_Haste"], "Al2_H", para_blender(ENCAIXE_ALAVANCA_HASTE), (math.radians(35.0), 0.0, 0.0), parent=al2_b)
    copias.extend([al1_b, al1_h, al2_b, al2_h])

    # MesaMapa com os 3 pedaços encaixados na moldura
    mesa = _clonar(por_nome["MesaMapa"], "R_Mesa", (2.65, 0.2, 0.0), (0.0, 0.0, math.radians(18.0)))
    mp_a = _clonar(por_nome["PedacoMapa_A"], "R_MpA", para_blender(ENCAIXE_MAPA_A), parent=mesa)
    mp_b = _clonar(por_nome["PedacoMapa_B"], "R_MpB", para_blender(ENCAIXE_MAPA_B), parent=mesa)
    mp_c = _clonar(por_nome["PedacoMapa_C"], "R_MpC", para_blender(ENCAIXE_MAPA_C), parent=mesa)
    copias.extend([mesa, mp_a, mp_b, mp_c])

    # 3 pedaços de mapa separados na frente (inclinados para a câmera ler o recorte e o X!)
    copias.extend([
        _clonar(por_nome["PedacoMapa_A"], "R_SoltoA", (1.85, -1.65, 0.26), (math.radians(52.0), 0.0, 0.0), 1.35),
        _clonar(por_nome["PedacoMapa_B"], "R_SoltoB", (2.45, -1.65, 0.26), (math.radians(52.0), 0.0, 0.0), 1.35),
        _clonar(por_nome["PedacoMapa_C"], "R_SoltoC", (3.05, -1.65, 0.26), (math.radians(52.0), 0.0, 0.0), 1.35),
    ])

    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1080
    camera.location = (0.4, -12.0, 5.2)
    apontar(camera, (0.4, -0.2, 0.55))
    dados_cam.ortho_scale = 7.4
    cena.render.filepath = str(PREVIAS / "ilha_pirata_puzzles.png")
    print("Renderizando ilha_pirata_puzzles.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 4) ilha_pirata_submerso.png — Destroços, Baú fechado e aberto, Âncora, Corais, Algas e Concha
    esconder_todos()
    cena.world.color = (0.34, 0.62, 0.72)  # azul-esverdeado suave de baía rasa
    bau_f_b = _clonar(por_nome["BauSubmerso_Base"], "BF_B", (-1.15, -1.4, 0.0), (0.0, 0.0, 0.28))
    bau_f_t = _clonar(por_nome["BauSubmerso_Tampa"], "BF_T", para_blender(ENCAIXE_BAU_SUB_TAMPA), (0.0, 0.0, 0.0), parent=bau_f_b)
    bau_a_b = _clonar(por_nome["BauSubmerso_Base"], "BA_B", (0.35, -1.4, 0.0), (0.0, 0.0, -0.32))
    bau_a_t = _clonar(por_nome["BauSubmerso_Tampa"], "BA_T", para_blender(ENCAIXE_BAU_SUB_TAMPA), (math.radians(-75.0), 0.0, 0.0), parent=bau_a_b)
    copias = [
        _clonar(por_nome["DestrocoSubmerso_A"], "R_DestA", (-3.6, 1.8, 0.0), (0.0, 0.0, 0.35)),
        _clonar(por_nome["DestrocoSubmerso_B"], "R_DestB", (3.2, 1.6, 0.0), (0.0, 0.0, -0.45)),
        bau_f_b, bau_f_t, bau_a_b, bau_a_t,
        _clonar(por_nome["Ancora"], "R_Anc", (-3.1, -1.5, 0.0), (0.0, 0.0, 0.42)),
        _clonar(por_nome["Coral_A"], "R_CorA", (1.9, -1.3, 0.0), (0.0, 0.0, 0.2)),
        _clonar(por_nome["Coral_B"], "R_CorB", (3.1, -1.4, 0.0), (0.0, 0.0, -0.3)),
        _clonar(por_nome["Coral_C"], "R_CorC", (4.3, -1.3, 0.0), (0.0, 0.0, 0.4)),
        _clonar(por_nome["Alga_A"], "R_AlgA", (-4.8, -0.6, 0.0), (0.0, 0.0, 0.2)),
        _clonar(por_nome["Alga_B"], "R_AlgB", (5.2, -0.6, 0.0), (0.0, 0.0, -0.3)),
        _clonar(por_nome["Concha"], "R_Concha", (1.9, -2.5, 0.0), (0.0, 0.0, 0.35), 2.4),
    ]
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (0.3, -17.5, 7.2)
    apontar(camera, (0.3, 0.2, 0.85))
    dados_cam.ortho_scale = 12.6
    cena.render.filepath = str(PREVIAS / "ilha_pirata_submerso.png")
    print("Renderizando ilha_pirata_submerso.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)

    # 5) ilha_pirata_props.png — Catálogo próximo de Palmeira, Bandeira, Canhão, Barril, Corda, Caveira, Concha
    esconder_todos()
    cena.world.color = (0.50, 0.75, 0.86)
    copias = [
        _clonar(por_nome["PalmeiraTorta"], "P_Palm", (-4.2, 1.0, 0.0), (0.0, 0.0, math.radians(-68.0))),
        _clonar(por_nome["BandeiraRasgada"], "P_Band", (-0.6, 0.8, 0.0), (0.0, 0.0, math.radians(80.0))),
        _clonar(por_nome["CanhaoVelho"], "P_Canh", (1.8, 0.0, 0.0), (0.0, 0.0, math.radians(-38.0))),
        _clonar(por_nome["BarrilQuebrado"], "P_Barr", (3.7, -0.2, 0.0), (0.0, 0.0, 0.4)),
        _clonar(por_nome["CordaEnrolada"], "P_Cord", (4.9, -0.4, 0.0), (0.0, 0.0, -0.3), 1.4),
        _clonar(por_nome["Caveira"], "P_Cav", (3.7, -1.6, 0.0), (0.0, 0.0, math.radians(-22.0)), 2.6),
        _clonar(por_nome["Concha"], "P_Conc", (4.9, -1.6, 0.0), (0.0, 0.0, math.radians(24.0)), 2.4),
    ]
    cena.render.resolution_x = 1920
    cena.render.resolution_y = 1080
    camera.location = (0.4, -15.5, 5.2)
    apontar(camera, (0.4, 0.2, 2.2))
    dados_cam.ortho_scale = 12.2
    cena.render.filepath = str(PREVIAS / "ilha_pirata_props.png")
    print("Renderizando ilha_pirata_props.png", flush=True)
    bpy.ops.render.render(write_still=True)
    limpar(copias)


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

    material = criar_material()

    construtores = (
        navio_naufragado_proa,
        navio_naufragado_popa,
        ruina_muro_a,
        ruina_muro_b,
        ruina_arco,
        torre_forte,
        canhao_velho,
        cofre_corpo,
        cofre_porta,
        cofre_disco_1,
        cofre_disco_2,
        cofre_disco_3,
        alavanca_base,
        alavanca_haste,
        pedaco_mapa_a,
        pedaco_mapa_b,
        pedaco_mapa_c,
        mesa_mapa,
        destroco_submerso_a,
        destroco_submerso_b,
        bau_submerso_base,
        bau_submerso_tampa,
        ancora,
        coral_a,
        coral_b,
        coral_c,
        alga_a,
        alga_b,
        concha,
        palmeira_torta,
        caveira,
        bandeira_rasgada,
        barril_quebrado,
        corda_enrolada,
    )
    objetos = [fn().objeto(material) for fn in construtores]
    bpy.context.view_layer.update()

    contagens = {}
    for obj in objetos:
        contagens[obj.name] = validar(obj)

    # Validação dos limites compostos pedidos
    tri_naufragio = contagens["NavioNaufragado_Proa"] + contagens["NavioNaufragado_Popa"]
    assert tri_naufragio <= 4000, f"NavioNaufragado (Proa+Popa) ultrapassou 4000 tri ({tri_naufragio})"
    print(f"VALIDADO NavioNaufragado completo (Proa + Popa): {tri_naufragio} tri (<= 4000)", flush=True)

    tri_cofre = (
        contagens["Cofre_Corpo"] + contagens["Cofre_Porta"]
        + contagens["Cofre_Disco_1"] + contagens["Cofre_Disco_2"] + contagens["Cofre_Disco_3"]
    )
    assert tri_cofre <= 800, f"Cofre completo ultrapassou 800 tri ({tri_cofre})"
    print(f"VALIDADO Cofre completo (Corpo + Porta + 3 Discos): {tri_cofre} tri (<= 800)", flush=True)

    tri_alavanca = contagens["Alavanca_Base"] + contagens["Alavanca_Haste"]
    assert tri_alavanca <= 250, f"Alavanca completa ultrapassou 250 tri ({tri_alavanca})"
    print(f"VALIDADO Alavanca completa (Base + Haste): {tri_alavanca} tri (<= 250)", flush=True)

    tri_bau_sub = contagens["BauSubmerso_Base"] + contagens["BauSubmerso_Tampa"]
    assert tri_bau_sub <= 400, f"BauSubmerso completo ultrapassou 400 tri ({tri_bau_sub})"
    print(f"VALIDADO BauSubmerso completo (Base + Tampa): {tri_bau_sub} tri (<= 400)", flush=True)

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
