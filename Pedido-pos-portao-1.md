# Pedido pós-Portão 1

**29/11/2026 · decisões do Arthur + análises do Claude do PC e do Gemini, já juntas**

## Respostas e decisões

- **Portão 1:** aprovado com ajustes (Bloco A). As capturas atuais viram a nova base.
- **LOD:** sim, ligue o LOD de detalhes na Savana, Caverna e Vulcão (pior ângulo abaixo de 220 chamadas).
- **M5-02:** o APK travado no Baixo fica para o passe final de otimização.
- **M2-03, M3-03, M6-02:** dependem do Arthur no celular. Ele avisa quando fizer.
- **Duração da campanha:** **12 a 18 horas**, como está no GDD. Não encurtar. A duração vem de **conteúdo**, não de espera ou grind.
- **Pacote KayKit Skeletons:** o Arthur coloca em `Arte/Fontes/Pacotes/kaykit_skeletons`.

---

## BLOCO A — Correções visuais (executar agora)

**Como trabalhar:**
- Dividir entre Claude Code e Antigravity pelos territórios da seção 2 do Plano-melhorias.md, registrando as tarefas no plano.
- **Prova:** prints antes e depois das vistas citadas + checagem de 60 fps no S24 FE no fim.
- **Ordem:** começar pela A1, que explica boa parte do resto.

### A1 — Texturas de paleta e rochas
- **Causa provável do "tudo azul-acinzentado chapado".** Arcos, barris, caixotes, tochas e as mesmas pedras azuis aparecem na Caverna, no Vulcão e na Pirata. Ao converter os modelos dos pacotes (kaykit_dungeon-pack, kaykit_resource-bits, quaternius_ultimate-stylized-nature) para `Jogo/Toon`, o importador descartou a textura de paleta original (`_BaseMap`).
  - **Correção:** preservar a paleta de cada pacote no `Jogo/Toon`, com 1 textura compartilhada por pacote.
  - **GPU Instancing:** vale a seção 0 do Plano-melhorias.md.
- **Pedras por bioma:**
  - Savana: avermelhada (já está boa).
  - Pirata: clara e calcária.
  - Caverna: cinza-ardósia, combinando com o morro, e não azul-claro.
  - Vulcão: basalto escuro com brilho quente.
- **Rochas grandes e tudo que estiver facetado** (morros e terreno das ilhas, rochas, qualquer forma orgânica com cara de papel amassado):
  - testar a suavização das normais na importação (ângulo de 45–60°) para tirar o aspecto de papel amassado; cantos duros só em objetos feitos à mão (caixotes, tábuas, barris);
  - onde a silhueta continuar serrilhada contra o céu ou o mar, um pouco mais de polígonos só na borda (com LOD), em vez de subdividir o modelo inteiro;
  - enterrar as bases 35–45% no terreno (nada de pedra equilibrada na ponta sobre a areia).
- **Caverna:**
  - quebrar o anel simétrico de pedregulhos em volta do morro: paredões atrás e dos lados, frente aberta, algumas pedras para dentro da ilha;
  - por fora, vegetação do Quaternius (camada 8, com LOD) para dar escala;
  - por dentro, quebrar o azul com cores quentes (madeira da mina, musgo, terra).
- **Pirata:** trocar os tufos de mato em triângulos pontudos por folhagem do Quaternius.

### A2 — Tochas
- Remover a chama de malha em losango.
- Suporte de tocha do KayKit Dungeon, com a textura original.
- **Chama de partículas leve:** 8–10 partículas por tocha (núcleo amarelo-branco → laranja → vermelho sumindo) + 2–3 faíscas.
- **Luz falsa:** halo aditivo âmbar discreto e vertex color quente nas pedras vizinhas, legível no perfil Baixo, sem Point Light.

### A3 — Linha d'água ao nadar (jogo-10)
- **Hoje:** uma faixa reta e grossa, com a metade de baixo azul e vazia.
- **Objetivo, como na referência (`Arte/Referencias/delta-force-agua`):**
  - linha fina ondulando com as ondas (mesma fórmula);
  - leve distorção e gotas na lente ao cruzar a superfície;
  - embaixo, o mundo submerso visível (fundo da jangada, flutuadores, peixes, tubarão), com absorção pela profundidade.
