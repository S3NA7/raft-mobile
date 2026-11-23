"""E6: armas autorais em cor de vértice. Blender 4.5, sem dependências externas.

Executar com --background --factory-startup --python-exit-code 1 --python.
Reaproveita somente os construtores geométricos de modelar_personagens.py.
Exporta FBX e ícones; não abre Unity nem altera modelos anteriores.
"""
import math
import sys
from pathlib import Path
import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import modelar_personagens as base

RAIZ = Path(__file__).resolve().parents[2]
DESTINO = RAIZ / "Jogo/Assets/_Projeto/Modelos/Combate"
ICONES = RAIZ / "Jogo/Assets/_Projeto/Resources/Combate/Icones"
Malha, aneis, ovo = base.Malha, base.aneis, base.ovo


def haste(m, a, b, raio, cor, lados=8):
    aneis(m, [a, b], [raio, raio], cor, lados)


def espada():
    m = Malha("EspadaSucata")
    aneis(m, [(0, -.18, 0), (0, .03, 0), (0, .09, 0)], [.034, .037, .025], "madeira_escura")
    base.espiral(m, (0, -.17, 0), .037, .2, 5, .008, passos=30)
    haste(m, (-.15, .09, 0), (.13, .09, 0), .025, "metal")
    # Lâmina assimétrica com dois dentes, nervura e ponta larga de sucata.
    contorno = [(-.08,.12,0),(-.1,.55,0),(-.06,.72,0),(.035,.91,0),(.12,.66,0),
                (.08,.6,0),(.11,.56,0),(.065,.37,0),(.09,.32,0),(.075,.12,0)]
    centro = (0, .46, 0)
    vertices = contorno + [(centro[0], centro[1], -.028), (centro[0], centro[1], .028)]
    n = len(contorno)
    faces = [(i, (i+1)%n, n+j) for j in range(2) for i in range(n)]
    m.juntar(vertices, faces, ["costas"]*n + ["metal"]*n)
    for y in (.18, .27): ovo(m, (0,y,.03), (.018,.018,.009), "madeira_escura", 8, 4)
    return m


def arco(nome="Arco", horizontal=False):
    m = Malha(nome)
    pontos = [(0,-.62,.14),(0,-.46,.06),(0,-.23,-.08),(0,0,-.1),
              (0,.23,-.08),(0,.46,.06),(0,.62,.14)]
    if horizontal: pontos = [(y*.85, .05, z+.32) for _,y,z in pontos]
    aneis(m, pontos, [.016,.025,.035,.04,.035,.025,.016], "madeira", 8)
    haste(m, pontos[0], pontos[-1], .006, "corda", 5)
    if horizontal:
        aneis(m, [(0,0,-.3),(0,.04,0),(0,.04,.65)], [(.07,.055),(.05,.05),(.025,.025)], "madeira_escura")
        haste(m, (0,-.02,-.08),(0,-.19,-.18), .04, "madeira")
        haste(m, (-.035,.085,-.05),(-.035,.085,.58), .012, "metal")
        haste(m, (.035,.085,-.05),(.035,.085,.58), .012, "metal")
    else:
        base.espiral(m,(0,-.1,-.1),.043,.2,6,.007,passos=36)
    return m


def flecha(nome="Flecha", comprimento=.8):
    m = Malha(nome)
    haste(m, (0,0,-comprimento*.5), (0,0,comprimento*.42), .009, "madeira", 6)
    aneis(m, [(0,0,comprimento*.39),(0,0,comprimento*.45),(0,0,comprimento*.57)],
          [.014,.036,.001], "metal", 4)
    for a in (0, 2*math.pi/3, 4*math.pi/3):
        u = Vector((math.cos(a),math.sin(a),0))
        p = [tuple(u*r + Vector((0,0,z))) for r,z in [(0,-comprimento*.48),(.05,-comprimento*.45),(.025,-comprimento*.25),(0,-comprimento*.24)]]
        # Pena fechada, com espessura em vez de plano invisível pelo avesso.
        normal = Vector((-math.sin(a),math.cos(a),0))*.003
        meio = sum((Vector(v) for v in p), Vector())/4
        m.juntar(p+[tuple(meio+normal),tuple(meio-normal)],
                 [(i,(i+1)%4,4+j) for j in range(2) for i in range(4)], "vermelho")
    return m


