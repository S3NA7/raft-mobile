"""P3-03/P3-04: peças autorais da jangada, em metros, para Blender 4.5 LTS.

Executar com --background --factory-startup --python este_arquivo.py.
Só escreve os seis FBX e as duas prévias; não abre o Unity.
"""

import math
import random
from pathlib import Path

import bpy
import bmesh
from collections import Counter
from mathutils import Euler, Vector
from mathutils.bvhtree import BVHTree


RAIZ = Path(__file__).resolve().parents[2]
TEXTURAS = RAIZ / "Jogo/Assets/_Projeto/Texturas"
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Jangada"
MODELOS_ITENS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Itens"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
FAIXAS = ((0.01, 0.24), (0.26, 0.49), (0.51, 0.74), (0.76, 0.99))
SEMENTE = 230311
PALETA_ITENS = {
    "haste_folha": "5B842B",
    "folha_base": "4B8B2E",
    "folha_corpo": "5DA337",
    "folha_clara": "69AE3E",
    "folha_ponta": "7BB946",
    "caixa_base": "98663D",
    "caixa_borda": "D6A86E",
    "caixa_ripa": "C6955C",
    "caixa_ferro": "5A4134",
}


def material(nome, arquivo, normal=None):
    """Compartilha as imagens existentes; não copia nem modifica texturas."""
    mat = bpy.data.materials.new(nome)
    mat.use_nodes = True
    nos = mat.node_tree.nodes
    ligacoes = mat.node_tree.links
    bsdf = nos.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.83
    bsdf.inputs["Specular IOR Level"].default_value = 0.22
    cor = nos.new("ShaderNodeTexImage")
    cor.image = bpy.data.images.load(str(TEXTURAS / arquivo), check_existing=True)
    cor.extension = "REPEAT"
    ligacoes.new(cor.outputs["Color"], bsdf.inputs["Base Color"])
    if normal:
        textura_normal = nos.new("ShaderNodeTexImage")
        textura_normal.image = bpy.data.images.load(str(TEXTURAS / normal), check_existing=True)
        textura_normal.image.colorspace_settings.name = "Non-Color"
        relevo = nos.new("ShaderNodeNormalMap")
        relevo.inputs["Strength"].default_value = 0.45
        ligacoes.new(textura_normal.outputs["Color"], relevo.inputs["Color"])
        ligacoes.new(relevo.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


class Malha:
    """Acumula partes fechadas numa única malha com dois materiais."""

    def __init__(self, nome):
        self.nome = nome
        self.vertices = []
        self.faces = []
        self.uvs = []
        self.slots = []

    def adicionar(self, vertices, faces, uvs, slot=0):
        inicio = len(self.vertices)
        self.vertices.extend(vertices)
        self.faces.extend(tuple(inicio + i for i in face) for face in faces)
        self.uvs.extend(uvs)
        self.slots.extend([slot] * len(faces))

    def objeto(self, materiais):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata(self.vertices, [], self.faces)
        dados.materials.clear()
        for mat in materiais:
            dados.materials.append(mat)
        uv = dados.uv_layers.new(name="UVMap")
        for face, coords, slot in zip(dados.polygons, self.uvs, self.slots):
            face.material_index = slot
            for indice, coord in zip(face.loop_indices, coords):
                uv.data[indice].uv = coord
        # Recalcular no BMesh preserva as UVs mesmo ao inverter uma face.
        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(aresta.is_manifold for aresta in bm.edges), self.nome + ": parte aberta"
        bm.to_mesh(dados)
        bm.free()
        for face in dados.polygons:
            face.use_smooth = True
        dados.set_sharp_from_angle(angle=math.radians(40))
        # O shader do jogo multiplica a textura pela cor de vértice.
        cores = dados.color_attributes.new(name="Cor", type="BYTE_COLOR", domain="CORNER")
        for cor in cores.data:
            cor.color = (1, 1, 1, 1)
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
        return obj


def faces_aneis(quantidade, lados):
    faces = [tuple(reversed(range(lados)))]
    for anel in range(quantidade - 1):
        for lado in range(lados):
            seguinte = (lado + 1) % lados
            a, b = anel * lados, (anel + 1) * lados
            faces.append((a + lado, a + seguinte, b + seguinte, b + lado))
    faces.append(tuple((quantidade - 1) * lados + lado for lado in range(lados)))
    return faces


def secao_chanfrada(largura, espessura, raio, segmentos):
    pontos = []
    # Dois segmentos em cada canto das tábuas visíveis, sem modificador pendente.
    for sy, sz, inicio in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        cy, cz = sy * (largura / 2 - raio), sz * (espessura / 2 - raio)
        for passo in range(segmentos + 1):
            angulo = math.radians(inicio + passo * 90 / segmentos)
            pontos.append((cy + raio * math.cos(angulo), cz + raio * math.sin(angulo)))
    return pontos


def tabua(malha, comprimento, largura, espessura, transformar, faixa, deslocamento,
          rng, detalhada=True, deformar=True, escala_u=2.85):
    """Comprimento local X; largura Y. UV longitudinal em escala maior para menos repetição."""
    raio = 0.012 if detalhada else 0.008
    segmentos = 2 if detalhada else 1
    if detalhada:
        aneis = ((-0.5, raio), (-0.5 + raio * 0.293 / comprimento, raio * 0.293),
                 (-0.5 + raio / comprimento, 0), (0.5 - raio / comprimento, 0),
                 (0.5 - raio * 0.293 / comprimento, raio * 0.293), (0.5, raio))
    else:
        aneis = ((-0.5, raio), (-0.5 + raio / comprimento, 0),
                 (0.5 - raio / comprimento, 0), (0.5, raio))
    torcao = math.radians(rng.uniform(-1.5, 1.5)) if deformar else 0
    inclinacao = math.radians(rng.uniform(-0.12, 0.12)) if deformar else 0
    torto = rng.uniform(-0.002, 0.002) if deformar else 0
    ponta = rng.uniform(-0.003, 0.003) if deformar else 0
    direcao_u = -1.0 if rng.random() < 0.5 else 1.0
    vertices, locais = [], []
    for t, recuo in aneis:
        secao = secao_chanfrada(largura - 2 * recuo, espessura - 2 * recuo,
                               max(0.001, raio - recuo * 0.7), segmentos)
        for y, z in secao:
            x = t * comprimento + ponta * (y / largura) * (2 * t)
            y2 = y + torto * 2 * t
            z2 = z + math.sin(torcao * 2 * t) * y + inclinacao * x
            vertices.append(transformar(x, y2, z2))
            locais.append((x, y, z))
    faces = faces_aneis(len(aneis), 4 * (segmentos + 1))
    v0, v1 = FAIXAS[faixa]
    uvs = []
    for face in faces:
        # Faces laterais também recebem área de UV, nunca uma linha degenerada.
        largura_face = max(locais[i][1] for i in face) - min(locais[i][1] for i in face)
        tampa = len(face) > 4
        coords = []
        for i in face:
            x, y, z = locais[i]
            if tampa:
                u = deslocamento + 0.1 + (z / espessura) * 0.04
                v = v0 + (y / largura + 0.5) * (v1 - v0)
            else:
                u = deslocamento + direcao_u * (x + comprimento / 2) / escala_u
                transversal = z / espessura if largura_face < largura * 0.08 else y / largura
                v = v0 + (transversal + 0.5) * (v1 - v0)
            coords.append((u, max(v0, min(v1, v))))
        uvs.append(coords)
    malha.adicionar(vertices, faces, uvs)


def tronco(malha, inicio, fim, raio, faixa, rng, lados=10, aneis=3, escuro=False):
    inicio, fim = Vector(inicio), Vector(fim)
    eixo = (fim - inicio).normalized()
    lateral = eixo.cross(Vector((0, 0, 1)))
    if lateral.length < 0.1:
        lateral = eixo.cross(Vector((0, 1, 0)))
    lateral.normalize()
    vertical = eixo.cross(lateral).normalized()
    comprimento = (fim - inicio).length
    deslocamento = rng.random()
    ondulacao = [rng.uniform(0.94, 1.06) for _ in range(lados)]
    vertices = []
    for anel in range(aneis):
        t = anel / (aneis - 1)
        centro = inicio.lerp(fim, t) + lateral * (math.sin(t * math.pi) * raio * 0.12)
        escala = 0.90 if anel in (0, aneis - 1) else 1.08
        for lado in range(lados):
            angulo = math.tau * lado / lados
            vetor = lateral * math.cos(angulo) + vertical * math.sin(angulo)
            vertices.append(tuple(centro + vetor * raio * escala * ondulacao[lado]))
    faces = faces_aneis(aneis, lados)
    v0, v1 = FAIXAS[faixa]
    uvs = []
    for numero, face in enumerate(faces):
        if escuro:
            # Pequena ilha no sulco escuro da faixa 2; preserva área para as tangentes.
            coords = [(0.410 + math.cos(math.tau * j / len(face)) * 0.001,
                       0.637 + math.sin(math.tau * j / len(face)) * 0.001)
                      for j in range(len(face))]
        elif numero in (0, len(faces) - 1):
            coords = [(deslocamento + 0.08 * math.cos(math.tau * (i % lados) / lados),
                       (v0 + v1) / 2 + 0.08 * math.sin(math.tau * (i % lados) / lados)) for i in face]
        else:
            lado = (numero - 1) % lados
            # A costura fecha em V=1 sem interpolar de 1 para 0 na última face.
            coords = [(deslocamento + (i // lados) / (aneis - 1) * comprimento / 2.6,
                       v0 + (lado + (1 if j in (1, 2) else 0)) / lados * (v1 - v0))
                      for j, i in enumerate(face)]
        uvs.append(coords)
    malha.adicionar(vertices, faces, uvs)


def corda(malha, caminho, raio=0.011, referencia=(0, 1, 0)):
    """Tubo de quatro lados, com UV por distância e costura por face."""
    pontos = [Vector(p) for p in caminho]
    vertices, distancias = [], [0.0]
    for i, ponto in enumerate(pontos):
        if i:
            distancias.append(distancias[-1] + (ponto - pontos[i - 1]).length)
        tangente = (pontos[min(i + 1, len(pontos) - 1)] - pontos[max(0, i - 1)]).normalized()
        # Uma referência perpendicular ao plano da volta evita inverter a seção
        # quando a corda contorna o poste e muda a direção da tangente.
        lateral = tangente.cross(Vector(referencia))
        if lateral.length < 0.1:
            lateral = tangente.cross(Vector((1, 0, 0)))
        lateral.normalize()
        vertical = tangente.cross(lateral).normalized()
        for lado in range(4):
            angulo = math.tau * lado / 4 + math.pi / 4
            vertices.append(tuple(ponto + raio * (lateral * math.cos(angulo) + vertical * math.sin(angulo))))
    faces = faces_aneis(len(pontos), 4)
    uvs = []
    for numero, face in enumerate(faces):
        if numero in (0, len(faces) - 1):
            uvs.append([(0.5 + 0.4 * math.cos(j * math.pi / 2),
                         0.5 + 0.4 * math.sin(j * math.pi / 2)) for j in range(4)])
        else:
            lado = (numero - 1) % 4
            uvs.append([(distancias[i // 4] / 0.10, (lado + (j in (1, 2))) / 4)
                        for j, i in enumerate(face)])
    malha.adicionar(vertices, faces, uvs, slot=1)


def amarracao_piso(malha, x, y, largura):
    # Duas voltas contínuas abraçam a tábua e a viga transversal logo abaixo.
    # Oito pontos por volta arredondam os quatro cantos sem pesar no celular.
    meia = largura / 2 + 0.005
    alto, baixo, canto = 0.010, -0.230, 0.038
    contorno = ((-meia + canto, alto), (meia - canto, alto),
                (meia, alto - canto), (meia, baixo + canto),
                (meia - canto, baixo), (-meia + canto, baixo),
                (-meia, baixo + canto), (-meia, alto - canto))
    caminho = []
    for passo in range(17):
        lateral, z = contorno[passo % 8]
        caminho.append((x + lateral, y + (passo / 8 - 1) * 0.029, z))
    corda(malha, caminho)


def amarracao_poste(malha, centro, raio, altura, voltas=3):
    x, y = centro
    caminho = []
    for passo in range(voltas * 10 + 1):
        angulo = passo * math.tau / 10
        caminho.append((x + math.cos(angulo) * raio, y + math.sin(angulo) * raio,
                        altura + passo * 0.027 / 10))
    corda(malha, caminho, 0.012, referencia=(0, 0, 1))


def fundacao(nome, indice):
    rng = random.Random(SEMENTE + indice)
    malha = Malha(nome)
    pesos = [rng.uniform(0.92, 1.08) for _ in range(5)]
    larguras = [p / sum(pesos) * 1.46 for p in pesos]
    cursor, anterior, tabuas = -0.75, -1, []
    for largura in larguras:
        centro = cursor + largura / 2
        faixa = rng.choice([i for i in range(4) if i != anterior])
        altura = -0.03 + rng.uniform(-0.001, 0.001)
        inicio_vertices = len(malha.vertices)
        tabua(malha, 1.516, largura, 0.060,
              lambda u, v, w, c=centro, h=altura: (c + v, u, h + w),
              faixa, rng.random(), rng)
        # Termina entre 0 e 1 cm além da célula, mesmo com a ponta tortinha.
        for i in range(inicio_vertices, len(malha.vertices)):
            x, y, z = malha.vertices[i]
            malha.vertices[i] = (max(-0.755, min(0.755, x)), max(-0.759, min(0.759, y)), z)
        tabuas.append((centro, largura))
        cursor += largura + 0.01
        anterior = faixa
    # Juntas em alturas distintas evitam faces coplanares piscando (z-fighting).
    # O limite exato da célula impede sobreposição da camada inferior entre módulos.
    for i in range(4):
        centro = (i - 1.5) * 0.3775
        altura = -0.077 - i * 0.0015
        tabua(malha, 1.500, 0.3895, 0.054,
              lambda u, v, w, c=centro, h=altura: (u, max(-0.75, min(0.75, c + v)), h + w),
              (i + indice + 1) % 4, rng.random(), rng, detalhada=False, deformar=False)
    for y in (-0.51, 0.51):
        tronco(malha, (-0.744, y, -0.166), (0.744, y + 0.005, -0.166), 0.059, 2, rng)
    # B2: posição e quantidade das amarras variam entre Fundacao_A..D para eliminar o padrão de grade repetido.
    amarras_por_variante = (
        ((0, -0.51), (3, 0.51)),   # Fundacao_A: 2 amarras assimétricas
        ((2, -0.51),),             # Fundacao_B: 1 amarra central
        ((1, 0.51), (4, -0.51)),   # Fundacao_C: 2 amarras invertidas
        ((4, 0.51),),              # Fundacao_D: 1 amarra no canto oposto
    )
    amarras = amarras_por_variante[indice % len(amarras_por_variante)]
    ocupadas = set()
    for lado, y in amarras:
        centro, largura = tabuas[lado]
        amarracao_piso(malha, centro, y + rng.uniform(-0.015, 0.015), largura)
        ocupadas.add((lado, y))
    # Pinos escuros em tábuas sem amarra naquela viga, variando também entre as 4 variantes.
    candidatos_pinos = [
        (t, y) for t in range(5) for y in (-0.51, 0.51) if (t, y) not in ocupadas
    ]
    rng.shuffle(candidatos_pinos)
    for lado, y in candidatos_pinos[:2 + indice % 2]:
        x = tabuas[lado][0] + rng.uniform(-0.045, 0.045)
        # A haste fica enterrada; a cabeça achatada fica acima de qualquer torção.
        tronco(malha, (x, y, -0.004), (x + 0.001, y, 0.009), 0.018, 2, rng,
               lados=6, aneis=2, escuro=True)
    return malha


def parede():
    rng = random.Random(SEMENTE + 10)
    malha = Malha("Parede")
    anterior = -1
    for i in range(7):
        centro = (i - 3) * 0.187
        altura = rng.uniform(1.245, 1.325)
        faixa = rng.choice([j for j in range(4) if j != anterior])
        tabua(malha, altura, rng.uniform(0.169, 0.179), 0.052,
              lambda u, v, w, c=centro, h=altura: (c + v, w, u + h / 2),
              faixa, rng.random(), rng)
        anterior = faixa
    for z in (0.26, 1.035):
        tabua(malha, 1.41, 0.114, 0.043,
              lambda u, v, w, h=z: (u, 0.046 + w, h + v),
              1, rng.random(), rng)
    for x, desvio in ((-0.662, -0.007), (0.662, 0.009)):
        tronco(malha, (x, 0, 0), (x + desvio, 0.003, 1.415), 0.061, 2, rng, aneis=4)
        for z in (0.24, 1.01):
            amarracao_poste(malha, (x + desvio * z / 1.415, 0.003 * z / 1.415), 0.080, z, voltas=2)
    # Base exata no plano de encaixe, apesar da irregularidade das pontas.
    malha.vertices = [(x, y, max(0.0, z)) for x, y, z in malha.vertices]
    return malha


def pilar():
    rng = random.Random(SEMENTE + 20)
    malha = Malha("Pilar")
    tronco(malha, (0, 0, 0), (0.018, -0.008, 2.4), 0.085, 1, rng, aneis=6)
    for z in (0.11, 2.21):
        t = z / 2.4
        amarracao_poste(malha, (0.018 * t + math.sin(t * math.pi) * 0.0102,
                              -0.008 * t), 0.103, z)
    # O tronco inclina levemente, mas suas bases continuam no plano horizontal.
    minimo = min(v[2] for v in malha.vertices)
    maximo = max(v[2] for v in malha.vertices)
    malha.vertices = [(x, y, (z - minimo) * 2.4 / (maximo - minimo)) for x, y, z in malha.vertices]
    return malha


def validar(obj):
    dados = obj.data
    dados.calc_loop_triangles()
    quantidade = len(dados.loop_triangles)
    assert [m.name for m in dados.materials] == ["Madeira", "Corda"]
    assert len(obj.modifiers) == 0
    assert tuple(obj.location) == (0, 0, 0) and tuple(obj.scale) == (1, 1, 1)
    assert all(p.area > 1e-10 for p in dados.polygons), obj.name + ": face degenerada"
    assert all(p.material_index in (0, 1) for p in dados.polygons)
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co)
    if obj.name.startswith("Fundacao"):
        assert 600 <= quantidade <= 1500, (obj.name, quantidade)
        # Amostra por baixo de todo o módulo: detecta frestas de uma camada à outra.
        arvore = BVHTree.FromPolygons([v.co for v in dados.vertices],
                                     [tuple(p.vertices) for p in dados.polygons])
        for x in range(151):
            for y in range(151):
                origem = Vector((-0.75 + x * 0.01, -0.75 + y * 0.01, -0.4))
                assert arvore.ray_cast(origem, Vector((0, 0, 1)), 0.5)[0] is not None, (
                    obj.name, "fresta vertical", tuple(origem))
    dimensoes = tuple(round(v, 4) for v in obj.dimensions)
    print(f"VALIDADO {obj.name}: {quantidade} triangulos; dimensoes Blender XYZ={dimensoes}", flush=True)
    return quantidade


def exportar(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=str(MODELOS / (obj.name + ".fbx")), use_selection=True,
        object_types={"MESH"}, global_scale=1.0, apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False,
        use_triangles=True, bake_anim=False, add_leaf_bones=False,
        path_mode="RELATIVE", embed_textures=False, use_custom_props=False)


def conferir_fbx(original):
    """Reimporta para verificar unidade, origem, materiais e vértices exportados."""
    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=str(MODELOS / (original.name + ".fbx")))
    importados = list(set(bpy.data.objects) - anteriores)
    assert len(importados) == 1 and importados[0].type == "MESH"
    importado = importados[0]
    # Atualizar a matriz explicitamente: o importador pode ainda não ter avaliado
    # a conversão de Y para Z vertical usada pelo próprio Blender.
    matriz = importado.matrix_basis
    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in original.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in (matriz @ v.co)) for v in importado.data.vertices)
    assert len(esperados) == len(recebidos), original.name + ": vertices alterados no FBX"
    assert all(abs(a - b) < 0.00003 for v, w in zip(esperados, recebidos)
               for a, b in zip(v, w)), original.name + ": escala/eixos alterados"
    assert importado.location.length < 0.00001, original.name + ": origem alterada"
    assert [m.name.split(".")[0] for m in importado.data.materials] == ["Madeira", "Corda"]
    assert len(importado.data.polygons) == len(original.data.polygons)
    assert importado.data.uv_layers.active is not None
    malha_importada = importado.data
    bpy.data.objects.remove(importado, do_unlink=True)
    bpy.data.meshes.remove(malha_importada)
    for mat in set(bpy.data.materials) - materiais_anteriores:
        if mat.users == 0:
            bpy.data.materials.remove(mat)
    print("FBX CONFERIDO: " + original.name + " (metros, origem, eixos, UV e slots)", flush=True)


