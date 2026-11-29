# GDD — Documento de Design do Jogo

**Versão 1.1 · 22 de novembro de 2026 · escrito pelo Claude a pedido do Arthur, revisado com as críticas técnicas do Codex e do Antigravity (seção 0)**
**Para:** Arthur e as três IAs do terminal (Claude Code, Codex, Antigravity).

> **Status (22/11/2026):** o Arthur mandou começar a **E1** junto com o P7 e as otimizações do P9 (Frente 2 aprovada). As decisões da seção 27 seguem os **padrões recomendados** até ele responder (marcados como provisórios). A **seção 0** (revisão técnica) vale sobre o resto do texto onde houver conflito.

**Como este GDD se encaixa nos outros documentos**

| Documento | Vale para |
|---|---|
| `AGENTS.md` | regras de trabalho (português, papéis, commits, Unity Hub aberto, licenças) |
| `Plano-polimento.md` | a fase de polimento em andamento |
| **`GDD.md` (este)** | **design e arquitetura da expansão.** Onde conflitar com as seções 8 a 11 do `Plano-do-jogo.md` (conteúdo, progressão, história, camadas C3 em diante), **vale o GDD** |
| `Plano-do-jogo.md` | visão geral, direção de arte (seção 4), orçamento técnico (seção 3), som e controles (5 e 6), que continuam valendo |

---

## 0. Revisão técnica v1.1 (vale sobre o resto do texto onde conflitar)

Revisão do Codex e do Antigravity contra o código real, conferida pelo Claude. Cada item corrige uma afirmação do texto abaixo.

**0.1 O que o texto dizia errado sobre o projeto de hoje**
- **Shader:** o `Jogo/Toon` não tem luz extra (pontual), nem emissão, nem lightmap. As qualidades Média e Baixa desligam luzes extras, HDR e bloom.
  - A **tocha** será **uma luz pontual global calculada no próprio `Jogo/Toon`** (posição, cor e raio por `Shader.SetGlobal*`), funcionando igual nos 3 perfis.
  - Cristais e lava usam um shader leve `Jogo/Emissivo`, bonito **sem bloom**.
- **Distâncias de visão:** a câmera vê até 240 m, a neblina fecha em 190 m e o mar tem 200 m de raio. Todas as distâncias do texto foram ajustadas (0.3).
- **Ilha em cena aditiva:**
  - a `OrigemFlutuante` só move a cena ativa, então precisa de **registro de raízes**, e isso não é ajuste leve;
  - o mar (`AguaGlobais`) só recorta **uma** ilha, com raio fixo;
  - objetos **Static** não podem ser movidos, e a ilha muda de lugar.
- **Coisas dadas como prontas que não existem:**
  - não há item martelo; o reparo é pelo **Usar**, gastando tábua;
  - paredes não têm vida;
  - o kit de reviver não existe;
  - fome e sede tiram vida por um caminho próprio (`StatusJogador`), que também precisa passar pelo sistema de dano;
  - o pool **guarda** objetos e não libera memória;
  - a pausa só bloqueia a entrada: fome, sede e mundo continuam.
- **Itens e inventário:**
  - o visual dos itens vem primeiro do prefab por ID (o enum `FormaItem` é a reserva);
  - o inventário é um `Dictionary<string,int>`;
  - a `Entrada` tem pressionar, segurar, soltar e ataque separado, então não basta renomear "Gancho".
- **Assemblies:** `Jogo.Core` fica em `Core/Dados`, e mais `Itens/`, `Qualidade/Logica/` e `Inimigos/Logica/` por `.asmref`. `Partida` e `PoolObjetos` estão no assembly `Jogo`. Lógica pura nova vai em pastas `Logica/` com `.asmref` para `Jogo.Core`.

**0.2 Regras técnicas novas (S24 FE)**
- **Orçamento:** GPU ≤ 11,5 ms deixa só ~3 ms além dos 8,6 ms de hoje. Também valem:
  - CPU ≤ 10 ms;
  - memória do Unity ≤ 150 MB;
  - 20 min sem aquecimento acima de "leve";
  - transparência medida pelo tamanho na tela, não pelo número de sistemas.
  - O atlas da interface e as malhas combinadas da jangada entram já (E0).
- **Carregar ilha sem travar:**
  - colisores simples ou `bakeCollisionMeshes` ligado;
  - shaders aquecidos na abertura;
  - ilha ligada em lotes por quadro;
  - nada de `UnloadUnusedAssets` no meio do jogo;
  - ativação medida separada do carregamento.
- **Cena de ilha "muda":**
  - sem câmera, luz direcional, `Volume`, `EventSystem` ou `RenderSettings` próprios;
  - atmosfera só pela `SobrescritaAmbiente` lida pelo `CicloDia`;
  - sem lightmap: sombra pintada nos vértices.
- **Sem decals:** o círculo de impacto do canhão é um anel simples do pool, colado no piso da jangada ou na altura da onda.
- **Piratas:**
  - 1 material compartilhado e 2 ossos por vértice;
  - sem sombra além de 15 m;
  - `Animator` em `CullUpdateTransforms`;
  - dano e decisões fora dos eventos de animação.
- **Navio:**
  - colisores do convés só com caixas;
  - velas onduladas no shader;
  - quase sem balanço depois de rendido, para a abordagem;
  - ordem fixa a cada quadro: mover a plataforma, depois os passageiros, depois o visual.
- **Save v3:**
  - flags `temNavioAtivo` e `temDropAtivo` (o `JsonUtility` não salva nulo);
  - plataforma do jogador e posição local;
  - temporizadores como contagem regressiva, e `tempoDeJogo` em `double`;
  - receitas já premiadas com XP;
  - começo da janela do teto de XP;
  - medir o salvamento com uma campanha cheia.

**0.3 Distâncias ajustadas à visão real**
- **Ilha liberada:** surge à frente a ~350 m. A cena carrega aos poucos a partir de ~350 m e fica visível a partir de ~190 m. A fumaça e as aves aparecem acima da neblina.
- **Navio:** é avistado a ~200 m (silhueta escura que corta a neblina) e combate a 30–45 m.
- **Avião:** passa a 60–110 m de altura. O sinalizador acerta se a distância horizontal até a rota for menor que 120 m.

**0.4 Contratos**
- `ContextoInteracao` não recebe o `JogadorControle` concreto: recebe capacidades e o item na mão, e devolve um resultado.
- `Dano` leva também quem atacou, para o crédito de XP.
- **Aliados:** Jogador e Jangada não se ferem.
- Eventos são da **partida** (de instância), com inscrição, retirada e limpeza, em vez de estáticos.
- `IPlataforma` precisa de identidade persistente, velocidade herdada e escolha entre pisos sobrepostos. Ela é desenhada só quando o navio existir (E9).

---

## Índice

0. Revisão técnica v1.1 (vale sobre o resto onde conflitar)

**Parte I — O jogo**
1. Visão em uma página
2. O que o jogo já é hoje
3. Loop principal (do minuto à campanha)

**Parte II — Crítica e melhorias das ideias do Arthur**
4. Análise ideia por ideia

**Parte III — Design da expansão**
5. Progressão: níveis e XP
6. Guiar o jogador sem poluir a tela
7. Sistema de biomas e as 4 ilhas
8. Puzzles e itens escondidos
9. Calor
10. Combate unificado
11. Navios piratas: combate, abordagem e saque
12. Aviões, sinalizador e supply drop
13. Kit de Reviver (singleplayer agora, cooperativo depois)
14. Final do jogo
15. Interface da expansão

**Parte IV — Auditoria do projeto atual**
16. O que existe, o que se reaproveita e o que precisa de refatoração

**Parte V — Arquitetura modular**
17. Princípios
18. Módulos, pastas e quem conversa com quem
19. Interfaces e contratos
20. ScriptableObjects (dados)
21. Eventos e ganchos de áudio
22. Save v3
23. Orçamento de desempenho da expansão
24. Convenções de modelos 3D e placeholders

**Parte VI — Roteiro**
25. Fases E0 a E13 (pronto quando, risco de FPS, downloads, quem faz)
26. Lista mestra de downloads
27. Decisões que são do Arthur

---

# Parte I — O jogo

## 1. Visão em uma página

**Ideia.** Sobrevivência em primeira pessoa numa jangada, no mar aberto, para Android. Você puxa entulho com o gancho, transforma em água, comida, ferramentas e uma casa flutuante. Ao ganhar experiência, novas ilhas temáticas aparecem no horizonte, e com elas puzzles, segredos e tesouros. Também surgem navios piratas que atacam a jangada e podem ser saqueados, e aviões que só soltam suprimentos para quem acerta o sinalizador na hora certa. O objetivo final é ser **resgatado**.

**Pilares.**

1. **Sobreviver:** fome, sede, calor, tubarão e piratas. Pressão constante, mas justa.
2. **Construir:** a jangada cresce e se arma (canhão, paredes, estações).
3. **Explorar e resolver:** cada ilha é um pequeno quebra-cabeça com segredos.
4. **Lutar e saquear:** um único sistema de combate serve para tubarão, piratas e navios.
5. **Ser visto:** os aviões e o sinalizador criam momentos de tensão e recompensa.

**Celular primeiro.**
- Sessões de 5 a 20 minutos rendem progresso.
- Botões contextuais, sem encher a tela.
- 60 fps no Galaxy S24 FE.
- Save automático e jogo offline.

**Duração alvo:** campanha de 12 a 18 horas até o resgate, depois modo livre.

