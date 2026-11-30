# Plano de evolução — Bloco B

**29/11/2026 · aprovado pelo Arthur com os ajustes P1 a P5 (`Pedido-ajustes-bloco-A.md`)**

- **Origem:** o Bloco B do `Pedido-pos-portao-1.md` (B1 a B12), as respostas do Gemini e as decisões que estão no fim daquele pedido.
- **Este documento não tem código.** Os nomes de classes e arquivos dizem *onde* cada coisa entra, para ninguém criar um sistema paralelo.
- **Portão do A8 liberado em 30/11/2026:** o Arthur mandou executar este plano até o fim, com o Claude Code, o Antigravity e o Codex. **A revisão visual com a outra Claude acontece no fim**, a partir dos prints e dos relatórios de cada fase. O que ele já anotou está em `Capturas/para-analise/OBSERVACOES-DO-ARTHUR.md`.
- **O que continua parando o trabalho:** decisões só do Arthur (seção 9), instalar programas, contas e pagamentos, e o portão de desempenho no celular no fim de cada fase.
- **Marcação:** cada tarefa ganha `[x]` quando o critério de pronto for provado com a ferramenta indicada, com o número medido no NOTAS.md (mesma regra do Plano-melhorias.md).

---

## Andamento

Cada tarefa ganha `[x]` quando o critério de pronto for provado, com o número no NOTAS.md.

- **Antes de seguir (`Pedido-fix-01-a-04.md`, 30/11/2026)**
  - [ ] FIX-01 modelos CC0
  - [x] FIX-02 navio atravessando a ilha
  - [x] FIX-03 tocha
  - [x] FIX-04 mochila e fabricação
- **Fase 1**
  - [ ] V1-01 registro de jogadores
  - [ ] V1-02 construção 3D
  - [x] V1-03 mochila e baús
  - [ ] V1-04 save v4
  - [ ] V1-05 configurações
  - [ ] portão de desempenho da fase 1
- **Fase 2**
  - [ ] V2-01 campanha em 5 atos
  - [ ] V2-02 navegação
  - [ ] V2-03 tubarões
  - [ ] V2-04 esqueletos e chefe
  - [ ] portão de desempenho da fase 2
- **Fase 3**
  - [ ] V3-01 música
  - [ ] V3-02 história
  - [ ] V3-03 mar vivo
  - [ ] V3-04 dificuldade
  - [ ] V3-05 água e nado, parte 2
  - [ ] portão de desempenho da fase 3
- **Fases 4 a 6**
  - [ ] fase 4: acabamento comercial
  - [ ] fase 5: cooperativo com rede
  - [ ] fase 6: publicação

---

## 0. Regras de sempre (valem em todas as fases)

- **Desempenho:** 60 fps e GPU ≤ 11,5 ms no S24 FE, 0 travadas acima de 100 ms e sem aquecer em 20 min. As chamadas de desenho são **alerta, não limite** (decisão do Arthur, 29/11/2026).
- **Tamanho do jogo:** pode chegar a GBs, porque só o que está na tela pesa no desempenho. Acima de ~200 MB na Google Play entra o Play Asset Delivery (fase 6; conferir os limites na época).
- **Portão de desempenho no fim de cada fase (P1):** pior caso ≤ **11,0 ms** de GPU no S24 FE. Se passar, a fase só fecha depois de recuperar a folga (alavancas em ordem na seção 6).
- **Prints na prova (P4):** toda fase com arte nova termina com prints antes e depois em `Capturas/para-analise`, para a revisão visual: V1-02, V2-02, V2-04, V3-03, V3-05 e fase 4.
- **`Ondas.AlturaEm` e `OndasComum.hlsl` intocáveis.** Tudo que boia usa a fórmula, ninguém a altera.
- **0 alocação no `Update`** (`medir-lixo.ps1`: 0 B/quadro no código do jogo).
- **`OrigemFlutuante`:** tudo que guarda posição do mundo se ajusta no `Recentrou`.
- **`PoolObjetos`:** tudo que nasce e some com frequência (esqueletos, tubarões, projéteis, peixes, aves, destroços) vem do pool.
- **Save:** hoje é o **v3** (`ArmazemSave.VersaoAtual = 3`). A fase 1 junta todas as mudanças estruturais num **v4 único**, com migração em `ArmazemSave.Migrar` e teste "save v3 abre igual no v4".
- **Estender o que existe.** Cada fase diz qual arquivo atual cresce. Sistema novo só quando não há nada parecido.
- **Lógica pura** em `Jogo.Core`, com teste em `Jogo.Testes`. Valores de equilíbrio em ScriptableObject.
- **Textos** só na tabela pt-BR (dona: Claude Code). **`EstadoJogo.cs`** só o Claude Code mexe.
- **Sem tutorial.** O jogo ensina pelo cenário.

---

## 1. Auditoria: o que já existe

| Tema | O que existe hoje (arquivos) | O que falta para o Bloco B |
|---|---|---|
| **Jogador único** | `JogadorControle` é referenciado direto em 15 scripts de jogo: `Arma`, `CanhaoJangada`, `ConstrutorJogador`, `Partida`, `EstadoSensacaoTela`, `NavioPirata`, `PranchaAbordagem`, `Tubarao`, `SistemaCalor`, `ControladorTochaMao`, `Ilha`, `Colecionavel`, `Gatilho`, `ControlesToque`, `HUD` | Um registro de jogadores, para tubarões, navios e calor escolherem um alvo entre 1 e 4 |
| **Caído / reviver** | `Partida.Itens.cs` já tem `Caido` e `Reviver(fracaoVida)` (pelo `IUsuarioItem`); `EfeitoReviver` e o kit de reviver existem (GDD §13) | A interface `IAlvoRevivivel` do GDD (§19) ainda não existe separada; o estado Caído não é visível para outro jogador |
| **Plataformas** | `IPlataforma` (jangada e navio), `PlataformaJangada`, plataforma do navio, `TransicaoPlataforma` | Nada estrutural; serve para esqueletos e amigos andarem em coordenadas locais |
| **Construção** | `DadosJangada`: `CelulaJangada` (x, z, tipo, vida), `DadosParede` (x, z, lado), `DadosEstacao`; `ConstrutorJogador`; `CombinadorMalhasJangada`; peças de fundação, parede e estações | **Um andar só**; sem pilar, piso de cima, escada, telhado, porta, janela, cerca, decoração e pintura |
| **Mochila** | `Inventario`: dicionário item → quantidade, **sem limite de espaços**; `ItemDefinicao`, `ReceitaDefinicao`, `MigracaoItemV2` | Espaços, pilhas com limite, durabilidade, baús |
| **Navegação** | Vela e vento em `Jangada.cs` (`ImpulsoVelas`, `Balanceamento.velocidadeVela`); `SistemaIlhas` faz a ilha "aparecer à frente"; `AlvoBussola` / `IAlvoBussola` + bússola na HUD | Leme, motor, combustível, ilhas em coordenadas, pilotar |
| **Tubarão** | `Tubarao.cs` + `Tubarao.Nado.cs` + `ConfiguracaoNadoTubarao`; vida em `Balanceamento.vidaTubarao`; golpes para espantar; renasce depois de um tempo | Espécies, invulnerabilidade curta, respawn salvo, 2º tubarão |
| **Piratas** | `NavioPirata`, `NavioPirataDefinicao` (T1 e T2), `PoolPiratas`, `AtiradorPirata`, `CanhaoPirata`, `PontoFracoNavio`, `PranchaAbordagem`, `ContainerSaqueNavio`, `LogicaLootNavio` | O tier 3 do GDD (§11.4: piratas que pulam na jangada) não foi feito; sem tripulação animada nem chefe |
| **Encontros e ritmo** | `DiretorEncontros` + `LogicaDiretorEncontros` + `LogicaDiretorPiratas`, com janelas de respiro (M6-02) | Orçamento de tensão por ato e marcos garantidos salvos |
| **Progressão** | `SistemaProgressao`, `ConfigProgressao` (60 + 100·n XP; simulação: 12,1 h jogador médio, 9,3 h ativo), diário, bússola | Atos com portão duplo (nível + itens-chave) |
| **História** | Diário na HUD, colecionáveis, `DiretorFinal` (farol, resgate) | Bilhetes, rádio, uma linha por ato |
| **Áudio** | `SistemaAudio` (8 canais, prioridade, mudo), 31 eventos, 264 KB | Música |
| **Configurações** | Sensibilidade fixa no `EntradaJogador` (campo do Inspector); mudo; qualidade automática (`GerenciadorQualidade`) + menu de depuração | Tela de configurações, dificuldade |
| **Textos** | `Textos.T` + `Resources/Textos/pt-BR.json` | Inglês e espanhol |
| **Desempenho (S24 FE, depois do Bloco A, 29/11)** | 60 fps em todas as cenas; GPU 8,6 a **10,3 ms** (Navio T2); memória ≤ **101 MB**; 133 a 274 chamadas de média, com **pico de 470 no Navio T2**; aquecimento 0 em 2 min por cena. Os 20 min sem aquecer foram medidos antes do Bloco A (M5-03) | Folga de **1,2 ms** até o teto de 11,5 ms e de **0,7 ms** até o portão de 11,0 ms |