- **Vista jogo-11:** a câmera tem que ficar **embaixo** da jangada olhando os flutuadores (hoje mostra o chão de cima).

### A4 — Navios T1 e T2
Referência: `Capturas/portao-1/navio-T1.jpg` e `navio-T2.jpg`.
- **Casco:** hoje é uma caixa reta, parece barcaça. Usar as formas do Kenney Pirate Kit (casco curvo, proa e popa, amurada com detalhes, canhões nas portinholas), mantendo as caixas de piso da `PlataformaNavio` e os `PontoDeSubida`.
- **Convés:** hoje é cor lisa. Usar a madeira pintada da jangada.
- **Bug na foto da chegada do T1:** quadrados pretos boiando, ilha ao fundo verde-neon chapada e faixa preta embaixo da imagem. Descobrir a causa e corrigir.

### A5 — Vulcão
- **Base:** hoje é uma "panqueca" cinza lisa. Dar relevo (campos de lava solidificada, areia preta na praia, desníveis), variação de cor no chão e lava mais visível.
- **Vista ilha-vulcao-20:** hoje mostra uma parede marrom colada na câmera. Reenquadrar para mostrar a subida e a cratera.

### A6 — Braços
Reabrir a M2-05, se foi fechada.
- **Hoje:** a mão continua a mesma de brinquedo (jogo-07, 12 e 13), e os braços nadando não aparecem na jogo-10.
- **Objetivo:**
  - braços com modelo e animação de verdade;
  - braçadas (estica e puxa) com a câmera no ritmo, visíveis na vista da linha d'água.

### A7 — Aproveitar os pacotes inteiros (o grande salto)
Pedido do Arthur: **todo modelo útil dos pacotes tem que ganhar lugar no jogo.** Onde usar cada um: `Arte/Fontes/Pacotes/GUIA-PACOTES.md`.
- **Importar** os 8 pacotes KayKit novos (Skeletons, Fantasy Weapons, RPG Tools, Forest Nature, Medieval Hexagon, Character Animations, Adventurers, Halloween Bits), cada um em pasta própria, pela pasta `fbx(unity)`:
  - 1 material `Jogo/Toon` por pacote, com a textura de paleta original (mesma regra do A1); no Adventurers, 1 por personagem;
  - as animações `Rig_Medium` só uma vez (as dos pacotes Skeletons e Adventurers repetem as do Character Animations);
  - crédito no `CREDITOS.md`.
- **Catálogo de uso** em `Arte/Fontes/Pacotes/USO-DOS-MODELOS.md`: todos os modelos de todos os pacotes da pasta, inclusive os já importados (Kenney, Quaternius, Dungeon, ResourceBits), cada um com um destino:
  1. **usado agora:** onde (ilha, navio, estação, item, prefab);
  2. **reservado:** para qual parte do Bloco B (amigos do co-op, invasão dos esqueletos, história, construção...), entrando no `Plano-evolucao.md` com o nome do modelo;
  3. **fora:** só o que o guia marca como "não usar" (abóboras, livros de magia, ladrilhos hexagonais...), com o motivo.

  **Critério:** nenhum modelo sem destino. Uma ferramenta de editor (ou teste em `Jogo.Testes`) lista os modelos importados que nenhum prefab ou cena usa, e cada um deles tem que estar no catálogo como reservado ou fora.