## 2. O que o jogo já é hoje

Estes sistemas estão funcionando, testados no editor e no S24 FE:

- **Mar:** ondas sincronizadas entre shader e C#, céu com nuvens, dia e noite de 12 minutos, tempestade, embaixo d'água.
- **Jangada:** grade de 1,5 m, fundações, paredes nas bordas, estações (purificador, grelha, horta, rede de coleta, vela com vento, cama), flutuação por amostras da onda.
- **Jogador:** anda nas coordenadas da jangada (sem física escorregando), nada, sobe pela borda, ferramentas (gancho, vara, lança), pesca.
- **Sobrevivência:**
  - fome cai 5 por minuto e sede 7 por minuto;
  - a vida cai quando alguma barra zera;
  - ao desmaiar, acorda na cama.
- **Tubarão:** circula, morde a fundação da borda, caça quem nada, foge após 3 golpes, morre, solta carne e renasce.
- **Uma ilha** com recursos (cocos, peças de motor), que reaparece à frente se a jangada passar direto.
- **Save v2:** 3 espaços, `.bak` e migração.
- **Infraestrutura:** textos em tabela pt-BR, origem flutuante, qualidade automática, medidor de fps, fotógrafo automático, cena de estresse, 67 testes automáticos.

## 3. Loop principal

**Micro (segundos a minutos).** Gancho → material → fabricar e construir → beber e comer → defender a jangada do tubarão.

**Médio (uma sessão de 10 a 20 minutos).**
1. Aparece um objetivo: uma ilha nova na bússola, um navio no horizonte ou o ronco de um avião.
2. Você se prepara: água, comida, arma, munição de sinalizador.
3. Você executa: explora e resolve o puzzle, vence e saqueia o navio, ou acerta o avião.
4. Você ganha recompensa: blueprint, recurso exclusivo, munição, kit e XP.
5. Você melhora a jangada e o equipamento.

**Longo (a campanha).** O nível sobe e libera a próxima ilha, ameaças mais fortes e aviões maiores, até o final.

**Como as atividades se alimentam (o coração do loop):**

| Atividade | Dá | Precisa de |
|---|---|---|
| Gancho e pesca | materiais básicos, comida, pouco XP | nada |
| Ilhas e puzzles | **blueprints** (armas, tocha, oxigênio, roupa térmica), recursos exclusivos, muito XP | preparo (água, luz, equipamento) |
| Navios piratas | **munição do sinalizador**, metal, tecido, blueprints de combate, XP | armas melhores (vindas das ilhas) |
| Aviões | **comida boa, água limpa, kit de reviver**, bônus raros, XP | munição do sinalizador (vinda dos piratas e das ilhas) |
| Combate | segurança, carne, saque | armas e munição |

Cada atividade pede o que a outra dá. É isso que faz o jogador querer "só mais um pouco".

---

# Parte II — Crítica e melhorias das ideias do Arthur

## 4. Análise ideia por ideia

**4.1 Níveis e XP: boa ideia, com dois cuidados.**
- **Risco de grind.** Se puxar entulho dá XP sem limite, o jogo vira "ficar parado puxando tábua".
  - **Melhoria:** ações repetitivas dão pouco XP e têm teto por janela de tempo.
  - A maior parte do XP vem de **descobertas e marcos**: primeira vez de cada receita, ilha nova, puzzle, colecionável, navio, avião.
- **Risco de travar de forma artificial.** "Precisa ser nível 8" sozinho parece arbitrário.
  - **Melhoria (híbrido):** o nível **revela** a próxima ilha (ela aparece na bússola e no horizonte), mas entrar nela de verdade pede **preparo técnico**. Exemplos: tocha para a caverna, oxigênio para a ilha pirata, roupa térmica para o vulcão.
  - Assim o nível dá ritmo, e o equipamento dá sentido.

**4.2 Quatro ilhas temáticas data-driven: ótima.** Duas correções técnicas:
- **"Gerador de ilhas" não existe ainda.** Hoje há um gerador de terreno que roda **no editor** para uma única ilha, mais a lógica de reposicionar essa ilha à frente. Será preciso criar o sistema de biomas e o carregamento sob demanda (seção 7).
- **"Sistema de calor" também não existe.** Será criado como sistema pequeno (seção 9).

**4.3 Puzzles modulares (gatilho → condição → recompensa): excelente arquitetura.**
- **Melhoria:** a lógica fica em C# puro e testável, e o estado é salvo por ID. Os puzzles usam o botão **Usar** que já existe.
- **Cuidado de design:** puzzles leves e legíveis no celular (5 a 10 minutos cada). Nada de pixel-hunting: itens escondidos têm um **brilho sutil** visível de perto.

**4.4 Navios piratas com combate e saque: a ideia mais divertida, e também a mais arriscada.** Personagens humanos animados andando num convés que balança é o item mais caro em tempo e desempenho de todo o plano.
- **Melhoria (fatiar):**
  - **Tier 1:** o navio é o inimigo. Canhões com aviso, pontos fracos (canhões, mastro, leme), rendição, abordagem e saque. Sem tripulação humana lutando.
  - **Tier 2:** piratas no convés atirando de longe (animações simples, sem andar muito).
  - **Tier 3:** abordagem, com 1 ou 2 piratas pulando na jangada para luta corpo a corpo.
- Assim a parte divertida (canhão, rendição, saque) chega cedo, e o caro chega por último.

**4.5 Aviões + sinalizador + supply drop: ótimo "momento".** Barato de fazer e muito recompensador.
- **Melhoria:** a munição do sinalizador é **escassa** e vem de piratas, puzzles e dos próprios drops. Isso liga os sistemas.
- **Melhoria:** a regra de acerto é uma conta simples e testável (seção 12), não física complicada.

**4.6 Kit de Reviver Amigo.**
- **Solução:** no singleplayer ele funciona como **"segunda chance"**. Se a vida zerar com um kit na mochila, você se levanta na hora com 50% de vida, no mesmo lugar e sem perder nada, e o kit é gasto.
- No código, ele **será** um item com o efeito "reviver" aplicado sobre um **alvo revivível** (ainda não existe; o desmaio de hoje volta à cama ou, sem cama, a uma fundação). O cooperativo depois só adiciona "outro jogador caído" como alvo, sem reescrever nada (seção 13).

**4.7 Regras globais do Arthur.** Todas foram incorporadas:
- nada de arte por código: só prefabs com placeholder simples e substituível (seção 24);
- save local já previsto (seção 22);
- embarque sem bugs de física: plataforma móvel em coordenadas locais (seção 11.5);
- HUD limpo com botões contextuais (seção 15);
- ganchos de áudio (seção 21).

**4.8 Proposta extra: um final de verdade.** A expansão não tinha fim. Proposta: a recompensa final do vulcão permite fabricar o **Farol de Resgate**. Ligado na jangada, ele chama o avião de carga, e o resgate acontece. Isso costura as ilhas, os aviões e a ideia antiga do Farol (seção 14). É uma decisão do Arthur.

---

# Parte III — Design da expansão

## 5. Progressão: níveis e XP

**Curva (inicial, ajustável no ScriptableObject):**
- Para passar do nível *n* ao *n+1*: **60 + 100·n XP** (calibrado no M6-01, 29/11/2026; antes 80 + 40·n, que dava o nível 20 em 3–5 h na simulação).
- Nível máximo: 20. Total até o 20: 20.140 XP.
- Alvo: chegar ao 20 entre 12 e 18 horas de jogo.

**Fontes de XP:**

| Ação | XP | Limite contra grind |
|---|---|---|
| Item puxado pelo gancho ou rede | 1 | no máx. 60 XP a cada 10 min |
| Peixe pescado | 3 | no máx. 45 XP a cada 10 min |
| Fabricar uma receita **pela primeira vez** | 20 | uma vez por receita |
| Construir uma peça | 2 | no máx. 40 XP a cada 10 min |
| Espantar o tubarão / matar o tubarão | 25 / 60 | espantar: no máx. 50 XP a cada 10 min (M6-01) |
| Descobrir uma ilha (pisar nela) | 100 | uma vez por ilha |
| Resolver um puzzle | 75 a 200 (definido no puzzle) | uma vez por puzzle |
| Achar um colecionável | 30 | uma vez por item |
| Derrotar ou render um navio (tier 1/2/3) | 150 / 250 / 400 | — |
| Saquear um navio por completo | 50 | — |
| Fazer um avião soltar o drop (tier 1/2/3) | 80 / 120 / 160 | — |

**Desbloqueios por nível (rascunho):**

| Nível | Desbloqueia |
|---|---|
| 1 | começo do jogo |
| 3 | **Ilha Savana** surge no horizonte |
| 5 | **Avião tier 1** (monomotor) passa a aparecer |
| 6 | **Piratas tier 1** (só o navio com canhões) |
| 8 | **Ilha Caverna** (entrar exige tocha) |
| 10 | **Avião tier 2** (bimotor) |
| 11 | **Piratas tier 2** (atiradores no convés) |
| 13 | **Ilha Pirata** (mergulho exige oxigênio e nadadeiras) |
| 15 | **Avião tier 3** (cargueiro) |
| 16 | **Piratas tier 3** (abordagem) |
| 18 | **Ilha Vulcão** (exige roupa térmica e água) |
| 20 | Farol de Resgate pode ser ligado → final |

**Pré-requisitos técnicos (o "preparo"):**