def bala():
    m=Malha("BalaCanhao")
    ovo(m,(0,0,0),(.12,.12,.12),"costas",12,8)
    return m


def canhao_base():
    m=Malha("CanhaoBase")
    for x in (-.27,.27):
        aneis(m,[(x,.12,-.35),(x,.23,-.15),(x,.28,.28)],[.12,.14,.1],"madeira_escura",4)
        for z in (-.25,.23):
            haste(m,(x-.055,.15,z),(x+.055,.15,z),.15,"madeira",12)
            haste(m,(x-.06,.15,z),(x+.06,.15,z),.055,"metal",8)
    haste(m,(-.35,.43,0),(.35,.43,0),.08,"metal")
    return m


def canhao_tubo():
    m=Malha("CanhaoTubo")
    aneis(m,[(0,0,-.4),(0,0,-.25),(0,0,.45),(0,0,.68)], [.17,.2,.14,.17],"costas",12)
    for z,r in ((-.24,.213),(.4,.158),(.65,.182)):
        haste(m,(0,0,z-.025),(0,0,z+.025),r,"metal",12)
    # Boca escura rebaixada e aro, orientada para +Z no Unity.
    haste(m,(0,0,.681),(0,0,.683),.126,"noite",12)
    ovo(m,(0,0,-.43),(.09,.09,.09),"metal",8,4)
    return m


def alvo():
    m=Malha("AlvoTreino")
    for x in (-.55,.55): haste(m,(x,-1.3,0),(x,-.25,0),.07,"madeira_escura")
    # Disco de palha em camadas, centro local exatamente na mira.
    haste(m,(0,0,-.08),(0,0,.08),.85,"corda",16)
    for raio,z,cor in ((.64,.083,"vermelho"),(.43,.086,"corda"),(.2,.089,"vermelho")):
        haste(m,(0,0,z),(0,0,z+.003),raio,cor,16)
    return m


def icone(obj, identificador):
    cena=bpy.context.scene
    for outro in bpy.data.objects: outro.hide_render = outro.type == "MESH" and outro != obj
    limites=[obj.matrix_world @ Vector(p) for p in obj.bound_box]
    centro=sum(limites,Vector())/8
    tamanho=max(obj.dimensions)
    dados=bpy.data.cameras.new("CameraIcone")
    camera=bpy.data.objects.new("CameraIcone",dados); cena.collection.objects.link(camera)
    camera.location=centro+Vector((1.6, -3.5, 1.5))*max(1,tamanho)
    camera.rotation_euler=(centro-camera.location).to_track_quat('-Z','Y').to_euler()
    dados.type='ORTHO'; dados.ortho_scale=tamanho*1.25; cena.camera=camera
    cena.render.engine='BLENDER_WORKBENCH'
    cena.display.shading.light='STUDIO'; cena.display.shading.color_type='VERTEX'
    cena.display.shading.show_shadows=True; cena.display.shading.show_cavity=True
    cena.render.film_transparent=True
    cena.render.resolution_x=cena.render.resolution_y=256; cena.render.resolution_percentage=100
    cena.render.image_settings.file_format='PNG'; cena.render.image_settings.color_mode='RGBA'
    cena.render.filepath=str(ICONES/('ic_'+identificador+'.png'))
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(camera,do_unlink=True)


def executar():
    DESTINO.mkdir(parents=True,exist_ok=True); ICONES.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    material=bpy.data.materials.new('Combate_CorVertices'); material.diffuse_color=(1,1,1,1)
    base.MODELOS=DESTINO
    modelos=[(espada(),'espada_sucata'),(arco(),'arco'),(arco('Besta',True),'besta'),
             (flecha(),'flecha'),(flecha('Virote',.48),'virote'),(bala(),'bala_canhao'),
             (canhao_base(),None),(canhao_tubo(),'canhao'),(alvo(),None)]
    for malha,identificador in modelos:
        obj=malha.objeto(material); bpy.context.view_layer.update()
        assert len(obj.data.polygons)<5000, obj.name
        base.exportar_conferir(obj)
        if identificador: icone(obj,identificador)
        obj.hide_render=True
    print('E6: nove FBX conferidos e sete ícones exportados.',flush=True)


if __name__=='__main__': executar()
