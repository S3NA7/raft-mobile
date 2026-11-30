"""V2-03: tubarão-martelo autoral, sem texturas, Blender 4.5 LTS.

Executar com --background --factory-startup --python-exit-code 1 --python.
Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
Segue exatamente a estrutura do tubarão atual (1 malha fechada, sem ossos,
ondulação no shader Jogo/Toon) para reaproveitar o nado em Tubarao.Nado.cs.
Só grava Modelos/Personagens/TubaraoMartelo.fbx e Arte/Fontes/Previas/tubarao_martelo.png.
"""

from collections import Counter
import math
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Personagens"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
DESTINO_FBX = MODELOS / "TubaraoMartelo.fbx"
DESTINO_PREVIA = PREVIAS / "tubarao_martelo.png"

PALETA = {
    "pele": "C88F65", "pele_clara": "DDA77B", "pele_sombra": "AF745C",
    "camisa": "729EB9", "bainha": "4D7D9F", "madeira": "D9A56A",
    "madeira_escura": "8A5A34", "corda": "E2C795", "vermelho": "D9473F",
    "metal": "9FB8CF", "costas": "5B7A99", "barriga": "E8EEF2",
    "nadadeira": "466486", "noite": "1B2A55", "branco": "F4FFFF",
    "boca": "633D61", "batata": "C99764", "olhinho": "8A5A34",
}
CORES_TUBARAO = ("costas", "barriga", "nadadeira", "noite", "branco")
LIMITE_TRIANGULOS = (1500, 3500)