**Conclusão:** quase tudo do Bloco B **cresce de um arquivo que já existe**. Os únicos sistemas realmente novos são o registro de jogadores, a grade 3D de construção, o baú, os esqueletos, a música e a vida marinha.

---

## 2. Arquitetura modular

### Como os módulos conversam

```
Jogo.Core (lógica pura, testada)          Jogo (cena)                         Dados (ScriptableObject)
───────────────────────────────           ─────────────────────────           ─────────────────────────
RegistroJogadores ◄── IJogadorAlvo ───── JogadorControle (1 a 4)           EscalaCoop
LogicaConstrucao3D (grade, encaixes) ◄── ConstrutorJogador, Jangada        PecaDefinicao
LogicaInventario (espaços, pilhas)  ◄─── Inventario, Bau, HUD da mochila   ItemDefinicao (+ pilha, durabilidade)
LogicaNavegacao (rumo, marchas)     ◄─── Jangada, Leme, Motor              Balanceamento (+ navegação)
LogicaCampanha (atos, marcos)       ◄─── DiretorEncontros, SistemaIlhas    CronogramaCampanha
LogicaDiretorEncontros (+ tensão)   ◄─── DiretorEncontros                  Balanceamento (+ orçamento)
LogicaTubarao (espécie, respawn)    ◄─── Tubarao, GerenciadorTubaroes      EspecieTubarao
LogicaCaminhoPlataforma (BFS/A*)    ◄─── EsqueletoPirata, PirataChefe      NavioPirataDefinicao (+ T3)
LogicaHistoria (bilhetes, rádio)    ◄─── Bilhete, RadioFarol, Diário       BilheteDefinicao
LogicaDificuldade                   ◄─── Partida, StatusJogador            ModoDificuldade
                                         ControladorMusica                   TrilhaDefinicao
                                         DiretorMarVivo + VidaMarinhaInstanciada
```

### Regras da arquitetura

1. **Um jogador é um `IJogadorAlvo`, nunca o `JogadorControle` direto.** Dados mínimos: IdJogador, posição, vida, plataforma atual, Vivo/Caído. Tubarões, esqueletos, canhões, `DiretorEncontros`, `SistemaCalor` e plataformas perguntam ao `RegistroJogadores` ("o jogador vivo mais perto", "todos na plataforma X").
2. **O estado continua fora da cena.** Tudo que o host do co-op precisaria mandar (jangada, inventários por Id, marcos, tubarões, navio) vive no `EstadoJogo` (save v4).
3. **Regras puras pensando no host autoritativo:** cada pedido do jogador vira uma ação com Id ("construir peça X na célula Y", "transferir pilha Z") validada por uma função pura. No singleplayer a função roda local; no co-op, no host.
4. **Um combinador só.** As malhas da construção usam o mesmo princípio do `CombinadorMalhasJangada` / `CombinadorIlha`: por setor e material, refazendo só o setor alterado.
5. **Um diretor só.** Tensão, eventos do mar vivo e marcos de campanha entram no `DiretorEncontros` (ou ao lado dele, falando pela mesma lógica), nunca num segundo diretor que compete pelo mesmo minuto.

### Save v4 (uma migração só, na fase 1)

| Campo novo | Padrão para saves antigos |
|---|---|
| Jogadores por Id (inventário, vida, posição) | o jogador atual vira o Id 0 |
| Espaços da mochila e das barras | itens do dicionário v3 distribuídos em pilhas; o que não couber vai para um baú criado na jangada |
| Durabilidade por pilha de ferramenta | 100% |
| Baús (célula, andar, conteúdo) | nenhum |
| Jangada em 3D (andar em cada peça, pilares, pisos, escadas, telhados, pintura) | tudo no andar 0, madeira crua |
| Marcos da campanha (ato, marcos garantidos) | deduzidos do nível e das ilhas visitadas |
| Tubarões (espécie, vida, tempo até renascer) | 1 tubarão comum vivo |
| Dificuldade | Normal |

---

## 3. Ordem de prioridade

Ordem do Gemini, aceita pelo Claude do PC:

| # | Fase | O que entra | Por quê nesta ordem |
|---|---|---|---|
| **1** | **Base estrutural** | B1 (co-op ready) + B5 (construção 3D) + B6 (mochila e baús) + save v4 + **configurações (V1-05)** | Mexem no save e na jangada. Feito depois, tudo o que vier antes seria refeito |
| **2** | **Espinha dorsal das 12–18 h** | B2 (5 atos) + B7 (navegação) + B3 (tubarões) + B4 (esqueletos e chefe) | É o que dá direção e ritmo; depende da mochila (portões por item) e da jangada 3D (esqueletos sobem escada) |
| **3** | **Imersão e acessibilidade** | B10 (música) → B8 (história) → B9 (mar vivo) → B11 (dificuldade) → **água e nado, parte 2 (V3-05)** | Enche as 12–18 h de sentido e deixa o jogo confortável no celular |
| **4** | **Acabamento comercial** | B12 parte 1: nome, tela inicial com a jangada ao vivo, inglês e espanhol, telemetria por ato, relatório de crashes, teste em celular intermediário | Só faz sentido com o jogo inteiro de pé |
| **5** | **Cooperativo com rede** | NGO + Transport + Relay/Lobby, por cima de um singleplayer estável | A fase 1 já deixou tudo pronto; a rede é a última peça |
| **6** | **Publicação** | B12 parte 2: Google Play | — |

> **Decidido pelo Arthur (P5):** as configurações da B11 vêm para o fim da fase 1 (V1-05). A dificuldade continua na fase 3 (V3-04). O controle Bluetooth saiu do plano em 30/11/2026.

---

## 4. Fases em detalhe

**Legenda de cada tarefa:** o que entra · arquivos (estende / novo) · critério de pronto medível · prova automática · impacto no S24 FE · quem faz.
**Tamanho:** P (1–2 dias) · M (3–5 dias) · G (1–2 semanas), em trabalho das IAs.

### FASE 1 — Base estrutural