| Ilha | Precisa | De onde vem |
|---|---|---|
| Savana | nada especial (calor moderado: leve água) | — |
| Caverna | **tocha** | blueprint no puzzle da Savana |
| Pirata | **oxigênio + nadadeiras** | blueprints na Caverna; metal da Caverna |
| Vulcão | **roupa térmica + 3 garrafas de água** | blueprint no cofre do capitão (Ilha Pirata) |

**Feedback de nível:** número pequeno ao lado do status, barra fininha de XP embaixo dele, e faixa curta "Nível 8!" com o que foi liberado (2 s). Nada fixo e grande na tela.

## 6. Guiar o jogador sem poluir a tela

1. **Bússola que só aparece quando precisa:** uma faixa fina no topo central, visível **apenas** quando existe um alvo ativo (ilha liberada e não visitada, navio, avião, drop). Ela mostra de 1 a 3 ícones pequenos com a distância aproximada e some quando não há alvo.
2. **Pistas no horizonte (sem interface):**
   - coluna de fumaça e aves circulando sobre a ilha liberada;
   - de noite, uma luz fraca;
   - velas escuras do navio pirata visíveis de longe (modelo simplificado na distância);
   - fumaça colorida do supply drop.
3. **Áudio direcional:** ronco do avião e sino do navio vêm da direção certa. Junto, uma setinha na borda da tela por 3 segundos.
4. **Diário:** o menu de pausa ganha a aba "Mapa e diário", com as ilhas descobertas, "colecionáveis 4/7" e pistas lidas. Não é tutorial, é registro.

## 7. Sistema de biomas e as 4 ilhas

### 7.1 Como funciona
- **`BiomaDefinicao` (ScriptableObject)** com:
  - identificação: id, nome, nível mínimo, pré-requisitos;
  - **cena da ilha** (aditiva);
  - visual: paleta de céu, neblina e luz para quando o jogador está nela (mistura suave com o `PaletaCeu` atual);
  - conteúdo: tabela de recursos, nível de calor, lista de puzzles e colecionáveis, música, criaturas.
- **Uma ilha temática carregada por vez:**
  - cada ilha é uma **cena aditiva** (`Ilha_Savana.unity` etc.);
  - o `SistemaIlhas` carrega de forma assíncrona quando a jangada chega a ~700 m;
  - descarrega quando passa de ~1.000 m e o jogador não está nela;
  - a raiz da cena se registra na **origem flutuante**.
- **Onde a ilha aparece:** ao ser liberada, ela é posicionada **à frente na rota** da jangada, a ~500 m, reaproveitando a lógica que existe hoje. A posição fica salva.
  - Se o jogador passar direto e se afastar demais, ela é reposicionada à frente de novo, sem perder o progresso dos puzzles.
  - Assim ninguém precisa de motor para chegar.
- **Ilhas comuns:** a ilha de coqueiros atual vira o bioma "Comum", com recursos básicos, e continua aparecendo entre as temáticas.

### 7.2 As 4 ilhas

**Ilha Savana (início, nível 3)**
- **Visual:** terreno seco e dourado, baobás e árvores secas, capim alto balançando, pedras com totens.
- **Calor:** moderado (sede +30% ao sol). Sombra das árvores alivia.
- **Recursos exclusivos:** madeira seca resistente, fibra (para corda forte e arco), frutas secas.
- **Puzzles:**
  - **"Os três totens":** achar 3 pedras-símbolo espalhadas e encaixar nos totens na ordem mostrada numa pintura rupestre. Recompensa: blueprint da tocha + XP.
  - **"Baú enterrado":** pistas em marcas nas árvores levam até um monte de terra (Usar com a pá). Recompensa: **pistola sinalizadora + 2 cartuchos**.
- **Colecionáveis:** 5 (pistas e artefatos).

**Ilha Caverna (intermediária, nível 8)**
- **Visual:** ilha rochosa, entrada de caverna escura, cristais e cogumelos que brilham.
- **Luz:** a **tocha** é a única luz em tempo real no escuro, com um raio limitado. Cristais e cogumelos são emissivos, sem luz real.
- **Recursos:** minério de ferro e cobre, pedra, cogumelos (comida), salitre (para pólvora).
- **Puzzles:**
  - **"Braseiros":** acender 4 braseiros com a tocha na ordem certa (a ordem aparece no reflexo da água). Abre o portão.
  - **"Engrenagens":** achar 2 engrenagens escondidas e colocar no mecanismo. Ergue a ponte.
  - Recompensas: blueprints de **oxigênio, nadadeiras e espada de sucata**; receita de **cartucho de sinalizador** (pólvora = carvão + salitre).
- **Colecionáveis:** 6.

**Ilha Pirata (avançada, nível 13)**
- **Visual:** navio naufragado tombado na praia, ruínas de forte costeiro, baía rasa com destroços submersos.
- **Recursos:** sucata rara, tecido, pólvora, munição, mapas.
- **Puzzles:**
  - **"O mapa rasgado":** 3 pedaços de mapa (um submerso) mostram onde ficam as 3 alavancas.
  - **"O cofre do capitão":** combinação de 3 alavancas cuja ordem está no diário do capitão. Recompensa: blueprint da **roupa térmica**, **besta**, ouro (decoração ou troféu).
- **Colecionáveis:** 7.

**Ilha Vulcão (final, nível 18)**
- **Visual:** rocha vulcânica escura, fumaça e cinzas leves, rios de lava (emissivos e animados no shader, sem partícula pesada).
- **Calor:** extremo. Sem roupa térmica, você toma dano. Água acaba rápido.
- **Recursos:** obsidiana e titânio (ferramentas e armas finais).
- **Puzzles:**
  - **"As válvulas":** fechar válvulas de vapor para abrir uma rota segura entre a lava (o calor muda conforme as válvulas).
  - **"Os selos antigos":** 3 selos ativados com artefatos das ilhas anteriores. Recompensa final: **Núcleo do Farol**.
- **Colecionáveis:** 5.

## 8. Puzzles e itens escondidos

### 8.1 Peças (componentes nas cenas das ilhas)

| Tipo | Componente | Estado | Interação |
|---|---|---|---|
| Alavanca | `GatilhoAlavanca` | ligado / desligado | Usar |
| Placa de pressão | `GatilhoPlaca` | pisada / livre | pisar (jogador ou objeto pesado) |
| Braseiro / tocha | `GatilhoBraseiro` | aceso / apagado | Usar com tocha na mão |
| Símbolo giratório | `GatilhoSimbolo` | posição 0..N | Usar (gira) |
| Fechadura | `GatilhoFechadura` | aberta / fechada | Usar com a chave certa |
| Encaixe | `GatilhoEncaixe` | vazio / com item X | Usar com o item |
| Área | `GatilhoArea` | dentro / fora | entrar |

### 8.2 Controlador
O `ControladorPuzzle` fica na raiz do puzzle e tem:
- um **ID estável** (`savana/totens`);
- uma lista de **Condições**:
  - **Todas:** todos os gatilhos no estado alvo;
  - **Qualquer:** pelo menos um;
  - **Sequência:** ativados nesta ordem; se errar, reinicia;
  - **Combinação:** valores exatos;
- uma lista de **Recompensas**: abrir porta (animação), abrir baú, dar item, dar blueprint, dar XP, ativar objeto, tocar evento de áudio.
- A lógica de condição é uma **classe C# pura** (`LogicaPuzzle`), testada no EditMode.

### 8.3 Itens escondidos (colecionáveis)
- O componente `Colecionavel` tem um ID e um tipo: pista (texto no diário), chave, artefato (vira decoração ou troféu na jangada), blueprint ou recurso exclusivo.
- Brilho sutil a até ~6 m de distância, para não exigir pixel-hunting no celular.
- O progresso por ilha ("4/7") é salvo e aparece no diário.

### 8.4 Regras
- Todo puzzle se resolve com **Usar**, pisar ou entrar, sem botões novos.
- **Pistas ficam no mundo** (pinturas, reflexos, diários). Nada de tutorial.
- Tempo alvo: 5 a 10 minutos por puzzle.

## 9. Calor

- **`ZonaCalor`** (volume na cena) com nível de 0 a 3. O `SistemaCalor` pega o maior nível em que o jogador está.

| Nível | Efeito sem proteção | Proteção |
|---|---|---|
| 0 | nenhum | — |
| 1 (Savana, sol) | sede ×1,3 | sombra, chapéu |
| 2 (Savana ao meio-dia, Pirata) | sede ×1,6 | sombra, chapéu |
| 3 (Vulcão) | sede ×2,5 + **dano 2/s** | roupa térmica (sem dano, sede ×1,5) |

- **Interface:** um ícone de termômetro pequeno aparece ao lado do status **só** quando o nível é 1 ou mais, e pulsa no nível 3. Nenhuma barra nova.
- **Configuração:** `CalorConfig` em ScriptableObject.

## 10. Combate unificado

### 10.1 Base
- **`Dano`** (struct): valor, tipo (corte, perfuração, impacto, explosão, fogo, mordida, calor), ponto, direção, facção de origem.
- **`IDanificavel`:** tudo que leva dano. Jogador, peça da jangada, tubarão, pirata, ponto fraco do navio.
- **`Vida`** (componente reutilizável): máximo, atual, resistências por tipo, invencibilidade curta após levar dano, eventos de dano, morte e cura.
- **Facções:** Jogador, Jangada, Fauna, Piratas e Neutro. Ataques não ferem a própria facção.

