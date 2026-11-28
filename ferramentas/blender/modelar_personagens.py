"""P4-02 a P4-05: sete modelos autorais, sem texturas, Blender 4.5 LTS.

Executar com --background --factory-startup --python-exit-code 1 --python.
Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
Só grava os FBX de Personagens e renders em Arte/Fontes/Previas.
"""

import math
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Personagens"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
PALETA = {
    "pele": "C88F65", "pele_clara": "DDA77B", "pele_sombra": "AF745C",
    "camisa": "729EB9", "bainha": "4D7D9F", "madeira": "D9A56A",
    "madeira_escura": "8A5A34", "corda": "E2C795", "vermelho": "D9473F",
    "metal": "9FB8CF", "costas": "5B7A99", "barriga": "E8EEF2",
    "nadadeira": "466486", "noite": "1B2A55", "branco": "F4FFFF",
    "boca": "633D61", "batata": "C99764", "olhinho": "8A5A34",
}
LIMITES = {"Mao": (1500, 2500), "Gancho": (300, 600), "Vara": (300, 600),
           "Lanca": (200, 400), "Tubarao": (1200, 2000),
           "Batata": (150, 300), "RoloCorda": (150, 300)}


def cor_linear(nome):
    valores = [int(PALETA[nome][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
                 for v in valores) + (1.0,)


def para_blender(p):
    return (p[0], -p[2], p[1])


class Malha:
    def __init__(self, nome):
        self.nome = nome
        self.vertices = []
        self.faces = []
        self.cores = []

    def juntar(self, vertices, faces, cor):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        self.faces.extend(tuple(inicio + i for i in face) for face in faces)
        self.cores.extend([cor] * len(faces) if isinstance(cor, str) else cor)

    def objeto(self, material):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)
        dados.materials.append(material)
        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face, cor in zip(dados.polygons, self.cores):
            for indice in face.loop_indices:
                atributo.data[indice].color = cor_linear(cor)
        dados.color_attributes.active_color = atributo
        # Recalcular a orientação preserva as cores de cada canto.
        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(a.is_manifold for a in bm.edges), self.nome + ": superfície aberta"
        bm.to_mesh(dados)
        bm.free()
        for face in dados.polygons:
            face.use_smooth = True
        dados.set_sharp_from_angle(angle=math.radians(40))
        obj = bpy.data.objects.new(self.nome, dados)
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        triangulos = obj.modifiers.new("Triangulação final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulos.name)
        dados.update()
        return obj


def aneis(m, centros, raios, cor, lados=8, eixo=None):
    """Seções elípticas ao longo de uma linha desenhada; pontas sempre fechadas."""
    vertices = []
    anterior = None
    for i, (centro, raio) in enumerate(zip(centros, raios)):
        tangente = Vector(centros[min(i + 1, len(centros) - 1)]) - Vector(centros[max(0, i - 1)])
        tangente.normalize()
        if anterior is None:
            guia = Vector(eixo or ((0, 0, 1) if abs(tangente.z) < 0.85 else (0, 1, 0)))
            u = tangente.cross(guia).normalized()
        else:
            # Transporta a seção pela curva, evitando giros bruscos de 90°.
            u = anterior.rotation_difference(tangente) @ u
        anterior = tangente.copy()
        v = tangente.cross(u).normalized()
        rx, ry = raio if isinstance(raio, tuple) else (raio, raio)
        for j in range(lados):
            a = 2 * math.pi * j / lados
            vertices.append(tuple(Vector(centro) + u * (rx * math.cos(a)) + v * (ry * math.sin(a))))
    faces = [tuple(reversed(range(lados)))]
    for i in range(len(centros) - 1):
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((i * lados + j, i * lados + k, (i + 1) * lados + k, (i + 1) * lados + j))
    faces.append(tuple((len(centros) - 1) * lados + j for j in range(lados)))
    m.juntar(vertices, faces, cor)


def curva_macia(pontos, raios, quantidade):
    """Catmull-Rom com poucas amostras para arredondar articulações."""
    resultado, grossuras = [], []
    for i in range(quantidade):
        parametro = i / (quantidade - 1) * (len(pontos) - 1)
        indice = min(int(parametro), len(pontos) - 2)
        t = parametro - indice
        p0, p1, p2, p3 = [Vector(pontos[max(0, min(j, len(pontos) - 1))])
                          for j in (indice - 1, indice, indice + 1, indice + 2)]
        resultado.append(tuple(.5 * ((2 * p1) + (-p0 + p2) * t
                          + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)))
        grossuras.append(raios[indice] * (1 - t) + raios[indice + 1] * t)
    return resultado, grossuras


def ovo(m, centro, escala, cor, lados=10, faixas=6, irregular=False):
    vertices = [(centro[0], centro[1] - escala[1], centro[2])]
    for i in range(1, faixas):
        a = -math.pi / 2 + math.pi * i / faixas
        for j in range(lados):
            b = 2 * math.pi * j / lados
            r = 1 + (0.06 * math.sin(3 * b + i * 1.7) if irregular else 0)
            vertices.append((centro[0] + escala[0] * math.cos(a) * math.cos(b) * r,
                             centro[1] + escala[1] * math.sin(a),
                             centro[2] + escala[2] * math.cos(a) * math.sin(b) * r))
    topo = len(vertices)
    vertices.append((centro[0], centro[1] + escala[1], centro[2]))
    faces = []
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, 1 + k, 1 + j))
        for i in range(faixas - 2):
            a = 1 + i * lados
            faces.append((a + j, a + k, a + lados + k, a + lados + j))
        a = 1 + (faixas - 2) * lados
        faces.append((a + j, a + k, topo))
    m.juntar(vertices, faces, cor)


