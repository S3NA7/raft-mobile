"""V2-02: modelos autorais da navegação (leme e motor), em metros, para Blender 4.5 LTS.

Executar com:
  ferramentas\\externas\\blender-4.5.16-windows-x64\\blender.exe --background --factory-startup --python ferramentas/blender/modelar_navegacao.py

Gera 4 FBX em Jogo/Assets/_Projeto/Modelos/Navegacao/:
  - LemeBase.fbx    (coluna de madeira + reforços de corda, base em y = 0)
  - LemeRoda.fbx    (roda de 8 raios com pegadores, diâmetro 0,75 m, pivô exato no centro, gira em Z local)
  - MotorBase.fbx   (suporte de borda, caixa de madeira e metal, escape, haste até y = -0,70)
  - MotorHelice.fbx (hélice de 3 pás, pivô exato no centro, gira em Z local)

E a prévia em Arte/Fontes/Previas/navegacao.png.
Não altera arquivos existentes nem abre o Unity.
"""

import math
import random
import sys
from collections import Counter
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Vector

PASTA_BLENDER = Path(__file__).resolve().parent
if str(PASTA_BLENDER) not in sys.path:
    sys.path.insert(0, str(PASTA_BLENDER))

import modelar_construcao as mc
import modelar_jangada as mj


MODELOS = mj.RAIZ / "Jogo/Assets/_Projeto/Modelos/Navegacao"
PREVIAS = mj.PREVIAS
SEMENTE = 301127

# Contrato de posições/eixos compartilhado com MontarNavegacao.cs (em espaço local Unity).
POS_RODA_UNITY = (0.0, 1.00, -0.06)
ANG_RODA_X_GRAUS = 14.0  # inclina a roda para quem pilota (em -Z olhando para +Z)
POS_HELICE_UNITY = (0.0, -0.54, 0.98)
POS_ESCAPE_UNITY = (0.24, 0.94, 0.20)

ORCAMENTO_LEME = 1800
ORCAMENTO_MOTOR = 2500

BRANCO = (1.0, 1.0, 1.0, 1.0)

# Paleta sRGB para as peças metálicas do motor (convertida para espaço linear na gravação).
PALETA_METAL = {
    "ferro_escuro": "464D54",
    "ferro_medio": "646D75",
    "aco_claro": "8E979E",
    "ferrugem": "6E4331",
    "bronze": "BD8E44",
    "bronze_claro": "D4A85E",
    "cobre": "A85F3C",
    "boca_escura": "1E2022",
}