### 10.2 Armas (todas pelo botão principal, conforme o item na mão)

| Arma | Tipo | Notas |
|---|---|---|
| Lança (já existe) / espada de sucata | corpo a corpo | golpe curto em cone, com mira assistida leve |
| Arco / besta | distância | projétil com gravidade, reaproveitado do pool; segurar mira, soltar atira |
| Arpão | distância embaixo d'água | só na água |
| Pistola sinalizadora | sinalização | também espanta o tubarão por 10 s (uso de emergência) |
| **Canhão da jangada** | estação | Usar para assumir; botão principal atira; a mira é o olhar; Usar de novo para sair |

### 10.3 Mira assistida
Num cone de ~10°, a mira "puxa" levemente para o alvo ou ponto fraco mais próximo. A força é configurável nas configurações.

### 10.4 Retorno
- piscada de cor no alvo;
- partículas pequenas reaproveitadas;
- vibração curta;
- som pelo gancho de áudio;
- **barra de vida discreta só do alvo atual**, no topo central, que some 3 s depois do último golpe.

### 10.5 Jangada como alvo
Cada fundação e parede implementa `IDanificavel` por meio da `Jangada`. Os reparos usam o martelo, que já existe. O tubarão e os canhões usam o mesmo caminho de dano.

## 11. Navios piratas: combate, abordagem e saque

### 11.1 Estados do navio
1. **Avistado:** aparece no horizonte a 400–600 m, com sino ou corneta, e o ícone vai pra bússola.
2. **Aproximando:** navega até 30–45 m da jangada.
3. **Combate:** circula de lado a essa distância e dispara os canhões.
4. **Rendido:** com os pontos fracos destruídos (tier 1) ou a tripulação derrotada (tier 2 e 3), baixa as velas e levanta bandeira branca, e então se aproxima e encosta.
5. **Abordável:** o jogador sobe e saqueia.
6. **Afundando:** depois do saque, ou depois de 4 min rendido, inclina e afunda com bolhas.
7. **Removido:** volta ao pool e libera memória.
- **Saída por desistência:** se o jogador fugir para longe (>250 m) ou ignorar o navio por 5 min, ele vai embora.

### 11.2 Ataque com aviso justo
- Cada **canhão** mostra fumaça no cano e um **círculo vermelho na água ou na jangada** onde o tiro vai cair, 2 segundos antes. Assim dá tempo de sair dali ou de se proteger.
- A bala faz um arco (projétil do pool) e causa dano em área pequena nas peças da jangada.
- **Telegraph de áudio:** "pavio" + "bum" (ganchos).

### 11.3 Pontos fracos (tier 1)
- **Pontos e efeitos:**
  - **2 a 4 canhões:** cada um destruído para de atirar;
  - **mastro:** destruído, o navio fica lento;
  - **leme:** destruído, o navio só anda em círculo.
- **Rendição:** acontece com todos os canhões fora de combate, ou com mastro e leme destruídos.
- **Com que atacar:** canhão da jangada, besta, arco, ou lança de perto (se o navio encostar).

### 11.4 Tiers

| Tier | Nível | Composição |
|---|---|---|
| 1 | 6 | navio pequeno, 2 canhões, sem tripulação lutando |
| 2 | 11 | navio médio, 3 canhões + 2 atiradores no convés (ficam em pontos fixos, atiram e se abaixam) |
| 3 | 16 | navio grande, 4 canhões + atiradores + 1 ou 2 piratas que **pulam na jangada** para luta corpo a corpo |

### 11.5 Abordagem sem bugs de física
- O jogador **nunca** anda com física em cima de algo que balança. É o mesmo sistema da jangada de hoje: a jangada e o navio são **plataformas móveis**, e o jogador anda nas **coordenadas locais** da plataforma.
  - Na jangada, o chão vem da grade (como hoje).
  - No navio, o chão vem de um raio para baixo contra os colisores do convés, calculado em coordenadas locais (camada "Plataforma").
- **Formas de subir:**
  1. **Escada lateral:** nadando perto dela e apertando Pular, sobe (é o `TentarSubir` generalizado para qualquer plataforma).
  2. **Prancha de abordagem:** com o navio rendido encostado, aparece "Atravessar" no Usar. O jogador é levado suavemente da jangada para o navio.
- **Troca de plataforma:** a `TransicaoPlataforma` converte a posição local da jangada para a do navio no mesmo quadro, sem teleporte visível.
- **Movimento do navio:** cinemático, com flutuação de **5 a 7 amostras** da mesma fórmula de ondas (`Ondas.AlturaEm`) e amortecimento para não tremer. **Nunca mexe na fórmula das ondas.**

### 11.6 Saque
- Baús e barris no convés são `IInteragivel` com tabelas de loot por tier:
  - munição do sinalizador;
  - comida;
  - metal e tecido;
  - blueprints (canhão da jangada no primeiro navio, besta, colete);
  - chance de um mapa do tesouro, que vira pista para um colecionável.

## 12. Aviões, sinalizador e supply drop

### 12.1 Aviões

| Tier | Nível | Modelo | Drop |
|---|---|---|---|
| 1 | 5 | monomotor | comida boa, água limpa, 1 kit de reviver |
| 2 | 10 | bimotor | + 1 cartucho, metal |
| 3 | 15 | cargueiro | + blueprint raro ou titânio, 2 kits |

- **Agenda:** o `DiretorEncontros` agenda o primeiro voo ao desbloquear e depois a cada 12 a 20 minutos de jogo, **nunca** durante combate com piratas.
- **Aviso:** o ronco do motor aumenta ~8 s antes, uma seta aparece na borda da tela, e o avião surge da neblina do horizonte com rastro de condensação.
- **Passagem:** reta, a 120–200 m de altura, cruzando perto da jangada. A janela útil dura ~12 s.

### 12.2 Sinalizador
- **Item:** pistola sinalizadora, mais o cartucho como munição.
- **Disparo:** botão principal, para cima, na direção do olhar.
- **Visual:** projétil brilhante (emissivo), rastro e fumaça (pool).
- **Regra de acerto** (conta pura, testável), o avião "vê" o sinal se:
  - o disparo acontecer **dentro da janela** de passagem;
  - a **distância horizontal** entre o sinal e a rota do avião for menor que 250 m;
  - o tiro for **para cima** (inclinação maior que 35°).
- **Reação do avião:** balança as asas e solta a caixa à frente da jangada, a 30–60 m na direção da correnteza.

### 12.3 Supply drop
- **Queda:** cai de paraquedas devagar, balançando, de forma cinemática.
- **Na água:** passa a boiar com a **mesma flutuação** dos itens (`ItemFlutuante`/`CorpoFlutuante`). O paraquedas murcha e some.
- **Fumaça colorida:** pool de partículas leves por 3 minutos, visível de longe e com versão simplificada a distância.
- **Pegar:** com o **gancho** (puxa como entulho grande) ou nadando até ela e apertando **Usar**.
- **Sumir:** depois de saqueada, ou 8 minutos depois sem ninguém pegar.

## 13. Kit de Reviver (singleplayer agora, cooperativo depois)

- **Item real** na mochila: `kit_reviver`, com pilha máxima de 3.
- **Singleplayer:** quando a vida chega a 0 e há kit na mochila:
  1. a câmera escurece;
  2. em 1,5 s o jogador se levanta com 50% de vida no mesmo lugar;
  3. o kit é gasto;
  4. o aviso mostra "Kit de reviver usado".

  Sem kit, vale o desmaio de hoje (acorda na cama).
- **Gancho para o cooperativo, sem código de rede:**
  - a interface `IAlvoRevivivel` (`Caido`, `Reviver(float vida)`) é implementada pelo jogador;
  - o efeito do item é um `EfeitoReviver` (ScriptableObject) que age sobre um `IAlvoRevivivel`;
  - no singleplayer o alvo é sempre você. No cooperativo, um jogador caído vira `IInteragivel` ("Reviver") e o mesmo efeito é aplicado nele.
  - Nada de rede agora. O estado da partida já é separado da cena, o que facilita depois.

## 14. Final do jogo (proposta)

1. No nível 18+, a Ilha Vulcão rende o **Núcleo do Farol**.
2. Com núcleo, titânio e obsidiana, fabrica-se o **Farol de Resgate**, uma estação na jangada.
3. Ao ligar o farol à noite, chega o **avião tier 3** numa passagem especial.
4. O jogador precisa disparar **3 sinalizadores** durante a passagem, enquanto um navio pirata **tier 2** ataca, como prova final (v1.1: o tier 3 foi adiado).
5. **Cena final:** o avião circula, e um bote de resgate encontra a jangada.
6. Em seguida, **modo livre** liberado, com aviões e piratas continuando a aparecer.

## 15. Interface da expansão

Tudo segue a paleta e o estilo do P6.

| Elemento | Onde | Quando aparece |
|---|---|---|
| Número do nível + barra fina de XP | sob o status, em cima à esquerda | sempre (bem pequeno) |
| Termômetro | ao lado do status | só com calor ≥ 1 |
| Faixa da bússola | topo central | só com alvo ativo |
| Barra de vida do alvo | topo central, abaixo da bússola | 3 s após golpear algo |
| Círculo de impacto do canhão | no mundo (decal) | 2 s antes do tiro cair |
| Seta de borda (avião, navio) | borda da tela | 3 s no aviso |
| Faixa "Nível X!" / "Puzzle resolvido!" | topo central | 2 s |
| Aba "Mapa e diário" | menu de pausa | ao abrir |