#### V1-01 — Registro de jogadores e `IJogadorAlvo` (B1) · M
- **Entra:**
  - `RegistroJogadores` (Core) e `IJogadorAlvo` (IdJogador, posição, vida, plataforma atual, Vivo/Caído);
  - `IAlvoRevivivel` separado, como no GDD §19, implementado pela `Partida`;
  - estado **Caído** na `Vida`: no singleplayer continua a segunda chance do kit; no co-op, reviver um amigo pelo Usar (`IInteragivel` "Reviver", reaproveitando o `EfeitoReviver`).
- **Arquivos:**
  - estende `JogadorControle`, `Partida.Vida`, `Partida.Itens`, `Combate/Vida`;
  - troca a referência direta nos 15 scripts da auditoria;
  - novo `Core/Jogadores/RegistroJogadores.cs`.
- **`EscalaCoop`** (ScriptableObject, multiplicadores para 1–4 jogadores): vida dos tubarões, número de esqueletos, vida do chefe, saque. Com 1 jogador, tudo vale 1 (o jogo fica igual).
- **Pronto quando:** nenhum script de jogo fora de `Jogador/` usa `JogadorControle` direto, e o jogo fica idêntico por fora.
- **Prova:**
  - `ArquiteturaTestes`: busca no código, 0 usos diretos fora da lista permitida;
  - `RegistroJogadoresTestes`: alvo mais perto, caído é ignorado;
  - `provar-combate`, `provar-navio` e `provar-final` continuam verdes.
- **Impacto:** nenhum na GPU; CPU desprezível (lista de 1–4).
- **Quem faz:** Claude Code (Core e integração). Codex pode fazer a troca nos 15 scripts em lote.

#### V1-02 — Construção 3D completa (B5) · G
- **Entra:**
  - **Grade 3D** (x, andar, z) com encaixe por tipo:
    - pilar nas quinas e bordas;
    - piso de cima só sobre pilar ou parede;
    - telhado sobre piso ou parede;
    - escada ocupando 1 célula e ligando um andar ao de cima.
  - **Peças:** pilar, piso de 2º e 3º andar, escada, escada de mão, telhado (reto e inclinado), cerca, porta, meia-parede, janela, decoração livre e pintura.
  - **Suporte:** remover peça que segura outras avisa e derruba em cascata, devolvendo 100% do material.
  - **Pintura:** tinta fabricável simples, por cor de vértice ou deslocamento de UV numa paleta única. Nunca um material por cor.
  - **Escada sem MeshCollider:** a altura é calculada dentro da célula.
- **Interface no toque:**
  - colocação pelo centro da tela, com o fantasma imantado no encaixe mais próximo;
  - "Girar 90°" é botão contextual só no modo construção; confirmar fica no botão principal;
  - fantasma claro (verde pode, vermelho não pode, com o motivo em 1 palavra).
- **Desempenho:** combinador por setores 3D (4×4 células por andar e por material), refazendo só o setor alterado.
- **Co-op:** cada ação de construir/desmontar é uma ação com Id validada pela regra pura (dá para dois jogadores construírem).
- **Arquivos:**
  - estende `DadosJangada` (andar nas células e paredes; listas de pilares, pisos, escadas, telhados, decoração), `ConstrutorJogador`, `CombinadorMalhasJangada`, `PlataformaJangada` (chão por andar), `JogadorControle` (subir escada);
  - novos `Core/Construcao/LogicaConstrucao3D.cs` e `PecaDefinicao` (ScriptableObject);
  - peças modeladas no Blender por script (`ferramentas/blender/modelar_jangada.py`), no padrão da madeira aprovada.
- **Pronto quando:** uma casa de 3 andares numa jangada 12×12 roda a 60 fps no S24 FE.
- **Prova:**
  - `Construcao3DTestes`: encaixes, suporte, cascata, devolução de 100%;
  - `provar-construcao.ps1` (novo): monta por script a casa de 3 andares 12×12 no Play e mede chamadas e triângulos;
  - **prints antes e depois** da casa (de fora, de dentro, escada, telhado e fantasma de construção);
  - `medir-lixo` construindo: 0 B/quadro;
  - S24 FE com `gerar-apk -EstresseCasa` (novo).
- **Impacto estimado:**
  - GPU +1,0 a 1,5 ms no pior caso (12×12×3 andares ≈ 250–300 mil triângulos), compensado pela combinação por setor;
  - +40 a 80 chamadas no pior ângulo (meta da jangada cheia: ≤ 120);
  - memória +10 a 20 MB (malhas combinadas).
- **Quem faz:**
  - Codex: `LogicaConstrucao3D` + testes;
  - Claude Code: integração, plataforma, save e provas;
  - Antigravity: peças no Blender, fantasma, combinador 3D e interface de construção.

#### V1-03 — Mochila com limite e baús (B6) · M
- **Entra:**
  - **Espaços:** barra de 8 + mochila de 20 (5×4), expansível até 24–28;
  - **Pilhas:** 20–30 nos recursos comuns; 1 nas ferramentas;
  - **Durabilidade** das ferramentas, com aviso antes de quebrar;
  - **Baús:** pequeno (12) e grande (24).
- **Tela dividida:**
  - toque simples transfere a pilha;
  - "Guardar iguais";
  - "Pegar tudo" / "Ordenar".
  - Arrastar e soltar não é obrigatório.
  - A interface não é reconstruída inteira a cada transferência.
- **Fabricar puxa dos baús próximos** (6–8 m).
- **Arquivos:**
  - estende `Inventario` (espaços e pilhas), `ItemDefinicao` (pilha máxima, durabilidade), a mochila da HUD e as estações;
  - novos `Core/Itens/LogicaInventario.cs` e `Construcao/Bau.cs` (`IInteragivel`).
- **Pronto quando:**
  - a mochila enche e o jogador precisa escolher o que levar;
  - um save v3 cheio abre no v4 sem perder nenhum item;
  - transferir 100 pilhas gera 0 B/quadro.
- **Prova:**
  - `InventarioV2Testes` (pilhas, limites, guardar iguais, fabricar puxando de baús);
  - `MigracaoSaveV4Testes`;
  - `medir-lixo` com a tela de baú aberta;
  - `fotografar` vista nova "baú aberto".
- **Impacto:** nenhum na GPU (interface); memória desprezível.
- **Quem faz:**
  - Claude Code: Core, save v4, testes;
  - Antigravity: tela da mochila/baú e modelo dos baús (KayKit Dungeon/Hexagon).

#### V1-04 — Save v4 · P
- Junta V1-01 a V1-03 numa migração só (tabela da seção 2).
- **Prova:** saves v3 reais guardados em `Jogo.Testes` (início, meio e fim de campanha) abrem iguais.
- **Quem faz:** Claude Code (dono do `EstadoJogo`).

#### V1-05 — Configurações (parte da B11, adiantada por decisão do Arthur) · M
- **Entra:**
  - sensibilidade separada para olhar e para mirar;
  - inverter Y e campo de visão (65–85°);
  - **desligar o balanço e a tremida da câmera** (contra enjoo);
  - tamanho e opacidade dos botões, e modo canhoto;
  - volumes Geral e Efeitos (o de Música aparece junto com a V3-01).
- **Arquivos:**
  - estende `EntradaJogador` (a sensibilidade vira configuração), `SensacaoCamera` (usa o `MultiplicadorBalanco` que já existe), `ControlesToque` e `HUD.Faixas` (tamanho, opacidade e canhoto), a conta de enquadramento da mão feita no A8-02 (campo de visão e canhoto) e `SistemaAudio`;
  - novo `Core/Configuracoes/Configuracoes.cs`. As configurações são do aparelho, não do save.
- **Pronto quando:** cada opção muda o jogo na hora, fica salva ao fechar e reabrir, e nenhuma combinação extrema põe o item na mão ou a HUD embaixo dos botões.
- **Prova:**
  - `ConfiguracoesTestes` (padrões, limites, salvar e carregar);
  - `HudLayoutTestes` estendido: canhoto, botões no tamanho máximo, campo de visão de 65° e de 85°, 3 proporções de tela, 0 sobreposição com o item na mão;
  - `fotografar` com as configurações extremas.
