"""A6: braços autorais, dois desenhos, um material, sem clips de animação.

Só grava Modelos/Personagens/Bracos.fbx. Coordenadas em metros nos eixos
do Unity; a origem da palma é a pega. O montador aplica Jogo/Toon.
Executar no Blender 4.5 com --background --factory-startup --python-exit-code 1.
"""
import math
from pathlib import Path
import bpy
import bmesh
from mathutils import Vector

DESTINO = Path(__file__).resolve().parents[2] / "Jogo/Assets/_Projeto/Modelos/Personagens/Bracos.fbx"


def eixo(p):
    return Vector((p[0], -p[2], p[1]))


def cor(hexadecimal):
    rgb = [int(hexadecimal[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in rgb) + (1,)


def construir(lado, prefixo, material):
    vertices, faces, cores, pesos = [], [], [], []
    ossos = []

    def osso(nome, inicio, fim, pai=None):
        ossos.append((prefixo + nome, eixo(inicio), eixo(fim), prefixo + pai if pai else None))

    def tubo(secoes, lados=10):
        # Seção: centro, largura, altura, pesos, cor. Anéis XY ao longo de Z.
        base = len(vertices)
        for centro, rx, ry, influencias, tinta in secoes:
            for j in range(lados):
                a = 2 * math.pi * j / lados
                vertices.append(eixo((lado * (centro[0] + rx * math.cos(a)),
                                      centro[1] + ry * math.sin(a), centro[2])))
                pesos.append({prefixo + nome: valor for nome, valor in influencias.items()})
                # Variação discreta no dorso; sem textura nem material adicional.
                c = cor(tinta)
                luz = .94 + .06 * max(0, math.sin(a))
                cores.append(tuple(v * luz for v in c[:3]) + (1,))
        faces.append(tuple(base + j for j in reversed(range(lados))))
        for i in range(len(secoes) - 1):
            for j in range(lados):
                k = (j + 1) % lados
                faces.append((base + i*lados+j, base + i*lados+k,
                              base + (i+1)*lados+k, base + (i+1)*lados+j))
        faces.append(tuple(base + (len(secoes)-1)*lados+j for j in range(lados)))

    osso("Ombro", (0, -.12, -.72), (0, -.06, -.39))
    osso("Cotovelo", (0, -.06, -.39), (0, .032, -.085), "Ombro")
    osso("Punho", (0, .032, -.085), (0, .032, .012), "Cotovelo")
    tubo([
        ((0, -.12, -.74), .067, .061, {"Ombro": 1}, "709BA9"),
        ((0, -.10, -.65), .072, .062, {"Ombro": 1}, "7FAAB6"),
        ((0, -.08, -.51), .060, .052, {"Ombro": 1}, "709BA9"),
        ((0, -.066, -.43), .052, .047, {"Ombro": .8, "Cotovelo": .2}, "668E9C"),
        ((0, -.06, -.39), .048, .044, {"Ombro": .5, "Cotovelo": .5}, "C58B69"),
        ((0, -.048, -.35), .050, .044, {"Ombro": .15, "Cotovelo": .85}, "D49A75"),
        ((0, -.018, -.27), .049, .039, {"Cotovelo": 1}, "D9A17B"),
        ((0, .014, -.17), .035, .029, {"Cotovelo": 1}, "D49A75"),
        ((0, .030, -.105), .028, .023, {"Cotovelo": .7, "Punho": .3}, "CB916D"),
        ((0, .032, -.085), .028, .023, {"Cotovelo": .3, "Punho": .7}, "D49A75"),
        ((0, .033, -.052), .044, .022, {"Punho": 1}, "DDA782"),
        ((0, .033, -.018), .047, .022, {"Punho": 1}, "D9A17B"),
        ((0, .033, .009), .043, .020, {"Punho": 1}, "D49A75"),
    ], 12)
    # Bainha dobrada com recorte irregular: parte da mesma malha/material.
    tubo([
        ((0, -.075, -.465), .062, .053, {"Ombro": 1}, "9AB7BD"),
        ((0, -.071, -.45), .064, .054, {"Ombro": 1}, "A9C3C7"),
        ((0, -.066, -.425), .059, .051, {"Ombro": .85, "Cotovelo": .15}, "88A9B1"),
        ((0, -.065, -.419), .053, .047, {"Ombro": .8, "Cotovelo": .2}, "5C8593"),
    ], 12)
    for i, (x, comprimento, raio) in enumerate([(-.033, .068, .010), (-.011, .080, .011),
                                               (.012, .074, .0105), (.033, .057, .009)]):
        nome = "Dedo" + str(i)
        z = .006 - (abs(x) / .033) * .003
        meio = z + comprimento * .53
        osso(nome, (lado*x, .033, z), (lado*x, .033, meio), "Punho")
        osso(nome + "Ponta", (lado*x, .033, meio), (lado*x, .033, z+comprimento), nome)
        tubo([
            ((x, .033, z-.004), raio*.93, raio, {nome: 1}, "D49A75"),
            ((x, .034, z+.012), raio, raio, {nome: 1}, "DEA680"),
            ((x, .033, meio-.007), raio*.88, raio*.9, {nome: .8, nome+"Ponta": .2}, "D49A75"),
            ((x, .033, meio+.006), raio*.86, raio*.88, {nome: .2, nome+"Ponta": .8}, "D9A17B"),
            ((x, .033, z+comprimento-.008), raio*.76, raio*.8, {nome+"Ponta": 1}, "DEA680"),
            ((x, .033, z+comprimento), raio*.3, raio*.35, {nome+"Ponta": 1}, "D49A75"),
        ], 8)
    osso("Polegar", (-lado*.038, .028, -.062), (-lado*.064, .017, -.035), "Punho")
    osso("PolegarPonta", (-lado*.064, .017, -.035), (-lado*.075, .015, .005), "Polegar")
    tubo([
        ((-.038, .028, -.065), .019, .020, {"Punho": .3, "Polegar": .7}, "D49A75"),
        ((-.057, .022, -.049), .016, .016, {"Polegar": 1}, "DDA782"),
        ((-.064, .017, -.035), .014, .014, {"Polegar": .5, "PolegarPonta": .5}, "CB916D"),
        ((-.072, .015, -.016), .013, .013, {"PolegarPonta": 1}, "D9A17B"),
        ((-.075, .015, .005), .006, .007, {"PolegarPonta": 1}, "D49A75"),
    ], 8)

    dados = bpy.data.meshes.new(prefixo + "Pele")
    dados.from_pydata(vertices, [], faces)
    dados.materials.append(material)
    atributo = dados.color_attributes.new(name="Cor", type="FLOAT_COLOR", domain="POINT")
    for i, c in enumerate(cores):
        atributo.data[i].color = c
    dados.color_attributes.active_color = atributo
    bm = bmesh.new()
    bm.from_mesh(dados)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), "Superfície aberta"
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    assert all(f.calc_area() > 1e-10 for f in bm.faces), "Face degenerada"
    bm.to_mesh(dados)
    bm.free()
    for p in dados.polygons:
        p.use_smooth = True
    malha = bpy.data.objects.new(prefixo + "Malha", dados)
    bpy.context.collection.objects.link(malha)
    armadura = bpy.data.armatures.new(prefixo + "Ossos")
    rig = bpy.data.objects.new(prefixo + "Rig", armadura)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for nome, inicio, fim, pai in ossos:
        b = armadura.edit_bones.new(nome)
        b.head, b.tail = inicio, fim
        if pai:
            b.parent = armadura.edit_bones[pai]
    bpy.ops.object.mode_set(mode="OBJECT")
    grupos = {nome: malha.vertex_groups.new(name=nome) for nome, _, _, _ in ossos}
    for indice, influencias in enumerate(pesos):
        assert abs(sum(influencias.values()) - 1) < 1e-6 and len(influencias) <= 2
        for nome, peso in influencias.items():
            grupos[nome].add([indice], peso, "REPLACE")
    modificador = malha.modifiers.new("Pele", "ARMATURE")
    modificador.object = rig
    malha.parent = rig
    assert len(dados.polygons) <= 1500
    print(f"[A6] {prefixo}: {len(dados.polygons)} triângulos, {len(ossos)} ossos, até 2 pesos/vértice")
    return malha


def executar():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system = "METRIC"
    material = bpy.data.materials.new("Personagens_CorVertices")
    malhas = [construir(1, "D_", material), construir(-1, "E_", material)]
    total = sum(len(m.data.polygons) for m in malhas)
    assert total <= 3000
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(filepath=str(DESTINO), use_selection=True,
        object_types={"MESH", "ARMATURE"}, axis_forward="-Z", axis_up="Y",
        global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        use_space_transform=True, bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type="OFF", use_triangles=True,
        colors_type="LINEAR", bake_anim=False, add_leaf_bones=False,
        use_armature_deform_only=True)
    # Reimportação independente: pesos, ossos, cores, unidades e número de faces.
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(DESTINO), colors_type="LINEAR")
    recebidas = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(recebidas) == 2
    assert sum(len(o.data.polygons) for o in recebidas) == total
    for o in recebidas:
        assert len(o.data.materials) == 1 and o.data.color_attributes.active_color
        assert len(o.vertex_groups) == 13
        assert all(1 <= len(v.groups) <= 2 and abs(sum(g.weight for g in v.groups)-1) < 1e-5 for v in o.data.vertices)
        assert .7 < o.dimensions.length < 1.1
        assert o.parent.type == "ARMATURE" and len(o.parent.data.bones) == 13
    print(f"[A6] FBX reimportado e conferido: {total} triângulos, 2 malhas, 26 ossos, 1 material. {DESTINO}")


if __name__ == "__main__":
    executar()