- **Usar já neste bloco** (o catálogo completa a lista):
  - **todas as ilhas:** pedras, arbustos, grama e árvores do Forest Nature, tingidos por bioma (A1); árvores secas (Forest + Halloween) no Vulcão e na Savana;
  - **Savana:** no puzzle "Baú enterrado", a cova aberta depois de cavar (`floor_dirt_grave`) e a pá do RPG Tools;
  - **Ilha Pirata:** ruínas do forte (muralhas e torres do Medieval Hexagon + grades e arcos do Halloween), árvore seca com lanterna e caveira, túmulos de náufragos, os pedaços do "Mapa rasgado" (`map`, `map_rolled`), barris, caixotes e sacos;
  - **Caverna:** entrada de mina (`building_mine`), velas, lanternas, ossos, caveiras, carrinho de mão e caixotes;
  - **navios piratas:** caveiras, ossos, lanternas, barris e caixotes no convés (junto com o casco do A4);
  - **itens na mão e no chão:** trocar pelos modelos do RPG Tools e do Fantasy Weapons toda ferramenta ou arma ainda feita à mão que estiver feia (machado, martelo, pá, picareta, serrote, lança, espada, arco); a caneca do Adventurers como copo; bússola, mapa, diário e bilhetes do RPG Tools;
  - **ícones da mochila:** onde o ícone atual for pior que o modelo, renderizar o modelo como ícone, no estilo dos ícones aprovados.
- **Tocha (pedido do Arthur):**
  - **tocha da mão** (o item do GDD que abre a Caverna): modelo `torch` do RPG Tools em 1ª pessoa, com a chama de partículas do A2. Continua sendo a única luz de verdade da Caverna, sem sombra, como no GDD;
  - **tochas de parede** na Caverna, nas ruínas e nos navios: suporte do Dungeon ou `torch` do RPG Tools, com a chama e a luz falsa do A2;
  - **`torch_burnt`:** tochas apagadas espalhadas pela Caverna (alguém passou antes) e o estado apagado das tochas de parede, que o jogador acende com a tocha da mão (reaproveitar o `GatilhoBraseiro`).
- **Desempenho:** detalhes pequenos (velas, ossos, pedrinhas, grama) na camada 8, com distância de corte e LOD; pior ângulo abaixo de 220 chamadas; 60 fps no S24 FE no fim do bloco.

**Portão do Bloco A:**
- prints antes e depois de jogo-10, jogo-11, das 4 ilhas (de fora e de dentro), dos navios e da Caverna com a tocha na mão;
- o catálogo `USO-DOS-MODELOS.md`;
- uma prancha por pacote com os modelos importados já no `Jogo/Toon` (para conferir a paleta).

---

## BLOCO B — Plano de evolução (NÃO escrever código; só o plano)

**Entrega:** o `Plano-evolucao.md`, para o Arthur aprovar, com:
- auditoria do que já existe;
- arquitetura modular;
- fases com critério de pronto medível e os arquivos de cada fase;
- divisão Claude Code × Antigravity sem conflito;
- impacto estimado de GPU e memória no S24 FE;
- quais provas automáticas validam cada fase;
- os modelos marcados como **reservados** no catálogo do A7, cada um na fase em que entra;
- **ordem de prioridade**.

**Regras de sempre:** 60 fps / GPU ≤ 11,5 ms no S24 FE, `Ondas.AlturaEm` intocável, 0 alocação no `Update`, `OrigemFlutuante`, `PoolObjetos` e Save v3.

**Importante:**
- O `GDD.md` já tem diretor de encontros, progressão por níveis, tiers de piratas (o tier 3 já previa abordagem), kit de reviver com `IAlvoRevivivel` e o cooperativo como fase futura.
- O `Plano-do-jogo.md` (camadas C4, C6, C7, C9, C11 e C12) já descreve parte do B5 ao B12.
- **Estender o que existe, não criar sistemas paralelos.**
- As respostas do Gemini sobre estes mesmos pontos já estão no fim deste pedido.

### B1 — Preparação para cooperativo de até 4 amigos
Sem rede agora. No futuro: Netcode for GameObjects + Transport + Relay/Lobby.
- **`RegistroJogadores`** com `IJogadorAlvo` (IdJogador, posição, vida, plataforma atual, Vivo/Caído), no lugar das referências diretas a um único `JogadorControle` (tubarões, esqueletos, canhões, `DiretorEncontros`, `SistemaCalor`, `IPlataforma`).
- **Estado Caído na `Vida`:** no singleplayer continua a segunda chance do kit; no co-op, reviver um amigo pelo Usar.
- **`EscalaCoop`** (ScriptableObject com multiplicadores para 1–4 jogadores): vida dos tubarões, número de esqueletos, vida do chefe, saque.
- **Regras puras** em `Jogo.Core`, pensando no host autoritativo do futuro.