def espiral(m, centro, raio, altura, voltas, espessura, cor="corda", passos=24, lados=5):
    pontos = []
    for i in range(passos + 1):
        a = i / passos * voltas * math.tau
        pontos.append((centro[0] + raio * math.cos(a), centro[1] + altura * (i / passos - .5),
                       centro[2] + raio * math.sin(a)))
    aneis(m, pontos, [espessura] * len(pontos), cor, lados)


# ---------- Mão e antebraço em primeira pessoa (modelo estilizado low-poly) ----------

_CORES_MAO = {
    "pele_base": "DA9F76",
    "pele_luz": "E6B28C",
    "pele_ao": "B57654",
    "pele_unha": "F1D5C1",
    "manga_base": "6C97B2",
    "manga_luz": "81ACC6",
    "manga_sombra": "527A96",
    "bainha": "4D7D9F",
    "bainha_luz": "608FAF",
    "manga_dentro": "2A475E",
}


def _rgb_linear(hex_str):
    valores = [int(hex_str[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in valores)


_RGB_MAO = {nome: _rgb_linear(codigo) for nome, codigo in _CORES_MAO.items()}


def _quantizar_cor(rgb):
    # Múltiplos de 0.004 nunca caem em .xxx5, evitando desvios no round(c, 3) ao reimportar o FBX.
    return tuple(round(max(0.0, min(1.0, c)) * 250.0) / 250.0 for c in rgb) + (1.0,)


def _misturar_mao(nome_a, nome_b, fator):
    t = max(0.0, min(1.0, fator))
    ca, cb = _RGB_MAO[nome_a], _RGB_MAO[nome_b]
    return _quantizar_cor(tuple(a * (1.0 - t) + b * t for a, b in zip(ca, cb)))


def _cor_pele(luz=0.0, ao=0.0, unha=0.0):
    base = _RGB_MAO["pele_base"]
    if luz > 0.0:
        t = min(1.0, luz)
        clara = _RGB_MAO["pele_luz"]
        base = tuple(a * (1.0 - t) + b * t for a, b in zip(base, clara))
    if ao > 0.0:
        t = min(1.0, ao)
        escura = _RGB_MAO["pele_ao"]
        base = tuple(a * (1.0 - t) + b * t for a, b in zip(base, escura))
    if unha > 0.0:
        t = min(1.0, unha)
        alvo = _RGB_MAO["pele_unha"]
        base = tuple(a * (1.0 - t) + b * t for a, b in zip(base, alvo))
    return _quantizar_cor(base)


class _MalhaMao:
    """Malha exclusiva da mão: cor suave por vértice e controle de bordas vivas só na manga."""

    def __init__(self, nome):
        self.nome = nome
        self.vertices = []
        self.cores_vertice = []
        self.faces = []
        self.faces_vivas = []

    def juntar_tubo(self, aneis_pts, aneis_cores, polo_inicio, cor_inicio, polo_fim, cor_fim, bordas_vivas=False):
        """Liga anéis fechados com pólos arredondados nas duas pontas (superfície 100% fechada)."""
        lados = len(aneis_pts[0])
        n_aneis = len(aneis_pts)
        idx_inicio = len(self.vertices)
        self.vertices.append(polo_inicio)
        self.cores_vertice.append(cor_inicio)

        base_aneis = len(self.vertices)
        for pts, cores in zip(aneis_pts, aneis_cores):
            self.vertices.extend(pts)
            self.cores_vertice.extend(cores)

        idx_fim = len(self.vertices)
        self.vertices.append(polo_fim)
        self.cores_vertice.append(cor_fim)

        novas_faces = []
        for j in range(lados):
            k = (j + 1) % lados
            novas_faces.append((idx_inicio, base_aneis + k, base_aneis + j))
        for i in range(n_aneis - 1):
            a0 = base_aneis + i * lados
            a1 = base_aneis + (i + 1) * lados
            for j in range(lados):
                k = (j + 1) % lados
                novas_faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
        ultimo = base_aneis + (n_aneis - 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            novas_faces.append((ultimo + j, ultimo + k, idx_fim))

        self.faces.extend(novas_faces)
        self.faces_vivas.extend([bordas_vivas] * len(novas_faces))

    def objeto(self, material):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)
        dados.materials.append(material)

        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(a.is_manifold for a in bm.edges), self.nome + ": superfície aberta"
        bm.faces.ensure_lookup_table()
        bm.faces.index_update()
        for face in bm.faces:
            face.smooth = True
        limite_vivo = math.radians(32)
        for aresta in bm.edges:
            if any(self.faces_vivas[f.index] for f in aresta.link_faces):
                aresta.smooth = aresta.calc_face_angle(0.0) <= limite_vivo
            else:
                aresta.smooth = True
        bm.to_mesh(dados)
        bm.free()

        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face in dados.polygons:
            for indice in face.loop_indices:
                atributo.data[indice].color = self.cores_vertice[dados.loops[indice].vertex_index]
        dados.color_attributes.active_color = atributo

        obj = bpy.data.objects.new(self.nome, dados)
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        triangulos = obj.modifiers.new("Triangulação final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulos.name)
        dados.update()
        return obj


def _antebraco_e_palma(m):
    """Antebraço musculoso, pulso afinando e palma/dorso esculpidos com volume e concha."""
    # (cx, cy, cz, rx, ry, concav_palma, superelipse, tenar, nos, ao_anel, ulna)
    secoes = [
        (0.004, -0.165, -0.540, 0.047, 0.052, 0.00, 0.00, 0.00, 0.00, 0.45, 0.0),
        (0.008, -0.132, -0.440, 0.047, 0.052, 0.00, 0.00, 0.00, 0.00, 0.40, 0.0),
        (0.013, -0.100, -0.350, 0.048, 0.053, 0.00, 0.00, 0.00, 0.00, 0.35, 0.0),
        (0.017, -0.078, -0.290, 0.047, 0.051, 0.00, 0.00, 0.00, 0.00, 0.08, 0.0),
        (0.021, -0.057, -0.230, 0.041, 0.046, 0.00, 0.00, 0.00, 0.00, 0.00, 0.0),
        (0.025, -0.039, -0.175, 0.033, 0.040, 0.00, 0.02, 0.00, 0.00, 0.00, 0.3),
        (0.028, -0.023, -0.125, 0.028, 0.036, 0.00, 0.06, 0.05, 0.00, 0.04, 1.0),
        (0.031, -0.013, -0.088, 0.026, 0.040, 0.08, 0.10, 0.35, 0.00, 0.05, 0.3),
        (0.036, -0.006, -0.052, 0.025, 0.049, 0.28, 0.14, 0.85, 0.00, 0.06, 0.0),
        (0.043, -0.002, -0.020, 0.023, 0.056, 0.52, 0.18, 1.00, 0.15, 0.08, 0.0),
        (0.045,  0.000,  0.005, 0.022, 0.058, 0.48, 0.22, 0.45, 0.55, 0.06, 0.0),
        (0.045,  0.001,  0.022, 0.019, 0.056, 0.28, 0.20, 0.05, 1.00, 0.04, 0.0),
        (0.043,  0.001,  0.033, 0.013, 0.050, 0.12, 0.12, 0.00, 0.45, 0.12, 0.0),
        (0.039,  0.001,  0.038, 0.007, 0.040, 0.00, 0.04, 0.00, 0.00, 0.25, 0.0),
    ]
    lados = 16
    ys_nos = (0.0435, 0.0145, -0.0150, -0.0415)
    aneis_pts, aneis_cores = [], []

    for cx, cy, cz, rx, ry, concav, sup, tenar, nos, ao_anel, ulna in secoes:
        pts, cores = [], []
        expoente = 1.0 - 0.18 * sup
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = math.cos(a), math.sin(a)
            # Seção superelíptica suave na palma/dorso: volume plano elegante em vez de tubo mole.
            sx = math.copysign(abs(ca) ** expoente, ca)
            sy = math.copysign(abs(sa) ** expoente, sa)
            x = cx + rx * sx
            y = cy + ry * sy
            z = cz

            # Concha da palma (-X) abraçando o cabo cilíndrico em XZ=(0,0).
            if concav > 0.0 and ca < 0.0:
                peso_palma = (-ca) ** 1.6 * (1.0 - 0.55 * sa * sa)
                x += 0.0095 * concav * peso_palma

            # Almofada tenar (base do polegar, +Y/-X) e hipotenar discreta (-Y/-X).
            if tenar > 0.0 and ca < 0.25 and sa > 0.10:
                peso_tenar = max(0.0, (0.25 - ca) / 1.25) * (sa ** 1.3)
                x -= 0.010 * tenar * peso_tenar
                y += 0.006 * tenar * peso_tenar
            if tenar > 0.0 and ca < 0.0 and sa < -0.25:
                peso_hipo = (-ca) * ((-sa) ** 1.4)
                x -= 0.004 * tenar * peso_hipo

            # Leve ossinho da ulna no pulso (+X/-Y).
            if ulna > 0.0 and ca > 0.2 and sa < -0.2:
                sal = ca * (-sa)
                x += 0.0028 * ulna * sal
                y -= 0.0018 * ulna * sal

            # Dois tendões largos no dorso ligam o punho à palma sem virar um tubo reto.
            # Só esculpe atrás do encaixe: o cabo continua centrado em XZ=(0,0).
            tendao = max(0.0, 1.0 - abs(cz + 0.090) / 0.085)
            if ca > 0.0:
                relevo = math.exp(-((sa - 0.42) / 0.24) ** 2)
                relevo += 0.7 * math.exp(-((sa + 0.38) / 0.22) ** 2)
                x += 0.0025 * tendao * ca * relevo

            # Nós dos dedos (MCP) e arco natural (indicador/médio mais à frente, mínimo recuado).
            luz_no = 0.0
            if nos > 0.0:
                z += nos * (0.005 * sa - 0.003 * (1.0 - sa * sa) * (1.0 if sa < 0 else 0.0))
                if ca > 0.25:
                    pico = max(math.exp(-((y - yn) / 0.011) ** 2) for yn in ys_nos)
                    x += 0.0032 * nos * ca * pico
                    z += 0.0022 * nos * ca * pico
                    luz_no = 0.55 * nos * ca * pico

            # Cor contínua de pele: leve luz no topo/dorso/nós e AO suave na palma/borda da manga.
            luz = max(0.0, 0.22 * max(0.0, sa) + 0.16 * max(0.0, ca) + luz_no)
            ao = ao_anel
            if ca < 0.0:
                ao += 0.34 * (-ca) * (0.35 + 0.65 * concav)
            if sa < -0.35:
                ao += 0.14 * (-sa - 0.35)
            pts.append((x, y, z))
            cores.append(_cor_pele(luz=luz, ao=ao))
        aneis_pts.append(pts)
        aneis_cores.append(cores)

    m.juntar_tubo(
        aneis_pts, aneis_cores,
        (0.002, -0.175, -0.552), _cor_pele(ao=0.50),
        (0.037, 0.001, 0.042), _cor_pele(ao=0.30),
        bordas_vivas=False,
    )


def _dedo_mao(m, y_base, escala_r, y_desvio, dz_mcp, alcance_graus):
    """Dedo articulado (MCP, PIP, DIP + unha) curvado e fechado em volta do cabo em XZ=(0,0)."""
    # (frac_angulo, raio_orbita, rx_espessura, ry_largura, saliencia_no, ao_junta, fator_unha)
    estacoes = [
        (0.00, 0.0440, 0.0135, 0.0145, 0.00, 0.28, 0.0),  # raiz dentro do metacarpo
        (0.14, 0.0505, 0.0156, 0.0154, 1.00, 0.00, 0.0),  # nó MCP
        (0.29, 0.0472, 0.0142, 0.0144, 0.00, 0.05, 0.0),  # meio falange proximal
        (0.45, 0.0502, 0.0150, 0.0148, 0.85, 0.10, 0.0),  # junta PIP
        (0.61, 0.0462, 0.0136, 0.0138, 0.00, 0.08, 0.0),  # meio falange média
        (0.76, 0.0472, 0.0138, 0.0138, 0.55, 0.12, 0.0),  # junta DIP
        (0.86, 0.0442, 0.0128, 0.0132, 0.00, 0.16, 0.25), # cutícula / base da unha
        (0.93, 0.0418, 0.0118, 0.0126, 0.00, 0.06, 1.00), # meio da unha
        (0.98, 0.0390, 0.0098, 0.0108, 0.00, 0.08, 0.85), # ponta da unha
        (1.00, 0.0365, 0.0062, 0.0070, 0.00, 0.15, 0.0),  # fechamento arredondado
    ]
    ang_ini = math.radians(-4.0)
    ang_fim = math.radians(alcance_graus)
    centros = []
    for frac, r_orb, *_ in estacoes:
        ang = ang_ini + (ang_fim - ang_ini) * frac
        # Na raiz/MCP acompanha o escalonamento natural dos nós no eixo Z.
        peso_mcp = max(0.0, 1.0 - frac * 2.4)
        x = r_orb * math.cos(ang)
        z = r_orb * math.sin(ang) + dz_mcp * peso_mcp
        y = y_base + y_desvio * (frac ** 1.3)
        centros.append(Vector((x, y, z)))

    lados = 12
    cima = Vector((0.0, 1.0, 0.0))
    aneis_pts, aneis_cores = [], []
    for i, (frac, _, rx, ry, no, ao_junta, fator_unha) in enumerate(estacoes):
        tangente = (centros[min(i + 1, len(centros) - 1)] - centros[max(0, i - 1)]).normalized()
        # +u aponta sempre para o lado externo/dorsal do dedo; +v aponta para +Y.
        u = cima.cross(tangente).normalized()
        v = tangente.cross(u).normalized()
        rx_s = rx * escala_r
        # As larguras antigas se sobrepunham entre MCP/PIP: quatro dedos viravam
        # uma luva na silhueta. Mantém o raio de pega e abre vãos reais de 3–5 mm.
        ry_s = ry * escala_r * 0.79
        pts, cores = [], []
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = math.cos(a), math.sin(a)
            # Achatamento leve no lado palmar (-u) encostado no cabo e na placa da unha (+u).
            du = rx_s * ca
            dv = ry_s * sa
            if ca < 0.0:
                du *= 0.88
            if no > 0.0 and ca > 0.15:
                du += 0.0020 * escala_r * no * (ca ** 1.6)
            if fator_unha > 0.3 and ca > 0.55:
                du -= 0.0010 * escala_r * fator_unha * (ca - 0.55)
            p = centros[i] + u * du + v * dv
            pts.append(tuple(p))

            # Variação sutil de pele: nós claros, vãos entre dedos e lado interno com AO quente.
            luz = 0.0
            ao = 0.06 * (1.0 - frac)
            if ca > 0.2:
                luz += 0.24 * ca + 0.38 * no * (ca ** 1.5)
            if ca < 0.0:
                ao += 0.42 * (-ca) + 0.35 * ao_junta * (-ca)
            # Sombra quente nas fendas entre dedos vizinhos (+v e -v).
            ao += 0.28 * (abs(sa) ** 2.2)

            unha = 0.0
            if fator_unha > 0.0 and ca > 0.58 and abs(sa) < 0.72:
                unha = fator_unha * min(1.0, (ca - 0.58) / 0.28)
                ao *= 0.25
                luz *= 0.35
            elif fator_unha > 0.0 and fator_unha < 0.4 and ca > 0.50:
                # Cutícula discreta antes da unha.
                ao += 0.18 * ca
            cores.append(_cor_pele(luz=luz, ao=ao, unha=unha))
        aneis_pts.append(pts)
        aneis_cores.append(cores)

    t0 = (centros[1] - centros[0]).normalized()
    t1 = (centros[-1] - centros[-2]).normalized()
    m.juntar_tubo(
        aneis_pts, aneis_cores,
        tuple(centros[0] - t0 * 0.004), _cor_pele(ao=0.35),
        tuple(centros[-1] + t1 * 0.0045), _cor_pele(ao=0.18),
        bordas_vivas=False,
    )


def _polegar_mao(m):
    """Polegar da mão direita nascendo da almofada tenar e fechando por cima do cabo/indicador."""
    # (centro, dorsal_alvo, ru, rv, no, fator_unha)
    estacoes = [
        (( 0.015, 0.012, -0.072), (-0.70, 0.55, -0.20), 0.0220, 0.0250, 0.0, 0.0),  # raiz na palma
        ((-0.008, 0.028, -0.052), (-0.75, 0.60, -0.10), 0.0250, 0.0270, 0.0, 0.0),  # eminência tenar
        ((-0.029, 0.044, -0.030), (-0.78, 0.62,  0.00), 0.0205, 0.0215, 0.2, 0.0),  # metacarpo
        ((-0.047, 0.060, -0.008), (-0.76, 0.64,  0.10), 0.0172, 0.0186, 0.9, 0.0),  # junta MCP
        ((-0.045, 0.067,  0.012), (-0.68, 0.72,  0.18), 0.0154, 0.0172, 0.0, 0.0),  # falange proximal
        ((-0.032, 0.065,  0.030), (-0.52, 0.80,  0.28), 0.0156, 0.0172, 0.7, 0.0),  # junta IP
        ((-0.019, 0.065,  0.043), (-0.36, 0.86,  0.36), 0.0140, 0.0164, 0.0, 0.25), # cutícula
        ((-0.005, 0.062,  0.051), (-0.25, 0.88,  0.40), 0.0124, 0.0154, 0.0, 1.00), # meio da unha
        (( 0.008, 0.058,  0.055), (-0.18, 0.88,  0.42), 0.0098, 0.0124, 0.0, 0.85), # ponta da unha
        (( 0.014, 0.055,  0.056), (-0.15, 0.88,  0.42), 0.0056, 0.0072, 0.0, 0.0),  # fechamento
    ]
    centros = [Vector(e[0]) for e in estacoes]
    lados = 12
    aneis_pts, aneis_cores = [], []

    for i, (_, dorsal_alvo, ru, rv, no, fator_unha) in enumerate(estacoes):
        tangente = (centros[min(i + 1, len(centros) - 1)] - centros[max(0, i - 1)]).normalized()
        alvo = Vector(dorsal_alvo)
        u = (alvo - tangente * alvo.dot(tangente)).normalized()
        v = tangente.cross(u).normalized()
        pts, cores = [], []
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = math.cos(a), math.sin(a)
            du = ru * ca
            dv = rv * sa
            if ca < 0.0:
                du *= 0.90
            if no > 0.0 and ca > 0.2:
                du += 0.0020 * no * (ca ** 1.5)
            if fator_unha > 0.3 and ca > 0.55:
                du -= 0.0010 * fator_unha * (ca - 0.55)
            pts.append(tuple(centros[i] + u * du + v * dv))

            luz = 0.0
            ao = 0.0
            if ca > 0.2:
                luz += 0.28 * ca + 0.35 * no * (ca ** 1.5)
            if ca < 0.0:
                ao += 0.38 * (-ca)
            if i <= 1:
                ao += 0.14 * (2 - i) * 0.5
            unha = 0.0
            if fator_unha > 0.0 and ca > 0.56 and abs(sa) < 0.76:
                unha = fator_unha * min(1.0, (ca - 0.56) / 0.26)
                ao *= 0.25
                luz *= 0.35
            elif fator_unha > 0.0 and fator_unha < 0.4 and ca > 0.50:
                ao += 0.18 * ca
            cores.append(_cor_pele(luz=luz, ao=ao, unha=unha))
        aneis_pts.append(pts)
        aneis_cores.append(cores)

    t0 = (centros[1] - centros[0]).normalized()
    t1 = (centros[-1] - centros[-2]).normalized()
    m.juntar_tubo(
        aneis_pts, aneis_cores,
        tuple(centros[0] - t0 * 0.005), _cor_pele(ao=0.35),
        tuple(centros[-1] + t1 * 0.0045), _cor_pele(ao=0.14),
        bordas_vivas=False,
    )


def _manga_mao(m):
    """Manga da camisa azul-acinzentada com bainha dobrada, forro interno escuro e bordas vivas."""
    # Eixo alinhado ao antebraço (z = -0.290 em (0.017, -0.078)).
    def eixo_braco(z):
        dz = z + 0.290
        return Vector((0.017 + 0.052 * dz, -0.078 + 0.348 * dz, z))

    direcao = (eixo_braco(-0.290) - eixo_braco(-0.680)).normalized()
    u = Vector((0.0, 1.0, 0.0)).cross(direcao).normalized()
    v = direcao.cross(u).normalized()

    # (z, rx, ry, prega, cor_base, cor_topo, cor_baixo)
    aneis_def = [
        (-0.680, 0.062, 0.068, 0.0018, "manga_base",   "manga_luz",   "manga_sombra"),
        (-0.590, 0.065, 0.071, 0.0022, "manga_base",   "manga_luz",   "manga_sombra"),
        (-0.490, 0.062, 0.068, 0.0024, "manga_base",   "manga_luz",   "manga_sombra"),
        (-0.395, 0.059, 0.065, 0.0018, "manga_base",   "manga_base",  "manga_sombra"),
        (-0.378, 0.058, 0.064, 0.0010, "manga_sombra", "manga_sombra","manga_dentro"),  # vinco sob a bainha
        (-0.374, 0.066, 0.072, 0.0012, "bainha",       "bainha_luz",  "manga_sombra"),  # degrau da dobra
        (-0.342, 0.065, 0.071, 0.0014, "bainha",       "bainha_luz",  "manga_sombra"),  # meio da bainha
        (-0.314, 0.064, 0.070, 0.0010, "bainha_luz",   "bainha_luz",  "bainha"),        # borda externa da boca
        (-0.308, 0.060, 0.066, 0.0005, "bainha",       "bainha_luz",  "manga_sombra"),  # chanfro frontal
        (-0.312, 0.054, 0.060, 0.0000, "manga_dentro", "manga_dentro","manga_dentro"),  # entrada do forro
        (-0.355, 0.049, 0.055, 0.0000, "manga_dentro", "manga_dentro","manga_dentro"),  # forro interno
        (-0.395, 0.036, 0.040, 0.0000, "manga_dentro", "manga_dentro","manga_dentro"),  # fundo do forro (dentro do braço)
    ]
    lados = 16
    aneis_pts, aneis_cores = [], []
    for z, rx, ry, prega, c_base, c_topo, c_baixo in aneis_def:
        centro = eixo_braco(z)
        pts, cores = [], []
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = math.cos(a), math.sin(a)
            # Pregas longitudinais variam ao longo do braço; a bainha continua arredondada.
            dobra = prega * (0.65 * math.sin(3.0 * a + z * 9.0)
                             + 0.35 * math.cos(5.0 * a - z * 6.0))
            pts.append(tuple(centro + u * ((rx + dobra) * ca) + v * ((ry + dobra) * sa)))
            if sa >= 0.0:
                cor = _misturar_mao(c_base, c_topo, 0.55 * sa)
            else:
                cor = _misturar_mao(c_base, c_baixo, 0.55 * (-sa))
            cores.append(cor)
        aneis_pts.append(pts)
        aneis_cores.append(cores)

    m.juntar_tubo(
        aneis_pts, aneis_cores,
        tuple(eixo_braco(-0.692)), _misturar_mao("manga_sombra", "manga_dentro", 0.3),
        tuple(eixo_braco(-0.402)), _misturar_mao("manga_dentro", "manga_dentro", 0.0),
        bordas_vivas=True,
    )


def mao():
    m = _MalhaMao("Mao")
    _antebraco_e_palma(m)
    # 4 dedos separados (indicador, médio, anelar, mínimo) fechados em volta do cabo em XZ=(0,0).
    for y_base, escala_r, y_desvio, dz_mcp, alcance in (
        ( 0.0435, 0.97, -0.003,  0.002, 194.0),  # indicador
        ( 0.0145, 1.03, -0.001,  0.005, 200.0),  # médio
        (-0.0150, 0.95,  0.002, -0.001, 192.0),  # anelar
        (-0.0415, 0.83,  0.005, -0.008, 180.0),  # mínimo
    ):
        _dedo_mao(m, y_base, escala_r, y_desvio, dz_mcp, alcance)
    _polegar_mao(m)
    _manga_mao(m)
    return m


def gancho():
    m = Malha("Gancho")
    aneis(m, [(0, -.13, 0), (0, -.10, 0), (.006, .20, 0), (0, .25, 0)],
           [.023, .03, .025, .016], "madeira_escura", 8)
    espiral(m, (0, -.035, 0), .031, .14, 4, .009, passos=18)
    # As três garras têm perfil curvo e seção que afina até a ponta.
    for a in (0, math.tau / 3, 2 * math.tau / 3):
        perfil = [(0, .17, .025), (.06, .19, .028), (.125, .235, .025),
                  (.156, .30, .021), (.14, .365, .014), (.105, .397, .003)]
        aneis(m, [(r * math.cos(a), y, r * math.sin(a)) for r, y, _ in perfil],
               [g for _, _, g in perfil], "vermelho", 10)
    return m


def vara():
    m = Malha("Vara")
    pontos = [(0, -.18, 0), (0, .05, 0), (.008, .36, 0), (.02, .69, .006),
              (.038, 1.02, .023), (.065, 1.34, .055), (.10, 1.61, .10)]
    aneis(m, pontos, [.029, .027, .023, .019, .015, .010, .003], "madeira", 8)
    for x, y, z, r in ((.008, .36, 0, .025), (.02, .69, .006, .021), (.038, 1.02, .023, .017)):
        aneis(m, [(x, y - .012, z), (x, y + .012, z)], [r, r], "madeira_escura", 8)
    espiral(m, (0, -.04, 0), .029, .19, 4, .008, passos=16)
    aneis(m, [(0, .10, .015), (0, .10, .065)], [.014, .014], "madeira_escura", 6)
    aneis(m, [(-.045, .10, .077), (-.035, .10, .077), (.035, .10, .077), (.045, .10, .077)],
           [.054, .042, .042, .054], "vermelho", 10)
    aneis(m, [(.05, .10, .077), (.07, .10, .077), (.07, .04, .077)], [.009] * 3, "metal", 6)
    ovo(m, (.075, .04, .077), (.019, .015, .02), "madeira_escura", 6, 4)
    return m


def lanca():
    m = Malha("Lanca")
    aneis(m, [(0, -.87, 0), (-.012, -.63, .006), (0, 0, 0), (.012, .62, .007), (0, .83, 0)],
           [.014, .024, .028, .024, .018], "madeira", 8)
    # Pedra lascada com crista central; silhueta larga e ponta arredondada curta.
    contorno = [(-.037, .72), (-.074, .84), (-.059, .95), (.006, 1.16),
                (.067, .95), (.073, .84), (.033, .72)]
    vertices = [(x, y, 0) for x, y in contorno] + [(0, .89, -.034), (0, .89, .034)]
    faces = [(i, (i + 1) % 7, lado) for lado in (7, 8) for i in range(7)]
    m.juntar(vertices, faces, ["costas"] * 7 + ["metal"] * 7)
    espiral(m, (0, .775, 0), .039, .11, 3, .009, passos=18)
    return m


def barbatana(m, contorno, espessura, cor="costas", peitoral=False):
    """Lente fechada com crista, sem planos finos invisíveis pelo avesso."""
    centro = sum((Vector(p) for p in contorno), Vector()) / len(contorno)
    normal = Vector((0, 1, 0) if peitoral else (1, 0, 0)) * espessura
    vertices = list(contorno) + [tuple(centro + normal), tuple(centro - normal)]
    n = len(contorno)
    faces = [(i, (i + 1) % n, n + j) for j in range(2) for i in range(n)]
    m.juntar(vertices, faces, cor)


def tubarao():
    m = Malha("Tubarao")
    # Vinte e um anéis: barriga gordinha, nariz curto e pedúnculo fino.
    perfil = [(-1.27, .055, .09, 0), (-1.18, .08, .105, 0), (-1.06, .12, .14, 0),
              (-.92, .17, .19, 0), (-.78, .23, .24, 0), (-.64, .28, .29, .01),
              (-.50, .33, .33, .02), (-.36, .37, .36, .03), (-.22, .40, .38, .03),
              (-.08, .42, .40, .03), (.06, .435, .41, .03), (.20, .44, .41, .03),
              (.34, .43, .40, .03), (.48, .405, .38, .025), (.62, .37, .345, .02),
              (.75, .325, .30, .02), (.87, .27, .255, .02), (.98, .215, .21, .025),
              (1.08, .155, .165, .03), (1.155, .095, .115, .035), (1.195, .025, .045, .04)]
    lados = 20
    vertices = []
    for z, largura, altura, y in perfil:
        for j in range(lados):
            a = math.tau * j / lados
            vertices.append((largura * math.cos(a), y + altura * math.sin(a), z))
    faces, cores = [], []
    for i in range(len(perfil) - 1):
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((i * lados + j, i * lados + k, (i + 1) * lados + k, (i + 1) * lados + j))
            cores.append("barriga" if math.sin((j + .5) * math.tau / lados) < -.31 else "costas")
    faces += [tuple(reversed(range(lados))), tuple((len(perfil) - 1) * lados + j for j in range(lados))]
    cores += ["costas", "costas"]
    m.juntar(vertices, faces, cores)
    barbatana(m, [(0, .34, .38), (0, .51, .21), (0, .92, -.15), (0, .96, -.20),
                  (0, .68, -.25), (0, .43, -.42), (0, .31, -.56)], .065)
    for s in (-1, 1):
        barbatana(m, [(s * .30, -.10, .37), (s * .54, -.17, .17), (s * .86, -.28, -.25),
                      (s * .91, -.30, -.34), (s * .67, -.28, -.31), (s * .30, -.17, -.10)],
                  .045, "nadadeira", True)
        barbatana(m, [(s * .18, -.13, -.57), (s * .35, -.20, -.84), (s * .12, -.18, -.77)],
                  .025, "nadadeira", True)
    # Crescente vertical: pontas recuadas, borda traseira côncava.
    barbatana(m, [(0, 0, -1.12), (0, .22, -1.27), (0, .48, -1.49), (0, .59, -1.60),
                  (0, .34, -1.52), (0, .10, -1.38), (0, 0, -1.35),
                  (0, -.14, -1.42), (0, -.42, -1.58), (0, -.35, -1.43), (0, -.14, -1.21)], .045)
    # Olhos pequenos mas expressivos; branco, pupila azul-noite e brilho.
    for s in (-1, 1):
        ovo(m, (s * .282, .105, .78), (.039, .073, .078), "barriga", 10, 6)
        ovo(m, (s * .315, .108, .804), (.017, .046, .047), "noite", 8, 5)
        ovo(m, (s * .329, .126, .82), (.008, .014, .014), "branco", 6, 3)
        # Três fendas de guelra pintadas em relevo muito baixo.
        for i in range(3):
            z = .26 - .105 * i
            aneis(m, [(s * .407, .055, z), (s * .431, -.015, z - .018),
                      (s * .409, -.095, z - .025)], [.008, .009, .005], "nadadeira", 4)
    # Sorriso em faixa rasa, sem lábios de tubo; dentes saem da borda superior.
    for s in (-1, 1):
        caminho = [(s * .334, -.12, .69), (s * .289, -.15, .79),
                   (s * .230, -.15, .91), (s * .147, -.119, 1.045), (s * .065, -.085, 1.13)]
        aneis(m, caminho, [(.005, .006), (.006, .039), (.006, .04), (.005, .027), (.004, .005)],
               "noite", 8, eixo=(0, 1, 0))
        for x, y, z in ((.301, -.119, .79), (.244, -.118, .91), (.174, -.095, 1.015)):
            vertices = [(s * (x - .014), y, z + .025), (s * (x + .014), y, z - .025),
                        (s * x, y - .061, z + .006), (s * (x - .014), y + .005, z - .012)]
            m.juntar(vertices, [(0, 1, 2), (0, 3, 1), (1, 3, 2), (2, 3, 0)], "branco")
    return m


def batata():
    m = Malha("Batata")
    ovo(m, (0, 0, 0), (.047, .041, .061), "batata", 12, 7, True)
    # Olhinhos botânicos, pequenos vincos escuros; não um rosto de personagem.
    for centro in ((.028, .025, .035), (-.018, .036, .012), (.031, .022, -.026), (-.028, .018, .04)):
        ovo(m, centro, (.004, .0025, .005), "olhinho", 5, 3)
    return m


def rolo_corda():
    m = Malha("RoloCorda")
    # Duas voltas espessas, seção hexagonal e vão central real.
    pontos = []
    for i in range(23):
        a = i / 22 * 2 * math.tau
        pontos.append((.12 * math.cos(a), -.023 + .046 * i / 22, .12 * math.sin(a)))
    pontos += [(.142, .032, .035), (.157, .028, .064)]
    aneis(m, pontos, [.023] * len(pontos), "corda", lados=6)
    return m


def validar(obj):
    obj.data.calc_loop_triangles()
    n = len(obj.data.loop_triangles)
    assert LIMITES[obj.name][0] <= n <= LIMITES[obj.name][1], (obj.name, n)
    assert not obj.modifiers and obj.location.length == 0 and tuple(obj.scale) == (1, 1, 1)
    assert all(p.area > 1e-11 for p in obj.data.polygons), obj.name + ": face degenerada"
    assert all(math.isfinite(c) for v in obj.data.vertices for c in v.co)
    assert len(obj.data.materials) == 1 and obj.data.color_attributes.active_color
    dimensoes = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    print(f"VALIDADO {obj.name}: {n} tri; dimensões Unity XYZ={tuple(round(v, 4) for v in dimensoes)}", flush=True)


def exportar_conferir(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(MODELOS / (obj.name + ".fbx")), use_selection=True, object_types={"MESH"},
        global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True, use_tspace=False,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False, embed_textures=False)
    anteriores = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(MODELOS / (obj.name + ".fbx")), colors_type="LINEAR")
    novos = list(set(bpy.data.objects) - anteriores)
    assert len(novos) == 1 and novos[0].type == "MESH"
    novo = novos[0]
    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in obj.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in novo.matrix_basis @ v.co) for v in novo.data.vertices)
    assert len(esperados) == len(recebidos)
    assert all(abs(a - b) < .00003 for v, w in zip(esperados, recebidos) for a, b in zip(v, w)), obj.name
    assert novo.location.length < .00001
    assert len(novo.data.polygons) == len(obj.data.polygons)
    assert len(novo.data.materials) == 1
    cores = novo.data.color_attributes.active_color
    assert cores and len(cores.data) == len(obj.data.color_attributes.active_color.data)
    # Confere o conjunto de cores e sua frequência, tolerando a quantização FBX.
    from collections import Counter
    def contar(atributo):
        return Counter(tuple(round(c, 3) for c in d.color) for d in atributo.data)
    assert contar(cores) == contar(obj.data.color_attributes.active_color), obj.name + ": cores alteradas"
    dados = novo.data
    bpy.data.objects.remove(novo, do_unlink=True)
    bpy.data.meshes.remove(dados)
    print("FBX CONFERIDO: " + obj.name + " — escala, eixos, origem, triângulos e cores", flush=True)


