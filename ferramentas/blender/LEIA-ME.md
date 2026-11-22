# Madeira da jangada — P3-03 e P3-04

Na raiz `C:\RAFT-MOBILE`, execute no PowerShell:

```powershell
& '.\ferramentas\externas\blender-4.5.16-windows-x64\blender.exe' --background --factory-startup --python-exit-code 1 --python ferramentas/blender/modelar_jangada.py
```

Requer Blender 4.5 LTS e as texturas existentes `MadeiraCor.png`, `MadeiraNormal.png` e `Corda.png`. A semente fixa reproduz a geometria e as UVs. O script só grava:

- `Jogo/Assets/_Projeto/Modelos/Jangada/Fundacao_A.fbx` até `Fundacao_D.fbx`, `Parede.fbx` e `Pilar.fbx`;
- `Arte/Fontes/Previas/jangada_cima.png` e `jangada_baixo.png`: montagem 2×2 com parede e pilar, texturas existentes, fundo azul e luz lateral.

As prévias são renders Eevee do Blender, não capturas do jogo. A geração verifica faces fechadas, materiais, escala e passagem vertical pelas fundações em 22.801 pontos por peça. Depois reimporta cada FBX para conferir vértices, unidade, origem, eixos, UVs e slots. Não grava `.blend`, não copia texturas, não abre Unity e não executa outros scripts do projeto.

Contagens verificadas no Blender 4.5.16 LTS:

| FBX | Triângulos |
|---|---:|
| Fundacao_A.fbx | 1.356 |
| Fundacao_B.fbx | 1.376 |
| Fundacao_C.fbx | 1.356 |
| Fundacao_D.fbx | 1.376 |
| Parede.fbx | 2.068 |
| Pilar.fbx | 604 |

## Integração pelo Claude

Cada FBX contém uma malha, sem câmera/luz, com transformações aplicadas, UVMap, cor de vértice branca e normais suavizadas a 40°. Exportação `forward -Z`, `up Y`, **1 unidade = 1 metro**. No importador Unity: escala 1, conversão de unidades do arquivo habilitada, importar normais e calcular tangentes. Confirmar as dimensões antes de integrar à fábrica visual.

- Slots nesta ordem: **0 = Madeira**, **1 = Corda**. Remapear para os materiais do jogo; a corda só aparece nas amarrações. Pregos usam a faixa escura de Madeira.
- Fundações: origem no centro do piso nominal, `y=0`; célula de **1,5 × 1,5 m**, tábuas longitudinais em Z. Pequenas irregularidades em torno do piso; estrutura toda por baixo. Posicionar origens a cada 1,5 m. Tábuas inferiores cruzadas fecham a vista através das frestas.
- Parede: origem na base, `y=0`, centro da largura em `x=0`; largura ao longo de X, espessura em Z. Posicionar na borda da célula. Tábuas com aproximadamente 1,3 m; postes um pouco mais altos.
- Pilar: origem na base, `y=0`, altura **2,4 m**.

No Unity, testar primeiro quatro fundações espaçadas 1,5 m, olhando de cima e de baixo; depois colocar parede e pilar sobre o piso. Importar as normais e calcular as tangentes preserva o acabamento com o normal map. As cordas salientes entram na caixa visual: a fundação mede aproximadamente 1,535 × 0,256 × 1,518 m em XYZ do Unity; a grade e o piso nominal continuam em 1,5 m. A parede mede aproximadamente 1,51 × 1,42 × 0,17 m contando postes e cordas.

A integração, revisão independente, capturas no jogo, medição no celular e marcação das tarefas ficam com o Claude. Os flutuadores citados no plano são uma parte separada da integração; estes arquivos cobrem as peças de madeira solicitadas.

Referência da exportação: [API oficial do Blender 4.5](https://docs.blender.org/api/4.5/bpy.ops.export_scene.html).