### B2 — Campanha com direção e ritmo (12 a 18 h)
- **`CronogramaCampanha` em 5 atos**, cada um com tempo-alvo, somando 12–18 h:
  1. Jangada.
  2. Savana.
  3. Caverna + navio T1.
  4. Pirata + navio T2 com chefe.
  5. Vulcão + resgate.
- **Portão duplo por ilha:** nível mínimo + upgrades ou itens-chave obrigatórios (ex.: vela e bússola para a Savana).
- **`DiretorEncontros` com orçamento de tensão:**
  - intervalos mínimos entre eventos;
  - nunca tempestade pesada + navio + avião no mesmo minuto;
  - marcos garantidos por ato, salvos no save.
- **Duração vinda de conteúdo** (ilhas, puzzles, construção, navios, eventos, história). Nada de XP lento demais nem tempos de espera artificiais.

### B3 — Tubarões
- **`EspecieTubarao`** (ScriptableObject): vida, velocidade, investida, dano na jangada, intervalo de ataque, golpes para espantar, tempo de respawn, loot, prefab.
- **Hoje ele morre rápido demais** (~1,2 s de lança, ~1,7 s de espada). Proposta:
  - vida de ~260–300;
  - invulnerabilidade curta entre golpes (~0,35 s) contra toque repetido;
  - recuo imediato no 3º golpe.
- **Respawn** com o tempo salvo no save (não renasce ao recarregar).
- **2ª espécie** (tubarão-martelo ou tigre) a partir do ato 3: mais rápida, curva fechada, ~420–480 de vida, mais dano, loot melhor.
- **`GerenciadorTubaroes`** para até 2 tubarões (águas avançadas ou co-op), pelo pool.
- Validar os números com `provar-combate.ps1`.

### B4 — Navio pirata com invasão de esqueletos e Pirata-Chefe
- **Pacote KayKit Skeletons:**
  - 1 material de paleta no `Jogo/Toon`;
  - 2 ossos por vértice;
  - no máximo 3–4 esqueletos + 1 chefe, vindos do pool;
  - registrado no `CREDITOS.md`.
- **Cara de pirata:** os esqueletos do pacote têm visual de masmorra (chifres, chapéu de mago).
  - Trocar a paleta para cores de pirata (vermelho e preto, bandana).
  - Se der, acrescentar acessórios: chapéu de capitão no chefe, sabres.
  - O esqueleto grandão de armadura vira o **Pirata-Chefe**. Os menores viram a tripulação (guerreiro com sabre, atirador).
- **O encontro em 4 fases:**
  1. Aproximação e 2–3 salvas de canhão com aviso.
  2. Atracagem ao lado da jangada, com prancha, e invasão de esqueletos (sabre e/ou tiro). Eles andam por pontos de passagem no convés e na prancha + a grade da jangada. **Sem NavMesh em tempo real sobre a água.**
  3. Entrada do Pirata-Chefe: aviso, visual maior, barra de chefe na HUD, golpes carregados com aviso e janela para contra-atacar.
  4. Recompensa (comida, água, cartuchos, materiais raros, blueprints ou chaves) e saque do navio antes de ele desatracar e afundar, limpando o pool.

### B5 — Construção completa
É o coração do jogo e ainda falta. Hoje existem só fundação, parede e estações.
- **Peças:** pilar, piso de 2º e 3º andar, escada, escada de mão, telhado (reto e inclinado), cerca, porta, meia-parede, janela, decoração livre e pintura.
- **Encaixes** com andares, regras de suporte e desmontar devolvendo 100% do material.
- **Desempenho:** malhas combinadas por andar.
- **Interface de construção no toque:** girar e confirmar separados, fantasma claro.
- **Pensar no co-op** (mais de um jogador construindo).
- **Meta:** casa de 3 andares numa jangada 12×12 a 60 fps.

### B6 — Mochila com limite + baús
- **Espaços:** barra de 8 + mochila de 20 + expansões.
- **Itens:** pilhas com limite, durabilidade das ferramentas.
- **Baús:** pequeno e grande, com "guardar tudo do mesmo tipo" e "pegar tudo".
- **Por quê:** com limite, o jogador decide o que levar para cada ilha, e o baú passa a importar.

