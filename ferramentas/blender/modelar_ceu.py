"""Fase E7: modelos de aviões, sinalizador e supply drop, Blender 4.5 LTS.

Executar a partir da raiz C:\\RAFT-MOBILE:
  .\\ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe ^
    --background --factory-startup --python-exit-code 1 ^
    --python ferramentas/blender/modelar_ceu.py

Coordenadas de construção em eixos Unity: X direita, Y cima, Z frente.
1 unidade = 1 metro. Material único com cor de vértice (CorDeVertice).
Exporta 8 FBX em Jogo/Assets/_Projeto/Modelos/Ceu/ e 5 prévias Workbench
em Arte/Fontes/Previas/ceu_*.png. Não abre Unity nem grava .blend.
"""

from collections import Counter
import math
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


RAIZ = Path(__file__).resolve().parents[2]
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Ceu"
PREVIAS = RAIZ / "Arte/Fontes/Previas"

PALETA = {
    "branco_gelo":     "EDF5F8",
    "branco_sombra":   "C8DCE5",
    "cinza_claro":     "B8CCD6",
    "laranja":         "F06A28",
    "laranja_escuro":  "C24B18",
    "vermelho":        "D9423A",
    "vermelho_escuro": "A32B27",
    "petroleo":        "245C73",
    "petroleo_claro":  "397D96",
    "petroleo_escuro": "193E52",
    "vidro":           "2C4F6B",
    "vidro_claro":     "6FA4C2",
    "amarelo":         "F2C230",
    "metal":           "9FB8CF",
    "metal_escuro":    "5B738A",
    "noite":           "1B2A55",
    "madeira":         "D9A56A",
    "madeira_sombra":  "B27F4D",
    "madeira_escura":  "8A5A34",
    "corda":           "E2C795",
    "corda_escura":    "B89B6A",
}

LIMITES_MAX = {
    "AviaoMonomotor":      2500,
    "AviaoBimotor":        4000,
    "AviaoCargueiro":      5000,
    "PistolaSinalizadora":  800,
    "Cartucho":             150,
    "CaixaSuprimentos":     600,
    "Paraquedas":          1200,
    "ParaquedasMurcho":    1200,
}

# Perfil aerodinâmico de asa horizontal (fração da corda, fração da espessura).
# Faces 0..3 ficam no dorso (+Y) e 4..7 no bordo de fuga / barriga (-Y).
PERFIL_ASA = (
    (0.00,  0.00),
    (0.15,  0.42),
    (0.42,  0.55),
    (0.75,  0.34),
    (1.00,  0.045),
    (1.00, -0.045),
    (0.68, -0.26),
    (0.22, -0.32),
)

# Perfil simétrico para leme vertical (fração da corda, fração da espessura em X).
PERFIL_LEME = (
    (0.00,  0.00),
    (0.22,  0.46),
    (0.60,  0.40),
    (1.00,  0.06),
    (1.00, -0.06),
    (0.60, -0.40),
    (0.22, -0.46),
)