- **Impacto:** nenhum.
- **Quem faz:**
  - Claude Code: lógica, HUD e testes;
  - Antigravity: tela de configurações no estilo da P6.

### FASE 2 — Espinha dorsal das 12–18 h

#### V2-01 — Campanha em 5 atos (B2) · M
- **`CronogramaCampanha`** (ScriptableObject) com 5 atos, cada um com tempo-alvo:

| Ato | Conteúdo | Duração | Portão para entrar |
|---|---|---|---|
| 1 | Jangada | 1,5–2 h | — |
| 2 | Savana | 2,5–3,5 h | nível 3 + **vela e bússola** |
| 3 | Caverna + navio T1 | 3–4 h | nível 8 + **tocha** |
| 4 | Pirata + navio T3 (esqueletos) com chefe | 3–4,5 h | nível 13 + **oxigênio e nadadeiras** |
| 5 | Vulcão + resgate | 2–4 h | nível 18 + **roupa térmica e 3 águas** |

- **Navio T3 no ato 4 (P3):** o GDD libera o tier 3 no nível 16, e o ato 4 vai do nível 13 ao 18. O marco garantido do chefe fica depois do nível 16; até lá aparecem os navios T2.
- **Portão duplo por ilha:** nível mínimo + upgrades ou itens-chave (os pré-requisitos do GDD §5 viram regra).
- **Uma mudança real de jogabilidade a cada 30–45 min:** ferramenta nova, automação do trabalho anterior (rede no lugar da coleta à mão, motor no lugar do vento) ou um perigo novo. A tabela de "o que muda quando" fica no próprio `CronogramaCampanha` e o simulador confere.
- **Ilhotas e recifes recorrentes** entre as 4 ilhas grandes (paradas curtas; ver V3-03).
- **`DiretorEncontros` com orçamento de tensão:**
  - intervalos mínimos entre eventos (já existe o respiro do M6-02: estender);
  - nunca tempestade pesada + navio + avião no mesmo minuto;
  - marcos garantidos por ato (ex.: "o 1º navio T1 aparece até 40 min depois de chegar ao ato 3"), salvos no save.
- **Duração vem de conteúdo:** nada de XP mais lento nem espera artificial. A curva de XP do M6-01 fica.
- **Arquivos:**
  - estende `LogicaDiretorEncontros`, `DiretorEncontros`, `SistemaIlhas`, `ConfigProgressao`, `BalanceamentoSimulacaoTestes`;
  - novos `CronogramaCampanha` (ScriptableObject) e `Core/Campanha/LogicaCampanha.cs`.
- **Pronto quando:**
  - o simulador dá 12–18 h para o jogador médio, cada ato na sua faixa, sem buraco de mais de 45 min sem novidade;
  - nunca dois eventos grandes no mesmo minuto.
- **Prova:**
  - `SimulacaoCampanhaTestes` (estende o simulador do M6-01 com atos e portões);
  - `EncontrosEspacamentoTestes` com o orçamento;
  - log local do tempo de cada marco no APK de teste (`Jogo/Logs/marcos.txt`, lido por `ferramentas/ler-marcos.ps1`).
- **Impacto:** nenhum.
- **Quem faz:** Claude Code (Core, simulador). Codex pode fazer o simulador.

#### V2-02 — Navegar de verdade (B7) · M
- **Peças:** leme, motor com combustível (óleo da refinaria, como no GDD) e bússola/receptor apontando o destino.
- **Jangada cinemática com velocidade suavizada.** A jangada **não gira** (decisão): o que vira aos poucos é o rumo.
  - A vela empurra conforme o vento.
  - O motor dá velocidade constante gastando combustível.
  - O leme muda o rumo aos poucos.
- **Ao pilotar:** câmera virada para o rumo, campo de visão um pouco maior, joystick só para mudar o rumo e marchas Parado/Lento/Rápido.
- **Ilhas (modelo híbrido):** ao abrir o ato, a ilha-alvo fica a 250–400 m, num ângulo à frente, guiada pela bússola. Se o jogador se afastar por muito tempo, ela reaparece no rumo atual (o "aparece à frente" de hoje vira só rede de segurança).
- **Arquivos:**
  - estende `Jangada.cs` (impulso), `Balanceamento` (navegação), `SistemaIlhas`, `AlvoBussola`, `Estacoes` (leme e motor como estações), `SensacaoCamera`;
  - novo `Core/Navegacao/LogicaNavegacao.cs`.
- **Pronto quando:** dá para escolher o rumo e chegar a uma ilha a 300 m em até 3 min de motor, sem enjoo (sem giro da jangada), e a origem flutuante recentra no meio do caminho sem tranco.
- **Prova:**
  - `NavegacaoTestes` (rumo, marchas, combustível);
  - `provar-navegacao.ps1` (novo, Play): pilota até a ilha e confere a chegada e o recentro;
  - **prints antes e depois** da pilotagem (leme, motor, marchas e bússola).
- **Impacto:** nenhum na GPU; motor = 1 som em loop.
- **Quem faz:**
  - Claude Code: Core e integração;
  - Antigravity: leme, motor e tanque (modelos), interface de pilotar.
- **Modelos reservados que entram:** RPG Tools `compass_base` (bússola), Medieval Hexagon `building_windmill` (cata-vento, se usado).

#### V2-03 — Tubarões com espécie (B3) · M
- **`EspecieTubarao`** (ScriptableObject): vida, velocidade, investida, dano na jangada, intervalo de ataque, golpes para espantar, tempo de respawn, loot, prefab.
- **Tubarão comum:**
  - vida de ~260–300 (hoje morre em ~1,2 s de lança e ~1,7 s de espada);
  - invulnerabilidade curta entre golpes (~0,35 s) contra toque repetido;
  - recuo imediato no 3º golpe.
- **Respawn** com o tempo salvo no save (não renasce ao recarregar).
- **2ª espécie** (tubarão-martelo ou tigre) a partir do ato 3: mais rápida, curva fechada, ~420–480 de vida, mais dano, loot melhor.
- **`GerenciadorTubaroes`** para até 2 tubarões (águas avançadas ou co-op), pelo pool.
- **Arquivos:**
  - estende `Tubarao.cs`, `Tubarao.Nado.cs`, `ConfiguracaoNadoTubarao`, `Balanceamento` (os números saem dele para a espécie);
  - novos `EspecieTubarao`, `Inimigos/GerenciadorTubaroes.cs`, `Core/Inimigos/LogicaTubarao.cs`.
- **Pronto quando:** tempo para matar de 6–9 s com a lança e 4–6 s com a espada (comum), e o dobro na 2ª espécie; respawn salvo.
- **Prova:**
  - `provar-combate.ps1` com faixas novas;
  - `TubaraoEspecieTestes` (invulnerabilidade, recuo, respawn salvo);
  - simulador de TTK do M6-01 atualizado.
- **Impacto:** 2º tubarão ≈ +1 chamada, +3 mil triângulos, +0,2 ms de CPU.
- **Quem faz:**
  - Claude Code: lógica e provas;
  - Antigravity: modelo e animação da 2ª espécie (Blender por script, no estilo do tubarão atual).

#### V2-04 — Navio com invasão de esqueletos e Pirata-Chefe (B4) · G
É o tier 3 que o GDD já previa (§11.4), agora com esqueletos.
- **Pacote KayKit Skeletons:**
  - 1 material de paleta no `Jogo/Toon`, com a paleta trocada para pirata (vermelho e preto, bandana);
  - 2 ossos por vértice, Update When Offscreen desligado;
  - Animator de 4 estados (Idle, Walk, Attack, Die) + extras (levantar do chão, provocar).
