# Pedido: ajustes do Bloco A + ajustes do Plano de evolução

**29/11/2026 · Claude do PC, a partir das capturas de `Capturas/para-analise` (antes × depois), do catálogo `USO-DOS-MODELOS.md` e do `Plano-evolucao.md`.**

## Decisões do Arthur

- **Bloco A:** aprovado **com os ajustes da parte 1**. O ganho foi grande:
  - 60 fps em todas as cenas;
  - Vulcão por dentro transformado;
  - entrada de mina e tochas na Caverna;
  - convés do T2 com tochas acesas;
  - bug da chegada do T1 resolvido;
  - braços finalmente aparecendo;
  - vista de baixo da jangada corrigida;
  - paletas preservadas.
- **Plano-evolucao.md:** aprovado **com os ajustes da parte 2**.
- **Configurações da B11:** adiantar para o fim da fase 1 (ver P5). A dificuldade continua na fase 3.
- **Ordem:** parte 1 → portão com prints → a fase 1 começa quando o Arthur liberar o portão.

---

## PARTE 1 — Ajustes visuais (A8)

**Como trabalhar:**
- Dividir pelos territórios de sempre.
- **Prova:** prints antes e depois das vistas citadas em cada item + checagem rápida de 60 fps no S24 FE no fim.

### A8-01 — Tocha flutuando fora da mão (`ilha-caverna-21`)
- **Hoje:**
  - a tocha da mão aparece **solta no meio da tela**, sem mão segurando, grande demais e tampando a entrada da mina;
  - a mão aparece separada no canto, branca.
- **Correção:**
  - prender a tocha no mesmo ponto da mão usado pelo gancho, com a mão visível segurando o cabo;
  - escala ~60–70% da atual;
  - posição embaixo à direita, fora dos botões (ver A8-02);
  - chama e luz única presas na ponta;
  - a mão com o mesmo tom de pele dos braços das outras vistas.
- **Vistas:** `ilha-caverna-21` + uma vista nova "tocha na mão no convés à noite".

### A8-02 — Item na mão atrás dos botões (`jogo-07`, `09`, `12`, `13`, `14`, `navio-T1-5`)
- **Hoje:** o braço novo levou o gancho para o canto de baixo à direita, **embaixo dos botões** Construir, Interagir e GANCHO. A tela fica amontoada e os botões perdem leitura.
- **Correção:** deslocar o modelo da mão (posição e campo de visão próprios) para a faixa centro-direita do terço de baixo (~55–70% da largura), longe dos botões e do joystick. Vale para todo item na mão: gancho, lança, espada, martelo, tocha, pá.
- **Prova automática:** estender o `HudLayoutTestes`. Projetar na tela os limites do item na mão e exigir 0 sobreposição com os retângulos dos botões em 3 proporções (19,5:9, 20:9, 16:9).

### A8-03 — Savana "de dentro" piorou (`ilha-savana-20`)
- **Hoje:** a câmera fica colada num monte de terra, com uma moita verde enorme no meio, uma árvore seca vermelha que parece uma espada fincada e um pedaço de muralha cinza escura tampando a direita. Antes dava para ver a trilha, as acácias e os totens.
- **Correção:**
  - reenquadrar a vista para a trilha, as acácias e os totens;
  - tirar o que estiver na frente da câmera;
  - muralha de pedra cinza **não** combina com a Savana: usar só onde um puzzle precisar, com a cor do bioma;
  - árvores secas da Savana com tom de madeira desbotada (cinza-bege), não vermelho.

### A8-04 — Arbustos verde-neon (Pirata, Savana, Caverna)
- **Hoje:** os arbustos do Forest Nature ficaram com o verde-limão original. De perto parecem bolhas de plástico (`ilha-pirata-20`); de longe viram pontos neon nas pranchas das ilhas.
- **Correção:**
  - **1 material por bioma** (sem MaterialPropertyBlock, para não quebrar o SRP Batcher):
    - Savana: verde-oliva seco;
    - Pirata: verde tropical mais fundo;
    - Caverna: verde-musgo escuro;
  - escurecer a base (cor de vértice ou gradiente por altura no `Jogo/Toon`);
  - enterrar 20–30%;
  - variar o tamanho;
  - não amontoar na frente das câmeras das vistas.
- **Vistas:** as 4 pranchas das ilhas + `ilha-pirata-20`.

### A8-05 — Pedras pretas na Caverna (`ilha-caverna-20`, prancha da Caverna)
- **Hoje:** saíram do azul para quase preto. Parecem buracos, e de longe a ilha vira uma mancha escura.
- **Correção:** cinza-ardósia médio (um pouco azul-esverdeado), com lado claro e lado escuro visíveis na rampa do toon; musgo opcional no topo. A ilha tem que ser lida a 150 m.

### A8-06 — Casco liso dos navios (`navio-T1-1`, `T2-3`, `T2-4`)
- **Hoje:** a forma melhorou (proa curva, castelo de popa), mas o casco é um marrom liso e uniforme, com cara de brinquedo de plástico. O A4 pedia amurada com detalhes e canhões nas portinholas.
- **Correção:**
  - madeira pintada em tábuas, a mesma da jangada;
  - faixa escura na linha d'água;
  - friso vermelho ou dourado;
  - portinholas com canhões (Kenney Pirate Kit);
  - T1 e T2 com cores um pouco diferentes;
  - manter as caixas da `PlataformaNavio` e os `PontoDeSubida`.