def cor_linear(nome):
    valores = [int(PALETA[nome][i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    lin = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in valores]
    # Múltiplos de 0.004 nunca caem em .xxx5, evitando desvios no round(c, 3) do FBX.
    return tuple(round(max(0.0, min(1.0, c)) * 250.0) / 250.0 for c in lin) + (1.0,)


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
        if isinstance(cor, str):
            self.cores.extend([cor] * len(faces))
        else:
            assert len(cor) == len(faces), (self.nome, len(cor), len(faces))
            self.cores.extend(cor)

    def objeto(self, material, pivo=(0.0, 0.0, 0.0), pai=None):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender(p) for p in self.vertices], [], self.faces)
        dados.materials.append(material)

        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face, cor in zip(dados.polygons, self.cores):
            rgba = cor_linear(cor)
            for indice in face.loop_indices:
                atributo.data[indice].color = rgba
        dados.color_attributes.active_color = atributo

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
        obj.location = para_blender(pivo)
        bpy.context.collection.objects.link(obj)
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        triangulos = obj.modifiers.new("Triangulação final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulos.name)
        dados.update()

        if pai is not None:
            obj.parent = pai
        return obj


# ---------- Primitivas geométricas fechadas (coordenadas Unity XYZ) ----------

def loft_secoes(m, secoes_pts, cores_quads, cor_ini, cor_fim):
    """Liga anéis fechados do mesmo número de pontos, tampando início e fim."""
    n_sec = len(secoes_pts)
    lados = len(secoes_pts[0])
    assert n_sec >= 2 and lados >= 3
    vertices = []
    for pts in secoes_pts:
        assert len(pts) == lados
        vertices.extend(pts)

    faces = [tuple(reversed(range(lados)))]
    cores = [cor_ini]
    for i in range(n_sec - 1):
        a0 = i * lados
        a1 = (i + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
            if isinstance(cores_quads, str):
                cores.append(cores_quads)
            else:
                cores.append(cores_quads[i * lados + j])
    ultimo = (n_sec - 1) * lados
    faces.append(tuple(ultimo + j for j in range(lados)))
    cores.append(cor_fim)
    m.juntar(vertices, faces, cores)


def aneis(m, centros, raios, cor, lados=8, eixo=None):
    """Tubo elíptico fechado ao longo de uma polilinha suave."""
    assert len(centros) >= 2 and len(centros) == len(raios)
    secoes = []
    anterior = None
    u = None
    for i, (centro, raio) in enumerate(zip(centros, raios)):
        tangente = Vector(centros[min(i + 1, len(centros) - 1)]) - Vector(centros[max(0, i - 1)])
        assert tangente.length > 1e-6, (m.nome, "centros coincidentes em aneis")
        tangente.normalize()
        if anterior is None:
            guia = Vector(eixo or ((0, 0, 1) if abs(tangente.z) < 0.85 else (0, 1, 0)))
            u = tangente.cross(guia).normalized()
        else:
            u = anterior.rotation_difference(tangente) @ u
        anterior = tangente.copy()
        v = tangente.cross(u).normalized()
        rx, ry = raio if isinstance(raio, tuple) else (raio, raio)
        pts = []
        for j in range(lados):
            a = math.tau * j / lados
            pts.append(tuple(Vector(centro) + u * (rx * math.cos(a)) + v * (ry * math.sin(a))))
        secoes.append(pts)

    if isinstance(cor, str):
        cores_q, c_ini, c_fim = cor, cor, cor
    else:
        assert len(cor) == len(centros) - 1
        cores_q = [c for c in cor for _ in range(lados)]
        c_ini, c_fim = cor[0], cor[-1]
    loft_secoes(m, secoes, cores_q, c_ini, c_fim)


def revolucao_eixo(m, origem, eixo_idx, perfil, cores_seg, lados=10, cor_ini=None, cor_fim=None):
    """Sólido de revolução fechado em torno do eixo X(0), Y(1) ou Z(2).
    Permite dobras para dentro (ex.: boca oca do cano) sem torção.
    """
    assert len(perfil) >= 2
    ox, oy, oz = origem
    secoes = []
    for pos, r in perfil:
        assert r > 1e-4, (m.nome, "raio zero em revolucao_eixo")
        pts = []
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = r * math.cos(a), r * math.sin(a)
            if eixo_idx == 0:
                pts.append((ox + pos, oy + ca, oz + sa))
            elif eixo_idx == 1:
                pts.append((ox + ca, oy + pos, oz + sa))
            else:
                pts.append((ox + ca, oy + sa, oz + pos))
        secoes.append(pts)

    if isinstance(cores_seg, str):
        cores_q = cores_seg
        c_ini = cor_ini or cores_seg
        c_fim = cor_fim or cores_seg
    else:
        assert len(cores_seg) == len(perfil) - 1
        cores_q = [c for c in cores_seg for _ in range(lados)]
        c_ini = cor_ini or cores_seg[0]
        c_fim = cor_fim or cores_seg[-1]
    loft_secoes(m, secoes, cores_q, c_ini, c_fim)


def caixa(m, centro, meios, cores):
    """Caixa fechada. `cores` pode ser 1 string ou lista [-Z, +Z, -Y, +Y, -X, +X]."""
    cx, cy, cz = centro
    mx, my, mz = meios
    v = [
        (cx - mx, cy - my, cz - mz),
        (cx + mx, cy - my, cz - mz),
        (cx + mx, cy + my, cz - mz),
        (cx - mx, cy + my, cz - mz),
        (cx - mx, cy - my, cz + mz),
        (cx + mx, cy - my, cz + mz),
        (cx + mx, cy + my, cz + mz),
        (cx - mx, cy + my, cz + mz),
    ]
    faces = [
        (0, 3, 2, 1),  # -Z
        (4, 5, 6, 7),  # +Z
        (0, 1, 5, 4),  # -Y
        (2, 3, 7, 6),  # +Y
        (0, 4, 7, 3),  # -X
        (1, 2, 6, 5),  # +X
    ]
    m.juntar(v, faces, cores)


def caixa_inclinada(m, p_ini, p_fim, meia_larg, meia_esp, cor):
    """Placa/rampa retangular fechada estendida de p_ini até p_fim (largura em X)."""
    v_ini = Vector(p_ini)
    v_fim = Vector(p_fim)
    dir_v = (v_fim - v_ini).normalized()
    normal = dir_v.cross(Vector((1.0, 0.0, 0.0))).normalized() * meia_esp
    x_vec = Vector((meia_larg, 0.0, 0.0))
    v = [
        tuple(v_ini - x_vec - normal),
        tuple(v_ini + x_vec - normal),
        tuple(v_ini + x_vec + normal),
        tuple(v_ini - x_vec + normal),
        tuple(v_fim - x_vec - normal),
        tuple(v_fim + x_vec - normal),
        tuple(v_fim + x_vec + normal),
        tuple(v_fim - x_vec + normal),
    ]
    faces = [
        (0, 3, 2, 1),
        (4, 5, 6, 7),
        (0, 1, 5, 4),
        (2, 3, 7, 6),
        (0, 4, 7, 3),
        (1, 2, 6, 5),
    ]
    m.juntar(v, faces, cor)


def asa_estacoes(m, estacoes, cores_seg, cor_pontas=None, vertical=False):
    """Constrói asa horizontal ou leme vertical fechado com perfil aerodinâmico.
    Horizontal: estacoes = [(x, y_c, z_frente, corda, espessura), ...].
    Vertical:   estacoes = [(y, x_c, z_frente, corda, espessura), ...].
    cores_seg[i] pode ser str ou (cor_cima, cor_baixo) para asa horizontal.
    """
    perfil = PERFIL_LEME if vertical else PERFIL_ASA
    lados = len(perfil)
    secoes = []
    for est in estacoes:
        if vertical:
            y, xc, zf, corda, esp = est
            secoes.append([(xc + tx * esp, y, zf - tz * corda) for tz, tx in perfil])
        else:
            x, yc, zf, corda, esp = est
            secoes.append([(x, yc + ty * esp, zf - tz * corda) for tz, ty in perfil])

    assert len(cores_seg) == len(estacoes) - 1
    cores_q = []
    for spec in cores_seg:
        if isinstance(spec, tuple):
            c_cima, c_baixo = spec
            for j in range(lados):
                cores_q.append(c_cima if j < 4 else c_baixo)
        else:
            cores_q.extend([spec] * lados)

    def _cor_ponta(spec):
        return spec[0] if isinstance(spec, tuple) else spec

    c_ini = cor_pontas or _cor_ponta(cores_seg[0])
    c_fim = cor_pontas or _cor_ponta(cores_seg[-1])
    loft_secoes(m, secoes, cores_q, c_ini, c_fim)


def fuselagem_secoes(m, secoes, lados, cor_fn, superelipse=1.0, cor_tras=None, cor_frente=None):
    """Fuselagem perfilada ao longo de Z.
    secoes: lista de (z, rx, ry_topo, ry_baixo, yc) em ordem crescente de Z.
    cor_fn(indice_seg, angulo_meio_rad) -> nome da cor na PALETA.
    """
    pts_secoes = []
    for z, rx, ry_t, ry_b, yc in secoes:
        pts = []
        for j in range(lados):
            a = math.tau * j / lados
            ca, sa = math.cos(a), math.sin(a)
            sx = math.copysign(abs(ca) ** superelipse, ca)
            sy = math.copysign(abs(sa) ** superelipse, sa)
            ry = ry_t if sa >= 0.0 else ry_b
            pts.append((rx * sx, yc + ry * sy, z))
        pts_secoes.append(pts)

    cores_q = []
    for i in range(len(secoes) - 1):
        for j in range(lados):
            ang = math.tau * (j + 0.5) / lados
            cores_q.append(cor_fn(i, ang))

    c_ini = cor_tras or cor_fn(0, 0.0)
    c_fim = cor_frente or cor_fn(len(secoes) - 2, 0.0)
    loft_secoes(m, pts_secoes, cores_q, c_ini, c_fim)


def nacele_motor(m, cx, cy, z_tras, z_frente, raio, cor_corpo="petroleo", cor_boca="laranja"):
    """Nacele aerodinâmico de motor turboélice/pistão com anel frontal vivo."""
    comp = z_frente - z_tras
    perfil = [
        (z_tras,                raio * 0.34),
        (z_tras + comp * 0.20,  raio * 0.72),
        (z_tras + comp * 0.52,  raio * 0.96),
        (z_tras + comp * 0.80,  raio * 1.00),
        (z_tras + comp * 0.94,  raio * 0.86),
        (z_frente,              raio * 0.58),
    ]
    cores = ["metal_escuro", cor_corpo, cor_corpo, cor_boca, cor_boca]
    revolucao_eixo(
        m, (cx, cy, 0.0), 2, perfil, cores, lados=10,
        cor_ini="petroleo_escuro", cor_fim="petroleo_escuro",
    )
    # Tomada de ar inferior estilizada (visível de baixo).
    caixa(
        m,
        (cx, cy - raio * 0.88, z_tras + comp * 0.74),
        (raio * 0.36, raio * 0.24, comp * 0.22),
        ["petroleo_escuro", "noite", "petroleo_escuro", cor_corpo, cor_corpo, cor_corpo],
    )


def criar_helice(nome, pivo, raio, n_pas, material, pai, angulo_inicial=0.35):
    """Objeto separado de hélice com pivô no cubo (eixo +Z local) para girar no Unity."""
    m = Malha(nome)
    # Spinner cônico aerodinâmico na frente.
    perfil_spinner = [
        (-raio * 0.08, raio * 0.145),
        ( raio * 0.05, raio * 0.165),
        ( raio * 0.18, raio * 0.115),
        ( raio * 0.30, raio * 0.048),
        ( raio * 0.35, raio * 0.015),
    ]
    revolucao_eixo(
        m, (0.0, 0.0, 0.0), 2, perfil_spinner,
        ["metal_escuro", "laranja", "laranja", "laranja"],
        lados=8, cor_ini="metal_escuro", cor_fim="laranja",
    )

    # Pás largas e estilizadas com ponta amarela para excelente leitura girando.
    secao_pa = (
        (-0.50,  0.00),
        (-0.22,  0.50),
        ( 0.25,  0.46),
        ( 0.50,  0.00),
        ( 0.22, -0.44),
        (-0.22, -0.46),
    )
    estacoes_pa = (
        (0.08, 0.11, 0.052, math.radians(32.0)),
        (0.46, 0.20, 0.040, math.radians(22.0)),
        (0.80, 0.18, 0.028, math.radians(16.0)),
        (1.00, 0.11, 0.018, math.radians(12.0)),
    )
    for k in range(n_pas):
        ang = angulo_inicial + math.tau * k / n_pas
        rad_dir = Vector((math.cos(ang), math.sin(ang), 0.0))
        tan_dir = Vector((-math.sin(ang), math.cos(ang), 0.0))
        z_dir = Vector((0.0, 0.0, 1.0))
        secoes = []
        for frac_r, frac_larg, frac_esp, passo in estacoes_pa:
            centro = rad_dir * (frac_r * raio) + z_dir * (raio * 0.03)
            larg = frac_larg * raio
            esp = frac_esp * raio
            cp, sp = math.cos(passo), math.sin(passo)
            eixo_c = tan_dir * cp + z_dir * sp
            eixo_e = -tan_dir * sp + z_dir * cp
            secoes.append([tuple(centro + eixo_c * (u * larg) + eixo_e * (v * esp)) for u, v in secao_pa])
        cores_pa = ["metal_escuro"] * 6 + ["metal_escuro"] * 6 + ["amarelo"] * 6
        loft_secoes(m, secoes, cores_pa, "metal_escuro", "amarelo")

    return m.objeto(material, pivo=pivo, pai=pai)


def casca_cupula(m, aneis_ext, polo_ext, aneis_int, polo_int,
                 cores_ext, cor_topo_ext, cores_int, cor_topo_int, cores_borda):
    """Superfície de cúpula com espessura real (100% fechada, visível por cima e por baixo)."""
    n_aneis = len(aneis_ext)
    lados = len(aneis_ext[0])
    assert len(aneis_int) == n_aneis

    vertices = []
    for anel in aneis_ext:
        assert len(anel) == lados
        vertices.extend(anel)
    idx_p_ext = len(vertices)
    vertices.append(polo_ext)

    base_int = len(vertices)
    for anel in aneis_int:
        assert len(anel) == lados
        vertices.extend(anel)
    idx_p_int = len(vertices)
    vertices.append(polo_int)

    faces = []
    cores = []

    # Superfície externa
    for r in range(n_aneis - 1):
        a0, a1 = r * lados, (r + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + j, a0 + k, a1 + k, a1 + j))
            cores.append(cores_ext[r][j])
    topo_ext_a = (n_aneis - 1) * lados
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((topo_ext_a + j, topo_ext_a + k, idx_p_ext))
        cores.append(cor_topo_ext[j] if isinstance(cor_topo_ext, list) else cor_topo_ext)

    # Superfície interna
    for r in range(n_aneis - 1):
        a0, a1 = base_int + r * lados, base_int + (r + 1) * lados
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((a0 + k, a0 + j, a1 + j, a1 + k))
            cores.append(cores_int[r][j])
    topo_int_a = base_int + (n_aneis - 1) * lados
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((topo_int_a + k, topo_int_a + j, idx_p_int))
        cores.append(cor_topo_int[j] if isinstance(cor_topo_int, list) else cor_topo_int)

    # Anel da borda conectando externa e interna
    for j in range(lados):
        k = (j + 1) % lados
        faces.append((k, j, base_int + j, base_int + k))
        cores.append(cores_borda[j])

    m.juntar(vertices, faces, cores)


# ---------- 1. AviaoMonomotor (vão ~10 m, asa alta, hélice separada "Helice") ----------

def aviao_monomotor(material):
    m = Malha("AviaoMonomotor")

    # Fuselagem: centro de massa na origem (0, 0, 0), comprimento ~7,3 m.
    secoes = [
        (-4.10, 0.11, 0.16, 0.11,  0.22),  # 0: cauda
        (-3.25, 0.19, 0.27, 0.18,  0.16),  # 1
        (-2.15, 0.35, 0.42, 0.32,  0.06),  # 2
        (-1.00, 0.56, 0.60, 0.46, -0.02),  # 3: trás da cabine
        ( 0.05, 0.66, 0.69, 0.52, -0.04),  # 4: centro sob a asa
        ( 0.92, 0.64, 0.67, 0.50, -0.04),  # 5: topo do para-brisa
        ( 1.54, 0.58, 0.36, 0.46, -0.02),  # 6: base do para-brisa / capô
        ( 2.48, 0.52, 0.33, 0.42, -0.01),  # 7: capô do motor
        ( 3.00, 0.41, 0.28, 0.34,  0.00),  # 8: anel laranja frontal
        ( 3.18, 0.22, 0.16, 0.18,  0.01),  # 9: fechamento do capô
    ]

    def cor_fus(seg, ang):
        sa = math.sin(ang)
        if seg == 5 and sa > 0.22:
            return "vidro_claro" if abs(math.cos(ang)) < 0.35 else "vidro"
        if seg == 8:
            return "laranja"
        if seg == 7 and sa < -0.35:
            return "laranja"
        if sa < -0.32:
            return "petroleo"
        if -0.32 <= sa <= 0.08:
            return "laranja"
        return "branco_gelo"

    fuselagem_secoes(
        m, secoes, lados=12, cor_fn=cor_fus, superelipse=0.86,
        cor_tras="petroleo", cor_frente="petroleo_escuro",
    )

    # Janelas laterais da cabine em relevo suave.
    for s in (-1.0, 1.0):
        caixa(m, (s * 0.61, 0.28, 0.12), (0.06, 0.21, 0.62), "vidro")

    # Asa alta: envergadura exata de 10,0 m (-5,0 a +5,0), faixas fortes vistas de baixo.
    est_asa = [
        (-5.00, 0.82, 0.68, 1.24, 0.18),
        (-4.00, 0.78, 0.76, 1.38, 0.21),
        (-3.00, 0.74, 0.84, 1.52, 0.24),
        (-2.00, 0.70, 0.90, 1.64, 0.27),
        (-0.85, 0.65, 0.95, 1.74, 0.30),
        ( 0.00, 0.63, 0.96, 1.76, 0.30),
        ( 0.85, 0.65, 0.95, 1.74, 0.30),
        ( 2.00, 0.70, 0.90, 1.64, 0.27),
        ( 3.00, 0.74, 0.84, 1.52, 0.24),
        ( 4.00, 0.78, 0.76, 1.38, 0.21),
        ( 5.00, 0.82, 0.68, 1.24, 0.18),
    ]
    cores_asa = [
        "laranja",                      # -5..-4 ponta
        ("branco_gelo", "branco_gelo"), # -4..-3
        "vermelho",                     # -3..-2 faixa forte
        ("branco_gelo", "branco_gelo"), # -2..-0.85
        ("branco_gelo", "petroleo"),    # centro esquerdo
        ("branco_gelo", "petroleo"),    # centro direito
        ("branco_gelo", "branco_gelo"), # +0.85..+2
        "vermelho",                     # +2..+3 faixa forte
        ("branco_gelo", "branco_gelo"), # +3..+4
        "laranja",                      # +4..+5 ponta
    ]
    asa_estacoes(m, est_asa, cores_asa, cor_pontas="laranja")

    # Montantes diagonais da asa alta.
    for s in (-1.0, 1.0):
        aneis(m, [(s * 0.46, -0.38, 0.25), (s * 2.45, 0.68, 0.32)],
              [(0.048, 0.072), (0.045, 0.068)], "petroleo", lados=6)

    # Estabilizador horizontal (vão 3,6 m).
    est_horiz = [
        (-1.80, 0.30, -3.28, 0.64, 0.10),
        (-1.15, 0.30, -3.18, 0.80, 0.12),
        ( 0.00, 0.30, -3.08, 0.98, 0.14),
        ( 1.15, 0.30, -3.18, 0.80, 0.12),
        ( 1.80, 0.30, -3.28, 0.64, 0.10),
    ]
    asa_estacoes(m, est_horiz, ["laranja", "branco_gelo", "branco_gelo", "laranja"], cor_pontas="laranja")

    # Leme vertical.
    est_leme = [
        (0.24, 0.0, -2.55, 1.52, 0.16),
        (0.76, 0.0, -3.00, 1.18, 0.13),
        (1.18, 0.0, -3.32, 0.92, 0.11),
        (1.52, 0.0, -3.52, 0.72, 0.09),
    ]
    asa_estacoes(m, est_leme, ["petroleo", "laranja", "vermelho"], cor_pontas="vermelho", vertical=True)

    # Trem de pouso fixo estilizado com carenagens ("botinhas") laranja.
    for s in (-1.0, 1.0):
        aneis(m, [(s * 0.38, -0.44, 0.86), (s * 1.02, -1.14, 0.94)],
              [(0.055, 0.075), (0.050, 0.068)], "petroleo_escuro", lados=6)
        # Carenagem aerodinâmica da roda.
        aneis(m, [(s * 1.04, -1.16, 0.46), (s * 1.04, -1.15, 0.96), (s * 1.04, -1.17, 1.38)],
              [(0.07, 0.09), (0.16, 0.19), (0.08, 0.10)], "laranja", lados=8)
        # Roda sobressaindo embaixo.
        revolucao_eixo(m, (s * 1.04, -1.27, 0.95), 0,
                       [(-0.085, 0.15), (-0.07, 0.18), (0.07, 0.18), (0.085, 0.15)],
                       "noite", lados=8)
    # Bequilha traseira.
    aneis(m, [(0.0, 0.12, -3.65), (0.0, -0.14, -3.82)], [0.04, 0.035], "petroleo_escuro", lados=6)
    revolucao_eixo(m, (0.0, -0.20, -3.85), 0, [(-0.045, 0.09), (0.045, 0.09)], "noite", lados=6)

    raiz = m.objeto(material)
    criar_helice("Helice", (0.0, 0.01, 3.22), raio=0.96, n_pas=2, material=material, pai=raiz)
    return raiz


# ---------- 2. AviaoBimotor (vão ~18 m, 2 hélices separadas) ----------

def aviao_bimotor(material):
    m = Malha("AviaoBimotor")

    # Fuselagem utilitária de salvamento marítimo (~13,0 m de comprimento).
    secoes = [
        (-6.85, 0.15, 0.24, 0.16,  0.52),  # 0: cauda
        (-5.65, 0.30, 0.44, 0.28,  0.38),  # 1
        (-4.10, 0.56, 0.68, 0.48,  0.18),  # 2
        (-2.25, 0.86, 0.94, 0.74,  0.02),  # 3
        (-0.40, 1.04, 1.12, 0.92, -0.05),  # 4: sob a asa
        ( 1.65, 1.06, 1.14, 0.94, -0.05),  # 5: frente da cabine
        ( 3.20, 1.00, 1.08, 0.88, -0.04),  # 6: topo do para-brisa
        ( 4.25, 0.88, 0.64, 0.78, -0.04),  # 7: base do para-brisa
        ( 5.30, 0.66, 0.46, 0.56, -0.06),  # 8: nariz
        ( 5.90, 0.38, 0.28, 0.34, -0.08),  # 9: ponta laranja
        ( 6.18, 0.14, 0.11, 0.13, -0.09),  # 10: fechamento
    ]

    def cor_fus(seg, ang):
        sa = math.sin(ang)
        if seg == 6 and sa > 0.18:
            return "vidro_claro" if abs(math.cos(ang)) < 0.38 else "vidro"
        if seg >= 8:
            return "laranja"
        if seg == 7 and sa < -0.45:
            return "vermelho"
        if sa < -0.78:
            return "vermelho"
        if sa < -0.25:
            return "petroleo"
        if -0.25 <= sa <= 0.08:
            return "laranja"
        return "branco_gelo"

    fuselagem_secoes(
        m, secoes, lados=14, cor_fn=cor_fus, superelipse=0.84,
        cor_tras="petroleo", cor_frente="laranja",
    )

    # Janelinhas laterais estilizadas.
    for s in (-1.0, 1.0):
        for z_jan in (2.35, 1.25, 0.15, -0.95):
            caixa(m, (s * 1.00, 0.36, z_jan), (0.09, 0.24, 0.34), "vidro")

    # Asa alta de 18,0 m de envergadura (-9,0 a +9,0).
    est_asa = [
        (-9.00, 1.32, 1.22, 1.54, 0.22),
        (-7.20, 1.24, 1.38, 1.84, 0.26),
        (-5.70, 1.17, 1.50, 2.08, 0.30),
        (-4.20, 1.10, 1.60, 2.30, 0.34),
        (-2.40, 1.03, 1.68, 2.52, 0.38),
        (-1.00, 0.98, 1.72, 2.66, 0.40),
        ( 0.00, 0.96, 1.74, 2.70, 0.40),
        ( 1.00, 0.98, 1.72, 2.66, 0.40),
        ( 2.40, 1.03, 1.68, 2.52, 0.38),
        ( 4.20, 1.10, 1.60, 2.30, 0.34),
        ( 5.70, 1.17, 1.50, 2.08, 0.30),
        ( 7.20, 1.24, 1.38, 1.84, 0.26),
        ( 9.00, 1.32, 1.22, 1.54, 0.22),
    ]
    cores_asa = [
        "laranja",                      # -9.0..-7.2 ponta
        ("branco_gelo", "branco_gelo"), # -7.2..-5.7
        "vermelho",                     # -5.7..-4.2 faixa externa
        ("branco_gelo", "branco_gelo"), # -4.2..-2.4 (motor)
        ("branco_gelo", "petroleo"),    # -2.4..-1.0 faixa interna embaixo
        ("branco_gelo", "petroleo"),    # centro E
        ("branco_gelo", "petroleo"),    # centro D
        ("branco_gelo", "petroleo"),    # +1.0..+2.4
        ("branco_gelo", "branco_gelo"), # +2.4..+4.2
        "vermelho",                     # +4.2..+5.7 faixa externa
        ("branco_gelo", "branco_gelo"), # +5.7..+7.2
        "laranja",                      # +7.2..+9.0 ponta
    ]
    asa_estacoes(m, est_asa, cores_asa, cor_pontas="laranja")

    # Dois naceles de motor e flutuadores de ponta de asa (silhueta forte vista de baixo).
    for s in (-1.0, 1.0):
        nacele_motor(m, s * 3.20, 0.94, z_tras=-0.45, z_frente=2.88, raio=0.48)
        # Flutuador sob o terço externo da asa.
        aneis(
            m,
            [(s * 7.35, 0.36, -0.95), (s * 7.35, 0.34, 0.10),
             (s * 7.35, 0.34, 1.05), (s * 7.35, 0.40, 1.55)],
            [(0.09, 0.11), (0.28, 0.26), (0.25, 0.23), (0.08, 0.09)],
            ["petroleo", "laranja", "laranja"], lados=8,
        )
        aneis(m, [(s * 7.35, 0.54, 0.15), (s * 7.35, 1.24, 0.35)], [0.085, 0.085], "petroleo_escuro", lados=6)

    # Leme vertical grande.
    est_leme = [
        (0.42, 0.0, -4.25, 2.55, 0.24),
        (1.38, 0.0, -5.05, 1.92, 0.20),
        (2.25, 0.0, -5.72, 1.48, 0.16),
        (3.12, 0.0, -6.18, 1.15, 0.13),
    ]
    asa_estacoes(m, est_leme, ["petroleo", "laranja", "vermelho"], cor_pontas="vermelho", vertical=True)

    # Estabilizador horizontal em meia-cauda (vão 6,0 m).
    est_horiz = [
        (-3.00, 1.38, -5.78, 0.95, 0.14),
        (-1.90, 1.38, -5.56, 1.24, 0.17),
        ( 0.00, 1.38, -5.32, 1.60, 0.21),
        ( 1.90, 1.38, -5.56, 1.24, 0.17),
        ( 3.00, 1.38, -5.78, 0.95, 0.14),
    ]
    asa_estacoes(m, est_horiz, ["laranja", "branco_gelo", "branco_gelo", "laranja"], cor_pontas="laranja")

    raiz = m.objeto(material)
    criar_helice("Helice_E", (-3.20, 0.94, 2.94), raio=1.28, n_pas=3, material=material, pai=raiz, angulo_inicial=0.20)
    criar_helice("Helice_D", ( 3.20, 0.94, 2.94), raio=1.28, n_pas=3, material=material, pai=raiz, angulo_inicial=0.75)
    return raiz


# ---------- 3. AviaoCargueiro (vão ~30 m, 4 motores, rampa traseira) ----------

def aviao_cargueiro(material):
    m = Malha("AviaoCargueiro")

    # Fuselagem larga e robusta (~22,2 m de comprimento, ~4,1 m de largura).
    # De z = -3.8 até -9.6 a barriga sobe formando a rampa traseira de carga.
    secoes = [
        (-11.80, 0.24, 0.36, 0.26,  1.65),  # 0: ponta da cauda
        (-10.10, 0.56, 0.80, 0.48,  1.42),  # 1
        ( -8.60, 1.05, 1.28, 0.66,  1.06),  # 2: topo da rampa
        ( -6.40, 1.62, 1.72, 1.06,  0.54),  # 3: meio da rampa
        ( -3.80, 2.02, 2.08, 1.76,  0.00),  # 4: início da rampa traseira
        ( -1.00, 2.08, 2.15, 1.82, -0.02),  # 5: corpo central sob a asa
        (  2.50, 2.08, 2.15, 1.82, -0.02),  # 6: corpo central frente
        (  5.40, 1.98, 2.05, 1.76, -0.02),  # 7: antes da cabine
        (  7.00, 1.78, 1.84, 1.62, -0.04),  # 8: topo do cockpit
        (  8.45, 1.48, 1.12, 1.38, -0.08),  # 9: base do cockpit
        (  9.70, 1.02, 0.78, 0.94, -0.14),  # 10: nariz
        ( 10.42, 0.42, 0.34, 0.40, -0.18),  # 11: radome frontal
    ]

    def cor_fus(seg, ang):
        sa = math.sin(ang)
        if seg == 8 and sa > 0.14:
            return "vidro_claro" if abs(math.cos(ang)) < 0.42 else "vidro"
        if seg == 10:
            return "laranja"
        if seg == 9 and sa < -0.50:
            return "laranja"
        # Faixas longitudinais bem fortes na barriga para leitura de baixo a 110 m.
        if sa < -0.78:
            return "vermelho"
        if sa < -0.35:
            return "petroleo"
        if -0.35 <= sa <= -0.08:
            return "laranja"
        return "branco_gelo" if sa > 0.25 else "cinza_claro"

    fuselagem_secoes(
        m, secoes, lados=16, cor_fn=cor_fus, superelipse=0.74,
        cor_tras="petroleo", cor_frente="petroleo_escuro",
    )

    # Rampa traseira de carga bem marcada em relevo sob a barriga inclinada.
    # Em caixa_inclinada, normal = dir_v x (+X) aponta para baixo/trás (+normal = face 3 externa).
    caixa_inclinada(
        m,
        p_ini=(0.0, -1.62, -4.05),
        p_fim=(0.0,  0.18, -8.10),
        meia_larg=0.88,
        meia_esp=0.14,
        cor=["petroleo_escuro", "petroleo_escuro", "petroleo_escuro", "laranja", "petroleo_escuro", "petroleo_escuro"],
    )
    # 3 nervuras longitudinais na rampa traseira para destacar a porta de carga.
    for x_nerv in (-0.52, 0.0, 0.52):
        caixa_inclinada(
            m,
            p_ini=(x_nerv, -1.72, -4.20),
            p_fim=(x_nerv,  0.07, -7.95),
            meia_larg=0.095,
            meia_esp=0.07,
            cor="petroleo_escuro",
        )

    # Saliências laterais do trem de pouso ("bochechas" típicas de cargueiro pesado).
    for s in (-1.0, 1.0):
        aneis(
            m,
            [(s * 2.02, -1.18, -2.95), (s * 2.12, -1.18, -1.60),
             (s * 2.12, -1.18,  1.80), (s * 2.00, -1.18,  3.15)],
            [(0.18, 0.24), (0.56, 0.66), (0.56, 0.66), (0.18, 0.24)],
            ["petroleo", "laranja", "petroleo"], lados=8,
        )

    # Asa alta gigante: envergadura exata de 30,0 m (-15,0 a +15,0).
    est_asa = [
        (-15.00, 1.72, 1.55, 2.05, 0.28),
        (-11.80, 1.82, 2.05, 2.72, 0.38),
        ( -9.80, 1.88, 2.34, 3.16, 0.45),
        ( -7.20, 1.95, 2.66, 3.68, 0.54),
        ( -5.60, 1.98, 2.82, 3.96, 0.58),
        ( -3.20, 2.02, 2.94, 4.24, 0.64),
        ( -1.80, 2.04, 2.98, 4.35, 0.66),
        (  0.00, 2.05, 3.00, 4.40, 0.66),
        (  1.80, 2.04, 2.98, 4.35, 0.66),
        (  3.20, 2.02, 2.94, 4.24, 0.64),
        (  5.60, 1.98, 2.82, 3.96, 0.58),
        (  7.20, 1.95, 2.66, 3.68, 0.54),
        (  9.80, 1.88, 2.34, 3.16, 0.45),
        ( 11.80, 1.82, 2.05, 2.72, 0.38),
        ( 15.00, 1.72, 1.55, 2.05, 0.28),
    ]
    cores_asa = [
        "laranja",                       # -15.0..-11.8 ponta enorme
        ("branco_gelo", "cinza_claro"),  # -11.8..-9.8
        ("branco_gelo", "branco_gelo"),  # -9.8..-7.2 (motor externo)
        "vermelho",                      # -7.2..-5.6 faixa entre motores
        ("branco_gelo", "branco_gelo"),  # -5.6..-3.2 (motor interno)
        ("branco_gelo", "petroleo"),     # -3.2..-1.8 faixa interna
        ("branco_gelo", "petroleo"),     # centro E
        ("branco_gelo", "petroleo"),     # centro D
        ("branco_gelo", "petroleo"),     # +1.8..+3.2
        ("branco_gelo", "branco_gelo"),  # +3.2..+5.6
        "vermelho",                      # +5.6..+7.2 faixa entre motores
        ("branco_gelo", "branco_gelo"),  # +7.2..+9.8
        ("branco_gelo", "cinza_claro"),  # +9.8..+11.8
        "laranja",                       # +11.8..+15.0 ponta enorme
    ]
    asa_estacoes(m, est_asa, cores_asa, cor_pontas="laranja")

    # Quatro naceles de motor (internos mais à frente, externos acompanhando o bordo).
    motores = (
        ("Helice_E1", -8.60, 1.48, -0.75, 3.85, 0.56, 0.15),
        ("Helice_E2", -4.40, 1.56, -0.30, 4.35, 0.60, 0.55),
        ("Helice_D1",  4.40, 1.56, -0.30, 4.35, 0.60, 0.30),
        ("Helice_D2",  8.60, 1.48, -0.75, 3.85, 0.56, 0.85),
    )
    for _, mx, my, zt, zf, mr, _ in motores:
        nacele_motor(m, mx, my, z_tras=zt, z_frente=zf, raio=mr)

    # Leme vertical imponente.
    est_leme = [
        (1.65, 0.0,  -7.20, 4.35, 0.40),
        (3.25, 0.0,  -8.65, 3.30, 0.32),
        (4.85, 0.0,  -9.95, 2.45, 0.25),
        (6.35, 0.0, -10.85, 1.82, 0.20),
    ]
    asa_estacoes(m, est_leme, ["petroleo", "laranja", "vermelho"], cor_pontas="vermelho", vertical=True)

    # Estabilizador horizontal (vão 10,8 m).
    est_horiz = [
        (-5.40, 1.85, -10.25, 1.18, 0.18),
        (-3.60, 1.85,  -9.85, 1.58, 0.23),
        (-1.80, 1.85,  -9.45, 1.98, 0.28),
        ( 0.00, 1.85,  -9.25, 2.24, 0.32),
        ( 1.80, 1.85,  -9.45, 1.98, 0.28),
        ( 3.60, 1.85,  -9.85, 1.58, 0.23),
        ( 5.40, 1.85, -10.25, 1.18, 0.18),
    ]
    asa_estacoes(
        m, est_horiz,
        ["laranja", ("branco_gelo", "vermelho"), "branco_gelo",
         "branco_gelo", ("branco_gelo", "vermelho"), "laranja"],
        cor_pontas="laranja",
    )

    raiz = m.objeto(material)
    for nome_h, mx, my, _, zf, _, ang0 in motores:
        criar_helice(nome_h, (mx, my, zf + 0.08), raio=1.65, n_pas=4,
                     material=material, pai=raiz, angulo_inicial=ang0)
    return raiz


# ---------- 4. PistolaSinalizadora (cabo na origem como ferramentas) ----------

def pistola_sinalizadora(material):
    m = Malha("PistolaSinalizadora")

    # Empunhadura anatômica passando exatamente pela origem (0, 0, 0), como Gancho/Vara.
    aneis(
        m,
        [(0.0, -0.098, -0.025),
         (0.0, -0.050, -0.012),
         (0.0,  0.000,  0.000),
         (0.0,  0.052,  0.012),
         (0.0,  0.088,  0.010)],
        [(0.021, 0.028), (0.022, 0.029), (0.022, 0.028), (0.023, 0.031), (0.025, 0.036)],
        ["laranja_escuro", "laranja", "laranja", "laranja"],
        lados=10,
    )
    # Talas laterais emborrachadas no cabo para contraste e aderência.
    for s in (-1.0, 1.0):
        caixa(m, (s * 0.020, -0.012, -0.003), (0.006, 0.044, 0.017), "petroleo_escuro")

    # Base/tampa inferior do cabo.
    caixa(m, (0.0, -0.102, -0.026), (0.024, 0.010, 0.032), "metal_escuro")

    # Corpo / culatra (frame robusto).
    caixa(
        m, (0.0, 0.100, 0.006), (0.027, 0.034, 0.064),
        ["laranja_escuro", "laranja_escuro", "laranja_escuro", "laranja", "laranja", "laranja"],
    )
    # Dobradiça inferior de quebra do cano.
    revolucao_eixo(
        m, (0.0, 0.076, 0.068), 0,
        [(-0.031, 0.014), (-0.028, 0.016), (0.028, 0.016), (0.031, 0.014)],
        "metal_escuro", lados=8,
    )

    # Cano grosso de sinalizador com faixa branca e boca oca escura (sem torção).
    perfil_cano = [
        (0.045, 0.029),  # colar da culatra
        (0.066, 0.027),  # início do cano
        (0.162, 0.027),  # corpo principal
        (0.170, 0.0285), # faixa branca
        (0.204, 0.0285), # fim da faixa branca
        (0.212, 0.031),  # reforço da boca
        (0.246, 0.031),  # frente da boca
        (0.244, 0.020),  # entrada interna
        (0.190, 0.018),  # fundo escuro do cano
    ]
    cores_cano = [
        "laranja_escuro",
        "laranja",
        "branco_gelo",
        "branco_gelo",
        "laranja",
        "laranja",
        "noite",
        "noite",
    ]
    revolucao_eixo(
        m, (0.0, 0.107, 0.0), 2, perfil_cano, cores_cano,
        lados=12, cor_ini="laranja_escuro", cor_fim="noite",
    )

    # Massa de mira na ponta do cano.
    caixa(m, (0.0, 0.141, 0.224), (0.005, 0.011, 0.014), "amarelo")

    # Cão (martelo) traseiro.
    aneis(
        m,
        [(0.0, 0.110, -0.044), (0.0, 0.128, -0.064), (0.0, 0.136, -0.074)],
        [(0.009, 0.012), (0.009, 0.011), (0.010, 0.008)],
        "metal_escuro", lados=6,
    )

    # Guarda-mato em arco fechado.
    aneis(
        m,
        [(0.0, 0.014, 0.020), (0.0, 0.014, 0.066),
         (0.0, 0.038, 0.088), (0.0, 0.074, 0.082)],
        [0.0075, 0.0075, 0.0075, 0.0075],
        "laranja_escuro", lados=6,
    )

    # Gatilho curvado.
    aneis(
        m,
        [(0.0, 0.072, 0.044), (0.0, 0.048, 0.054), (0.0, 0.029, 0.042)],
        [(0.0055, 0.0075), (0.0055, 0.0075), (0.0050, 0.0065)],
        "metal_escuro", lados=6,
    )

    return m.objeto(material)


# ---------- 5. Cartucho (cilindro laranja/vermelho com tampa, <= 150 tri) ----------

def cartucho(material):
    m = Malha("Cartucho")
    # 7 segmentos x 8 lados = 112 tri laterais + 12 tampas = 124 triângulos.
    perfil = [
        (-0.056, 0.0255),  # base do aro metálico
        (-0.049, 0.0255),  # topo do aro
        (-0.047, 0.0225),  # base de latão
        (-0.024, 0.0225),  # fim do latão
        ( 0.018, 0.0215),  # corpo vermelho
        ( 0.038, 0.0215),  # faixa laranja
        ( 0.041, 0.0240),  # tampa saliente
        ( 0.056, 0.0210),  # topo da tampa
    ]
    cores = [
        "amarelo",
        "amarelo",
        "amarelo",
        "vermelho",
        "laranja",
        "laranja",
        "laranja_escuro",
    ]
    revolucao_eixo(
        m, (0.0, 0.0, 0.0), 1, perfil, cores,
        lados=8, cor_ini="amarelo", cor_fim="branco_gelo",
    )
    return m.objeto(material)


# ---------- 6. CaixaSuprimentos (pivô NA LINHA D'ÁGUA y=0, <= 600 tri) ----------

def caixa_suprimentos(material):
    m = Malha("CaixaSuprimentos")

    # Base em y = -0,28 m, topo da tampa em y = +0,48 m -> linha d'água em y = 0.
    # Corpo principal de madeira.
    caixa(
        m, (0.0, 0.07, 0.0), (0.41, 0.34, 0.41),
        ["madeira", "madeira", "madeira_escura", "madeira", "madeira_sombra", "madeira_sombra"],
    )

    # Tampa superior com borda laranja de salvamento.
    caixa(
        m, (0.0, 0.435, 0.0), (0.445, 0.045, 0.445),
        ["laranja", "laranja", "madeira_escura", "madeira", "laranja", "laranja"],
    )

    # 4 cantoneiras metálicas verticais nos cantos.
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            caixa(m, (sx * 0.395, 0.065, sz * 0.395), (0.050, 0.345, 0.050), "petroleo")

    # 2 cintas metálicas horizontais (inferior e superior).
    caixa(m, (0.0, -0.235, 0.0), (0.438, 0.036, 0.438), "petroleo_escuro")
    caixa(m, (0.0,  0.355, 0.0), (0.438, 0.034, 0.438), "petroleo_escuro")

    # Cruz pintada (painel branco gelo + cruz vermelha) nos 4 lados e no topo.
    y_cruz = 0.095
    # Lados +Z e -Z
    for s in (-1.0, 1.0):
        caixa(m, (0.0, y_cruz, s * 0.416), (0.21, 0.21, 0.012), "branco_gelo")
        caixa(m, (0.0, y_cruz, s * 0.427), (0.055, 0.16, 0.010), "vermelho")
        caixa(m, (0.0, y_cruz, s * 0.427), (0.16, 0.055, 0.010), "vermelho")
    # Lados +X e -X
    for s in (-1.0, 1.0):
        caixa(m, (s * 0.416, y_cruz, 0.0), (0.012, 0.21, 0.21), "branco_gelo")
        caixa(m, (s * 0.427, y_cruz, 0.0), (0.010, 0.16, 0.055), "vermelho")
        caixa(m, (s * 0.427, y_cruz, 0.0), (0.010, 0.055, 0.16), "vermelho")
    # Topo da tampa
    caixa(m, (0.0, 0.484, 0.0), (0.23, 0.010, 0.23), "branco_gelo")
    caixa(m, (0.0, 0.493, 0.0), (0.062, 0.008, 0.175), "vermelho")
    caixa(m, (0.0, 0.493, 0.0), (0.175, 0.008, 0.062), "vermelho")

    # 2 alças laterais robustas em U (+X e -X, acima da cruz).
    for s in (-1.0, 1.0):
        aneis(
            m,
            [(s * 0.42, 0.34, -0.14),
             (s * 0.495, 0.34, -0.13),
             (s * 0.495, 0.34,  0.13),
             (s * 0.42, 0.34,  0.14)],
            [0.018, 0.018, 0.018, 0.018],
            "metal", lados=4, eixo=(0.0, 1.0, 0.0),
        )

    # 4 olhais de amarração nos cantos da tampa.
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            caixa(m, (sx * 0.34, 0.495, sz * 0.34), (0.036, 0.028, 0.036), "metal_escuro")

    return m.objeto(material)


# ---------- 7. Paraquedas (aberto, cúpula em gomos + cordas, <= 1.200 tri) ----------

def _cores_cupula_gomos(n_aneis, lados):
    """Alterna gomos laranja de salvamento e branco gelo, com saia e topo contrastantes."""
    cores_ext = []
    cores_int = []
    for r in range(n_aneis - 1):
        linha_ext = []
        linha_int = []
        for j in range(lados):
            gomo = j // 2
            if r == 0:
                c = "vermelho" if gomo % 2 == 0 else "petroleo"
                linha_ext.append(c)
                linha_int.append(c)
            else:
                if gomo % 2 == 0:
                    linha_ext.append("laranja")
                    linha_int.append("laranja_escuro")
                else:
                    linha_ext.append("branco_gelo")
                    linha_int.append("branco_sombra")
        cores_ext.append(linha_ext)
        cores_int.append(linha_int)

    cor_topo_ext = ["vermelho" if (j // 2) % 2 == 0 else "branco_gelo" for j in range(lados)]
    cor_topo_int = ["vermelho_escuro" if (j // 2) % 2 == 0 else "branco_sombra" for j in range(lados)]
    cores_borda = ["vermelho" if (j // 2) % 2 == 0 else "petroleo" for j in range(lados)]
    return cores_ext, cor_topo_ext, cores_int, cor_topo_int, cores_borda


def paraquedas_aberto(material):
    m = Malha("Paraquedas")

    # 12 gomos (24 lados): j par = costura das cordas, j ímpar = crista estufada do gomo.
    lados = 24
    # (y, raio, estufado_crista, recorte_saia)
    niveis = (
        (2.46, 1.84, 0.085, 0.065),
        (2.84, 1.98, 0.095, 0.015),
        (3.24, 1.76, 0.085, 0.000),
        (3.58, 1.24, 0.055, 0.000),
        (3.80, 0.56, 0.025, 0.000),
    )
    aneis_ext, aneis_int = [], []
    pontos_costura = []
    for idx_r, (y_base, r_base, estuf, recorte) in enumerate(niveis):
        pts_e, pts_i = [], []
        for j in range(lados):
            a = math.tau * j / lados
            eh_crista = (j % 2 == 1)
            r_e = r_base + (estuf if eh_crista else -estuf * 0.30)
            y_e = y_base + (recorte if eh_crista else 0.0)
            r_i = r_e - 0.045
            y_i = y_e + (0.012 if idx_r == 0 else -0.042)
            ca, sa = math.cos(a), math.sin(a)
            pts_e.append((r_e * ca, y_e, r_e * sa))
            pts_i.append((r_i * ca, y_i, r_i * sa))
            if idx_r == 0 and not eh_crista:
                pontos_costura.append(((r_e - 0.03) * ca, y_e + 0.02, (r_e - 0.03) * sa))
        aneis_ext.append(pts_e)
        aneis_int.append(pts_i)

    cores_ext, c_top_e, cores_int, c_top_i, c_borda = _cores_cupula_gomos(len(niveis), lados)
    casca_cupula(
        m, aneis_ext, (0.0, 3.91, 0.0), aneis_int, (0.0, 3.85, 0.0),
        cores_ext, c_top_e, cores_int, c_top_i, c_borda,
    )

    # 12 cordas convergindo no ponto de engate na origem (0, 0, 0).
    for px, py, pz in pontos_costura:
        meio = (px * 0.52, py * 0.50, pz * 0.52)
        aneis(m, [(0.0, 0.04, 0.0), meio, (px, py, pz)], [0.014, 0.015, 0.015], "corda", lados=4)

    # Nó e anel de engate exatamente na origem (0, 0, 0).
    revolucao_eixo(
        m, (0.0, 0.0, 0.0), 1,
        [(-0.02, 0.042), (0.02, 0.056), (0.075, 0.050), (0.11, 0.036)],
        ["metal_escuro", "corda_escura", "corda_escura"],
        lados=8, cor_ini="metal_escuro", cor_fim="corda_escura",
    )
    return m.objeto(material)


# ---------- 8. ParaquedasMurcho (caído na água, <= 1.200 tri) ----------

def paraquedas_murcho(material):
    m = Malha("ParaquedasMurcho")

    # Pivô (0, 0, 0) no ponto de amarração na linha d'água; pano desinflado caído atrás (-Z).
    lados = 24
    cz = -1.95
    niveis = (
        (1.55, 0.03, 0.055),
        (1.25, 0.09, 0.070),
        (0.88, 0.17, 0.065),
        (0.54, 0.23, 0.045),
        (0.24, 0.27, 0.022),
    )
    aneis_ext, aneis_int = [], []
    indices_corda = (0, 2, 4, 5, 7, 8, 10, 12)
    pontos_borda = []
    for idx_r, (r_base, y_base, amp_dobra) in enumerate(niveis):
        pts_e, pts_i = [], []
        for j in range(lados):
            a = math.tau * j / lados
            # Ondas irregulares de tecido molhado e dobrado sobre a água.
            onda_r = 1.0 + 0.14 * math.sin(2.0 * a + 0.6) + 0.08 * math.cos(5.0 * a - 0.9)
            if j % 2 == 1:
                onda_r += 0.045
            dobra_y = amp_dobra * (0.65 * math.sin(3.0 * a + idx_r * 0.55) + 0.35 * math.cos(6.0 * a - 0.4))
            r_atual = r_base * onda_r
            x = r_atual * math.cos(a) * 1.06
            z = cz + r_atual * math.sin(a) * 0.85
            y_e = max(0.025, y_base + dobra_y)
            # Deslocamento puramente vertical garante espessura uniforme e zero auto-interseção.
            y_i = y_e - 0.032
            pts_e.append((x, y_e, z))
            pts_i.append((x, y_i, z))
            if idx_r == 0 and j in indices_corda:
                pontos_borda.append((x, y_e, z))
        aneis_ext.append(pts_e)
        aneis_int.append(pts_i)

    cores_ext, c_top_e, cores_int, c_top_i, c_borda = _cores_cupula_gomos(len(niveis), lados)
    casca_cupula(
        m, aneis_ext, (0.10, 0.28, cz - 0.06), aneis_int, (0.10, 0.248, cz - 0.06),
        cores_ext, c_top_e, cores_int, c_top_i, c_borda,
    )

    # 8 cordas frouxas deitadas na água ligando a borda frontal/lateral ao nó em (0, 0, 0).
    for idx, (px, py, pz) in enumerate(pontos_borda):
        meio_x = px * 0.48 + (0.06 if idx % 2 == 0 else -0.06)
        meio_z = pz * 0.48
        meio_y = 0.055 + 0.022 * math.sin(idx * 1.4)
        aneis(m, [(0.0, 0.03, 0.0), (meio_x, meio_y, meio_z), (px, py, pz)],
              [0.015, 0.015, 0.015], "corda", lados=4)

    # Nó / argola de amarração na linha d'água (0, 0, 0).
    revolucao_eixo(
        m, (0.0, 0.0, 0.0), 1,
        [(-0.015, 0.042), (0.025, 0.055), (0.065, 0.044)],
        ["metal_escuro", "corda_escura"],
        lados=8, cor_ini="metal_escuro", cor_fim="corda_escura",
    )
    return m.objeto(material)


# ---------- Validação e conferência de FBX ----------

def grupo_hierarquia(raiz):
    return [raiz] + list(raiz.children)


def contar_cores(atributo):
    return Counter(tuple(round(c, 3) for c in d.color) for d in atributo.data)


def validar(raiz):
    grupo = grupo_hierarquia(raiz)
    assert raiz.location.length == 0.0, (raiz.name, "raiz fora da origem")
    total_tri = 0
    mins = [float("inf")] * 3
    maxs = [float("-inf")] * 3

    for obj in grupo:
        obj.data.calc_loop_triangles()
        n = len(obj.data.loop_triangles)
        total_tri += n
        assert not obj.modifiers and tuple(obj.scale) == (1.0, 1.0, 1.0), (raiz.name, obj.name)
        assert all(p.area > 1e-11 for p in obj.data.polygons), obj.name + ": face degenerada"
        assert all(math.isfinite(c) for v in obj.data.vertices for c in v.co), obj.name + ": NaN/Inf"
        assert len(obj.data.materials) == 1 and obj.data.materials[0].name == "CorDeVertice", obj.name
        assert obj.data.color_attributes.active_color is not None, obj.name
        for v in obj.data.vertices:
            p_b = obj.matrix_world @ v.co
            # Converte de volta de Blender (x, -z, y) para Unity (x, y, z).
            p_u = (p_b.x, p_b.z, -p_b.y)
            for k in range(3):
                mins[k] = min(mins[k], p_u[k])
                maxs[k] = max(maxs[k], p_u[k])

    limite = LIMITES_MAX[raiz.name]
    assert 0 < total_tri <= limite, (raiz.name, total_tri, "limite", limite)
    dims = tuple(round(maxs[k] - mins[k], 3) for k in range(3))
    faixa_y = (round(mins[1], 3), round(maxs[1], 3))
    filhos = [o.name for o in raiz.children]
    extra = f"; filhos={filhos}" if filhos else ""
    print(
        f"VALIDADO {raiz.name}: {total_tri}/{limite} tri; "
        f"dimensões Unity XYZ={dims}; Y={faixa_y}{extra}",
        flush=True,
    )


def exportar_conferir(raiz):
    grupo = grupo_hierarquia(raiz)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in grupo:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = raiz
    caminho = str(MODELOS / f"{raiz.name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=caminho, use_selection=True, object_types={"MESH"},
        global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True, use_tspace=False,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False, embed_textures=False,
    )

    anteriores = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=caminho, colors_type="LINEAR")
    bpy.context.view_layer.update()
    novos = list(set(bpy.data.objects) - anteriores)
    assert len(novos) == len(grupo), (raiz.name, len(novos), len(grupo))

    por_nome = {}
    for n in novos:
        assert n.type == "MESH", (raiz.name, n.name, n.type)
        base = n.name.split(".")[0]
        assert base not in por_nome, (raiz.name, "nome duplicado", base)
        por_nome[base] = n

    for orig in grupo:
        assert orig.name in por_nome, (raiz.name, "objeto ausente", orig.name)
        novo = por_nome[orig.name]
        if orig.parent is None:
            assert novo.parent is None, (raiz.name, orig.name)
        else:
            assert novo.parent is not None and novo.parent.name.split(".")[0] == orig.parent.name, (
                raiz.name, orig.name, "parentesco alterado"
            )
        erro_pivo = (novo.matrix_world.translation - orig.matrix_world.translation).length
        assert erro_pivo < 5e-4, (raiz.name, orig.name, "pivô desviou", erro_pivo)

        esperados = sorted(tuple(round(c, 4) for c in (orig.matrix_world @ v.co)) for v in orig.data.vertices)
        recebidos = sorted(tuple(round(c, 4) for c in (novo.matrix_world @ v.co)) for v in novo.data.vertices)
        assert len(esperados) == len(recebidos), (raiz.name, orig.name)
        assert all(
            abs(a - b) < 5e-4 for v, w in zip(esperados, recebidos) for a, b in zip(v, w)
        ), (raiz.name, orig.name, "vértices divergentes")
        assert len(novo.data.polygons) == len(orig.data.polygons), (raiz.name, orig.name)
        assert len(novo.data.materials) == 1, (raiz.name, orig.name)
        cores_novas = novo.data.color_attributes.active_color
        cores_orig = orig.data.color_attributes.active_color
        assert cores_novas and len(cores_novas.data) == len(cores_orig.data), (raiz.name, orig.name)
        assert contar_cores(cores_novas) == contar_cores(cores_orig), (raiz.name, orig.name, "cores alteradas")

    meshes_novos = [n.data for n in novos if n.data is not None]
    for n in novos:
        bpy.data.objects.remove(n, do_unlink=True)
    for d in meshes_novos:
        if d.users == 0:
            bpy.data.meshes.remove(d)
    print(f"FBX CONFERIDO: {raiz.name} ({len(grupo)} malha(s)) — escala, eixos, pivôs, triângulos e cores", flush=True)


# ---------- Prévias Workbench ----------

def apontar(camera, alvo):
    camera.rotation_euler = (Vector(alvo) - camera.location).to_track_quat("-Z", "Y").to_euler()


def definir_visibilidade(raizes, visiveis):
    nomes = set(visiveis)
    for raiz in raizes:
        esconder = raiz.name not in nomes
        for obj in grupo_hierarquia(raiz):
            obj.hide_render = esconder


def renderizar(raizes):
    por_nome = {r.name: r for r in raizes}
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_WORKBENCH"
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
    cena.world.color = (0.46, 0.72, 0.88)
    cena.display.render_aa = "32"

    dados = bpy.data.cameras.new("Câmera das prévias")
    camera = bpy.data.objects.new(dados.name, dados)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados.type = "ORTHO"
    dados.clip_start = 0.05
    dados.clip_end = 500.0

    # 1. Três aviões vistos de BAIXO (ângulo real do jogador olhando para o céu).
    definir_visibilidade(raizes, ("AviaoMonomotor", "AviaoBimotor", "AviaoCargueiro"))
    por_nome["AviaoMonomotor"].location = (-16.0, -4.5, 0.0)
    por_nome["AviaoMonomotor"].rotation_euler = (0.0, 0.0, math.radians(-18))
    por_nome["AviaoMonomotor"].scale = (1.0, 1.0, 1.0)

    por_nome["AviaoBimotor"].location = (-2.0, -2.0, 0.0)
    por_nome["AviaoBimotor"].rotation_euler = (0.0, 0.0, math.radians(-18))
    por_nome["AviaoBimotor"].scale = (1.0, 1.0, 1.0)

    por_nome["AviaoCargueiro"].location = (22.0, 4.0, 0.0)
    por_nome["AviaoCargueiro"].rotation_euler = (0.0, 0.0, math.radians(-18))
    por_nome["AviaoCargueiro"].scale = (1.0, 1.0, 1.0)

    cena.render.resolution_x = 2000
    cena.render.resolution_y = 1100
    camera.location = (8.0, -30.0, -58.0)
    apontar(camera, (8.0, 0.0, 0.0))
    dados.ortho_scale = 66.0
    cena.render.filepath = str(PREVIAS / "ceu_avioes_baixo.png")
    bpy.ops.render.render(write_still=True)

    # 2. Três aviões vistos de CIMA em 3/4 (proporções, asas, rampa, hélices).
    camera.location = (22.0, -44.0, 42.0)
    apontar(camera, (8.0, 0.0, 1.0))
    dados.ortho_scale = 64.0
    cena.render.filepath = str(PREVIAS / "ceu_avioes_topo.png")
    bpy.ops.render.render(write_still=True)

    # 3. Catálogo de sinalizador + cartucho + caixa + paraquedas aberto e murcho.
    # Itens pequenos (pistola e cartucho) ampliados apenas nesta montagem de catálogo.
    definir_visibilidade(
        raizes,
        ("PistolaSinalizadora", "Cartucho", "CaixaSuprimentos", "Paraquedas", "ParaquedasMurcho"),
    )
    montagem = {
        "PistolaSinalizadora": ((-3.8, -0.4, 1.45), (0.0, 0.0, math.radians(-62)), 4.6),
        "Cartucho":            ((-2.5, -0.5, 1.45), (math.radians(15), math.radians(-18), 0.3), 6.0),
        "CaixaSuprimentos":    ((-1.2, -0.2, 0.90), (0.0, 0.0, math.radians(32)), 1.25),
        "Paraquedas":          (( 1.35, 0.0, 0.00), (0.0, 0.0, math.radians(15)), 1.0),
        "ParaquedasMurcho":    (( 3.4,  0.2, 0.25), (0.0, 0.0, math.radians(-70)), 0.85),
    }
    for nome, (pos, rot, esc) in montagem.items():
        obj = por_nome[nome]
        obj.location = pos
        obj.rotation_euler = rot
        obj.scale = (esc, esc, esc)
    camera.location = (0.8, -16.0, 5.2)
    apontar(camera, (0.8, 0.0, 1.85))
    dados.ortho_scale = 12.6
    cena.render.filepath = str(PREVIAS / "ceu_sinalizador_drop.png")
    bpy.ops.render.render(write_still=True)

    # 4. Encaixe real 1:1 do supply drop descendo (Paraquedas sobre a CaixaSuprimentos).
    definir_visibilidade(raizes, ("CaixaSuprimentos", "Paraquedas"))
    por_nome["CaixaSuprimentos"].location = (0.0, 0.0, 0.0)
    por_nome["CaixaSuprimentos"].rotation_euler = (0.0, 0.0, math.radians(28))
    por_nome["CaixaSuprimentos"].scale = (1.0, 1.0, 1.0)
    por_nome["Paraquedas"].location = (0.0, 0.0, 0.49)
    por_nome["Paraquedas"].rotation_euler = (0.0, 0.0, math.radians(15))
    por_nome["Paraquedas"].scale = (1.0, 1.0, 1.0)
    cena.render.resolution_x = 1400
    cena.render.resolution_y = 1100
    camera.location = (4.2, -7.8, 1.4)
    apontar(camera, (0.0, 0.0, 2.05))
    dados.ortho_scale = 6.4
    cena.render.filepath = str(PREVIAS / "ceu_drop_conjunto.png")
    bpy.ops.render.render(write_still=True)

    # 5. Detalhe 1:1 da PistolaSinalizadora e Cartucho lado a lado.
    definir_visibilidade(raizes, ("PistolaSinalizadora", "Cartucho"))
    por_nome["PistolaSinalizadora"].location = (0.0, 0.0, 0.0)
    por_nome["PistolaSinalizadora"].rotation_euler = (0.0, 0.0, math.radians(-65))
    por_nome["PistolaSinalizadora"].scale = (1.0, 1.0, 1.0)
    por_nome["Cartucho"].location = (0.20, -0.04, 0.00)
    por_nome["Cartucho"].rotation_euler = (math.radians(10), math.radians(-12), 0.3)
    por_nome["Cartucho"].scale = (1.0, 1.0, 1.0)
    cena.render.resolution_x = 1400
    cena.render.resolution_y = 1000
    camera.location = (0.42, -0.90, 0.24)
    apontar(camera, (0.08, -0.04, 0.02))
    dados.ortho_scale = 0.50
    cena.render.filepath = str(PREVIAS / "ceu_pistola_detalhe.png")
    bpy.ops.render.render(write_still=True)


# ---------- Execução principal ----------

def executar():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

    cena = bpy.context.scene
    cena.unit_settings.system = "METRIC"
    cena.unit_settings.scale_length = 1.0

    material = bpy.data.materials.new("CorDeVertice")
    material.diffuse_color = (1.0, 1.0, 1.0, 1.0)
    material.use_nodes = True
    nos = material.node_tree.nodes
    atributo = nos.new("ShaderNodeVertexColor")
    atributo.layer_name = "Cor"
    bsdf = nos.get("Principled BSDF")
    material.node_tree.links.new(atributo.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.85

    construtores = (
        aviao_monomotor,
        aviao_bimotor,
        aviao_cargueiro,
        pistola_sinalizadora,
        cartucho,
        caixa_suprimentos,
        paraquedas_aberto,
        paraquedas_murcho,
    )
    raizes = [fn(material) for fn in construtores]
    bpy.context.view_layer.update()

    for raiz in raizes:
        validar(raiz)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for raiz in raizes:
        exportar_conferir(raiz)

    renderizar(raizes)
    print(f"Concluído: {len(raizes)} FBX conferidos e 5 prévias Workbench. Unity não foi aberto.", flush=True)


if __name__ == "__main__":
    executar()