def cor_linear(nome_ou_rgba):
    """Converte nome da paleta sRGB em RGBA linear, ou devolve a tupla RGBA já pronta."""
    if not isinstance(nome_ou_rgba, str):
        return nome_ou_rgba
    hex_str = PALETA_METAL[nome_ou_rgba]
    valores = [int(hex_str[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(
        v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
        for v in valores
    ) + (1.0,)


def de_unity(xu, yu, zu):
    """Converte ponto local do Unity (X direita, Y cima, Z frente) para Blender."""
    return mc.de_unity(xu, yu, zu)


def para_unity(xb, yb, zb):
    """Inverso de de_unity: converte ponto Blender para espaço local do Unity."""
    return (-xb, zb, -yb)


def bounds_unity(obj):
    return mc.bounds_unity(obj)


def centroide_unity(obj):
    verts = obj.data.vertices
    n = len(verts)
    sx = sum(-v.co.x for v in verts)
    sy = sum(v.co.z for v in verts)
    sz = sum(-v.co.y for v in verts)
    return (sx / n, sy / n, sz / n)


def material_metal_previa():
    """Material só para visualização no Blender (usa cor de vértice linear)."""
    mat = bpy.data.materials.new("Metal")
    mat.use_nodes = True
    nos = mat.node_tree.nodes
    ligacoes = mat.node_tree.links
    bsdf = nos.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.52
    bsdf.inputs["Metallic"].default_value = 0.35
    atrib = nos.new("ShaderNodeVertexColor")
    atrib.layer_name = "Cor"
    ligacoes.new(atrib.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


class MalhaNavegacao:
    """Acumula partes fechadas (manifold) com até 2 materiais e cor de vértice linear por face."""

    def __init__(self, nome):
        self.nome = nome
        self.vertices = []
        self.faces = []
        self.uvs = []
        self.slots = []
        self.cores = []

    def adicionar(self, vertices, faces, uvs, slot=0, cor=BRANCO):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        self.faces.extend(tuple(inicio + i for i in face) for face in faces)
        self.uvs.extend(uvs)
        self.slots.extend([slot] * len(faces))
        if isinstance(cor, (str, tuple)):
            rgba = cor_linear(cor)
            self.cores.extend([rgba] * len(faces))
        else:
            self.cores.extend(cor_linear(c) for c in cor)

    def objeto(self, materiais):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata(self.vertices, [], self.faces)
        dados.materials.clear()
        for mat in materiais:
            dados.materials.append(mat)

        # Criar uma camada pode mover as outras na memória: com a referência antiga, as UVs iam parar nas cores
        # (verde e roxo na prévia de 30/11/2026). As duas são buscadas só depois que ambas existem.
        dados.uv_layers.new(name="UVMap")
        dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        dados.color_attributes.active_color = dados.color_attributes["Cor"]
        uv = dados.uv_layers["UVMap"]
        cores = dados.color_attributes["Cor"]

        for face, coords, slot, rgba in zip(dados.polygons, self.uvs, self.slots, self.cores):
            face.material_index = slot
            for indice, coord in zip(face.loop_indices, coords):
                uv.data[indice].uv = coord
                cores.data[indice].color = rgba

        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        abertas = [a for a in bm.edges if not a.is_manifold]
        assert not abertas, f"{self.nome}: {len(abertas)} arestas abertas (parte nao fechada)"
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

        ponderadas = obj.modifiers.new("Normais das faces largas", "WEIGHTED_NORMAL")
        ponderadas.keep_sharp = True
        ponderadas.weight = 50
        bpy.ops.object.modifier_apply(modifier=ponderadas.name)

        triangulacao = obj.modifiers.new("Triangulacao final", "TRIANGULATE")
        triangulacao.keep_custom_normals = True
        bpy.ops.object.modifier_apply(modifier=triangulacao.name)

        dados.update()
        conferir_cores(dados, self.cores)
        return obj


def conferir_cores(dados, esperadas):
    """Só podem existir as cores pedidas para as faces: qualquer outra é dado de outra camada gravado por cima."""
    camada = dados.color_attributes["Cor"]
    permitidas = {tuple(round(v, 3) for v in rgba[:3]) for rgba in esperadas}
    achadas = {tuple(round(v, 3) for v in d.color[:3]) for d in camada.data}
    estranhas = {c for c in achadas if not any(all(abs(a - b) <= 0.002 for a, b in zip(c, p)) for p in permitidas)}
    assert not estranhas, f"{dados.name}: {len(estranhas)} cores fora da paleta, ex.: {sorted(estranhas)[:4]}"
    print(f"CORES OK {dados.name}: {len(achadas)} cor(es), todas da paleta")


# ---------- Primitivas fechadas em coordenadas Unity ----------


def _base_ortonormal(eixo_u):
    eixo = Vector(eixo_u).normalized()
    guia = Vector((0.0, 0.0, 1.0)) if abs(eixo.z) < 0.9 else Vector((0.0, 1.0, 0.0))
    u = eixo.cross(guia).normalized()
    v = eixo.cross(u).normalized()
    return eixo, u, v


def _uvs_aneis(faces, quantidade, lados, faixa, slot, escuro, desloc_uv, comp_u):
    v0, v1 = mj.FAIXAS[faixa]
    uvs = []
    for numero, face in enumerate(faces):
        if escuro:
            coords = [
                (0.410 + math.cos(math.tau * j / len(face)) * 0.001,
                 0.637 + math.sin(math.tau * j / len(face)) * 0.001)
                for j in range(len(face))
            ]
        elif numero in (0, len(faces) - 1):
            if slot == 1:
                coords = [
                    (0.5 + 0.35 * math.cos(math.tau * j / len(face)),
                     0.5 + 0.35 * math.sin(math.tau * j / len(face)))
                    for j in range(len(face))
                ]
            else:
                vc = (v0 + v1) * 0.5
                raio_v = (v1 - v0) * 0.35
                coords = [
                    (desloc_uv + 0.06 * math.cos(math.tau * j / len(face)),
                     vc + raio_v * math.sin(math.tau * j / len(face)))
                    for j in range(len(face))
                ]
        else:
            lado = (numero - 1) % lados
            if slot == 1:
                coords = [
                    (desloc_uv + (i // lados) / max(1, quantidade - 1) * max(0.3, comp_u),
                     (lado + (1 if j in (1, 2) else 0)) / lados)
                    for j, i in enumerate(face)
                ]
            else:
                coords = [
                    (desloc_uv + (i // lados) / max(1, quantidade - 1) * comp_u / 2.2,
                     v0 + (lado + (1 if j in (1, 2) else 0)) / lados * (v1 - v0))
                    for j, i in enumerate(face)
                ]
        uvs.append(coords)
    return uvs


def torneado_eixo_u(malha, origem_u, direcao_u, perfis, lados=8, slot=0,
                    cor=BRANCO, faixa=1, escuro=False, desloc_uv=0.15):
    """Peça de revolução fechada ao longo de direcao_u; perfis = [(s, raio), ...]."""
    eixo, u_vec, v_vec = _base_ortonormal(direcao_u)
    origem = Vector(origem_u)
    vertices = []
    for s, raio in perfis:
        centro = origem + eixo * s
        for i in range(lados):
            ang = math.tau * i / lados
            p = centro + u_vec * (raio * math.cos(ang)) + v_vec * (raio * math.sin(ang))
            vertices.append(de_unity(p.x, p.y, p.z))

    faces = mj.faces_aneis(len(perfis), lados)
    comp = max(0.05, abs(perfis[-1][0] - perfis[0][0]))
    uvs = _uvs_aneis(faces, len(perfis), lados, faixa, slot, escuro, desloc_uv, comp)
    malha.adicionar(vertices, faces, uvs, slot=slot, cor=cor)


def bloco_chanfrado_u(malha, centro_u, tamanho_u, slot=0, cor=BRANCO, faixa=1,
                      chanfro=0.010, rot_graus=(0.0, 0.0, 0.0), desloc_uv=0.1):
    """Paralelepípedo chanfrado fechado (28 triângulos) em espaço Unity."""
    sx, sy, sz = tamanho_u
    raio = min(chanfro, sy * 0.34, sz * 0.34)
    secao = mj.secao_chanfrada(sy, sz, max(0.001, raio), 1)
    rot = Euler(tuple(math.radians(a) for a in rot_graus), "XYZ").to_matrix()
    centro = Vector(centro_u)

    vertices, locais = [], []
    for t in (-0.5, 0.5):
        lx = t * sx
        for ly, lz in secao:
            p = rot @ Vector((lx, ly, lz)) + centro
            vertices.append(de_unity(p.x, p.y, p.z))
            locais.append((lx, ly, lz))

    faces = mj.faces_aneis(2, 8)
    uvs = mc._uvs_tabua(faces, locais, sx, sy, sz, faixa, desloc_uv, 1.0, 2.2, slot)
    malha.adicionar(vertices, faces, uvs, slot=slot, cor=cor)


def toro_chanfrado_u(malha, raio_medio, larg_radial, esp_axial, seg_anel=16,
                     chanfro=0.008, faixa=0, slot=0, cor=BRANCO):
    """Aro circular fechado com seção octogonal chanfrada no plano XY Unity (eixo Z)."""
    raio_c = min(chanfro, larg_radial * 0.34, esp_axial * 0.34)
    secao = mj.secao_chanfrada(larg_radial, esp_axial, max(0.001, raio_c), 1)
    lados = len(secao)

    vertices = []
    for i in range(seg_anel):
        ang = math.tau * i / seg_anel
        ca, sa = math.cos(ang), math.sin(ang)
        for dr, dz in secao:
            r = raio_medio + dr
            vertices.append(de_unity(r * ca, r * sa, dz))

    v0, v1 = mj.FAIXAS[faixa]
    faces, uvs = [], []
    perimetro = math.tau * raio_medio
    for i in range(seg_anel):
        i_prox = (i + 1) % seg_anel
        a = i * lados
        b = i_prox * lados
        u0 = (i / seg_anel) * perimetro / 2.4
        u1 = ((i + 1) / seg_anel) * perimetro / 2.4
        for j in range(lados):
            j_prox = (j + 1) % lados
            faces.append((a + j, a + j_prox, b + j_prox, b + j))
            vt0 = v0 + (j / lados) * (v1 - v0)
            vt1 = v0 + ((j + 1) / lados) * (v1 - v0)
            uvs.append([(u0, vt0), (u0, vt1), (u1, vt1), (u1, vt0)])

    malha.adicionar(vertices, faces, uvs, slot=slot, cor=cor)


def tubo_caminho_u(malha, pontos_u, raios, lados=6, slot=1, cor=BRANCO,
                   faixa=1, referencia_u=(0.0, 0.0, 1.0)):
    """Tubo fechado seguindo um caminho suave em coordenadas Unity (transporte paralelo)."""
    pts = [Vector(p) for p in pontos_u]
    n = len(pts)
    assert n >= 2 and len(raios) == n

    t0 = (pts[1] - pts[0]).normalized()
    ref = Vector(referencia_u)
    if abs(t0.dot(ref)) > 0.9:
        ref = Vector((1.0, 0.0, 0.0))
    u_vec = (ref - t0 * ref.dot(t0)).normalized()

    vertices = []
    comp_total = 0.0
    for i, (p, r) in enumerate(zip(pts, raios)):
        if i > 0:
            comp_total += (p - pts[i - 1]).length
        tang = (pts[min(i + 1, n - 1)] - pts[max(0, i - 1)]).normalized()
        u_proj = u_vec - tang * u_vec.dot(tang)
        if u_proj.length > 1e-5:
            u_vec = u_proj.normalized()
        v_vec = tang.cross(u_vec).normalized()
        for j in range(lados):
            ang = math.tau * j / lados
            pos = p + u_vec * (r * math.cos(ang)) + v_vec * (r * math.sin(ang))
            vertices.append(de_unity(pos.x, pos.y, pos.z))

    faces = mj.faces_aneis(n, lados)
    uvs = _uvs_aneis(faces, n, lados, faixa, slot, False, 0.0, max(0.2, comp_total))
    malha.adicionar(vertices, faces, uvs, slot=slot, cor=cor)


def pa_helice_u(malha, angulo_rad, cor=BRANCO):
    """Uma pá fechada com passo hidrodinâmico (44 triângulos), simétrica em torno do eixo Z."""
    ca, sa = math.cos(angulo_rad), math.sin(angulo_rad)
    er = Vector((ca, sa, 0.0))
    et = Vector((-sa, ca, 0.0))
    ez = Vector((0.0, 0.0, 1.0))

    # Seções radiais: (raio, corda, espessura, passo_graus, avanco_tangencial).
    secoes = (
        (0.032, 0.036, 0.016, 35.0, 0.000),
        (0.078, 0.076, 0.014, 29.0, 0.010),
        (0.128, 0.088, 0.010, 24.0, 0.016),
        (0.155, 0.044, 0.006, 20.0, 0.009),
    )
    # Contorno fechado de 6 pontos (aerofólio chanfrado).
    perfil = (
        (-0.50, 0.00),
        (-0.18, 0.50),
        (0.24, 0.44),
        (0.50, 0.00),
        (0.24, -0.44),
        (-0.18, -0.50),
    )

    vertices = []
    for r, corda, esp, passo_g, skew in secoes:
        ang_p = math.radians(passo_g)
        cp, sp = math.cos(ang_p), math.sin(ang_p)
        for uc, ve in perfil:
            lc = uc * corda
            le = ve * esp
            t_loc = skew + lc * cp - le * sp
            z_loc = lc * sp + le * cp
            p = er * r + et * t_loc + ez * z_loc
            vertices.append(de_unity(p.x, p.y, p.z))

    faces = mj.faces_aneis(len(secoes), len(perfil))
    uvs = _uvs_aneis(faces, len(secoes), len(perfil), 0, 1, False, 0.0, 0.3)
    malha.adicionar(vertices, faces, uvs, slot=0, cor=cor)


# ---------- 1. LEME (Base + Roda separada) ----------


def leme_base():
    """Coluna de madeira firme no piso (y=0), escoras, cabeçote, eixo e reforços de corda."""
    rng = random.Random(SEMENTE + 1)
    malha = MalhaNavegacao("LemeBase")

    # 2 sapatas longitudinais chanfradas apoiadas exatamente em y = 0.000 (56 tris).
    for sx in (-0.21, 0.21):
        mc.tabua_u(
            malha, 0.54, 0.135, 0.064,
            lambda u, v, w, cx=sx: (cx + v, 0.032 + w, 0.11 + u),
            0 if sx < 0 else 2, rng.random(), rng, deformar=False,
        )

    # 2 travessas transversais formando a base firme sobre as sapatas (56 tris).
    for idx, cz in enumerate((-0.07, 0.29)):
        mc.tabua_u(
            malha, 0.58, 0.110, 0.052,
            lambda u, v, w, z=cz: (u, 0.074 + w, z + v),
            (idx + 1) % 4, rng.random(), rng, deformar=False,
        )

    # 4 pinos escuros de fixação nos cantos da base (80 tris).
    for sx in (-0.21, 0.21):
        for cz in (-0.07, 0.29):
            mc.tronco_u(malha, (sx, 0.095, cz), (sx, 0.116, cz), 0.018, 2, rng,
                        lados=6, aneis=2, escuro=True)

    # Coluna principal robusta (de y = 0.04 até y = 1.07, centrada em z = 0.14) (28 tris).
    mc.tabua_u(
        malha, 1.03, 0.165, 0.155,
        lambda u, v, w: (v, 0.555 + u, 0.14 + w),
        1, rng.random(), rng, chanfro=0.014, deformar=False,
    )

    # 2 escoras laterais inclinadas da base até meia altura da coluna (56 tris).
    for lado in (-1.0, 1.0):
        ang = math.radians(lado * 18.0)
        ca, sa = math.cos(ang), math.sin(ang)
        mc.tabua_u(
            malha, 0.62, 0.074, 0.088,
            lambda u, v, w, s=lado, c=ca, sn=sa: (
                s * 0.145 + u * sn + v * c,
                0.355 + u * c - v * sn,
                0.14 + w,
            ),
            3 if lado > 0 else 0, rng.random(), rng, chanfro=0.010, deformar=False,
        )

    # Escora frontal (+Z) dando apoio contra o esforço de pilotar (28 tris).
    ang_f = math.radians(-20.0)
    cf, sf = math.cos(ang_f), math.sin(ang_f)
    mc.tabua_u(
        malha, 0.64, 0.088, 0.074,
        lambda u, v, w: (
            v,
            0.365 + u * cf - w * sf,
            0.235 + u * sf + w * cf,
        ),
        2, rng.random(), rng, chanfro=0.010, deformar=False,
    )

    # Cabeçote / caixa de direção no topo da coluna (28 tris).
    mc.tabua_u(
        malha, 0.25, 0.23, 0.23,
        lambda u, v, w: (u, 0.995 + v, 0.135 + w),
        0, rng.random(), rng, chanfro=0.014, deformar=False,
    )

    # 2 chapas laterais de madeira do mancal (56 tris).
    for sx in (-0.128, 0.128):
        mc.tabua_u(
            malha, 0.29, 0.17, 0.032,
            lambda u, v, w, cx=sx: (cx + w, 0.995 + u, 0.14 + v),
            2, rng.random(), rng, chanfro=0.008, deformar=False,
        )

    # Eixo/mancal que sai da coluna exatamente na direção e altura da Roda (inclinação 14° em X).
    # Em Unity, Quaternion.Euler(14, 0, 0) * Vector3.forward = (0, -sin(14°), cos(14°)).
    rad = math.radians(ANG_RODA_X_GRAUS)
    dir_eixo = (0.0, -math.sin(rad), math.cos(rad))
    torneado_eixo_u(
        malha, POS_RODA_UNITY, dir_eixo,
        perfis=((0.00, 0.036), (0.055, 0.044), (0.095, 0.052), (0.20, 0.046)),
        lados=8, slot=0, faixa=2, escuro=True,
    )

    # Tambor de transmissão na frente (+Z) da coluna onde o cabo de leme enrola (28 tris).
    torneado_eixo_u(
        malha, (-0.11, 0.955, 0.245), (1.0, 0.0, 0.0),
        perfis=((0.00, 0.058), (0.22, 0.058)),
        lados=8, slot=0, faixa=3,
    )

    # Reforços de corda (slot 1 = CordaJangada):
    # 1) Amarração na base da coluna segurando as escoras.
    mc.amarracao_poste_u(malha, 0.0, 0.14, 0.122, 0.16, voltas=1.2, passos_volta=5,
                         passo_vertical=0.028, raio_corda=0.013)
    # 2) Amarração sob o cabeçote no topo da coluna.
    mc.amarracao_poste_u(malha, 0.0, 0.14, 0.118, 0.80, voltas=1.4, passos_volta=5,
                         passo_vertical=0.026, raio_corda=0.013)
    # 3) Corda enrolada no tambor traseiro (espiral em torno do eixo X).
    caminho_tambor = []
    passos_t = 11
    for i in range(passos_t):
        ang_t = i * math.tau / 5.0
        xu = -0.075 + (i / (passos_t - 1)) * 0.150
        yu = 0.955 + math.cos(ang_t) * 0.068
        zu = 0.245 + math.sin(ang_t) * 0.068
        caminho_tambor.append(de_unity(xu, yu, zu))
    mj.corda(malha, caminho_tambor, raio=0.012, referencia=de_unity(1.0, 0.0, 0.0))

    # 2 cabos de comando descendo do tambor para a base (slot 1).
    for sx in (-0.065, 0.065):
        caminho_cabo = [
            de_unity(sx, 0.90, 0.265),
            de_unity(sx * 1.15, 0.48, 0.285),
            de_unity(sx * 1.25, 0.08, 0.280),
        ]
        mj.corda(malha, caminho_cabo, raio=0.010, referencia=de_unity(1.0, 0.0, 0.0))

    mc.clampar_malha_unity(malha, min_x=-0.45, max_x=0.45, min_y=0.0, max_y=1.18, min_z=-0.25, max_z=0.45)
    return malha


def leme_roda():
    """Roda do leme (8 raios + pegadores, diâmetro 0,75 m), pivô EXATO em (0,0,0), eixo local Z."""
    malha = MalhaNavegacao("LemeRoda")

    # Cubo central simétrico em torno do eixo Z (56 tris).
    torneado_eixo_u(
        malha, (0.0, 0.0, 0.0), (0.0, 0.0, 1.0),
        perfis=((-0.056, 0.058), (-0.044, 0.074), (0.044, 0.074), (0.056, 0.058)),
        lados=10, slot=0, faixa=2,
    )

    # Calota frontal escura (lado do piloto, -Z) simétrica no eixo Z (28 tris).
    torneado_eixo_u(
        malha, (0.0, 0.0, -0.054), (0.0, 0.0, -1.0),
        perfis=((0.000, 0.042), (0.014, 0.026)),
        lados=8, slot=0, faixa=2, escuro=True,
    )

    # Aro chanfrado de 16 segmentos no plano XY (256 tris): raio interno 0.241 m, externo 0.295 m.
    toro_chanfrado_u(
        malha, raio_medio=0.268, larg_radial=0.054, esp_axial=0.046,
        seg_anel=16, chanfro=0.008, faixa=0, slot=0,
    )

    # 8 raios torneados com pegadores idênticos a cada 45° (8 * 56 = 448 tris).
    # Ponta exata em r = 0.375 m → diâmetro total = 0.750 m.
    perfis_raio = (
        (0.054, 0.020),
        (0.246, 0.018),
        (0.296, 0.024),
        (0.346, 0.025),
        (0.375, 0.014),
    )
    for k in range(8):
        ang = k * math.tau / 8.0
        direcao = (math.cos(ang), math.sin(ang), 0.0)
        torneado_eixo_u(
            malha, (0.0, 0.0, 0.0), direcao,
            perfis=perfis_raio, lados=6, slot=0, faixa=(k % 2) + 1,
            desloc_uv=0.12 * k,
        )

    return malha


# ---------- 2. MOTOR (Base + Hélice separada) ----------


def motor_base():
    """Motor improvisado de madeira e metal preso na borda (+Z = água), haste até y = -0,70."""
    rng = random.Random(SEMENTE + 2)
    malha = MalhaNavegacao("MotorBase")

    # ---- Suporte e caixa de MADEIRA (slot 0, cor branca) — TUDO em y >= 0 e z <= 0.75 ----
    # 2 sapatas longitudinais apoiadas no piso (y = 0.000 até 0.072, z = 0.04..0.74) (56 tris).
    for sx in (-0.25, 0.25):
        mc.tabua_u(
            malha, 0.70, 0.125, 0.072,
            lambda u, v, w, cx=sx: (cx + v, 0.036 + w, 0.39 + u),
            0 if sx < 0 else 2, rng.random(), rng, deformar=False,
        )

    # 2 travessas transversais sobre as sapatas (56 tris).
    for idx, cz in enumerate((0.12, 0.66)):
        mc.tabua_u(
            malha, 0.66, 0.115, 0.054,
            lambda u, v, w, z=cz: (u, 0.095 + w, z + v),
            (idx + 1) % 4, rng.random(), rng, deformar=False,
        )

    # 4 pinos escuros prendendo o berço no convés (80 tris).
    for sx in (-0.25, 0.25):
        for cz in (0.12, 0.66):
            mc.tronco_u(malha, (sx, 0.118, cz), (sx, 0.136, cz), 0.017, 2, rng,
                        lados=6, aneis=2, escuro=True)

    # Laterais e painel frontal da caixa de madeira ao redor do bloco do motor (84 tris).
    for sx in (-0.275, 0.275):
        mc.tabua_u(
            malha, 0.54, 0.25, 0.046,
            lambda u, v, w, cx=sx: (cx + w, 0.245 + v, 0.39 + u),
            1 if sx < 0 else 3, rng.random(), rng, chanfro=0.009, deformar=False,
        )
    mc.tabua_u(
        malha, 0.56, 0.26, 0.048,
        lambda u, v, w: (u, 0.25 + v, 0.115 + w),
        0, rng.random(), rng, chanfro=0.009, deformar=False,
    )

    # ---- Braçadeiras de borda em METAL (slot 1, descem POR FORA da fundação em z >= 0.755) ----
    for sx in (-0.23, 0.23):
        # Aba superior apoiada em cima do suporte (y = 0.12..0.16, z = 0.60..0.80).
        bloco_chanfrado_u(malha, (sx, 0.142, 0.70), (0.072, 0.040, 0.21),
                          slot=1, cor="ferro_escuro", chanfro=0.006)
        # Chapa vertical descendo por fora da borda (z = 0.758..0.818, y = -0.22..0.16).
        bloco_chanfrado_u(malha, (sx, -0.03, 0.788), (0.076, 0.38, 0.058),
                          slot=1, cor="ferro_escuro", chanfro=0.006)
        # Parafuso/manípulo de aperto externo (lado da água).
        torneado_eixo_u(
            malha, (sx, -0.11, 0.812), (0.0, 0.0, 1.0),
            perfis=((0.0, 0.018), (0.035, 0.018), (0.040, 0.032), (0.058, 0.030)),
            lados=6, slot=1, cor="bronze",
        )
    # Travessa metálica ligando as duas braçadeiras por fora da borda (z = 0.788).
    bloco_chanfrado_u(malha, (0.0, -0.14, 0.788), (0.56, 0.068, 0.048),
                      slot=1, cor="ferro_medio", chanfro=0.006)

    # ---- Corpo do motor em METAL (slot 1) ----
    # Cárter principal dentro da caixa de madeira.
    bloco_chanfrado_u(malha, (0.0, 0.29, 0.41), (0.46, 0.30, 0.46),
                      slot=1, cor="ferro_escuro", chanfro=0.018)
    # Placa superior de fixação do cilindro.
    bloco_chanfrado_u(malha, (0.0, 0.445, 0.39), (0.34, 0.046, 0.34),
                      slot=1, cor="ferro_medio", chanfro=0.008)
    # Cilindro vertical principal (y = 0.45 até 0.71).
    torneado_eixo_u(
        malha, (0.0, 0.45, 0.39), (0.0, 1.0, 0.0),
        perfis=((0.00, 0.115), (0.24, 0.110), (0.26, 0.095)),
        lados=8, slot=1, cor="ferro_escuro",
    )
    # 3 aletas de resfriamento metálicas.
    for yu in (0.51, 0.57, 0.63):
        torneado_eixo_u(
            malha, (0.0, yu - 0.012, 0.39), (0.0, 1.0, 0.0),
            perfis=((0.0, 0.146), (0.024, 0.146)),
            lados=8, slot=1, cor="aco_claro",
        )
    # Cabeçote + tampa superior em latão/bronze.
    bloco_chanfrado_u(malha, (0.0, 0.715, 0.39), (0.24, 0.066, 0.24),
                      slot=1, cor="ferro_medio", chanfro=0.010)
    torneado_eixo_u(
        malha, (0.0, 0.745, 0.39), (0.0, 1.0, 0.0),
        perfis=((0.0, 0.036), (0.055, 0.026)),
        lados=6, slot=1, cor="bronze",
    )

    # Volante / polia lateral esquerda (x = -0.335).
    torneado_eixo_u(
        malha, (-0.30, 0.34, 0.41), (-1.0, 0.0, 0.0),
        perfis=((0.00, 0.145), (0.042, 0.150), (0.056, 0.132)),
        lados=12, slot=1, cor="ferro_medio",
    )
    torneado_eixo_u(
        malha, (-0.345, 0.34, 0.41), (-1.0, 0.0, 0.0),
        perfis=((0.00, 0.048), (0.035, 0.036)),
        lados=8, slot=1, cor="bronze",
    )

    # Pequeno reservatório auxiliar de cobre/latão no lado direito + alavanca de controle.
    torneado_eixo_u(
        malha, (0.25, 0.40, 0.48), (0.0, 1.0, 0.0),
        perfis=((0.00, 0.072), (0.17, 0.076), (0.19, 0.060)),
        lados=8, slot=1, cor="cobre",
    )
    torneado_eixo_u(
        malha, (0.25, 0.585, 0.48), (0.0, 1.0, 0.0),
        perfis=((0.0, 0.028), (0.030, 0.024)),
        lados=6, slot=1, cor="bronze_claro",
    )
    # Alavanca de marcha virada para o jogador (-Z).
    bloco_chanfrado_u(malha, (-0.16, 0.52, 0.16), (0.036, 0.24, 0.036),
                      slot=1, cor="aco_claro", chanfro=0.005, rot_graus=(-22.0, 0.0, 0.0))
    torneado_eixo_u(
        malha, (-0.16, 0.635, 0.115), (0.0, 1.0, 0.0),
        perfis=((-0.024, 0.028), (0.024, 0.028)),
        lados=8, slot=1, cor="cobre",
    )

    # ---- Cano de escape terminando EXATAMENTE em POS_ESCAPE_UNITY = (0.24, 0.94, 0.20) ----
    ex, ey, ez = POS_ESCAPE_UNITY
    pontos_escape = (
        (0.10, 0.55, 0.34),
        (0.18, 0.56, 0.28),
        (0.23, 0.61, 0.22),
        (ex, 0.72, ez),
        (ex, 0.86, ez),
        (ex, ey - 0.025, ez),
    )
    raios_escape = (0.034, 0.034, 0.035, 0.038, 0.042, 0.048)
    tubo_caminho_u(malha, pontos_escape, raios_escape, lados=8, slot=1, cor="ferrugem")
    # Anel do bocal + fundo escuro no ponto exato do Escape.
    torneado_eixo_u(
        malha, (ex, ey - 0.028, ez), (0.0, 1.0, 0.0),
        perfis=((0.000, 0.056), (0.028, 0.052)),
        lados=8, slot=1, cor="ferro_escuro",
    )
    torneado_eixo_u(
        malha, (ex, ey - 0.004, ez), (0.0, 1.0, 0.0),
        perfis=((0.000, 0.038), (0.005, 0.036)),
        lados=8, slot=1, cor="boca_escura",
    )

    # ---- Transmissão sobre a borda e haste descendo na água até y = -0,70 ----
    # Braço superior de transmissão (acima da borda, z = 0.56..0.88).
    bloco_chanfrado_u(malha, (0.0, 0.28, 0.73), (0.14, 0.12, 0.32),
                      slot=1, cor="ferro_medio", chanfro=0.012)
    # Articulação superior da haste em z = 0.855 (fora da borda 0.75).
    torneado_eixo_u(
        malha, (-0.095, 0.28, 0.855), (1.0, 0.0, 0.0),
        perfis=((0.0, 0.058), (0.19, 0.058)),
        lados=8, slot=1, cor="bronze",
    )
    # Haste principal que desce na água (z = 0.855, de y = 0.27 até y = -0.54).
    torneado_eixo_u(
        malha, (0.0, 0.27, 0.855), (0.0, -1.0, 0.0),
        perfis=((0.00, 0.044), (0.42, 0.038), (0.81, 0.036)),
        lados=8, slot=1, cor="aco_claro",
    )
    # Aleta / carenagem hidrodinâmica presa atrás da haste (z = 0.80..0.85, sempre > 0.75!).
    bloco_chanfrado_u(malha, (0.0, -0.14, 0.815), (0.030, 0.70, 0.072),
                      slot=1, cor="ferro_medio", chanfro=0.005)
    # Caixa de engrenagens inferior (torpedo em y = -0.54, z = 0.78..0.955).
    hx, hy, hz = POS_HELICE_UNITY
    torneado_eixo_u(
        malha, (hx, hy, 0.785), (0.0, 0.0, 1.0),
        perfis=((0.00, 0.024), (0.035, 0.062), (0.135, 0.058), (0.175, 0.034)),
        lados=10, slot=1, cor="ferro_escuro",
    )
    # Quilha protetora (skeg) descendo exatamente até y = -0.700 (sempre em z > 0.75).
    bloco_chanfrado_u(malha, (0.0, -0.635, 0.855), (0.026, 0.130, 0.115),
                      slot=1, cor="ferro_escuro", chanfro=0.005)

    return malha


def motor_helice():
    """Hélice de 3 pás em bronze/latão, pivô EXATO em (0,0,0), eixo local Z."""
    malha = MalhaNavegacao("MotorHelice")

    # Cubo cônico/ogiva centrado no eixo Z (z = -0.042 até +0.056) (92 tris).
    torneado_eixo_u(
        malha, (0.0, 0.0, -0.042), (0.0, 0.0, 1.0),
        perfis=((0.000, 0.042), (0.042, 0.046), (0.076, 0.034), (0.098, 0.016)),
        lados=12, slot=0, cor="bronze_claro",
    )

    # 3 pás simétricas a 0°, 120° e 240° (3 * 44 = 132 tris → total 224 tris).
    for k in range(3):
        pa_helice_u(malha, k * math.tau / 3.0, cor="bronze")

    return malha


# ---------- Validação, exportação e conferência FBX ----------


def contar_triangulos(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def validar_objeto(obj, materiais_esperados):
    nome = obj.name
    dados = obj.data
    tris = contar_triangulos(obj)
    assert [m.name for m in dados.materials] == materiais_esperados, (
        f"{nome}: materiais {[m.name for m in dados.materials]} != {materiais_esperados}"
    )
    assert len(obj.modifiers) == 0, f"{nome}: modificador pendente"
    assert tuple(obj.location) == (0, 0, 0) and tuple(obj.scale) == (1, 1, 1), f"{nome}: transform suja"
    assert all(p.area > 1e-10 for p in dados.polygons), f"{nome}: face degenerada"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co), f"{nome}: vertice nao finito"
    usados = {p.material_index for p in dados.polygons}
    assert usados == set(range(len(materiais_esperados))), f"{nome}: slots usados {usados}"
    assert dados.uv_layers.active is not None, f"{nome}: sem UV"
    assert dados.color_attributes.active_color is not None, f"{nome}: sem cor de vertice"

    b = bounds_unity(obj)
    c = centroide_unity(obj)
    print(
        f"VALIDADO {nome:12s}: {tris:4d} tris | "
        f"Unity X=[{b[0]:+.3f},{b[1]:+.3f}] Y=[{b[2]:+.3f},{b[3]:+.3f}] Z=[{b[4]:+.3f},{b[5]:+.3f}] | "
        f"centroide=({c[0]:+.4f},{c[1]:+.4f},{c[2]:+.4f})",
        flush=True,
    )
    return tris, b, c


def validar_contratos(por_nome):
    t_leme_base, b_leme_base, _ = validar_objeto(por_nome["LemeBase"], ["Madeira", "Corda"])
    t_leme_roda, b_leme_roda, c_leme_roda = validar_objeto(por_nome["LemeRoda"], ["Madeira"])
    t_motor_base, b_motor_base, _ = validar_objeto(por_nome["MotorBase"], ["Madeira", "Metal"])
    t_motor_hel, b_motor_hel, c_motor_hel = validar_objeto(por_nome["MotorHelice"], ["Metal"])

    total_leme = t_leme_base + t_leme_roda
    total_motor = t_motor_base + t_motor_hel
    assert total_leme <= ORCAMENTO_LEME, f"Leme: {total_leme} tris > {ORCAMENTO_LEME}"
    assert total_motor <= ORCAMENTO_MOTOR, f"Motor: {total_motor} tris > {ORCAMENTO_MOTOR}"

    # Leme: coluna apoiada em y = 0; roda com 0,75 m de diâmetro e pivô no centro exato.
    assert abs(b_leme_base[2]) <= 0.005, f"LemeBase nao apoia em y=0: minY={b_leme_base[2]:.4f}"
    diam_x = b_leme_roda[1] - b_leme_roda[0]
    diam_y = b_leme_roda[3] - b_leme_roda[2]
    assert abs(diam_x - 0.75) <= 0.012 and abs(diam_y - 0.75) <= 0.012, (
        f"LemeRoda fora de 0.75 m: diamX={diam_x:.4f}, diamY={diam_y:.4f}"
    )
    assert math.hypot(c_leme_roda[0], c_leme_roda[1]) <= 0.002, (
        f"LemeRoda pivo descentrado: centroide XY=({c_leme_roda[0]:.5f}, {c_leme_roda[1]:.5f})"
    )

    # Motor: haste até y = -0,70; nada entra no piso (y < 0) dentro da fundação (z < 0,75).
    assert abs(b_motor_base[2] - (-0.70)) <= 0.015, (
        f"MotorBase nao desce ate y=-0.70: minY={b_motor_base[2]:.4f}"
    )
    for v in por_nome["MotorBase"].data.vertices:
        xu, yu, zu = para_unity(v.co.x, v.co.y, v.co.z)
        if zu < 0.749:
            assert yu >= -0.002, (
                f"MotorBase entra no piso da fundacao: Unity ({xu:.3f}, {yu:.3f}, {zu:.3f})"
            )
    assert (b_motor_base[1] - b_motor_base[0]) <= 1.45, "MotorBase passa de 1.5 m em X"
    assert (b_motor_hel[1] - b_motor_hel[0]) <= 0.40, "MotorHelice grande demais"
    assert math.hypot(c_motor_hel[0], c_motor_hel[1]) <= 0.002, (
        f"MotorHelice pivo descentrado: centroide XY=({c_motor_hel[0]:.5f}, {c_motor_hel[1]:.5f})"
    )

    # Profundidade total do motor montado (base + hélice) cabe em 1,5 m.
    min_z_motor = b_motor_base[4]
    max_z_motor = max(b_motor_base[5], POS_HELICE_UNITY[2] + b_motor_hel[5])
    assert (max_z_motor - min_z_motor) <= 1.45, (
        f"Motor montado passa de 1.5 m em Z: [{min_z_motor:.3f}, {max_z_motor:.3f}]"
    )

    print(
        f"RESUMO ORCAMENTO: Leme={total_leme}/{ORCAMENTO_LEME} tris | "
        f"Motor={total_motor}/{ORCAMENTO_MOTOR} tris | "
        f"Motor Z=[{min_z_motor:+.3f},{max_z_motor:+.3f}] ({max_z_motor - min_z_motor:.3f} m)",
        flush=True,
    )
    return total_leme, total_motor


def exportar_fbx(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(MODELOS / (obj.name + ".fbx")),
        use_selection=True,
        object_types={"MESH"},
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        use_space_transform=True,
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="OFF",
        use_tspace=False,
        use_triangles=True,
        colors_type="LINEAR",
        bake_anim=False,
        add_leaf_bones=False,
        path_mode="RELATIVE",
        embed_textures=False,
        use_custom_props=False,
    )


def conferir_fbx(original, materiais_esperados):
    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(
        filepath=str(MODELOS / (original.name + ".fbx")),
        colors_type="LINEAR",
    )
    importados = list(set(bpy.data.objects) - anteriores)
    assert len(importados) == 1 and importados[0].type == "MESH", original.name + ": FBX invalido"
    importado = importados[0]
    matriz = importado.matrix_basis
    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in original.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in (matriz @ v.co)) for v in importado.data.vertices)
    assert len(esperados) == len(recebidos), original.name + ": vertices alterados no FBX"
    assert all(
        abs(a - b) < 0.00005 for v, w in zip(esperados, recebidos) for a, b in zip(v, w)
    ), original.name + ": escala/eixos alterados"
    assert importado.location.length < 0.00001, original.name + ": origem alterada"
    assert [m.name.split(".")[0] for m in importado.data.materials] == materiais_esperados, (
        original.name + ": materiais alterados no FBX"
    )
    assert len(importado.data.polygons) == len(original.data.polygons)
    assert importado.data.uv_layers.active is not None
    cores_imp = importado.data.color_attributes.active_color
    cores_orig = original.data.color_attributes.active_color
    assert cores_imp and len(cores_imp.data) == len(cores_orig.data), original.name + ": cores ausentes"

    def contar(atributo):
        return Counter(tuple(round(c, 2) for c in d.color) for d in atributo.data)

    assert contar(cores_imp) == contar(cores_orig), original.name + ": cores alteradas no FBX"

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
    cena.render.resolution_x = 1600
    cena.render.resolution_y = 1000
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.render.film_transparent = False
    cena.view_settings.view_transform = "AgX"
    cena.view_settings.look = "AgX - Medium High Contrast"
    cena.world.use_nodes = True
    fundo = cena.world.node_tree.nodes.get("Background")
    fundo.inputs["Color"].default_value = (0.24, 0.62, 0.86, 1.0)
    fundo.inputs["Strength"].default_value = 0.65

    # Leme montado à esquerda (x = -0.85 Unity) e Motor montado à direita (x = +0.85 Unity).
    por_nome["LemeBase"].location = de_unity(-0.85, 0.0, 0.0)
    por_nome["LemeRoda"].location = de_unity(
        -0.85 + POS_RODA_UNITY[0], POS_RODA_UNITY[1], POS_RODA_UNITY[2]
    )
    por_nome["LemeRoda"].rotation_euler = (math.radians(ANG_RODA_X_GRAUS), 0.0, 0.0)

    por_nome["MotorBase"].location = de_unity(0.85, 0.0, 0.0)
    por_nome["MotorHelice"].location = de_unity(
        0.85 + POS_HELICE_UNITY[0], POS_HELICE_UNITY[1], POS_HELICE_UNITY[2]
    )

    mj.luz("Sol lateral", "SUN", (-4, -6, 8), 2.3, (1.0, 0.88, 0.72))
    mj.luz("Preenchimento ceu", "AREA", (4, -6, 6), 360, (0.68, 0.84, 1.0), tamanho=6)
    mj.luz("Reflexo agua", "AREA", (0, -4, -4), 220, (0.60, 0.84, 1.0), tamanho=6)

    dados_cam = bpy.data.cameras.new("Camera previa navegacao")
    camera = bpy.data.objects.new("Camera previa navegacao", dados_cam)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados_cam.type = "ORTHO"
    dados_cam.ortho_scale = 3.4
    camera.location = de_unity(-3.6, 2.2, -3.8)
    mj.apontar(camera, de_unity(0.0, 0.35, 0.30))

    destino = PREVIAS / "navegacao.png"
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

    mat_madeira = mj.material("Madeira", "MadeiraCor.png", "MadeiraNormal.png")
    mat_corda = mj.material("Corda", "Corda.png")
    mat_metal = material_metal_previa()

    obj_leme_base = leme_base().objeto((mat_madeira, mat_corda))
    obj_leme_roda = leme_roda().objeto((mat_madeira,))
    obj_motor_base = motor_base().objeto((mat_madeira, mat_metal))
    obj_motor_helice = motor_helice().objeto((mat_metal,))
    bpy.context.view_layer.update()

    por_nome = {
        "LemeBase": obj_leme_base,
        "LemeRoda": obj_leme_roda,
        "MotorBase": obj_motor_base,
        "MotorHelice": obj_motor_helice,
    }
    total_leme, total_motor = validar_contratos(por_nome)

    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)

    especificacoes_export = (
        (obj_leme_base, ["Madeira", "Corda"]),
        (obj_leme_roda, ["Madeira"]),
        (obj_motor_base, ["Madeira", "Metal"]),
        (obj_motor_helice, ["Metal"]),
    )
    for obj, mats in especificacoes_export:
        exportar_fbx(obj)
        conferir_fbx(obj, mats)

    renderizar_previa(por_nome)
    print(
        f"Concluido: 4 FBX em {MODELOS} (Leme {total_leme} tris, Motor {total_motor} tris) "
        f"e previa em {PREVIAS / 'navegacao.png'}.",
        flush=True,
    )


if __name__ == "__main__":
    try:
        executar()
    except Exception as erro:
        print("ERRO em modelar_navegacao.py:", erro, file=sys.stderr, flush=True)
        sys.exit(1)