### B7 — Navegar de verdade
- **Peças:** leme, motor com combustível e bússola/receptor apontando o destino.
- **Ilhas em coordenadas do mundo** dentro de cada ato. O jogador escolhe o rumo.
- O "aparece à frente" de hoje fica só como rede de segurança para quem se perde.
- **Pilotar tem que ser gostoso no toque.**

### B8 — História costurando os 5 atos
- **Meios:** rádio do Farol, bilhetes nas ilhas e o próprio ambiente contando o que aconteceu.
- **Uma linha narrativa por ato**, registrada no diário.
- Sem tutorial e sem cena longa. Dá sentido às 12–18 h.

### B9 — Mar vivo entre as ilhas
O trecho entre ilhas é a maior parte do tempo de jogo.
- **Animais:** cardumes, aves (incluindo uma que rouba comida da horta ou da grelha), baleia passando ao longe.
- **Eventos:** barcos à deriva, campos de destroços grandes, garrafas com mensagem.
- Tudo com orçamento de desempenho.

### B10 — Música
- **Temas leves:** calmo no mar, ilha, perigo, chefe, noite e final, com trocas suaves.
- Licença para jogo vendido, registrada no `CREDITOS.md`.

### B11 — Dificuldade e configurações
- **Modos:** Tranquilo, Normal e Difícil (criativo depois).
- **Configurações completas:**
  - sensibilidade e inverter eixo;
  - tamanho e posição dos botões, modo canhoto;
  - gráficos;
  - volumes e vibração.
- **Por quê:** no celular, isso pesa muito na nota da loja.

### B12 — Preparação para o lançamento
- **Nome do jogo:** decisão do Arthur, ainda em aberto.
- **Idiomas:** inglês e espanhol pela tabela de textos.
- **Google Play Games:** conquistas e save na nuvem.
- **Modelo de venda:** decisão do Arthur, ideal decidir cedo porque afeta o design.
- **Teste com pessoas que nunca jogaram.**
- **Requisitos atuais da Google Play** para conta nova (teste fechado, classificação, política de privacidade).

---

## Respostas do Gemini às 12 perguntas (incorporar no Plano-evolucao.md)

### Ordem de prioridade (Gemini, aceita pelo Claude do PC)
1. **Base estrutural antes de mais conteúdo:** B1 (co-op ready) + B5 (construção em grade 3D) + B6 (mochila com limite e baús). Fazer depois dá retrabalho no save e na jangada.
2. **Espinha dorsal das 12–18 h:** B2 (5 atos com portões) + B7 (navegação) + B3 (2ª espécie e respawn) + B4 (invasão e chefe).
3. **Imersão e acessibilidade:** B10 (música), B8 (história), B9 (mar vivo), B11 (dificuldade e configurações).
4. **Acabamento comercial:** nome + tela inicial com a jangada ao vivo, inglês e espanhol, telemetria de tempo por ato, relatório de crashes, teste num celular intermediário.
5. **Cooperativo com rede** (NGO + Relay/Lobby), por cima de um singleplayer já estável.
6. **Publicação.**

### Recomendações técnicas por tema

**B5 — Construção**
- **Grade 3D** (x, andar, z) com encaixe por tipo:
  - pilar nas quinas e bordas;
  - piso de cima só sobre pilar ou parede;
  - telhado sobre piso ou parede;
  - escada ocupando 1 célula e ligando o andar ao andar de cima.
- **Colocação no toque:** pelo centro da tela, com o fantasma imantado no encaixe mais próximo. "Girar 90°" é botão contextual só no modo construção; confirmar fica no botão principal.
- **Combinador por setores 3D** (ex.: 4×4 células por andar e por material), refazendo só o setor alterado.
- **Pintura** por vertex color ou deslocamento de UV numa paleta única. Nunca um material por cor.
- **Escada sem MeshCollider:** a altura é interpolada matematicamente dentro da célula.

