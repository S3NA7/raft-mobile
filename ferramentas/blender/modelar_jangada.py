"""P3-03/P3-04: peças autorais da jangada, em metros, para Blender 4.5 LTS.

Executar com --background --factory-startup --python este_arquivo.py.
Só escreve os seis FBX e as duas prévias; não abre o Unity.
"""

import math
import random
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree


RAIZ = Path(__file__).resolve().parents[2]
TEXTURAS = RAIZ / "Jogo/Assets/_Projeto/Texturas"
MODELOS = RAIZ / "Jogo/Assets/_Projeto/Modelos/Jangada"
PREVIAS = RAIZ / "Arte/Fontes/Previas"
FAIXAS = ((0.01, 0.24), (0.26, 0.49), (0.51, 0.74), (0.76, 0.99))
SEMENTE = 230311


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
          rng, detalhada=True, deformar=True):
    """Comprimento local X; largura Y. UV longitudinal, inclusive nas laterais."""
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
                u = deslocamento + (x + comprimento / 2) / 1.5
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
            coords = [(deslocamento + (i // lados) / (aneis - 1) * comprimento / 1.5,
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
    # Duas voltas contínuas abraçam a tábua extrema e a viga transversal.
    # Oito pontos por volta arredondam os quatro cantos sem pesar no celular.
    meia = largura / 2 + 0.010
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
    for lado, y in ((0, -0.51), (4, 0.51)):
        centro, largura = tabuas[lado]
        amarracao_piso(malha, centro, y, largura)
    for i in range(2 + indice % 2):
        x = tabuas[1 + i][0] + rng.uniform(-0.045, 0.045)
        y = (-0.51, 0.51, -0.51)[i]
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
    bpy.context.view_layer.update()
    for obj in objetos:
        validar(obj)
    MODELOS.mkdir(parents=True, exist_ok=True)
    PREVIAS.mkdir(parents=True, exist_ok=True)
    for obj in objetos:
        exportar(obj)
        conferir_fbx(obj)
    renderizar(objetos)
    print("Concluido: seis FBX e duas previas. Integracao e teste no Unity ficam com o Claude.", flush=True)


if __name__ == "__main__":
    executar()