**Botões novos fixos: nenhum.** Atacar, atirar, sinalizar e mirar usam o **botão principal**, que muda com o item na mão. Alavancas, baús, braseiros, canhão e prancha usam o **Usar**.

---

# Parte IV — Auditoria do projeto atual

## 16. O que existe, o que se reaproveita e o que precisa de refatoração

| Sistema (arquivos) | Situação | Reaproveita? | Refatorar **antes** da expansão? |
|---|---|---|---|
| Ondas (`Mundo/Ondas.cs`, `Shaders/Oceano.shader`, `ConfiguracaoOndas`) | sólido; fórmula de 3 senos igual no shader e no C# | **sim, intocável** | não. Regra: tudo que boia usa `Ondas.AlturaEm` |
| Flutuação da jangada (`FlutuacaoJangada.cs`) | 5 amostras, cinemática | sim | **sim:** extrair um `CorpoFlutuante` genérico (amostras configuráveis) para navio, drop e destroços grandes |
| Item boiando (`ItemFlutuante.cs`) | funciona | sim | leve: usar o `CorpoFlutuante` para objetos grandes |
| Origem flutuante (`OrigemFlutuante.cs`) | funciona (teste de 10 km) | sim | leve: API de **registro** para cenas aditivas, navios, aviões e drops |
| Jangada e construção (`Jangada.cs`, `ConstrutorJogador.cs`, `Estacoes.cs`) | grade, paredes, estações | sim | **sim:** peças implementam `IDanificavel` via Jangada; a estação "canhão" entra como estação nova |
| Jogador (`JogadorControle.cs`) | modo local só para a classe `Jangada` concreta | sim | **sim:** trocar a dependência por **`IPlataforma`** (jangada e navio) + `TransicaoPlataforma` |
| Interação (`InteracaoJogador.cs`) | conhece tipos concretos (`ItemFlutuante`, `PecaJangada`) | sim | **sim:** **`IInteragivel`** genérico, com rótulo, ícone e prioridade |
| Dano | espalhado (`Partida.DanoNoJogador`, `Jangada.DanificarFundacao`, `Tubarao.Atingir`) | — | **sim:** `Dano` + `IDanificavel` + `Vida` |
| Itens (`ItemDefinicao.cs` com `enum FormaItem`) | visual escolhido por enum fixo; poucos campos | parcial | **sim:** item v2 (categoria, pilha, durabilidade, equipável, efeitos, prefab visual, ícone). O enum `FormaItem` sai |
| Inventário (`Inventario.cs`) | lista sem limite de espaços | sim | médio: blueprints, munição e kit funcionam com a lista atual; espaços limitados ficam pra depois |
| Ferramentas (`FerramentasJogador.cs`) | lista fixa `{"gancho","vara","lanca"}` | parcial | **sim:** item equipável data-driven (`AcaoPrincipal` vinda do item) |
| Entrada (`Entrada.cs`) | ações fixas (Gancho, Interagir, Pular...) | sim | leve: renomear "Gancho" para **AcaoPrincipal** |
| Ilha (`Ilha.cs` + `Editor/GerarTerrenoIlha.cs`) | **1 ilha** reposicionada à frente; recursos fixos no código; terreno gerado no editor | lógica de "à frente" sim | **sim:** `SistemaIlhas` + `BiomaDefinicao` + cenas aditivas |
| Clima (`Tempestade.cs`, `CicloDia.cs`, `PaletaCeu.cs`) | tempestade e paleta existem | sim | leve: aceitar "sobrescrita de bioma" (paleta e neblina) |
| Calor | **não existe** | — | criar (seção 9) |
| Tubarão (`Inimigos/Tubarao.cs`) | máquina de estados própria; bug de "grudar" no jogador | sim | **sim:** `Vida` + `IDanificavel`; corrigir a caça (já pedido na Frente 2) |
| Partida (`Core/Partida.cs`, 16 KB) | gerente central acumulando ações | sim | **sim:** vira "raiz de composição"; progressão, encontros, ilhas e calor viram sistemas próprios |
| Save (`ArmazemSave.cs`, v2) | 3 espaços, `.bak`, migração | **sim** | criar v3 com blocos novos (seção 22) |
| Textos (`Textos.cs`, tabela pt-BR) | bom | sim | todo texto novo vai na tabela |
| Interface (`HUD.*.cs`, `TemaUI`, `RespostaBotaoUI`) | refeita no P6, em partes | sim | adicionar `HUD.Bussola`, `HUD.Nivel`, `HUD.AlvoVida`, `HUD.Diario` |
| Pool (`Core/PoolObjetos.cs`) | existe | sim | usar para projéteis, partículas, fumaça, navios e drops |
| Qualidade e testes (`Qualidade/*`, fotógrafo, cena de estresse, 67 testes) | ótimo | sim | novas vistas e **novas cenas de estresse** (navio, caverna, vulcão) |
| `FabricaVisual.cs` (primitivas) | ainda existe como reserva | não para conteúdo novo | **congelar:** nada novo é criado por ela |
| Áudio | **não existe** | — | criar ganchos (seção 21) |

---

# Parte V — Arquitetura modular

## 17. Princípios

1. **Dados puros separados da cena.** Lógica de progressão, puzzles, loot, agenda de encontros, calor e regra do sinalizador ficam em classes C# **sem MonoBehaviour**, no assembly `Jogo.Core`, com testes EditMode.
2. **Definições em ScriptableObjects.** Nenhum número de balanceamento fixo no código.
3. **Comunicação por interfaces e eventos.** Um módulo não chama classes concretas de outro: usa interface ou evento.
4. **Poucos gerentes.** A `Partida` é a raiz que liga os sistemas. Nenhum singleton novo, além dos que já existem.
5. **Reaproveitar sempre:** pool, origem flutuante, `Ondas.AlturaEm`, tabela de textos, `Respingos`.
6. **Um dono por pasta em cada fase.** É o que permite três IAs trabalharem em paralelo sem conflito.

## 18. Módulos, pastas e quem conversa com quem

```
Scripts/
  Core/                      (Jogo.Core — C# puro + testes)
    Dados/                   EstadoJogo (v3), ArmazemSave, Textos, Balanceamento
    Progressao/              LogicaProgressao (curva, fontes, teto anti-grind, desbloqueios)
    Puzzles/                 LogicaPuzzle (Todas/Qualquer/Sequência/Combinação)
    Loot/                    RolarLoot (sorteio com semente)
    Encontros/               LogicaDiretor (agenda de aviões e piratas, exclusões)
    Combate/                 Dano, Faccao, TipoDano, RegraSinalizador (conta pura)
    Calor/                   LogicaCalor
  Mundo/                     Ondas, CorpoFlutuante, OrigemFlutuante, CicloDia, PaletaCeu, Tempestade
    Biomas/                  SistemaIlhas, BiomaDefinicao, RaizIlha, SobrescritaAmbiente
    Calor/                   SistemaCalor, ZonaCalor
  Plataformas/               IPlataforma, PlataformaJangada, PlataformaNavio, TransicaoPlataforma, PontoDeSubida
  Jogador/                   JogadorControle (usa IPlataforma), AcaoPrincipal, Equipamento, AnimacaoMao...
  Interacao/                 IInteragivel, ContextoInteracao, InteracaoJogador (genérica)
  Combate/                   Vida, IDanificavel, Arma, ArmaDefinicao, Projetil, MiraAssistida
  Itens/                     ItemDefinicao v2, EfeitoItem (Comer, Beber, Curar, Reviver, Equipar, AprenderReceita)
  Inimigos/
    Tubarao/                 Tubarao (usa Vida)
    Piratas/                 NavioPirata, Canhao, PontoFraco, AtiradorPirata, AbordadorPirata, NavioPirataDefinicao
  Eventos/                   DiretorEncontros, Aviao, AviaoDefinicao, Sinalizador, SupplyDrop
  Puzzles/                   Gatilho* (Alavanca, Placa, Braseiro, Simbolo, Fechadura, Encaixe, Area), ControladorPuzzle, Recompensa*, Colecionavel
  Progressao/                SistemaProgressao (liga LogicaProgressao aos eventos)
  Audio/                     EventoAudio, SistemaAudio (não faz nada se não houver som)
  UI/                        HUD.* (+ Bussola, Nivel, AlvoVida, Diario)
```

**Quem pode usar quem** (seta = "pode chamar ou conhecer"):
- `Core` não conhece nada da cena.
- Todos os outros podem usar `Core`.
- `Jogador` → `Plataformas`, `Interacao`, `Combate`, `Itens`.
- `Inimigos` e `Eventos` → `Combate`, `Mundo`, `Plataformas`.
- `Puzzles` → `Interacao`, `Itens`, `Progressao` (só por evento).
- `UI` só **escuta eventos** e lê estados. Nunca é chamada por sistemas de jogo.
- `Audio` só escuta `EventoAudio`.

## 19. Interfaces e contratos