**B6 — Mochila**
- **Espaços:** 20 (5×4), expansíveis até 24–28. Pilhas de 20–30 em recursos comuns.
- **Baús:** pequeno com 12 espaços, grande com 24.
- **Tela dividida:**
  - toque simples transfere a pilha;
  - "Guardar iguais";
  - "Pegar tudo" / "Ordenar".
- **Fabricação** puxa ingredientes dos baús próximos (6–8 m).
- Arrastar e soltar não é obrigatório.
- A interface não é reconstruída inteira a cada transferência.

**B7 — Navegação**
- **Jangada cinemática** com velocidade suavizada. **A jangada não gira** (ver Decisões); o que vira aos poucos é o rumo:
  - a vela empurra conforme o vento;
  - o motor dá velocidade constante gastando combustível;
  - o leme muda o rumo aos poucos.
- **Ao pilotar:** câmera virada para o rumo, campo de visão um pouco maior, joystick só para mudar o rumo e marchas Parado/Lento/Rápido.
- **Ilhas (modelo híbrido):** ao abrir o ato, a ilha-alvo fica a 250–400 m, num ângulo à frente, guiada pela bússola. Se o jogador se afastar por muito tempo, ela reaparece no rumo atual.

**B2 — Ritmo das 12–18 h**

| Ato | Duração |
|---|---|
| 1 | 1,5–2 h |
| 2 | 2,5–3,5 h |
| 3 | 3–4 h |
| 4 | 3–4,5 h |
| 5 | 2–4 h |

- **Uma mudança real de jogabilidade a cada 30–45 min:** ferramenta nova, automação do trabalho anterior (ex.: rede no lugar da coleta à mão, motor no lugar do vento) ou um perigo novo.
- **Ilhotas e recifes recorrentes** entre as 4 ilhas grandes.
- **Medição:** simulador em Jogo.Testes + log local do tempo de cada marco no APK de teste.

**B8 — História**
- **3 camadas que nunca travam o controle:**
  1. o ambiente das ilhas (acampamentos, ferramentas largadas, marcas de luta);
  2. 15–20 bilhetes curtos (3–4 linhas, 3–4 por ato), salvos no diário;
  3. transmissões curtas de rádio (estática + legenda no topo).
- Cada bilhete-chave dá uma pista do próximo passo, sem tom de tutorial.

**B9 — Mar vivo**
- **Elementos:**
  - baleias e cardumes passando a 60–90 m, com animação no shader e um jato d'água simples;
  - balsas abandonadas e recifes rasos com 1 baú (paradas de 2 min);
  - aves bicando a horta (espantalho resolve);
  - neblina ao amanhecer e marés de destroços.
- **Ritmo:** 1 acontecimento a cada 4–6 min no mar aberto.
- **Desempenho:** peixes e aves numa malha instanciada com movimento no shader. Nada de Animator por bicho.

**B10 — Música**
- **ControladorMusica** com 2 AudioSource em crossfade de 2–3 s. Estados: CalmoDia, CalmoNoite, Ilha, Perigo, Chefe, Final.
- **Faixas** de 60–90 s em Vorbis, com Load Type = Streaming.
- **Silêncios** de 2–3 min no mar calmo, só com mar e vento.
- **Volume** da música em ~50–60% do volume dos efeitos.
- **Licença:** pacote comercial livre de royalties ou CC0/CC BY 4.0 (nunca NC ou ND). Evitar música de IA com termos de uso ambíguos.

**B11 — Dificuldade e configurações**
- **Dificuldades** por multiplicadores do Balanceamento:
  - **Tranquilo:** fome e sede 50% mais lentas, metade do dano, sem perda de itens;
  - **Normal:** curva padrão;
  - **Difícil:** dano +35%, calor e fome mais duros, encontros mais frequentes, perda parcial da mochila ao desmaiar.
- **Configurações obrigatórias:**
  - sensibilidade separada para olhar e para mirar, inverter Y, campo de visão de 65–85°;
  - **desligar balanço e tremida da câmera** (contra enjoo);
  - tamanho e opacidade dos botões, modo canhoto, vibração;
  - volumes Geral, Efeitos e Música;
  - qualidade Auto/Baixo/Médio/Alto e trava de 30 ou 60 fps.
- **Controle Bluetooth:** barato com o Input System.