- **Elenco:**
  - `Skeleton_Warrior` com sabre (`Skeleton_Blade`);
  - `Skeleton_Rogue` atirador de besta (`Skeleton_Crossbow`);
  - `Skeleton_Minion` como marujo;
  - **Pirata-Chefe:** `Skeleton_Warrior` em ~1,7×, com escudo grande + machado ou alabarda, chapéu ou bandana de capitão, olhos de outra cor e barra de chefe. O chefe grandão da capa não vem na versão grátis.
- **Limites:** 3–4 esqueletos ativos + 1 chefe, todos do pool. O chefe entra só depois que o último esqueleto cair.
- **O encontro em 4 fases:**
  1. Aproximação e 2–3 salvas de canhão com aviso (já existe).
  2. Atracagem ao lado da jangada, com prancha (já existe a `PranchaAbordagem`), e invasão: os esqueletos andam por pontos de passagem no convés → prancha → grade da jangada. **Sem NavMesh em tempo real sobre a água.**
  3. Entrada do Pirata-Chefe: aviso, barra de chefe na HUD, golpes carregados com aviso e janela para contra-atacar.
  4. Recompensa (comida, água, cartuchos, materiais raros, blueprints ou chaves) e saque do navio antes de ele desatracar e afundar, limpando o pool.
- **Movimento:**
  - cinemático, em coordenadas locais da plataforma (`IPlataforma`);
  - busca em largura ou A* em arrays pré-alocados, recalculada a cada 0,5 s ou quando uma peça muda;
  - se uma parede ou estação bloquear o caminho, o esqueleto ataca a peça;
  - esqueletos sobem escada e o chefe invade a jangada (decisões).
- **Abordagem:** a posição do navio fica travada em relação à jangada enquanto durar.
- **Colisores:** os dos esqueletos não podem empurrar o jogador para fora da borda.
- **Arquivos:**
  - estende `NavioPirata`, `NavioPirataDefinicao` (T3), `LogicaDiretorPiratas`, `PoolPiratas`, `PranchaAbordagem`, `LogicaLootNavio`, `HUD` (barra de chefe);
  - novos `Inimigos/Piratas/EsqueletoPirata.cs`, `PirataChefe.cs` e `Core/Inimigos/LogicaCaminhoPlataforma.cs`.
- **Pronto quando:** o encontro completo roda no S24 FE a 60 fps, com 4 esqueletos + chefe, e o bot da prova vence sem travar.
- **Prova:**
  - `CaminhoPlataformaTestes` (caminho com peça bloqueando, 0 alocação);
  - `provar-esqueletos.ps1` (novo, Play): as 4 fases, chefe derrotado pelo bot, pool limpo no fim;
  - `medir-lixo -Combate`;
  - **prints antes e depois** da invasão e do chefe (chegada, prancha, luta no convés, barra de chefe, saque);
  - S24 FE com `gerar-apk -EstresseNavio 3`.
- **Impacto estimado (o maior risco do plano):**
  - ~30 mil triângulos animados (5 × ~5–6 mil);
  - +5 a 10 chamadas;
  - skinning na CPU +0,5 a 1,0 ms;
  - memória +6 a 10 MB (malhas e clipes Rig_Medium).
  - Plano B se passar do orçamento: 3 esqueletos e acessórios escondidos.
- **Quem faz:**
  - Codex: `LogicaCaminhoPlataforma` e a máquina de estados;
  - Claude Code: integração, provas, HUD;
  - Antigravity: paleta pirata, acessórios, Animator e efeitos.
- **Modelos reservados que entram:**
  - Skeletons: `Skeleton_Warrior`, `Skeleton_Rogue`, `Skeleton_Minion`, `Skeleton_Blade`, `Skeleton_Crossbow`, `Skeleton_Arrow*`, `Skeleton_Quiver`, `Skeleton_Shield_*`, `Skeleton_Axe`;
  - Fantasy Weapons: `halberd`;
  - Adventurers: `shield_*`, `axe_2handed`;
  - Character Animations: `Rig_Medium_CombatMelee`, `Rig_Medium_CombatRanged`, `Rig_Medium_Special`, `Rig_Medium_MovementAdvanced`.

### FASE 3 — Imersão e acessibilidade

#### V3-01 — Música (B10) · M
- **`ControladorMusica`** com 2 AudioSource em crossfade de 2–3 s. Estados: CalmoDia, CalmoNoite, Ilha, Perigo, Chefe, Final.
- **Faixas** de 60–90 s em Vorbis, com Load Type = Streaming.
- **Silêncios** de 2–3 min no mar calmo, só com mar e vento.
- **Volume** da música em ~50–60% do volume dos efeitos.
- **Licença:** pacote comercial livre de royalties ou CC0/CC BY 4.0 (nunca NC ou ND), registrado no `CREDITOS.md`. Evitar música de IA com termos de uso ambíguos.
- **Arquivos:** estende `SistemaAudio` (volume Música separado) e `MontarAudio`; novos `Audio/ControladorMusica.cs` e `TrilhaDefinicao`.
- **Pronto quando:** as trocas de estado são suaves, sem corte, e a música toca nos 6 estados.
- **Prova:** `MusicaTestes` (Streaming, licença registrada, APK +≤ 15 MB); `AudioTestes` estendido.
- **Impacto:** CPU +0,2–0,3 ms (decodificar o stream); memória +1–2 MB; APK +8–15 MB.
- **Quem faz:** Claude Code. **Decisão do Arthur antes:** pacote pago × curadoria CC0/CC BY.

#### V3-02 — História costurando os 5 atos (B8) · M
- **3 camadas que nunca travam o controle:**
  1. O ambiente das ilhas (acampamentos, ferramentas largadas, marcas de luta).
  2. 15–20 bilhetes curtos (3–4 linhas, 3–4 por ato), salvos no diário.
  3. Transmissões curtas de rádio do Farol (estática + legenda no topo, sem vozes gravadas).
- **Uma linha narrativa por ato**, registrada no diário. Cada bilhete-chave dá uma pista do próximo passo, sem tom de tutorial.
- **Arquivos:** estende o diário da HUD, `Colecionavel` (bilhete é um colecionável que se lê), `DiretorFinal`; novos `BilheteDefinicao`, `Core/Historia/LogicaHistoria.cs`, `Mundo/RadioFarol.cs`.
- **Pronto quando:** dá para ir do começo ao fim entendendo o porquê, com 1 linha por ato no diário.
- **Prova:** `HistoriaTestes` (todos os bilhetes com chave pt-BR, 3–4 por ato, nenhum bilhete inalcançável); `provar-final` verde.
- **Impacto:** desprezível.
- **Quem faz:**
  - Claude Code: texto (dono do pt-BR), lógica;
  - Antigravity: cenários de história nas ilhas.
- **Modelos reservados que entram:**
  - RPG Tools: `journal_open`, `journal_closed`, `map_empty`;
  - Halloween Bits: `grave_*`, `gravestone`, `gravemarker_*`, `plaque*`, `shrine*`, `crypt`, `coffin`;
  - Adventurers: o náufrago sentado (`Rogue` ou `Barbarian` sem acessórios, `Sit_Floor_Idle`) e o pessoal do resgate no final (`Waving`, `Cheering`);
  - Character Animations: `Rig_Medium_Simulation`.
- **Decisão do Arthur antes:** o tom da história (sugestão: aventura com mistério — piratas-esqueleto + o segredo do Farol).

