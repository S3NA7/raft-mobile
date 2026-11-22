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
LIMITES = {"Mao": (700, 1200), "Gancho": (300, 600), "Vara": (300, 600),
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


def mao():
    m = Malha("Mao")
    # Punho no encaixe; antebraço recua e desce, com cotovelo mais largo.
    aneis(m, [(0, -.15, -.56), (.015, -.115, -.43), (.012, -.065, -.28),
              (0, -.026, -.12), (.025, -.006, -.045), (.065, .005, .012),
              (.070, .005, .062), (.070, .005, .087), (.070, .005, .096)],
           [(.077, .071), (.074, .065), (.061, .054), (.046, .044), (.045, .043),
            (.043, .067), (.040, .063), (.026, .043), (.008, .015)], "pele", 12,
           eixo=(0, 1, 0))
    aneis(m, [(0, -.19, -.68), (.004, -.177, -.63), (.012, -.13, -.48), (.014, -.115, -.455)],
           [(.094, .082), (.098, .085), (.089, .08), (.085, .075)], "camisa", 12)
    aneis(m, [(.012, -.131, -.49), (.014, -.117, -.463), (.014, -.112, -.447)],
           [(.091, .082), (.091, .081), (.085, .074)], "bainha", 12)
    # Três dedos curvados + polegar oposto = mão cartoon de quatro dedos.
    # O canal do cabo atravessa Y, no centro XZ=(0,0).
    for y, tamanho in ((-.039, .92), (.003, 1.05), (.043, .96)):
        pontos, raios = curva_macia(
            [(.068, y, .023), (.066, y, .073), (.036, y, .096),
             (-.005, y, .085), (-.035, y, .052), (-.040, y, .022)],
            [r * tamanho for r in (.022, .024, .025, .024, .021, .011)], 8)
        aneis(m, pontos, raios, "pele_clara", 12, eixo=(0, 1, 0))
    pontos, raios = curva_macia(
        [(-.017, -.046, -.038), (-.054, -.04, -.005), (-.063, -.016, .032),
         (-.046, .008, .048), (-.029, .012, .041)], [.029, .03, .028, .025, .014], 7)
    aneis(m, pontos, raios, "pele_clara", 12, eixo=(0, 1, 0))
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
        (("Mao",), "mao_detalhe.png", (-1.1, -1.5, 1.1), (0, .22, -.06), .95),
        (("Mao", "Gancho"), "mao_gancho.png", (-1.1, -1.5, 1.1), (0, .15, .04), 1.12),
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