**B12 — Lançamento**
- **Primeira impressão:** tela inicial com a jangada ao vivo no mar, entrando no jogo sem corte seco. Os primeiros 15 minutos ensinam pelo cenário.
- **Google Play Games** (save na nuvem + conquistas) já na versão 1.0.
- **Testes:** num celular intermediário (4–6 GB de RAM), com relatório de crashes (Crashlytics ou Android Vitals).
- **Requisitos da Google Play citados pelo Gemini:**
  - teste fechado com 12+ testadores por 14 dias (recrutar 18–20);
  - AAB com a API alvo exigida, páginas de 16 KB;
  - IARC, Segurança de Dados e política de privacidade.

  **CONFERIR nas páginas oficiais na época do lançamento**, porque essas regras mudam.
- Nada de "Raft" no nome nem no ícone.

**B4 — Esqueletos**
- **Limites:** 3–4 ativos; o chefe entra só depois que o último cair.
- **Configuração:** TwoBones, Update When Offscreen desligado, Animator de 4 estados (Idle, Walk, Attack, Die), tudo pelo pool. Animações do GUIA-PACOTES.md, seção 6.
- **Movimento:** cinemático, em coordenadas locais da plataforma.
  - Pontos de passagem: convés → prancha → grade da jangada.
  - Busca em largura ou A* em arrays pré-alocados, recalculada a cada 0,5 s ou quando uma peça muda.
  - Se uma parede ou estação bloquear o caminho, o esqueleto ataca a peça.
- **Abordagem:** travar a posição do navio em relação à jangada enquanto durar.
- **Colisores:** os dos esqueletos não podem empurrar o jogador para fora da borda.

**B1 — Cooperativo (preparar agora; rede só no item 5 da prioridade)**
- **Sincronização:**
  - o host manda no relógio das ondas, na jangada e nos navios (10–15 Hz com interpolação);
  - os clientes calculam as ondas localmente;
  - jogador em plataforma envia o ID da plataforma + as coordenadas locais.
- **Save:** fica no host, com o inventário de cada amigo por ID.
- **Saída do host:** sem migração. Auto-save e aviso aos amigos ao sair.
- **Entulho:** por semente determinística + eventos de coleta por ID. Nunca um NetworkObject por entulho.
- **Celular:** tolerância de 15–20 s quando o host minimiza o app.
- Os preços do Relay e do Lobby citados pelo Gemini devem ser conferidos na página da Unity quando for ativar o co-op.

### Decisões

Valem as recomendações do Claude do PC, salvo se o Arthur mudar.

| Decisão | Recomendação |
|---|---|
| Tamanho máximo da jangada | 12×12 células, 3 andares |
| Remover peça que segura outras | avisa e derruba em cascata, devolvendo 100% do material (como no GDD) |
| Pintura | tinta fabricável simples |
| Fabricar puxando dos baús próximos | sim (6–8 m) |
| Desmaiar | sem perda no Tranquilo e no Normal; perda parcial no Difícil |
| A jangada gira ao virar? | não: orientação fixa, só o rumo muda (menos enjoo, mais simples, a máscara da água não muda). O Gemini sugeriu que ela girasse; se o Arthur preferir assim, vale a versão do Gemini |
| Combustível do motor | óleo da refinaria (como no GDD) |
| Rádio | estática + legenda, sem vozes gravadas |
| Esqueletos sobem escada | sim |
| O chefe invade a jangada | sim |
| Controle Bluetooth | sim |
| Trocar dificuldade no meio do save | sim, entre Tranquilo e Normal |
| Cooperativo | sala por código entre amigos; o resto se decide na fase da rede |
| Modelo de venda | o Gemini sugere demo grátis (Ato 1) + desbloqueio único. **Decisão do Arthur**, pode ficar para perto do lançamento, mas o Ato 1 já é pensado para funcionar como demo |
| Tom da história | **decisão do Arthur** (sugestão: aventura com mistério — piratas-esqueleto + o segredo do Farol) |
| Música (pacote pago × curadoria CC0/CC BY) | **decisão do Arthur**, antes da fase de música |
| Nome do jogo | **decisão do Arthur** |