### A8-07 — Água: braço embaixo d'água e o fundo (`jogo-10`, `jogo-11`, `jogo-04`)
- **Braço:** a parte do braço que está embaixo d'água não fica azulada e parece estar fora da água. Aplicar o mesmo tom submerso no braço abaixo da linha d'água, seja desenhando o braço antes do passe da linha d'água, seja calculando no shader do braço com a fórmula das ondas.
- **Fundo:** a metade de baixo continua um azul chapado. Adicionar:
  - gradiente de profundidade;
  - 2–3 feixes de luz aditivos;
  - partículas de "poeira" e bolhas perto da câmera (pool).

  Só nos perfis Médio e Alto.
- **`jogo-11`:** está certa agora, mas o quadro é só uma parede de tábuas.
  - Câmera 1,5–2 m abaixo, inclinada ~30–40°, mostrando os flutuadores e a borda clara da jangada contra a superfície.
  - Corrigir a emenda vertical no meio (as cáusticas e as tábuas mudam de repente).

### A8-08 — Vitrine dos pacotes embaixo d'água (`pranchas/`)
- **Hoje:** em todas as pranchas, as linhas de baixo ficam abaixo do nível do mar e aparecem como silhuetas azuis. Metade dos modelos não dá para conferir. Nas linhas visíveis, as paletas estão certas.
- **Correção:** montar a vitrine acima da água (ou sem o tom submerso) e gerar as pranchas de novo.

### A8-09 — Pequenos
- **A7d pela metade:** no catálogo, `axe`, `hammer`, `pickaxe` e `saw` (RPG Tools) e espadas, machados, martelos e arcos (Fantasy Weapons) estão "reservado A7d".
  - Item que **já existe no jogo** troca agora pelo modelo do pacote.
  - Item que ainda não existe vai para a fase em que for criado, e o catálogo é atualizado.
- **`navio-T2-2-aviso-canhao`:** a captura não mostra mais o navio. Enquadrar navio + círculo de aviso.
- **Gotas na lente:** aparecem na `jogo-07`, no convés. Conferir se somem 2–3 s depois de sair da água. Se for só a ordem das capturas, esperar antes de fotografar.
- **Travada de 108 ms na Savana** (1ª medição): aquecer os shaders no carregamento (ShaderVariantCollection).

**Portão dos ajustes:**
- prints antes e depois de:
  - `ilha-caverna-21` e da vista nova da tocha;
  - `jogo-04`, `07`, `09`, `10`, `11`, `12`, `13` e `14`;
  - `ilha-savana-20`, `ilha-pirata-20`, `ilha-caverna-20`;
  - das 4 pranchas das ilhas;
  - de `navio-T1-1`, `T2-2`, `T2-3` e `T2-4`;
- as pranchas dos pacotes refeitas;
- `HudLayoutTestes` verde;
- 60 fps e GPU ≤ 11,5 ms no S24 FE.

---

## PARTE 2 — Ajustes no `Plano-evolucao.md`

- **P1 — Orçamento de GPU:**
  - atualizar a base nas seções 1 e 6 com as medições de hoje: GPU até 10,3 ms, memória até 101 MB, Navio T2 com pico de 470 chamadas;
  - somadas, as estimativas da seção 6 dão +2,4 a +3,5 ms; sobre os 10,3 ms de hoje, isso passa dos 11,5 ms. Criar a regra **"portão de desempenho no fim de cada fase: pior caso ≤ 11,0 ms no S24 FE; se passar, a fase só fecha depois de recuperar a folga"**, com as alavancas em ordem:
    - combinar os enfeites estáticos das ilhas por material;
    - LOD e distância de corte nos modelos do A7 (camada 8);
    - menos sobreposição de partículas e transparências;
    - depois, as alavancas da V2-04.
- **P2 — Água e nado, parte 2 (pedido antigo do Arthur):** nova tarefa **V3-05** na fase 3, com a referência `Arte/Referencias/delta-force-agua`:
  - transparência com profundidade (textura opaca da câmera em meia resolução, só no Alto);
  - reflexo do céu + sonda de reflexo da jangada e da ilha;
  - respingos e espuma nas bordas;
  - braçadas melhores;
  - tabela por perfil de qualidade e prints lado a lado com a referência.
- **P3 — Tabela dos atos:** o ato 4 diz "navio T2 com chefe", mas a V2-04 é o tier 3 (esqueletos). Corrigir para "navio T3 (esqueletos) com chefe".
- **P4 — Prints nas provas:** toda fase com arte nova termina com prints antes e depois para a revisão visual: V1-02 (casa), V2-02 (pilotagem), V2-04 (invasão e chefe), V3-03 (mar vivo), V3-05 (água) e fase 4 (tela inicial). Hoje a V2-04 e a V3-03 não pedem prints.
- **P5 — Configurações adiantadas:** nova **V1-05** no fim da fase 1, com:
  - sensibilidade de olhar e de mirar;
  - inverter Y e campo de visão;
  - desligar balanço e tremida da câmera;
  - tamanho e opacidade dos botões e modo canhoto;
  - volumes.

  Dificuldade e controle Bluetooth continuam na V3-04.