#### V3-03 — Mar vivo entre as ilhas (B9) · M
- **Elementos:**
  - baleias e cardumes passando a 60–90 m, com animação no shader e um jato d'água simples;
  - balsas abandonadas e recifes rasos com 1 baú (paradas de 2 min);
  - aves bicando a horta (o espantalho resolve) e uma que rouba comida da grelha;
  - neblina ao amanhecer e marés de destroços;
  - barcos à deriva, campos de destroços grandes, garrafas com mensagem (que podem trazer bilhetes da V3-02).
- **Ritmo:** 1 acontecimento a cada 4–6 min no mar aberto, pedido ao `DiretorEncontros` (orçamento de tensão da V2-01).
- **Desempenho:** peixes e aves numa malha instanciada com movimento no shader. Nada de Animator por bicho.
- **Arquivos:** estende `DiretorEncontros`, `GeradorEntulho` (marés de destroços), `Tempestade`/`CicloDia` (neblina); novos `Mundo/MarVivo/DiretorMarVivo.cs` (fala pelo `DiretorEncontros`), `VidaMarinhaInstanciada.cs`, shader de cardume.
- **Pronto quando:** em 30 min de mar aberto acontecem 5–7 coisas diferentes, sem nunca duas ao mesmo tempo, a 60 fps.
- **Prova:** `MarVivoTestes` (ritmo e orçamento); **prints antes e depois** (cardume, baleia, aves, balsa, neblina); S24 FE com `gerar-apk -EstresseMarVivo` (novo); `medir-lixo`.
- **Impacto:** cardume + aves: 2–3 chamadas instanciadas, GPU +0,3 a 0,6 ms; baleia +1 chamada; memória +3–5 MB.
- **Quem faz:**
  - Antigravity: shaders, modelos e efeitos;
  - Claude Code: diretor e provas.
- **Modelos reservados que entram:** Medieval Hexagon `waterlily_*`, `waterplant_*` (recifes rasos); Halloween Bits e Medieval Hexagon `barrel`, `crate_*` (balsas abandonadas).

#### V3-04 — Dificuldade (B11) · M
As configurações de conforto já estão na V1-05.
- **Dificuldades** por multiplicadores do `Balanceamento`:
  - **Tranquilo:** fome e sede 50% mais lentas, metade do dano, sem perda de itens;
  - **Normal:** curva padrão;
  - **Difícil:** dano +35%, calor e fome mais duros, encontros mais frequentes, perda parcial da mochila ao desmaiar.
  - Pode trocar entre Tranquilo e Normal no meio do save (decisão).
- **Configurações que ficaram aqui:** vibração, qualidade Auto/Baixo/Médio/Alto, trava de 30 ou 60 fps e volume da Música (junto com a V3-01).
- **Arquivos:** estende `Balanceamento`, `EntradaJogador`, `GerenciadorQualidade` (perfil manual) e o `Configuracoes` da V1-05; novo `LogicaDificuldade.cs`.
- **Pronto quando:** cada dificuldade muda os números previstos, a troca no meio do save funciona, e o save guarda a dificuldade escolhida.
- **Prova:** `DificuldadeTestes`, `ConfiguracoesTestes` estendido; simulador da campanha nas 3 dificuldades.
- **Impacto:** nenhum (a trava de 30 fps ainda economiza bateria).
- **Quem faz:**
  - Claude Code: lógica, entrada e testes;
  - Antigravity: opções novas na tela de configurações.

#### V3-05 — Água e nado, parte 2 (P2, pedido antigo do Arthur) · G
Referência: `Arte/Referencias/delta-force-agua` (clima e recursos; nada é copiado). Continua o A3 e o A8-07.
- **Entra:**
  - **transparência com profundidade:** textura opaca da câmera em meia resolução, só no Alto; perto dá para ver o que está embaixo, longe some em azul-esverdeado, e o vermelho some primeiro;
  - **reflexos:** céu + sonda de reflexo da jangada e da ilha, esticados e mexidos pelas marolas;
  - **respingos e espuma nas bordas** (jangada, ilhas e navios), com a faixa molhada e escura na altura da água;
  - **braçadas melhores:** alternadas, com a câmera no ritmo, respeitando a opção de desligar o balanço (V1-05).
- **O que cada perfil tem:**

| Recurso | Baixo | Médio | Alto |
|---|---|---|---|
| Transparência com profundidade | cor por profundidade, sem textura opaca | cor por profundidade, sem textura opaca | textura opaca em meia resolução |
| Reflexo do céu | cor simples | sim | sim |
| Sonda de reflexo (jangada e ilha) | não | não | sim, atualizada aos poucos (1 face por quadro) |
| Respingos e espuma nas bordas | faixa simples no shader | faixa + partículas pela metade | completo |
| Feixes de luz e poeira debaixo d'água (A8-07) | não | sim | sim |
| Braçadas | iguais nos três perfis | iguais | iguais |

- **Arquivos:** estende `Oceano.shader`, `LinhaDagua.shader`, `FundoSubmerso.shader`, `EmbaixoDagua`, `Respingos`, `AnimacaoMao`/`BracosPrimeiraPessoa` e `ConfigurarQualidade` (URP_Alto); novo `Mundo/SondaReflexoJangada.cs`. A fórmula das ondas não muda.
- **Pronto quando:** os prints lado a lado com os 6 quadros da referência são aprovados na revisão visual, e o portão de desempenho da fase passa.
- **Prova:**
  - **prints antes e depois e prints lado a lado com a referência**, na mesma altura e no mesmo ângulo, nos três perfis;
  - testes das contas puras (absorção, espuma, fase da braçada);
  - S24 FE: medição com e sem cada recurso, para saber o custo de cada um.
- **Impacto estimado:** GPU +0,5 a 1,0 ms no Alto e ≈ 0 no Baixo; memória +4 a 6 MB (textura em meia resolução + sonda).
- **Quem faz:**
  - Antigravity: shaders e efeitos;
  - Claude Code: integração, perfis e provas;
  - Codex: conta das braçadas, se houver janela.

### FASE 4 — Acabamento comercial (B12, parte 1) · M
- **Nome do jogo:** decisão do Arthur, sem "Raft" no nome nem no ícone.
- **Primeira impressão:** tela inicial com a jangada ao vivo no mar, entrando no jogo sem corte seco. Os primeiros 15 minutos ensinam pelo cenário.
- **Inglês e espanhol** pela tabela de textos (`en.json`, `es.json`) e conferência de glifos (ñ, ¿, ¡) no atlas da fonte.
- **Telemetria local** do tempo por ato (reaproveita o log de marcos da V2-01) e **relatório de crashes** (Android Vitals; Crashlytics só se o Arthur quiser).
- **Teste num celular intermediário** (4–6 GB de RAM) para definir o mínimo anunciado (perfil Baixo).
- **Teste com pessoas que nunca jogaram** (C3-14, ainda aberto).
- **Prova:** `TextosTestes` (toda chave nas 3 línguas, glifos no atlas); **prints antes e depois** da tela inicial e `fotografar` em inglês e espanhol; `desempenho.ps1` no celular intermediário.
- **Quem faz:** Claude Code (textos, telemetria); Antigravity (tela inicial).

### FASE 5 — Cooperativo com rede (B1, parte 2) · G
- **Pilha:** Netcode for GameObjects + Unity Transport + Relay/Lobby. Sala por código entre amigos (decisão); o resto se decide nesta fase.
- **Sincronização:**
  - o host manda no relógio das ondas, na jangada e nos navios (10–15 Hz com interpolação);
  - os clientes calculam as ondas localmente (a fórmula é a mesma);
  - jogador em plataforma envia o Id da plataforma + as coordenadas locais.