def apontar(camera, alvo):
    camera.rotation_euler = (Vector(alvo) - camera.location).to_track_quat("-Z", "Y").to_euler()


def renderizar(objetos):
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_WORKBENCH"
    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.view_settings.view_transform = "Standard"
    sombra = cena.display.shading
    sombra.light = "STUDIO"
    sombra.studio_light = "paint.sl"
    sombra.studiolight_rotate_z = .35
    sombra.color_type = "VERTEX"
    sombra.show_shadows = True
    sombra.show_cavity = True
    sombra.cavity_type = "BOTH"
    sombra.curvature_ridge_factor = .7
    sombra.curvature_valley_factor = .35
    sombra.show_specular_highlight = False
    sombra.background_type = "WORLD"
    cena.world.color = (.46, .70, .83)
    cena.display.render_aa = "32"
    dados = bpy.data.cameras.new("Câmera das prévias")
    camera = bpy.data.objects.new(dados.name, dados)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados.type = "ORTHO"
    # Montagem de catálogo. Ampliação explícita dos objetos pequenos só no render.
    locais = {"Tubarao": ((-1.65, 0, 1.10), (0, 0, 1.05), 1),
              "Mao": ((-.25, -.2, .20), (math.radians(55), 0, -.65), 1.7),
              "Gancho": ((.75, -.10, .35), (0, -.20, .15), 1.8),
              "Vara": ((1.65, .20, .3), (0, -.10, -.12), 1),
              "Lanca": ((2.4, .28, 1.06), (0, .12, -.12), 1),
              "Batata": ((-2.3, -.25, -.28), (0, .2, .4), 3.5),
              "RoloCorda": ((-1.3, -.25, -.24), (.35, .2, .3), 1.8)}
    for obj in objetos:
        posicao, rotacao, escala = locais[obj.name]
        obj.location = posicao
        obj.rotation_euler = rotacao
        obj.scale = (escala,) * 3
    camera.location = (3.2, -12, 6.8)
    apontar(camera, (.05, 0, .8))
    dados.ortho_scale = 6.4
    cena.render.filepath = str(PREVIAS / "personagens.png")
    bpy.ops.render.render(write_still=True)
    # Detalhes e encaixe real, sem deslocar artificialmente o cabo na mão.
    for nomes, arquivo, posicao, alvo, escala in (
        (("Tubarao",), "tubarao_detalhe.png", (3.5, -6, 2.6), (0, 0, .1), 3.6),
        (("Mao",), "mao_detalhe.png", (-1.35, -1.25, .72), (0, .20, -.05), .88),
        (("Mao", "Gancho"), "mao_gancho.png", (-1.35, -1.25, .72), (0, .14, .08), 1.05),
    ):
        for obj in objetos:
            obj.hide_render = obj.name not in nomes
            if obj.name in nomes:
                obj.location = (0, 0, 0)
                obj.rotation_euler = (0, 0, 0)
                obj.scale = (1, 1, 1)
        camera.location = posicao
        apontar(camera, alvo)
        dados.ortho_scale = escala
        cena.render.resolution_x = 1400
        cena.render.resolution_y = 1000
        cena.render.filepath = str(PREVIAS / arquivo)
        bpy.ops.render.render(write_still=True)


def executar():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    cena = bpy.context.scene
    cena.unit_settings.system = "METRIC"
    cena.unit_settings.scale_length = 1
    material = bpy.data.materials.new("Personagens_CorVertices")
    material.diffuse_color = (1, 1, 1, 1)
    material.use_nodes = True
    nos = material.node_tree.nodes
    atributo = nos.new("ShaderNodeVertexColor")
    atributo.layer_name = "Cor"
    material.node_tree.links.new(atributo.outputs["Color"], nos.get("Principled BSDF").inputs["Base Color"])
    nos.get("Principled BSDF").inputs["Roughness"].default_value = .85
    objetos = [f().objeto(material) for f in (mao, gancho, vara, lanca, tubarao, batata, rolo_corda)]
    bpy.context.view_layer.update()
    for obj in objetos:
        validar(obj)
    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar_conferir(obj)
    renderizar(objetos)
    print("Concluído: sete FBX conferidos e quatro prévias Workbench. Unity não foi aberto.", flush=True)


if __name__ == "__main__":
    executar()