def apontar(obj, alvo):
    obj.rotation_euler = (Vector(alvo) - obj.location).to_track_quat("-Z", "Y").to_euler()


def luz(nome, tipo, posicao, energia, cor, tamanho=5):
    dados = bpy.data.lights.new(nome, tipo)
    dados.energy = energia
    dados.color = cor
    if tipo == "AREA":
        dados.shape = "DISK"
        dados.size = tamanho
    else:
        dados.angle = math.radians(15)
    obj = bpy.data.objects.new(nome, dados)
    bpy.context.collection.objects.link(obj)
    obj.location = posicao
    apontar(obj, (0, 0, 0))
    return obj


def renderizar(objetos):
    cena = bpy.context.scene
    cena.render.engine = "BLENDER_EEVEE_NEXT"
    cena.render.resolution_x = 1500
    cena.render.resolution_y = 1200
    cena.render.resolution_percentage = 100
    cena.render.image_settings.file_format = "PNG"
    cena.render.film_transparent = False
    cena.view_settings.view_transform = "AgX"
    cena.view_settings.look = "AgX - Medium High Contrast"
    cena.world.use_nodes = True
    fundo = cena.world.node_tree.nodes.get("Background")
    fundo.inputs["Color"].default_value = (0.24, 0.62, 0.86, 1)
    fundo.inputs["Strength"].default_value = 0.65
    for obj, local in zip(objetos[:4], ((-0.75, -0.75, 0), (0.75, -0.75, 0),
                                      (-0.75, 0.75, 0), (0.75, 0.75, 0))):
        obj.location = local
    objetos[4].location = (-0.75, 1.43, 0)
    objetos[5].location = (1.24, 1.24, 0)
    luz("Sol lateral", "SUN", (-3, -4, 7), 2.2, (1.0, 0.86, 0.68))
    luz("Preenchimento do ceu", "AREA", (2, -4, 5), 280, (0.65, 0.83, 1.0))
    luz("Reflexo suave da agua", "AREA", (0, -3, -4), 190, (0.63, 0.84, 1.0))
    dados = bpy.data.cameras.new("Camera da previa")
    camera = bpy.data.objects.new("Camera da previa", dados)
    bpy.context.collection.objects.link(camera)
    cena.camera = camera
    dados.type = "ORTHO"
    dados.lens = 48
    for nome, posicao, alvo, escala in (
        ("jangada_cima.png", (5.6, -7.6, 5.7), (0, 0, 0.62), 5.3),
        ("jangada_baixo.png", (5.4, -7.8, -4.8), (0, 0, 0.52), 5.3),
    ):
        camera.location = posicao
        apontar(camera, alvo)
        dados.ortho_scale = escala
        cena.render.filepath = str(PREVIAS / nome)
        print("Renderizando " + nome, flush=True)
        bpy.ops.render.render(write_still=True)