def cor_linear(nome):
    valores = [int(PALETA[nome][i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
                 for v in valores) + (1.0,)


PALETA_LINEAR = {nome: cor_linear(nome) for nome in CORES_TUBARAO}


def para_blender(p):
    return (p[0], -p[2], p[1])


def para_unity(p):
    return (p[0], p[2], -p[1])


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

        # Cria todas as camadas primeiro e pega as referências pelo nome depois.
        dados.uv_layers.new(name="UVMap")
        dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        camada_uv = dados.uv_layers["UVMap"]
        atributo_cor = dados.color_attributes["Cor"]
        dados.color_attributes.active_color = atributo_cor

        for face, cor in zip(dados.polygons, self.cores):
            rgba = PALETA_LINEAR[cor]
            for indice in face.loop_indices:
                atributo_cor.data[indice].color = rgba
                camada_uv.data[indice].uv = (0.0, 0.0)

        # Recalcular a orientação preserva as cores de cada canto.
        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(a.is_manifold for a in bm.edges), self.nome + ": superfície aberta"
        assert all(a.is_contiguous for a in bm.edges), self.nome + ": normais inconsistentes"
        bm.to_mesh(dados)
        bm.free()

        # Reobtém a camada ativa pelo nome após a conversão do bmesh.
        atributo_cor = dados.color_attributes["Cor"]
        dados.color_attributes.active_color = atributo_cor

        for face in dados.polygons:
            face.use_smooth = True
        dados.set_sharp_from_angle(angle=math.radians(42))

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
            u = anterior.rotation_difference(tangente) @ u
        anterior = tangente.copy()
        v = tangente.cross(u).normalized()
        rx, ry = raio if isinstance(raio, tuple) else (raio, raio)
        for j in range(lados):
            a = math.tau * j / lados
            vertices.append(tuple(Vector(centro) + u * (rx * math.cos(a)) + v * (ry * math.sin(a))))
    faces = [tuple(reversed(range(lados)))]
    for i in range(len(centros) - 1):
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((i * lados + j, i * lados + k, (i + 1) * lados + k, (i + 1) * lados + j))
    faces.append(tuple((len(centros) - 1) * lados + j for j in range(lados)))
    m.juntar(vertices, faces, cor)


def ovo(m, centro, escala, cor, lados=10, faixas=6):
    vertices = [(centro[0], centro[1] - escala[1], centro[2])]
    for i in range(1, faixas):
        a = -math.pi / 2 + math.pi * i / faixas
        for j in range(lados):
            b = math.tau * j / lados
            vertices.append((centro[0] + escala[0] * math.cos(a) * math.cos(b),
                             centro[1] + escala[1] * math.sin(a),
                             centro[2] + escala[2] * math.cos(a) * math.sin(b)))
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


def barbatana(m, contorno, espessura, cor="costas", peitoral=False, centro_crista=None):
    """Lente fechada com crista, sem planos finos invisíveis pelo avesso."""
    centro = Vector(centro_crista) if centro_crista is not None else (
        sum((Vector(p) for p in contorno), Vector()) / len(contorno)
    )
    normal = Vector((0, 1, 0) if peitoral else (1, 0, 0)) * espessura
    vertices = list(contorno) + [tuple(centro + normal), tuple(centro - normal)]
    n = len(contorno)
    faces = [(i, (i + 1) % n, n + j) for j in range(2) for i in range(n)]
    m.juntar(vertices, faces, cor)


def _superficie_corpo(perfil, z, angulo):
    for i in range(len(perfil) - 1):
        z0, rx0, ry0, cy0 = perfil[i]
        z1, rx1, ry1, cy1 = perfil[i + 1]
        if z0 <= z <= z1:
            t = (z - z0) / (z1 - z0)
            rx = rx0 + (rx1 - rx0) * t
            ry = ry0 + (ry1 - ry0) * t
            cy = cy0 + (cy1 - cy0) * t
            return (rx * math.cos(angulo), cy + ry * math.sin(angulo), z)
    raise ValueError(f"z fora do perfil: {z}")


def _corpo(m):
    # Corpo mais comprido e esguio (-1.42 a +1.10 em Z), afinando no pedúnculo e no pescoço.
    perfil = [
        (-1.42, 0.048, 0.082, 0.000),
        (-1.30, 0.072, 0.105, 0.002),
        (-1.16, 0.105, 0.135, 0.005),
        (-1.00, 0.145, 0.170, 0.008),
        (-0.84, 0.195, 0.210, 0.012),
        (-0.68, 0.245, 0.250, 0.016),
        (-0.52, 0.295, 0.285, 0.020),
        (-0.36, 0.335, 0.315, 0.024),
        (-0.20, 0.365, 0.335, 0.026),
        (-0.04, 0.385, 0.348, 0.028),
        ( 0.12, 0.395, 0.352, 0.028),
        ( 0.28, 0.388, 0.345, 0.026),
        ( 0.44, 0.368, 0.328, 0.022),
        ( 0.58, 0.338, 0.302, 0.018),
        ( 0.72, 0.300, 0.270, 0.012),
        ( 0.84, 0.260, 0.235, 0.008),
        ( 0.94, 0.228, 0.200, 0.004),
        ( 1.03, 0.215, 0.165, 0.000),
        ( 1.10, 0.160, 0.120, -0.005),
    ]
    lados = 22
    vertices = []
    for z, largura, altura, cy in perfil:
        for j in range(lados):
            a = math.tau * j / lados
            vertices.append((largura * math.cos(a), cy + altura * math.sin(a), z))
    faces, cores = [], []
    for i in range(len(perfil) - 1):
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((i * lados + j, i * lados + k, (i + 1) * lados + k, (i + 1) * lados + j))
            cores.append("barriga" if math.sin((j + 0.5) * math.tau / lados) < -0.26 else "costas")
    faces += [tuple(reversed(range(lados))), tuple((len(perfil) - 1) * lados + j for j in range(lados))]
    cores += ["costas", "costas"]
    m.juntar(vertices, faces, cores)
    return perfil


def _martelo(m):
    """Cefalofólio em forma de martelo simétrico ao longo do eixo X, fechado nos polos."""
    # (x, z_frente, z_tras, y_topo, y_baixo)
    metade = [
        (0.00, 1.26, 0.78, 0.208, -0.198),
        (0.14, 1.23, 0.82, 0.190, -0.175),
        (0.28, 1.19, 0.88, 0.148, -0.118),
        (0.44, 1.18, 0.91, 0.118, -0.076),
        (0.58, 1.16, 0.84, 0.112, -0.066),
        (0.66, 1.11, 0.83, 0.096, -0.050),
        (0.70, 1.03, 0.88, 0.066, -0.024),
    ]
    estacoes = [(-x, zf, zt, yt, yb) for x, zf, zt, yt, yb in reversed(metade[1:])] + metade
    lados = 14
    vertices = [( -0.722, 0.020, 0.960)]
    for x, zf, zt, yt, yb in estacoes:
        zc = 0.5 * (zf + zt)
        zm = 0.5 * (zf - zt)
        yc = 0.5 * (yt + yb)
        ym = 0.5 * (yt - yb)
        for j in range(lados):
            a = math.tau * j / lados
            ca = math.cos(a)
            sa = math.sin(a)
            sa_suave = math.copysign(abs(sa) ** 0.86, sa)
            # Borda frontal arredondada, borda traseira da asa mais afilada.
            fator_asa = 0.74 + 0.26 * ca
            z = zc + zm * ca
            y = yc + ym * sa_suave * fator_asa
            vertices.append((x, y, z))
    polo_dir = len(vertices)
    vertices.append((0.722, 0.020, 0.960))

    faces, cores = [], []
    base = 1
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((0, base + k, base + j))
        cores.append("barriga" if math.sin((j + 0.5) * math.tau / lados) < -0.15 else "costas")
    for i in range(len(estacoes) - 1):
        a0 = base + i * lados
        a1 = base + (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
            cores.append("barriga" if math.sin((j + 0.5) * math.tau / lados) < -0.15 else "costas")
    ultimo = base + (len(estacoes) - 1) * lados
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((ultimo + j, ultimo + k, polo_dir))
        cores.append("barriga" if math.sin((j + 0.5) * math.tau / lados) < -0.15 else "costas")
    m.juntar(vertices, faces, cores)


def _olhos_e_narinas(m):
    for s in (-1, 1):
        # Olho em cada extremidade do martelo: esclera clara, pupila azul-noite e brilho.
        ovo(m, (s * 0.695, 0.024, 0.975), (0.036, 0.060, 0.068), "barriga", 10, 6)
        ovo(m, (s * 0.718, 0.027, 0.992), (0.018, 0.038, 0.042), "noite", 8, 5)
        ovo(m, (s * 0.731, 0.043, 1.006), (0.007, 0.012, 0.013), "branco", 6, 3)
        # Narina em sulco discreto na borda frontal perto do olho.
        aneis(m, [(s * 0.52, 0.004, 1.155), (s * 0.58, 0.006, 1.140)],
              [(0.010, 0.008), (0.008, 0.006)], "nadadeira", 5, eixo=(0, 1, 0))


def _boca_e_guelras(m, perfil):
    # Boca ventral em arco atrás da testa do martelo, com fileira de dentes brancos.
    arco = [
        (-0.19, -0.140, 0.88),
        (-0.14, -0.168, 0.94),
        (-0.08, -0.186, 0.99),
        ( 0.00, -0.194, 1.02),
        ( 0.08, -0.186, 0.99),
        ( 0.14, -0.168, 0.94),
        ( 0.19, -0.140, 0.88),
    ]
    raios = [(.005, .006), (.006, .026), (.007, .034), (.007, .038),
             (.007, .034), (.006, .026), (.005, .006)]
    aneis(m, arco, raios, "noite", 8, eixo=(0, 1, 0))
    for s in (-1, 1):
        for x, y, z in ((0.045, -0.184, 1.005), (0.105, -0.172, 0.965), (0.155, -0.152, 0.915)):
            vertices = [
                (s * (x - 0.012), y, z + 0.020),
                (s * (x + 0.012), y, z - 0.018),
                (s * x, y - 0.052, z + 0.004),
                (s * (x - 0.012), y + 0.006, z - 0.010),
            ]
            m.juntar(vertices, [(0, 1, 2), (0, 3, 1), (1, 3, 2), (2, 3, 0)], "branco")

    # Quatro fendas de guelra assentadas na superfície do pescoço.
    for s in (-1, 1):
        for i in range(4):
            z_base = 0.64 - 0.095 * i
            p_topo = _superficie_corpo(perfil, z_base, 0.18 if s > 0 else math.pi - 0.18)
            p_meio = _superficie_corpo(perfil, z_base - 0.016, -0.05 if s > 0 else math.pi + 0.05)
            p_baixo = _superficie_corpo(perfil, z_base - 0.026, -0.34 if s > 0 else math.pi + 0.34)
            aneis(m, [p_topo, p_meio, p_baixo], [0.007, 0.009, 0.005], "nadadeira", 4)


def _barbatanas(m):
    # 1ª dorsal alta e falciforme; ponta em Y=1.05 perto de Z=-0.24 casa com o rastro na água.
    barbatana(m, [
        (0, 0.28, 0.38), (0, 0.48, 0.22), (0, 0.86, -0.06), (0, 1.05, -0.24),
        (0, 1.02, -0.31), (0, 0.72, -0.26), (0, 0.40, -0.34), (0, 0.24, -0.40),
    ], 0.055, "costas")
    # 2ª dorsal pequena e recuada.
    barbatana(m, [
        (0, 0.15, -0.78), (0, 0.34, -0.96), (0, 0.32, -1.07), (0, 0.11, -1.02),
    ], 0.028, "nadadeira")
    for s in (-1, 1):
        barbatana(m, [
            (s * 0.27, -0.10, 0.38), (s * 0.56, -0.18, 0.15), (s * 0.90, -0.29, -0.28),
            (s * 0.94, -0.31, -0.38), (s * 0.68, -0.27, -0.30), (s * 0.28, -0.16, -0.08),
        ], 0.042, "nadadeira", peitoral=True)
        barbatana(m, [
            (s * 0.17, -0.13, -0.58), (s * 0.36, -0.21, -0.88), (s * 0.12, -0.17, -0.80),
        ], 0.024, "nadadeira", peitoral=True)
    # Barbatana anal discreta antes da cauda.
    barbatana(m, [
        (0, -0.11, -0.86), (0, -0.25, -1.08), (0, -0.09, -1.06),
    ], 0.022, "nadadeira")
    # Cauda heterocerca alongada; centro da crista à frente do chanfro mantém estrela-convexidade.
    barbatana(m, [
        (0, 0.04, -1.22), (0, 0.26, -1.44), (0, 0.56, -1.75), (0, 0.68, -1.90),
        (0, 0.42, -1.80), (0, 0.14, -1.56), (0, 0.00, -1.52),
        (0, -0.16, -1.58), (0, -0.44, -1.74), (0, -0.36, -1.56), (0, -0.14, -1.32),
    ], 0.045, "costas", centro_crista=(0, 0.02, -1.44))


def tubarao_martelo():
    m = Malha("TubaraoMartelo")
    perfil = _corpo(m)
    _martelo(m)
    _olhos_e_narinas(m)
    _boca_e_guelras(m, perfil)
    _barbatanas(m)
    return m


def _cor_na_paleta(cor, tolerancia):
    return any(all(abs(a - b) <= tolerancia for a, b in zip(cor, ref))
               for ref in PALETA_LINEAR.values())


def _validar_objeto(obj, etapa, cores_esperadas=None):
    assert obj.type == "MESH", etapa + ": objeto não é malha"
    assert not any(o.type == "ARMATURE" for o in bpy.context.scene.objects), (
        etapa + ": tubarão atual não usa ossos; não deve haver Armature"
    )
    assert obj.parent is None, etapa + ": objeto não deve ter pai"
    assert len(obj.vertex_groups) == 0, etapa + ": não deve haver grupos de vértices"
    for v in obj.data.vertices:
        assert len(v.groups) <= 2, etapa + ": mais de 2 pesos por vértice"
        if v.groups:
            assert abs(sum(g.weight for g in v.groups) - 1.0) < 1e-5, etapa + ": soma de pesos != 1"

    assert not obj.modifiers, etapa + ": modificadores pendentes"
    assert obj.location.length < 1e-5, etapa + ": origem deslocada"
    assert all(abs(s - 1.0) < 1e-5 for s in obj.scale), etapa + ": escala alterada"

    dados = obj.data
    assert len(dados.materials) == 1, etapa + ": precisa ter exatamente 1 material"
    material = dados.materials[0]
    if material and material.use_nodes and material.node_tree:
        assert not any(n.type == "TEX_IMAGE" for n in material.node_tree.nodes), (
            etapa + ": não pode usar texturas"
        )

    assert all(len(p.vertices) == 3 for p in dados.polygons), etapa + ": malha não triangulada"
    n_tri = len(dados.polygons)
    assert LIMITE_TRIANGULOS[0] <= n_tri <= LIMITE_TRIANGULOS[1], (etapa, n_tri)
    assert all(p.area > 1e-11 for p in dados.polygons), etapa + ": face degenerada"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co), etapa + ": vértice inválido"

    bm = bmesh.new()
    bm.from_mesh(dados)
    assert all(e.is_manifold for e in bm.edges), etapa + ": superfície aberta"
    assert all(e.is_contiguous for e in bm.edges), etapa + ": normais invertidas"
    bm.free()

    pontos_unity = [para_unity(obj.matrix_basis @ v.co) for v in dados.vertices]
    xs = [p[0] for p in pontos_unity]
    ys = [p[1] for p in pontos_unity]
    zs = [p[2] for p in pontos_unity]
    larg_x = max(xs) - min(xs)
    alt_y = max(ys) - min(ys)
    comp_z = max(zs) - min(zs)
    assert 1.70 <= larg_x <= 2.10, (etapa + ": largura X fora da faixa", larg_x)
    assert 1.30 <= alt_y <= 1.70, (etapa + ": altura Y fora da faixa", alt_y)
    assert 3.00 <= comp_z <= 3.35, (etapa + ": comprimento Z fora da faixa", comp_z)
    xs_martelo = [p[0] for p in pontos_unity if p[2] > 0.72 and abs(p[1]) < 0.25]
    larg_martelo = max(xs_martelo) - min(xs_martelo)
    assert 1.25 <= larg_martelo <= 1.55, (etapa + ": martelo fora da faixa", larg_martelo)

    cor_attr = dados.color_attributes.get("Cor") or dados.color_attributes.active_color
    assert cor_attr is not None, etapa + ": falta camada de cor"
    assert len(cor_attr.data) == len(dados.loops), etapa + ": atributo de cor precisa estar por canto"
    tolerancia = 1e-4 if cores_esperadas is None else 0.006
    for dado in cor_attr.data:
        assert _cor_na_paleta(tuple(dado.color), tolerancia), (etapa + ": cor fora da paleta", tuple(dado.color))

    contagem = Counter(tuple(round(c, 3) for c in d.color) for d in cor_attr.data)
    if cores_esperadas is not None:
        assert contagem == cores_esperadas, etapa + ": cores alteradas após reimportação FBX"

    print(
        f"VALIDADO ({etapa}) {obj.name}: {n_tri} tri; "
        f"Unity XYZ=({larg_x:.4f}, {alt_y:.4f}, {comp_z:.4f}); "
        f"martelo={larg_martelo:.4f} m; ossos=0; fechado=True",
        flush=True,
    )
    return contagem, sorted(tuple(round(c, 5) for c in p) for p in pontos_unity), len(dados.polygons)


def exportar_conferir(obj):
    cores_orig, verts_orig, tris_orig = _validar_objeto(obj, "original")

    MODELOS.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(DESTINO_FBX), use_selection=True, object_types={"MESH"},
        global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True, use_tspace=False,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False, embed_textures=False,
    )

    anteriores = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(DESTINO_FBX), colors_type="LINEAR")
    novos = list(set(bpy.data.objects) - anteriores)
    assert len(novos) == 1 and novos[0].type == "MESH", "FBX reimportado precisa conter exatamente 1 malha"
    novo = novos[0]

    _, verts_reimp, tris_reimp = _validar_objeto(novo, "FBX reimportado", cores_esperadas=cores_orig)
    assert tris_reimp == tris_orig, "Número de triângulos mudou no FBX"
    assert len(verts_reimp) == len(verts_orig), "Número de vértices mudou no FBX"
    assert all(
        abs(a - b) < 0.00003
        for v, w in zip(verts_orig, verts_reimp)
        for a, b in zip(v, w)
    ), "Posição dos vértices alterada no FBX"

    dados_temp = novo.data
    bpy.data.objects.remove(novo, do_unlink=True)
    bpy.data.meshes.remove(dados_temp)
    print("FBX CONFERIDO: TubaraoMartelo — medidas, triângulos, ossos, pesos, fechado e paleta", flush=True)