- **Save:** fica no host, com o inventário de cada amigo por Id (já preparado no v4).
- **Saída do host:** sem migração. Auto-save e aviso aos amigos.
- **Entulho:** por semente determinística + eventos de coleta por Id. Nunca um NetworkObject por entulho.
- **Celular:** tolerância de 15–20 s quando o host minimiza o app.
- **Amigos vistos em 3ª pessoa:** personagens do Adventurers sem acessórios de fantasia, com a paleta repintada como roupa de náufrago.
- **Preços do Relay e do Lobby:** conferir na página da Unity ao ativar.
- **Prova:** testes das regras do host (Core); sessão de 2 instâncias no PC (ferramenta para isso: perguntar ao Arthur antes de instalar); 2 celulares na mesma sala por 20 min a 60 fps.
- **Impacto:** CPU +1–2 ms (rede e interpolação); memória +10–15 MB; 3 amigos visíveis ≈ +20 mil triângulos animados.
- **Quem faz:** Codex (camada de rede), Claude Code (integração e provas), Antigravity (amigos e animações).
- **Modelos reservados que entram:**
  - Adventurers: `Rogue`, `Ranger`, `Rogue_Hooded`, `Barbarian`, `Knight`, `Mage` (sem acessórios);
  - Character Animations: `Rig_Medium_Tools` (pescar, cortar, martelar), `Rig_Medium_Simulation` (deitar na rede, acenar), `Rig_Medium_General`, `Rig_Medium_MovementBasic`.

### FASE 6 — Publicação (B12, parte 2) · M
- **Google Play Games** (save na nuvem + conquistas) já na versão 1.0.
- **Requisitos da Google Play citados pelo Gemini:**
  - teste fechado com 12+ testadores por 14 dias (recrutar 18–20);
  - AAB com a API alvo exigida e páginas de 16 KB;
  - IARC, Segurança de Dados e política de privacidade.
- **CONFERIR nas páginas oficiais na época do lançamento**, porque essas regras mudam.
- **Modelo de venda:** decisão do Arthur. O Gemini sugere demo grátis (Ato 1) + desbloqueio único; o Ato 1 já é pensado para funcionar como demo.
- **Quem faz:** Claude Code (build AAB, Play Games); Arthur (conta, ficha da loja, testadores).

---

## 5. Divisão Claude Code × Antigravity (× Codex) sem conflito

Mesma regra da rodada de melhorias: **cada arquivo tem um dono por vez**. Em fases grandes, o Arthur pode abrir mais janelas, cada uma com lista fechada de arquivos e um contrato comum (como no Bloco A).

| Quem | Território |
|---|---|
| **Claude Code** | `Core/` (inclusive `EstadoJogo.cs` e o save v4), `pt-BR.json` e as outras línguas, `Jogador/`, `Combate/`, `Qualidade/`, `Audio/`, `HUD.cs`/`HUD.Base.cs`/`HUD.Faixas.cs`, `Jogo.Testes/`, ferramentas `.ps1`, integração, provas, medições e commits |
| **Antigravity** | Arte e cena: `Shaders/`, `Editor/Montar*` (ilhas, navios, efeitos, tema da interface), `GerarTerreno*`, `ferramentas/blender/`, painéis de interface novos (mochila/baú, construção, configurações, tela inicial), modelos, paletas, Animator |
| **Codex** (janelas extras) | Lógica pesada com lista fechada: `LogicaConstrucao3D`, `LogicaCaminhoPlataforma` + máquina de estados dos esqueletos, simulador de campanha, camada de rede |

**Arquivos que viram ponto de encontro** (um dono por fase, os outros pedem):

| Arquivo | Dono |
|---|---|
| `DadosJangada.cs` | Claude Code |
| `DiretorEncontros.cs` | Claude Code |
| `NavioPirata.cs` | Claude Code (o Antigravity mexe só nos montadores) |
| `CombinadorMalhasJangada.cs` | Antigravity |

---

## 6. Impacto estimado no S24 FE

Base medida em 29/11/2026, depois do Bloco A: **GPU até 10,3 ms**, **memória até 101 MB**, 133 a 274 chamadas de média, com **pico de 470 no Navio T2**. As chamadas são alerta, não limite.

| Fase | GPU | CPU | Chamadas | Memória | APK | Risco |
|---|---|---|---|---|---|---|
| V1-01 Registro de jogadores | 0 | ≈ 0 | 0 | 0 | 0 | baixo |
| V1-02 Construção 3D (casa de 3 andares 12×12) | +1,0 a 1,5 ms | +0,3 ms ao reconstruir um setor | +40 a 80 | +10 a 20 MB | +1 MB | **médio** |
| V1-03 Mochila e baús · V1-05 Configurações | 0 | ≈ 0 | +2 por baú | ≈ 0 | ≈ 0 | baixo |
| V2-02 Navegação | 0 | ≈ 0 | +3 (leme, motor) | ≈ 0 | ≈ 0 | baixo |
| V2-03 Tubarões (2) | +0,1 ms | +0,2 ms | +1 | +1 MB | ≈ 0 | baixo |
| V2-04 Esqueletos + chefe | +0,5 a 0,8 ms | +0,5 a 1,0 ms | +5 a 10 | +6 a 10 MB | +3 MB | **alto** |
| V3-01 Música | 0 | +0,2 a 0,3 ms | 0 | +1 a 2 MB | +8 a 15 MB | baixo |
| V3-03 Mar vivo | +0,3 a 0,6 ms | +0,1 ms | +3 a 4 | +3 a 5 MB | +2 MB | médio |
| V3-05 Água e nado, parte 2 (só no Alto) | +0,5 a 1,0 ms | ≈ 0 | +2 a 4 | +4 a 6 MB | +1 MB | médio |
| V5 Cooperativo (4 jogadores) | +0,5 ms | +1 a 2 ms | +10 | +10 a 15 MB | +5 MB | **alto** |

**A soma passa do teto.** Sem contar a V3-05, as estimativas somam **+2,4 a +3,5 ms**. Sobre os 10,3 ms de hoje, isso dá **12,7 a 13,8 ms**, acima dos 11,5 ms. Com a V3-05 no Alto, a conta vai a **13,2 a 14,8 ms**. Nem tudo aparece na tela ao mesmo tempo, então essa soma é o pior caso no papel. Quem decide é a medição.

### Portão de desempenho no fim de cada fase (P1)

**Regra: o pior caso tem que ficar em ≤ 11,0 ms de GPU no S24 FE. Se passar, a fase só fecha depois de recuperar a folga.**

- **O que se mede:** as 4 ilhas, o Navio T2 (e o T3, quando existir), a cena de estresse e a cena mais pesada criada na fase. São 2 min por cena no perfil Alto. O número vai para o NOTAS.md e para o `Capturas/linha-de-base.md`.
- **Alavancas, nesta ordem:**
  1. combinar por material os enfeites estáticos das ilhas;
  2. LOD e distância de corte nos modelos do A7 (camada 8);
  3. menos sobreposição de partículas e transparências;
  4. por último, as alavancas da V2-04: 3 esqueletos em vez de 4 → LOD nos andares de cima da casa → perfil Médio durante a invasão.
- **Folga por fase:** a fase que gastar mais do que a estimativa dela mostra de onde veio a diferença antes de fechar.

**Leitura:** a casa de 3 andares e os esqueletos aparecem juntos, porque a invasão é *na* jangada. Por isso a prova da V2-04 roda com a casa de 3 andares da V1-02 montada. Se passar de 11,0 ms, valem as alavancas do portão, na ordem acima.

---

## 7. Provas automáticas por fase