```csharp
// Combate
public enum Faccao { Jogador, Jangada, Fauna, Piratas, Neutro }
public enum TipoDano { Corte, Perfuracao, Impacto, Explosao, Fogo, Mordida, Calor }
public struct Dano { public float valor; public TipoDano tipo; public Faccao origem; public Vector3 ponto; public Vector3 direcao; }
public interface IDanificavel { Faccao Faccao { get; } bool Vivo { get; } void ReceberDano(in Dano dano); }

// Interação (botão Usar)
public struct ContextoInteracao { public JogadorControle jogador; public string itemNaMao; public float distancia; }
public interface IInteragivel
{
    int Prioridade { get; }                       // quando há dois na mira
    bool PodeInteragir(in ContextoInteracao c);
    string Rotulo(in ContextoInteracao c);         // vem da tabela de textos
    void Interagir(in ContextoInteracao c);
}

// Plataformas móveis (jangada, navio)
public interface IPlataforma
{
    Transform Raiz { get; }
    bool ChaoLocal(Vector3 posicaoLocal, out float alturaLocal);   // tem piso aqui?
    bool Bloqueado(Vector3 deLocal, Vector3 paraLocal);            // parede ou borda
    bool PontoDeSubidaPerto(Vector3 posicaoMundo, out Vector3 destinoLocal);
}

// Reviver (cooperativo-ready)
public interface IAlvoRevivivel { bool Caido { get; } void Reviver(float fracaoVida); }

// Flutuação genérica
// CorpoFlutuante: componente com pontos de amostra locais, amortecimento, profundidade. Usa Ondas.AlturaEm.
```

**Contratos que valem sempre:**
- A fórmula das ondas só existe em `Ondas` e no shader `Oceano`, e **ninguém a altera**.
- Tudo que se move no mundo e fica longe da origem **se registra** na `OrigemFlutuante`.
- Tudo que é criado com frequência (projétil, partícula, fumaça, drop, navio) vem do **pool**.
- Nenhum `FindObjectOfType`, `GetComponent` em loop ou alocação de memória no `Update`.

## 20. ScriptableObjects (dados)

| Asset | Campos principais |
|---|---|
| `ItemDefinicao` v2 | id, nome (chave de texto), categoria, pilha máx., durabilidade, equipável?, `AcaoPrincipal` (gancho, vara, corpo a corpo, distância, sinalizador, nenhuma), efeitos[], prefab visual, ícone |
| `EfeitoItem` (subclasses) | Comer/Beber (fome, sede), Curar, **Reviver** (fração de vida), AprenderReceita (blueprint), Equipar |
| `ReceitaDefinicao` v2 | ingredientes, resultado, estação exigida, como libera (inicial, blueprint, nível) |
| `ArmaDefinicao` | tipo, dano, tipo de dano, alcance, cadência, cone da mira, munição (id), projétil (prefab), evento de áudio |
| `ConfigProgressao` | curva, fontes de XP (valor e teto por janela), tabela de desbloqueios por nível |
| `BiomaDefinicao` | id, nível mínimo, pré-requisitos, cena, paleta e neblina, calor, tabela de recursos, puzzles e colecionáveis (ids), música |
| `TabelaLoot` | entradas (item, mín., máx., chance, nível mínimo) |
| `NavioPirataDefinicao` | tier, nível, prefab, vida dos pontos fracos, canhões (cadência, dano, aviso), velocidade, distância de combate, tripulação, loot |
| `AviaoDefinicao` | tier, nível, prefab, altura, velocidade, janela, raio de acerto, loot, eventos de áudio |
| `ConfigDiretorEncontros` | intervalos, pesos, exclusões (nada de avião durante combate, no máx. 1 navio) |
| `CalorConfig` | multiplicadores de sede e dano por nível, proteções |
| `EventoAudio` | id, clipes (vazio por enquanto), volume, distância, prioridade |

## 21. Eventos e ganchos de áudio

**Eventos de jogo** (estáticos, com dados em `struct`, sem alocar memória):
`XPGanho`, `NivelSubiu`, `Desbloqueado`, `IlhaDescoberta`, `PuzzleResolvido`, `ColecionavelAchado`, `DanoRecebido`, `Morreu`, `Revivido`, `NavioAvistado`, `NavioRendido`, `NavioSaqueado`, `AviaoAvistado`, `SinalizadorDisparado`, `DropSolto`, `DropPego`, `CalorMudou`.

**Ganchos de áudio** (`EventoAudio`, tocados por `SistemaAudio.Tocar(evento, posição)`, que não faz nada enquanto não houver clipe):

| Grupo | Eventos |
|---|---|
| Avião | `aviao_motor_longe`, `aviao_motor_perto`, `aviao_drop` |
| Sinalizador | `sinalizador_tiro`, `sinalizador_estouro` |
| Supply drop | `drop_paraquedas`, `drop_agua`, `drop_fumaca` |
| Piratas | `navio_sino`, `canhao_pavio`, `canhao_tiro`, `canhao_impacto`, `madeira_quebra`, `navio_rendido`, `navio_afunda`, `pirata_grito` |
| Combate | `golpe_acerto`, `golpe_erro`, `flecha_tiro`, `flecha_acerto`, `dano_jogador`, `morte_inimigo` |
| Puzzles | `alavanca`, `placa`, `braseiro_acende`, `porta_abre`, `bau_abre`, `puzzle_resolvido`, `colecionavel` |
| Progressão | `nivel_subiu`, `desbloqueio` |
| Calor | `calor_alerta` |
| Reviver | `reviver` |

## 22. Save v3

Novo bloco no `EstadoJogo` (versão 3, com migração v2 → v3 preenchendo valores padrão):

```text
progressao:  nivel, xp, xpPorFonteNaJanela[], desbloqueios[]
receitasConhecidas: [ids]                         // blueprints aprendidos
ilhas: [ { id, bioma, x, z (absolutos, double), visitada,
           coletados[], puzzlesResolvidos[], gatilhos[{id, valor}], colecionaveis[] } ]
calor: (não salva, é recalculado)
encontros: { proximoAviaoEm, proximoPirataEm,
             navioAtivo? { tier, estado, x, z, vidaPontosFracos[], baúsSaqueados[] },
             dropAtivo?  { tier, x, z, lootRestante[] } }
equipamento: { maoAtual, roupa, cabeça, pés }
```

**Regras:**
- IDs estáveis em texto (`pirata/cofre/alavanca_2`).
- Tudo salvo em listas simples, porque `JsonUtility` não salva dicionário.
- Teste automático de ida e volta + teste da migração v2 → v3.

## 23. Orçamento de desempenho da expansão

**Regra da expansão:** no fim de **cada fase**, a cena de estresse correspondente roda a 60 fps no S24 FE **com ~30% de folga** (GPU ≤ ~11,5 ms por quadro). A medição é só no fim da fase, não a cada tarefa.

**Limites simultâneos:**

| Coisa | Máximo ao mesmo tempo |
|---|---|
| Ilha temática carregada | 1 (+ 1 ilha comum) |
| Navio pirata | 1 |
| Avião | 1 |
| Supply drop ativo | 1 |
| Personagens com esqueleto animado (piratas) | 4 (animator desligado fora da câmera) |
| Luzes em tempo real | 2 (sol/lua + tocha) |
| Projéteis ativos | 12 (pool) |
| Sistemas de partícula ativos | 8 |

**Cenas de estresse novas:**
- **Navio:** jangada 10×10 + navio tier 3 + 3 balas no ar + chuva.
- **Caverna:** tocha + 30 cristais emissivos + 2 puzzles.
- **Vulcão:** lava + cinzas + calor nível 3.

**Riscos por sistema:**

| Sistema | Risco | Por quê | Como controlar |
|---|---|---|---|
| Progressão, puzzles, calor, kit | baixo | lógica | — |
| Aviões e drop | baixo-médio | rastro e fumaça | partículas leves, LOD da fumaça |
| Ilhas temáticas | médio | vegetação e carregamento | cena aditiva assíncrona, LOD, lotes estáticos, iluminação assada |
| Caverna | **alto** | luz dinâmica e transparência | 1 luz, sem sombra da tocha, emissivos |
| Navio tier 1 | médio | modelo grande + partículas | LOD, malha combinada, partículas do pool |
| Piratas tier 2 e 3 | **alto** | personagens animados | máx. 4, animator com culling, LOD, 1 material |
| Vulcão | **alto** | fumaça e lava | lava no shader (sem partícula), cinzas leves |

## 24. Convenções de modelos 3D e placeholders

- **Nada de arte construída por código.** Ilhas, navios, piratas, aviões, paraquedas, armas, objetos de puzzle e ícones vêm de **arquivos externos**.
- **Placeholder:** enquanto o modelo não chega, cada prefab tem um filho `Visual` com um placeholder simples, cinza com a etiqueta "PH", **salvo como prefab** (feito uma vez, não montado em tempo de execução).
  - Trocar o modelo = substituir só o `Visual`.
  - A lógica e os colisores ficam no prefab pai.
- **Escala e orientação:** 1 unidade = 1 metro, Y para cima, frente em +Z.
- **Pivô:**
  - objetos de chão: na base;
  - objetos que boiam: **na linha d'água**;
  - projéteis: no centro.
- **Colisores** simples (caixa, cápsula) separados do visual. Malha de colisão só em terreno e convés.
- **Limites de triângulos:**

| Categoria | Máximo |
|---|---|
| item / prop | 300–1.500 |
| arma | ≤ 2.000 |
| avião | ≤ 5.000 |
| personagem | ≤ 4.000 (1 material) |
| navio | ≤ 15.000 (com LOD) |
| ilha temática visível | ≤ 60.000 |

- **Texturas:** atlas de até 1024, em ASTC.
- **Formato:** **`.fbx`** de preferência. `.glb` só se instalarmos o pacote gratuito glTFast; decidir uma vez e não misturar.
- **Pastas:**
  - modelos: `Assets/_Projeto/Modelos/<Categoria>/<Nome>/`;
  - prefabs: `Assets/_Projeto/Prefabs/<Categoria>/`;
  - ícones: `Assets/_Projeto/UI/Icones/ic_*.png`.