def apontar(camera, alvo):
    camera.rotation_euler = (Vector(alvo) - camera.location).to_track_quat("-Z", "Y").to_euler()


def renderizar(obj):
    PREVIAS.mkdir(parents=True, exist_ok=True)
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_WORKBENCH"
    cena.render.resolution_x = 1400
    cena.render.resolution_y = 1000
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.view_settings.view_transform = "Standard"
    sombra = cena.display.shading
    sombra.light = "STUDIO"
    sombra.studio_light = "paint.sl"
    sombra.studiolight_rotate_z = 0.35
    sombra.color_type = "VERTEX"
    sombra.show_shadows = True
    sombra.show_cavity = True
    sombra.cavity_type = "BOTH"
    sombra.curvature_ridge_factor = 0.7
    sombra.curvature_valley_factor = 0.35
    sombra.show_specular_highlight = False
    sombra.background_type = "WORLD"
    cena.world.color = (0.46, 0.70, 0.83)
    cena.display.render_aa = "32"

    dados = bpy.data.cameras.new("Câmera tubarão-martelo")
    camera = bpy.data.objects.new(dados.name, dados)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados.type = "ORTHO"
    obj.location = (0, 0, 0)
    obj.rotation_euler = (0, 0, 0)
    obj.scale = (1, 1, 1)
    camera.location = (3.4, -5.6, 2.7)
    apontar(camera, (0.0, 0.30, 0.10))
    dados.ortho_scale = 3.9
    cena.render.filepath = str(DESTINO_PREVIA)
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
    nos.get("Principled BSDF").inputs["Roughness"].default_value = 0.85

    obj = tubarao_martelo().objeto(material)
    bpy.context.view_layer.update()
    exportar_conferir(obj)
    renderizar(obj)
    print(f"Concluído: {DESTINO_FBX} e {DESTINO_PREVIA}. Unity não foi aberto.", flush=True)


if __name__ == "__main__":
    executar()