def cor_linear_item(nome):
    valores = [int(PALETA_ITENS[nome][i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
                 for v in valores) + (1.0,)


def para_blender_unity(p):
    """Converte coordenadas Unity (X direita, Y cima, Z frente) para Blender."""
    return (p[0], -p[2], p[1])


class MalhaCorVertice:
    """Malha fechada com cores por vértice (sem textura), para itens autorais do entulho (B4)."""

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

    def objeto(self, mat):
        dados = bpy.data.meshes.new(self.nome)
        dados.from_pydata([para_blender_unity(p) for p in self.vertices], [], self.faces)
        dados.materials.append(mat)
        atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="CORNER")
        for face, cor in zip(dados.polygons, self.cores):
            rgba = cor_linear_item(cor)
            for indice in face.loop_indices:
                atributo.data[indice].color = rgba
        dados.color_attributes.active_color = atributo
        bm = bmesh.new()
        bm.from_mesh(dados)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        assert all(aresta.is_manifold for aresta in bm.edges), self.nome + ": parte aberta"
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
        triangulacao = obj.modifiers.new("Triangulacao final", "TRIANGULATE")
        bpy.ops.object.modifier_apply(modifier=triangulacao.name)
        dados.update()
        return obj


def tubo_cor(malha, centros, raios, cores_anel, lados=4, eixo_up=(0, 1, 0)):
    """Tubo/lâmina fechada (manifold) ao longo de uma linha em coordenadas Unity."""
    vertices = []
    n = len(centros)
    for i, (centro, (rx, ry)) in enumerate(zip(centros, raios)):
        tangente = (Vector(centros[min(i + 1, n - 1)]) - Vector(centros[max(0, i - 1)])).normalized()
        guia = Vector(eixo_up)
        if abs(tangente.dot(guia)) > 0.9:
            guia = Vector((1, 0, 0))
        u = tangente.cross(guia).normalized()
        v = u.cross(tangente).normalized()
        for j in range(lados):
            angulo = math.tau * j / lados
            vertices.append(tuple(Vector(centro) + u * (rx * math.cos(angulo)) + v * (ry * math.sin(angulo))))
    faces = [tuple(reversed(range(lados)))]
    cores = [cores_anel[0]]
    for i in range(n - 1):
        for j in range(lados):
            k = (j + 1) % lados
            faces.append((i * lados + j, i * lados + k, (i + 1) * lados + k, (i + 1) * lados + j))
            cores.append(cores_anel[i])
    faces.append(tuple((n - 1) * lados + j for j in range(lados)))
    cores.append(cores_anel[-1])
    malha.juntar(vertices, faces, cores)


def folha_palmeira():
    """B4: folha de palmeira achatada em verde folha natural, boiando rente à água."""
    m = MalhaCorVertice("FolhaPalmeira")

    def ponto_haste(t):
        z = -0.56 + 1.06 * t
        x = 0.032 * math.sin(t * math.pi)
        y = 0.024 + 0.036 * math.sin(t * math.pi)
        return (x, y, z)

    passos_haste = [i / 7.0 for i in range(8)]
    centros_haste = [ponto_haste(t) for t in passos_haste]
    raios_haste = [(0.016 - 0.010 * t, 0.012 - 0.007 * t) for t in passos_haste]
    tubo_cor(m, centros_haste, raios_haste, ["haste_folha"] * len(passos_haste), lados=4)

    # 5 pares de folíolos laterais em pena + 1 folíolo terminal na ponta.
    pares = (
        (0.18, 0.24, 0.048),
        (0.34, 0.34, 0.064),
        (0.50, 0.38, 0.068),
        (0.66, 0.33, 0.060),
        (0.82, 0.23, 0.046),
    )
    for idx, (t, comp, larg) in enumerate(pares):
        bx, by, bz = ponto_haste(t)
        cor_meio = "folha_corpo" if idx % 2 == 0 else "folha_clara"
        for lado in (-1.0, 1.0):
            direcao = Vector((lado * 0.84, 0.0, 0.54)).normalized()
            centros = []
            for s in (0.0, 0.35, 0.72, 1.0):
                p = Vector((bx, by, bz)) + direcao * (comp * s)
                p.y += 0.022 * math.sin(s * math.pi) - 0.016 * s * s
                centros.append(tuple(p))
            raios = [(0.014, 0.007), (larg, 0.008), (larg * 0.72, 0.006), (0.006, 0.004)]
            tubo_cor(m, centros, raios, ["folha_base", cor_meio, "folha_clara", "folha_ponta"], lados=4)

    # Folíolo terminal fechando a ponta da folha de palmeira.
    tx, ty, tz = ponto_haste(0.96)
    centros_ponta = []
    for s in (0.0, 0.35, 0.72, 1.0):
        centros_ponta.append((tx, ty + 0.014 * math.sin(s * math.pi) - 0.012 * s * s, tz + 0.20 * s))
    tubo_cor(m, centros_ponta, [(0.012, 0.006), (0.042, 0.007), (0.030, 0.005), (0.006, 0.004)],
             ["folha_base", "folha_corpo", "folha_clara", "folha_ponta"], lados=4)
    return m


def caixote_entulho():
    """B4: caixa de madeira com ripas e bordas claras, boiando inclinada, sem azul vivo."""
    m = MalhaCorVertice("CaixoteEntulho")
    inclinacao = Euler((math.radians(8.0), 0.0, math.radians(-6.0)), "XYZ").to_matrix()
    flutuacao = Vector((0.0, 0.08, 0.0))

    def caixa(centro, tamanho, cor, rot_local=(0.0, 0.0, 0.0)):
        cx, cy, cz = centro
        hx, hy, hz = tamanho[0] / 2.0, tamanho[1] / 2.0, tamanho[2] / 2.0
        rot = Euler(rot_local, "XYZ").to_matrix()
        cantos = (
            (-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
            (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz),
        )
        vertices = []
        for p in cantos:
            v = rot @ Vector(p) + Vector((cx, cy, cz))
            v = inclinacao @ v + flutuacao
            vertices.append(tuple(v))
        faces = (
            (0, 3, 2, 1), (4, 5, 6, 7),
            (0, 1, 5, 4), (2, 3, 7, 6),
            (0, 4, 7, 3), (1, 2, 6, 5),
        )
        m.juntar(vertices, faces, cor)

    # Corpo interno de madeira média.
    caixa((0.0, 0.0, 0.0), (0.68, 0.56, 0.68), "caixa_base")

    # 4 pilares verticais nos cantos (moldura em madeira clara).
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            caixa((sx * 0.325, 0.0, sz * 0.325), (0.09, 0.60, 0.09), "caixa_borda")

    # 8 travessas horizontais (topo e base, recuadas 2 mm dos pilares para evitar z-fighting).
    for sy in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            caixa((0.0, sy * 0.262, sz * 0.332), (0.56, 0.072, 0.072), "caixa_borda")
        for sx in (-1.0, 1.0):
            caixa((sx * 0.332, sy * 0.262, 0.0), (0.072, 0.072, 0.56), "caixa_borda")

    # 4 ripas diagonais nas laterais (leitura imediata de caixote de madeira de longe).
    ang = math.radians(35.0)
    for sz in (-1.0, 1.0):
        caixa((0.0, 0.0, sz * 0.348), (0.64, 0.068, 0.028), "caixa_ripa", (0.0, 0.0, sz * ang))
    for sx in (-1.0, 1.0):
        caixa((sx * 0.348, 0.0, 0.0), (0.028, 0.068, 0.64), "caixa_ripa", (sx * ang, 0.0, 0.0))

    # 2 ripas no topo + 4 cantoneiras discretas de ferrugem.
    for sz in (-0.14, 0.14):
        caixa((0.0, 0.286, sz), (0.55, 0.024, 0.095), "caixa_ripa")
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            caixa((sx * 0.325, 0.290, sz * 0.325), (0.096, 0.032, 0.096), "caixa_ferro")
    return m


def validar_item(obj, minimo, maximo):
    dados = obj.data
    dados.calc_loop_triangles()
    quantidade = len(dados.loop_triangles)
    assert minimo <= quantidade <= maximo, (obj.name, quantidade)
    assert len(obj.modifiers) == 0
    assert tuple(obj.location) == (0, 0, 0) and tuple(obj.scale) == (1, 1, 1)
    assert all(p.area > 1e-10 for p in dados.polygons), obj.name + ": face degenerada"
    assert all(math.isfinite(c) for v in dados.vertices for c in v.co)
    assert len(dados.materials) == 1 and dados.color_attributes.active_color
    dimensoes = (obj.dimensions.x, obj.dimensions.z, obj.dimensions.y)
    print(f"VALIDADO {obj.name}: {quantidade} triangulos; dimensoes Unity XYZ={tuple(round(v, 4) for v in dimensoes)}", flush=True)


def exportar_conferir_item(obj):
    destino = str(MODELOS_ITENS / (obj.name + ".fbx"))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(
        filepath=destino, use_selection=True, object_types={"MESH"},
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", use_space_transform=True, bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False,
        use_triangles=True, colors_type="LINEAR", bake_anim=False,
        add_leaf_bones=False, embed_textures=False, use_custom_props=False)
    anteriores = set(bpy.data.objects)
    materiais_anteriores = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=destino, colors_type="LINEAR")
    importados = list(set(bpy.data.objects) - anteriores)
    assert len(importados) == 1 and importados[0].type == "MESH"
    importado = importados[0]
    matriz = importado.matrix_basis
    esperados = sorted(tuple(round(c, 5) for c in v.co) for v in obj.data.vertices)
    recebidos = sorted(tuple(round(c, 5) for c in (matriz @ v.co)) for v in importado.data.vertices)
    assert len(esperados) == len(recebidos), obj.name + ": vertices alterados no FBX"
    assert all(abs(a - b) < 0.00003 for v, w in zip(esperados, recebidos)
               for a, b in zip(v, w)), obj.name + ": escala/eixos alterados"
    assert importado.location.length < 0.00001, obj.name + ": origem alterada"
    assert len(importado.data.polygons) == len(obj.data.polygons)
    assert len(importado.data.materials) == 1
    cores = importado.data.color_attributes.active_color
    assert cores and len(cores.data) == len(obj.data.color_attributes.active_color.data)

    def contar(atributo):
        return Counter(tuple(round(c, 3) for c in d.color) for d in atributo.data)

    assert contar(cores) == contar(obj.data.color_attributes.active_color), obj.name + ": cores alteradas"
    malha_importada = importado.data
    bpy.data.objects.remove(importado, do_unlink=True)
    bpy.data.meshes.remove(malha_importada)
    for mat in set(bpy.data.materials) - materiais_anteriores:
        if mat.users == 0:
            bpy.data.materials.remove(mat)
    print("FBX CONFERIDO: " + obj.name + " (metros, origem, eixos, triangulos e cores)", flush=True)


def executar():
    for arquivo in ("MadeiraCor.png", "MadeiraNormal.png", "Corda.png"):
        if not (TEXTURAS / arquivo).is_file():
            raise FileNotFoundError("Textura necessaria: " + str(TEXTURAS / arquivo))
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    # Libera nomes para que uma repetição na mesma sessão preserve os slots.
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    cena = bpy.context.scene
    cena.unit_settings.system = "METRIC"
    cena.unit_settings.scale_length = 1.0
    materiais = (material("Madeira", "MadeiraCor.png", "MadeiraNormal.png"),
                 material("Corda", "Corda.png"))
    malhas = [fundacao("Fundacao_" + letra, i) for i, letra in enumerate("ABCD")]
    malhas.extend((parede(), pilar()))
    objetos = [malha.objeto(materiais) for malha in malhas]

    # B4: itens autorais de entulho com cor de vértice (folha de palmeira e caixote com ripas).
    mat_vertice = bpy.data.materials.new("Itens_CorVertices")
    mat_vertice.use_nodes = True
    nos = mat_vertice.node_tree.nodes
    atrib = nos.new("ShaderNodeVertexColor")
    atrib.layer_name = "Cor"
    mat_vertice.node_tree.links.new(atrib.outputs["Color"], nos.get("Principled BSDF").inputs["Base Color"])
    nos.get("Principled BSDF").inputs["Roughness"].default_value = 0.85
    obj_folha = folha_palmeira().objeto(mat_vertice)
    obj_caixote = caixote_entulho().objeto(mat_vertice)
    objetos_itens = (obj_folha, obj_caixote)

    bpy.context.view_layer.update()
    for obj in objetos:
        validar(obj)
    validar_item(obj_folha, 200, 500)
    validar_item(obj_caixote, 150, 400)

    MODELOS.mkdir(parents=True, exist_ok=True)
    MODELOS_ITENS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar(obj)
        conferir_fbx(obj)
    for obj in objetos_itens:
        exportar_conferir_item(obj)
        obj.hide_render = True
    renderizar(objetos)
    print("Concluido: seis FBX da jangada, dois FBX de entulho e duas previas. Integracao e teste no Unity ficam com o Claude.", flush=True)


if __name__ == "__main__":
    executar()