- **Licença:** CC0, ou CC BY com crédito, registrada no `CREDITOS.md` **antes** do commit.

---

# Parte VI — Roteiro

## 25. Fases E0 a E13

**Situação (23/11/2026, atualizada a cada rodada):**

| Fase | Situação |
|---|---|
| E0 polimento | ✅ Frente 1 e 2 aprovadas; P7 feito; P9 em parte (atlas e malhas combinadas). Falta: P8 (som), resto do P9 |
| E1a / E1b / E1c | ✅ save v3, pausa real, eventos, áudio vazio, origem para cenas aditivas, dano, interação, itens v2, âncora fabricável; protótipo aprovado no S24 FE |
| E2 progressão | ✅ XP, nível, teto anti-grind, bússola, diário (falta a fonte de XP dos puzzles da Savana na E5) |
| E3 puzzles | ✅ lógica, gatilhos, controlador com save, colecionáveis, cena de teste; Usar ligado |
| E4 biomas e calor | ✅ calor completo; ilhas temáticas por cena aditiva (Savana e Caverna usando) |
| E5 Savana | ✅ cena, puzzles (totens, baú enterrado, pinturas), itens, tocha com blueprint; terreno com manchas ocre e trilhas |
| E6 combate | ✅ armas, mira (compensa a queda), barra de vida do alvo, canhão da jangada; provado no Play (`provar-combate.ps1`) |
| E7 aviões | ✅ regras, avião, drop, diretor, kit de reviver, pistola ligada ao botão |
| E8 Caverna | 🟡 cena (morro esculpido), braseiros, engrenagens, minérios, pólvora e cartucho, mergulho com fôlego/afogamento/tanque/nadadeiras; falta aprovar as vistas e medir no S24 FE |
| E9 navio tier 1 | 🟡 plataformas, navio, canhões com aviso, prancha, saque, diretor; provado no Play (`provar-navio.ps1`); falta medir no S24 FE |
| E10 Ilha Pirata | 🟡 cena, mapa rasgado, cofre do capitão, baía submersa, roupa térmica e besta; falta aprovar as vistas (areia clara demais) |
| E11 piratas tier 2 | 🔄 atiradores (lógica, componente, rendição, save), navio médio montado; prova `-Tier 2` |
| E12 Vulcão + final | 🔄 final pronto no código (`DiretorFinal`, provado com `provar-final.ps1`); modelos prontos; cena com o Antigravity |
| E13 | ⏳ balanceamento, otimização e som |

Cada fase termina **testável no celular**, com APK, prints antes e depois, testes passando e medição de fps no fim. "Dono" é a sugestão de quem lidera: a outra IA revisa, e o Claude Code integra e faz os commits.

### E0 — Terminar o polimento atual (pré-requisito)
- **Entra:** Frente 2 (**feita e aprovada**: tubarão, flutuadores, madeira, estações, entulho e manchas da vista 06), **P7** (sensação), **atlas da interface e malhas combinadas da jangada** (P9 antecipado) e o resto do P9 que o Arthur quiser. "Âncora como item fabricável", "mão" e "textura da folha" esperam a decisão do Arthur (a folha já foi refeita na Frente 2).
- **Pronto quando:** o Arthur aprovar.
- **Risco de FPS:** baixo.
- **Downloads:** nenhum.

### E1 — Refatorações de base, em entregas pequenas (o jogo continua igual por fora)
Cada entrega deixa o jogo jogável e passa nos testes antes da próxima.
- **E1a — base de dados e mundo:**
  - testes do comportamento atual (rede de segurança);
  - **save v3** com migração (seção 22 + 0.2);
  - **pausa real** (fome, sede e mundo param);
  - "Jogo salvo" só quando salvou de verdade;
  - eventos da partida + `EventoAudio` / `SistemaAudio` (vazio);
  - `OrigemFlutuante` com **registro de raízes** para cenas aditivas.
- **E1b — dano, interação e itens:**
  - `Dano` (com atacante), `IDanificavel`, `Vida`, facções com aliados: jogador, fundações e tubarão migrados, **incluindo fome e sede**;
  - `IInteragivel` com contexto sem classe concreta: itens, estações e peças migrados;
  - `ItemDefinicao` v2 + `EfeitoItem`, migrando o carregamento do visual antes de tirar o `FormaItem`;
  - `AcaoPrincipal` vinda do item, preservando pressionar, segurar e soltar, com cancelamento ao trocar de item ou abrir menu.
- **Fica para a E9:** `IPlataforma`, `PlataformaJangada` e `CorpoFlutuante`, quando o navio existir como segundo caso de uso.
- **Pronto quando:**
  - o jogo funciona **igualzinho**;
  - os testes antigos passam, com testes novos de save, migração, pausa, dano e interação;
  - as 9 vistas não mudaram.
- **Risco de FPS:** baixo (eventos e save maiores: medir).
- **Downloads:** nenhum.
- **Donos:** Claude Code (E1a e integração), Codex (E1b), Antigravity (revisão e testes).

### E1c — Protótipo técnico no S24 FE (1 a 2 dias, antes de produzir conteúdo)
- **Entra:**
  - cena aditiva de teste (~40 mil triângulos) carregando e descarregando com a origem flutuante;
  - **tocha global** no `Jogo/Toon` + shader `Jogo/Emissivo` nos 3 perfis;
  - **4 bonecos animados** CC0 com 1 material.
- **Pronto quando:** medido no S24 FE com ativação < 50 ms, 60 fps e memória de volta ao normal. O que não passar muda o GDD antes da E4.

### E2 — Progressão (XP, nível, desbloqueios) + bússola + diário
- **Entra:** `LogicaProgressao`, `SistemaProgressao`, fontes de XP com teto, desbloqueios, HUD do nível, faixa da bússola (aparece só com alvo), aba "Mapa e diário".
- **Pronto quando:**
  - subir do nível 1 ao 3 numa partida normal leva entre 40 e 70 min (medido com o menu de depuração acelerado);
  - testes da curva e do teto passam.
- **Risco de FPS:** baixo.
- **Downloads:** ícones `ic_xp`, `ic_bussola`, `ic_ilha`, `ic_navio`, `ic_aviao`, `ic_drop`, `ic_diario` (game-icons.net).
- **Donos:** Codex (lógica), Antigravity (HUD).

### E3 — Sistema de puzzles + colecionáveis (com uma "ilha de teste")
- **Entra:** gatilhos (alavanca, placa, braseiro, símbolo, fechadura, encaixe, área), `ControladorPuzzle`, recompensas, `Colecionavel`, brilho sutil, save do estado, uma cena de teste com 3 puzzles feitos de placeholders.
- **Pronto quando:** os 3 puzzles de teste funcionam, salvam e carregam, e os testes de `LogicaPuzzle` passam.
- **Risco de FPS:** baixo.
- **Downloads:** alavanca, placa de pressão, braseiro/tocha de parede, porta de pedra ou madeira, baú, fechadura e chave, pedestal (procurar em Kenney e KayKit, CC0).
- **Donos:** Codex (lógica), Antigravity (componentes e cena de teste).

### E4 — Biomas, carregamento de ilhas e calor
- **Entra:**
  - `BiomaDefinicao`, `SistemaIlhas` (cena aditiva assíncrona, posição à frente salva, reposicionamento);
  - sobrescrita de paleta e neblina;
  - a ilha atual vira o bioma "Comum";
  - `ZonaCalor` + `SistemaCalor` + termômetro na HUD.
- **Pronto quando:**
  - carregar e descarregar uma ilha não causa travada acima de 50 ms no S24 FE;
  - a memória volta ao normal depois de descarregar;
  - o teste de viagem de 10 km continua passando.
- **Risco de FPS:** médio (carregamento).
- **Downloads:** chapéu de palha (equipamento) e ícone `ic_calor`.
- **Donos:** Antigravity (ilhas), Codex (calor), Claude Code (save e origem).

### E5 — Ilha Savana (conteúdo)
- **Entra:** cena da ilha, recursos exclusivos, puzzles "Os três totens" e "Baú enterrado", 5 colecionáveis, pá, blueprint da tocha, pistola sinalizadora + 2 cartuchos no baú (a arma em si chega na E7).
- **Pronto quando:** dá pra jogar a ilha do começo ao fim sem ajuda (teste com 2 pessoas), e as vistas novas foram aprovadas pelo Arthur.
- **Risco de FPS:** médio (vegetação).
- **Downloads:** baobá e árvores secas, capim seco, pedras e rochas desérticas, totens e pedras com símbolos, frutas, monte de terra, pá (Quaternius "Nature", Kenney "Nature Kit", Poly Pizza CC0).
- **Donos:** Antigravity (cena), Codex (puzzles).

### E6 — Combate base
- **Entra:**
  - lança migrada para `Arma`;
  - espada de sucata, arco e besta, projéteis do pool;
  - mira assistida, barra de vida do alvo, retorno visual;
  - canhão da jangada como estação, com blueprint para teste;
  - tubarão 100% no novo sistema.
- **Pronto quando:** dá pra matar o tubarão com cada arma, e o canhão acerta um alvo de teste a 40 m.
- **Risco de FPS:** baixo-médio.
- **Downloads:** espada, arco, besta, flecha e virote, canhão de jangada, bala de canhão (Kenney "Pirate Kit" e similares CC0).
- **Donos:** Codex (combate), Antigravity (retorno visual e canhão).

