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

## Personagens, ferramentas e itens — P4-02 a P4-05

```powershell
& '.\ferramentas\externas\blender-4.5.16-windows-x64\blender.exe' --background --factory-startup --python-exit-code 1 --python ferramentas/blender/modelar_personagens.py
```

Fonte autoral e determinística, sem pacotes externos ou texturas. Usa seções desenhadas, curvas e superfícies fechadas; não instancia primitivas no jogo. A execução só grava sete FBX em `Jogo/Assets/_Projeto/Modelos/Personagens/` e quatro PNG em `Arte/Fontes/Previas/`. Não abre o Unity nem grava `.blend`.

As prévias **são renders do Blender, não capturas do jogo**: Workbench, cor de vértice, iluminação de estúdio e fundo azul claro. `personagens.png` mostra todos os modelos; os itens pequenos estão ampliados só nessa montagem (mão 1,7×, gancho/corda 1,8×, batata 3,5×). `tubarao_detalhe.png` e `mao_detalhe.png` permitem avaliar o acabamento. `mao_gancho.png` mostra o encaixe real: mão e gancho na origem, rotação zero e escala 1.

Verificado no Blender 4.5.16 LTS em 22/11/2026:

| Arquivo | Triângulos | Dimensões X × Y × Z no Unity, em metros | Origem e orientação |
|---|---:|---|---|
| Mao.fbx | 1.100 | 0,204 × 0,341 × 0,824 | Encaixe na palma/punho; braço direito recua em −Z e desce em Y; três dedos e polegar oposto, sem ossos. |
| Gancho.fbx | 594 | 0,276 × 0,529 × 0,311 | Ponto da pega no cabo; haste e garras seguem +Y. |
| Vara.fbx | 522 | 0,148 × 1,791 × 0,165 | Ponto da pega no cabo; ponta segue +Y, com pequena curvatura em +Z. |
| Lanca.fbx | 276 | 0,147 × 2,031 × 0,082 | Meio da haste na pega; ponta em +Y. |
| Tubarao.fbx | 1.580 | 1,820 × 1,380 × 2,795 | Centro do corpo, nível das peitorais; focinho em +Z (1,195 m), cauda em −Z (−1,600 m). |
| Batata.fbx | 224 | 0,095 × 0,082 × 0,121 | Centro do volume; comprimento em Z; olhinhos botânicos. |
| RoloCorda.fbx | 296 | 0,314 × 0,098 × 0,283 | Centro do rolo; voltas no plano XZ, empilhadas em Y. |

Total: **4.592 triângulos**. Cada FBX contém uma malha, um material branco `Personagens_CorVertices`, atributo `Cor` e nenhuma câmera, luz ou animação. Partes sobrepostas pertencem à mesma malha; cada superfície é fechada. Modificadores aplicados, normais suavizadas com limite de 40°. Exportação `axis_forward=-Z`, `axis_up=Y`, geometria convertida, escala 1, **1 unidade = 1 metro**. A construção usa `(x, y, z)` do Unity e converte para `(x, -z, y)` do Blender antes de exportar.

As cores hexadecimais da paleta são convertidas para espaço linear e exportadas com `colors_type=LINEAR`. Costas do tubarão `#5B7A99`, barriga `#E8EEF2`, dentes `#F4FFFF`; sombras e detalhes usam azul, marrom e tons quentes, sem textura. Remapear o único slot para `Jogo/Toon`, `_BaseColor` branco, `_BaseMap` branco, normal map desligado. Não multiplicar novamente as cores por um material colorido.

### Ondulação do tubarão

O acréscimo em `Toon.shader` é opcional e usa a mesma função nos passes `UniversalForward`, `ShadowCaster`, `DepthOnly` e `DepthNormals`. Também corrige normais pela derivada da deformação e tangentes para a iluminação acompanhar o corpo. Sem `_ONDULAR`, a função não altera posição, normal ou tangente.

| Propriedade | Valor inicial | Uso |
|---|---:|---|
| `_UsarOndulacao` | 0 | Toggle **Ondular tubarão**, ativa a keyword local `_ONDULAR`. |
| `_OndulacaoForca` | 0,12 | Deslocamento máximo em metros locais; faixa do Inspector: 0 a 0,4. |
| `_OndulacaoFrequencia` | 3 | Frequência espacial em radianos por metro. |
| `_OndulacaoVelocidade` | 4 | Velocidade da fase em radianos por segundo. |

Fórmula: `x += sin(z * frequencia - _Time.y * velocidade) * forca * peso`, com `peso = saturate((1.2 - z) / 2.8)²`. Focinho praticamente parado e influência crescente até a cauda. O corpo tem 21 anéis longitudinais com 20 vértices cada. Os limites em Z correspondem a este modelo; não recentralizar os vértices da malha durante a integração.

### Validação e integração pendente

O script verifica os limites de triângulos, faces fechadas antes da triangulação, ausência de faces degeneradas, coordenadas finitas, modificadores aplicados, origem e escala. Reimporta cada FBX e compara posição dos vértices, escala, eixos, origem, número de faces, único slot e todas as cores com suas frequências. As quatro prévias foram abertas e avaliadas; dedos, união punho/palma, curvatura das garras e leitura dos dentes foram refinados após a primeira versão.

Para testar na integração:

1. No importador dos FBX, usar escala 1, conversão de unidades habilitada e **Normals > Import**. Conferir as medidas da tabela. Para estes modelos sem normal map, tangentes são dispensáveis.
2. Colocar mão e ferramenta sob o mesmo encaixe, posição/rotação locais zero, escala 1. A orientação de repouso das ferramentas é +Y; inclinar o conjunto conforme a animação em primeira pessoa.
3. No material exclusivo do tubarão, ativar **Ondular tubarão** e conferir corpo, sombra, profundidade e normais durante o nado. Se a ativação for por código, habilitar também `_ONDULAR`; preservar a variante no build com um material que a use.
4. Manter o tubarão fora do batching estático, pois a ondulação depende das coordenadas locais. Na integração, ampliar os limites visuais (`Mesh.bounds` ou `Renderer.localBounds`) em X pela força usada, para a animação continuar visível perto das bordas da câmera.
5. Compilar e conferir no Unity 6.3; capturar o jogo e medir no S24 FE. Nada disso foi executado nesta entrega, conforme a restrição de não abrir o Unity.

A entrega cobre os modelos solicitados e a ondulação. Linha/boia da vara, corda dinâmica do gancho, animação da mão, espuma, mordida e reações permanecem na integração. Os planos e `NOTAS.md` não foram alterados porque estão fora da lista de arquivos autorizados; não marcar as tarefas P4 inteiras apenas por estes modelos.

**Revisão independente pendente:** a chamada ao Antigravity em 22/11/2026 não conseguiu revisar: informou falta de autenticação e acesso negado ao armazenamento do CLI neste ambiente. A compilação do shader e a revisão por Claude/Antigravity continuam pendentes. O commit fica com a integração pelo Claude; `.git` é somente leitura nesta sessão.