| Fase | Testes EditMode (`testar.ps1`) | Prova no Play | Celular (S24 FE) |
|---|---|---|---|
| V1-01 | `ArquiteturaTestes`, `RegistroJogadoresTestes` | `provar-combate`, `provar-navio`, `provar-final` | — |
| V1-02 | `Construcao3DTestes` | `provar-construcao.ps1` (novo) + **prints antes e depois da casa** | `-EstresseCasa` (novo) |
| V1-03 | `InventarioV2Testes`, `MigracaoSaveV4Testes` | `medir-lixo` com baú aberto | — |
| V1-04 | saves v3 reais abrindo no v4 | — | 1 save do Arthur migrado |
| V1-05 | `ConfiguracoesTestes`, `HudLayoutTestes` | `fotografar` com configurações extremas | 5 min no modo canhoto |
| V2-01 | `SimulacaoCampanhaTestes`, `EncontrosEspacamentoTestes` | log de marcos no APK de teste | sessão de 30–45 min do Arthur |
| V2-02 | `NavegacaoTestes` | `provar-navegacao.ps1` (novo) + **prints antes e depois da pilotagem** | pilotar 5 min |
| V2-03 | `TubaraoEspecieTestes` | `provar-combate.ps1` (faixas novas) | — |
| V2-04 | `CaminhoPlataformaTestes` | `provar-esqueletos.ps1` (novo), `medir-lixo -Combate` + **prints antes e depois da invasão e do chefe** | `-EstresseNavio 3` com a casa montada |
| V3-01 | `MusicaTestes`, `AudioTestes` | trocas de estado no Play | ouvir no celular |
| V3-02 | `HistoriaTestes` | `provar-final` | — |
| V3-03 | `MarVivoTestes` | `medir-lixo` + **prints antes e depois do mar vivo** | `-EstresseMarVivo` (novo) |
| V3-04 | `DificuldadeTestes`, `ConfiguracoesTestes` | simulador da campanha nas 3 dificuldades | 5 min em cada dificuldade |
| V3-05 | contas puras da água e da braçada | **prints antes e depois + lado a lado com a referência**, nos 3 perfis | custo de cada recurso, ligado e desligado |
| V4 | `TextosTestes` (3 línguas, glifos) | **prints antes e depois da tela inicial** + `fotografar` em en/es | celular intermediário |
| V5 | regras do host (Core) | 2 instâncias no PC | 2 celulares, 20 min |

No fim de **cada fase** entra também o portão de desempenho da seção 6 (pior caso ≤ 11,0 ms no S24 FE).

---

## 8. Modelos reservados do catálogo (A7), fase por fase

A lista completa, modelo por modelo, está em `Arte/Fontes/Pacotes/USO-DOS-MODELOS.md` (coluna "reservado"). Resumo:

| Fase | Pacote → modelos |
|---|---|
| **V1-02 Construção** | RPG Tools: `hammer`, `saw` e Fantasy Weapons: `hammer_A..C` (martelo e serrote na mão, quando esses itens forem criados); Medieval Hexagon: `fence_wood_straight(_gate)`, `fence_stone_straight(_gate)`, `ladder`, `building_scaffolding`, `building_well`, `building_watermill` (decoração); Halloween Bits: `bench`, `lantern_standing`, `lantern_hanging` (decoração livre); RPG Tools: `lantern` |
| **V1-03 Mochila e baús** | Dungeon: baús; RPG Tools: `blueprint`, `blueprint_stacked`, `bucket_metal`, `rope_bundle_A/B`, `nail`, `screw_A/B`, `wrench_A/B` (itens e ícones); RPG Tools: `anvil`, `grindstone`, `tongs` (estações) |
| **V2-01 Campanha** | RPG Tools: `axe`, `pickaxe`; Fantasy Weapons: `axe_A..C`, `bow_B*`, `arrow_B` (ferramentas e armas novas de cada ato, quando esses itens forem criados); pedras, arbustos e árvores dos pacotes de natureza (ilhotas) |
| **V2-02 Navegação** | RPG Tools: `compass_base`; Medieval Hexagon: `building_windmill` (cata-vento) |
| **V2-04 Esqueletos** | Skeletons (todos); Fantasy Weapons: `halberd`, `shield_A..C`, `sword_A..E`, `dagger_A/B`; Adventurers: `shield_*`, `axe_2handed`, `crossbow_2handed`, `arrow_crossbow`; Character Animations: CombatMelee, CombatRanged, Special, MovementAdvanced |
| **V3-02 História** | RPG Tools: `journal_open`, `journal_closed`, `map_empty`; Halloween Bits: `grave_*`, `gravestone`, `gravemarker_*`, `plaque*`, `shrine*`, `crypt`, `coffin`; Adventurers (náufrago e resgate); Character Animations: Simulation |
| **V3-03 Mar vivo** | Medieval Hexagon: `waterlily_*`, `waterplant_*`, `barrel`, `crate_*` (balsas); RPG Tools: `map_rolled` (garrafa com mensagem) |
| **V5 Cooperativo** | Adventurers: os 6 personagens; Character Animations: Tools, Simulation, General, MovementBasic |

---

## 9. Decisões

### Já tomadas (recomendações do Claude do PC; valem salvo se o Arthur mudar)

| Decisão | Valor |
|---|---|
| Tamanho máximo da jangada | 12×12 células, 3 andares |
| Remover peça que segura outras | avisa e derruba em cascata, devolvendo 100% do material |
| Pintura | tinta fabricável simples |
| Fabricar puxando dos baús próximos | sim (6–8 m) |
| Desmaiar | sem perda no Tranquilo e no Normal; perda parcial no Difícil |
| A jangada gira ao virar? | não: orientação fixa, só o rumo muda (o Gemini sugeriu girar; se o Arthur preferir, vale a versão dele) |
| Combustível do motor | óleo da refinaria |
| Rádio | estática + legenda, sem vozes gravadas |
| Esqueletos sobem escada | sim |
| O chefe invade a jangada | sim |
| Controle Bluetooth | **fora** (Arthur, 30/11/2026: "desnecessário"); a recomendação anterior era sim |
| Trocar dificuldade no meio do save | sim, entre Tranquilo e Normal |
| Cooperativo | sala por código entre amigos |
| **Este plano e a ordem das fases** | aprovados em 29/11/2026, com os ajustes P1 a P5 |
| **Configurações da B11** | adiantadas para o fim da fase 1 (V1-05); a dificuldade fica na V3-04 |
| **Portão de desempenho por fase** | pior caso ≤ 11,0 ms de GPU no S24 FE |

### Esperando o Arthur

| Decisão | Até quando |
|---|---|
| Tom da história (sugestão: aventura com mistério — piratas-esqueleto + o segredo do Farol) | antes da V3-02 |
| Música: pacote pago × curadoria CC0/CC BY | antes da V3-01 |
| Nome do jogo | antes da fase 4 |
| Modelo de venda (sugestão do Gemini: demo grátis do Ato 1 + desbloqueio único) | perto do lançamento; o Ato 1 já é feito para servir de demo |
| Ferramenta para testar 2 instâncias no PC (instalar algo) | antes da fase 5 |

---

## 10. Riscos principais

- **Esqueletos + casa de 3 andares + tempestade no mesmo minuto** é o pior caso de GPU e CPU. A prova da V2-04 mede exatamente isso, e o orçamento de tensão (V2-01) impede tempestade pesada durante a invasão.
- **Save v4** mexe em quase tudo. Por isso é uma migração só, com saves reais guardados nos testes.
- **Mochila com limite** pode irritar quem já joga. O Tranquilo pode ter mochila maior, se o Arthur quiser.
- **Duração de 12–18 h** só se sustenta com conteúdo. Se o simulador da V2-01 mostrar buraco, a resposta é conteúdo (ilhota, evento, receita nova), nunca XP mais lento.
- **Co-op no celular** depende do host ficar com o app aberto. A tolerância de 15–20 s e o auto-save reduzem o estrago, mas o teste com 2 celulares é obrigatório antes de anunciar.