### E7 — Aviões, sinalizador, supply drop e kit de reviver
- **Entra:**
  - `DiretorEncontros` (só aviões por enquanto);
  - 3 tiers de avião, sinalizador (arma + regra de acerto pura);
  - drop com paraquedas, flutuação, fumaça e loot;
  - `kit_reviver` com "segunda chance".
- **Pronto quando:**
  - acertar e errar o avião funcionam como na regra (testes da conta);
  - o drop boia certo e pode ser puxado pelo gancho;
  - morrer com kit levanta o jogador, e sem kit acorda na cama.
- **Risco de FPS:** baixo-médio.
- **Downloads:** 3 aviões low-poly (monomotor, bimotor, cargueiro), pistola sinalizadora, cartucho, caixa de suprimentos, paraquedas, ícones `ic_sinalizador`, `ic_kit_reviver`.
- **Donos:** Codex (diretor e regra), Antigravity (avião, drop e efeitos).

### E8 — Ilha Caverna
- **Entra:** cena com caverna, tocha (item + luz única), minérios, cogumelos, salitre, puzzles "Braseiros" e "Engrenagens", 6 colecionáveis, blueprints de oxigênio, nadadeiras e espada, receita de cartucho (pólvora), **oxigênio no mergulho**.
- **Pronto quando:** a cena de estresse da caverna está dentro do orçamento e o Arthur aprovou as vistas.
- **Risco de FPS:** **alto** (luz e transparência).
- **Downloads:** kit de caverna e rochas, cristais, cogumelos, minérios, braseiros, engrenagens e mecanismo, portão, ponte (KayKit "Dungeon", Quaternius, Poly Pizza CC0).
- **Donos:** Antigravity (cena e luz), Codex (puzzles e oxigênio).

### E9 — Navio pirata tier 1 (sem tripulação lutando)
- **Entra:**
  - `NavioPirata` com estados, flutuação por amostras e movimento cinemático;
  - canhões com aviso (círculo + pavio), pontos fracos, rendição;
  - **`PlataformaNavio`** + prancha de abordagem + escada;
  - saque por tabelas; afundar e voltar ao pool;
  - `DiretorEncontros` com piratas.
- **Pronto quando:**
  - o jogador vence, aborda, anda no convés com ondas grandes **sem escorregar nem atravessar** e saqueia;
  - o navio afunda e a memória volta ao normal;
  - a cena de estresse do navio está dentro do orçamento.
- **Risco de FPS:** médio-alto.
- **Downloads:** navio pirata pequeno com velas, canhão, bandeira pirata e bandeira branca, baús, barris, caixotes, escada de corda, prancha (Kenney "Pirate Kit", CC0).
- **Donos:** Codex (IA do navio e combate), Antigravity (plataforma e abordagem), Claude Code (diretor e save).

### E10 — Ilha Pirata
- **Entra:** cena com naufrágio, ruínas e baía rasa com destroços submersos; puzzles "O mapa rasgado" e "O cofre do capitão"; 7 colecionáveis; blueprints de roupa térmica e besta.
- **Pronto quando:** dá pra jogar sem ajuda, o mergulho com oxigênio funciona e as vistas foram aprovadas.
- **Risco de FPS:** médio.
- **Downloads:** navio naufragado, ruínas e forte costeiro, cofre, alavancas, pedaços de mapa, destroços submersos, corais e algas.
- **Donos:** Antigravity (cena), Codex (puzzles).

### E11 — Piratas tier 2 e 3 (tripulação)
- **Entra:** atiradores no convés (tier 2: pontos fixos, atirar e se abaixar), abordadores (tier 3: pulam na jangada, luta corpo a corpo simples), IA humanoide leve, animações (parado, mirar, atirar, correr, atacar, morrer).
- **Pronto quando:** combate legível no celular, com no máx. 4 piratas animados, dentro do orçamento.
- **Risco de FPS:** **alto**.
- **Downloads:** 2 ou 3 personagens piratas low-poly **com esqueleto e animações** (CC0: Quaternius, KayKit; ou animações do Mixamo, conferindo a licença), pistola ou mosquete, sabre, navios médio e grande.
- **Donos:** Codex (IA), Antigravity (animação e LOD).

### E12 — Ilha Vulcão + final
- **Entra:** cena com lava (shader emissivo animado), cinzas leves, calor nível 3, puzzles "As válvulas" e "Os selos antigos", 5 colecionáveis, obsidiana e titânio, Farol de Resgate, sequência final, modo livre.
- **Pronto quando:** dá pra jogar até o fim sem ajuda e a cena de estresse do vulcão está dentro do orçamento.
- **Risco de FPS:** **alto**.
- **Downloads:** rochas vulcânicas, cratera, válvulas e canos, selos e altares, obsidiana, farol (estação), bote de resgate.
- **Donos:** Antigravity (cena e efeitos), Codex (puzzles e final).

### E13 — Balanceamento, otimização e som da expansão
- **Entra:** ajuste de XP, loot e intervalos jogando; passe de otimização (atlas, LOD, lotes); colocar os sons nos ganchos (sons CC0); textos revisados.
- **Pronto quando:** a campanha completa roda a 60 fps no S24 FE, e o Arthur joga do nível 1 ao final.

**Ordem e paralelismo (v1.1):** E0 → E1a → E1b → E1c → (E2 ∥ E3) → E4 → E5 Savana → E6 combate → E7 aviões (usa as armas e projéteis da E6, então não é paralela) → **E9 navio tier 1** (antes da Caverna, para fechar cedo o ciclo ilha, navio, sinalizador e drop e calibrar XP e loot) → E8 Caverna (com **mergulho de verdade**, além do oxigênio) → E10 Ilha Pirata → E11 piratas tier 2 → E12 Vulcão + final → E13. **Piratas tier 3 (abordagem na jangada) ficam para depois da expansão** (decisão provisória da seção 27).

## 26. Lista mestra de downloads

**Regras:** `.fbx`, low-poly ou estilizado, licença CC0 (ou CC BY com crédito). Salvar em `Assets/_Projeto/Modelos/<Categoria>/<Nome>/` e anotar no `CREDITOS.md`. As IAs do terminal podem baixar sozinhas de Kenney, Quaternius, KayKit e Poly Pizza (CC0). Pacotes da Unity Asset Store precisam da conta do Arthur.

| Fase | Categoria | O que procurar |
|---|---|---|
| E2 | UI | ícones de XP, bússola, ilha, navio, avião, drop, diário |
| E3 | Puzzles | alavanca, placa de pressão, braseiro, porta, baú, fechadura e chave, pedestal |
| E4 | Equipamento | chapéu de palha; ícone de calor |
| E5 | Savana | baobá e árvores secas, capim seco, rochas desérticas, totens e pedras com símbolos, frutas, monte de terra, pá |
| E6 | Armas | espada, arco, besta, flecha e virote, canhão de jangada, bala de canhão |
| E7 | Céu e resgate | aviões monomotor, bimotor e cargueiro; pistola sinalizadora; cartucho; caixa de suprimentos; paraquedas; ícones de sinalizador e kit |
| E8 | Caverna | rochas e paredes de caverna, cristais, cogumelos, minérios, braseiros, engrenagens, portão, ponte |
| E9 | Navio | navio pirata pequeno, canhões, bandeiras, baús, barris, escada de corda, prancha |
| E10 | Ilha Pirata | navio naufragado, ruínas e forte, cofre, pedaços de mapa, destroços submersos, corais e algas |
| E11 | Piratas | 2–3 personagens piratas com esqueleto e animações, pistola ou mosquete, sabre, navios médio e grande |
| E12 | Vulcão | rochas vulcânicas, cratera, válvulas e canos, selos e altares, obsidiana, farol, bote de resgate |

**Onde procurar:** kenney.nl (Pirate Kit, Survival Kit, Nature Kit), quaternius.com, kaylousberg.com (KayKit), poly.pizza (filtrar CC0). Quando um pacote não tiver a peça, a IA avisa e propõe a mais parecida.

## 27. Decisões que são do Arthur

1. **Aprovar o GDD** (ou pedir mudanças) antes de qualquer código da expansão.
2. **Final:** o "Farol de Resgate" com o avião cargueiro (seção 14) ou outra ideia.
3. **Ritmo:** os níveis e desbloqueios da seção 5 parecem bons, ou mais rápido ou mais lento?
4. **Inventário limitado** (espaços, como no Raft): fazer agora, junto da E1, ou depois da expansão?
5. **Formato dos modelos:** só `.fbx` (recomendado) ou também `.glb` (precisa do pacote glTFast)?
6. **Tema:** manter o sabor brasileiro nas comidas e nomes, ou deixar neutro?
7. **Piratas tier 3** (abordagem na jangada): manter no plano ou cortar, se o desempenho apertar?

**Padrões provisórios (v1.1), valendo até o Arthur responder:**
1. GDD aprovado para começar a E1 (o Arthur mandou começar).
2. Final: Farol de Resgate com o avião cargueiro.
3. Ritmo: o da seção 5, ajustado na E13 jogando.
4. Inventário limitado: **depois** da expansão.
5. Modelos: **só `.fbx`**.
6. Tema: **manter** o sabor atual (comidas e nomes como estão hoje).
7. Piratas tier 3: **adiados** para depois da expansão (o final usa tier 2).
