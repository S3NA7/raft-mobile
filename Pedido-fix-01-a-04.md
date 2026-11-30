# Pedido FIX-01 a FIX-04 (Arthur, 30/11/2026)

Problemas que apareceram nos testes no celular. **Passam na frente do resto do Plano-evolucao.md.** O Arthur se ausentou e autorizou continuar até terminar, inclusive depois que o limite de uso voltar. Ele traz o celular depois.

Regras fixas do pedido: 60 fps e GPU ≤ 11,5 ms no S24 FE, `Ondas.AlturaEm` intocável, 0 alocação no `Update`, `Jogo/Toon` com o `_BaseMap` original e GPU Instancing, tudo no `AtlasUI` e na tabela `pt-BR.json`, sem revisão cruzada entre IAs (prova automática e prints).

> **Chamadas de desenho:** o pedido cita um limite de 220 no FIX-01. Em 29/11/2026 o Arthur trocou esse limite por um alerta ("troque a regra"). O número é medido e anotado, mas o que reprova é 60 fps e a GPU. Se ele quiser o limite de volta, é só dizer.

## FIX-01 — Aproveitar os modelos CC0 já baixados (Antigravity)

1. Todos os `.zip` de `Arte/Fontes/Pacotes/` extraídos no padrão `kaykit_*`. Remover duplicados (`KayKit-ResourceBits` e `KayKit_ResourceBits_1.0_FREE (1)`) **só depois de conferir, arquivo por arquivo, que são iguais ao que fica**.
2. Auditar os prefabs que ainda usam malha feita por código e trocar pelos modelos dos pacotes:
   - FantasyWeaponsBits: espada, arco, besta, lança e armas do chefe e dos esqueletos;
   - RPGToolsBits: machado, martelo, picareta, tocha e ferramentas de exploração;
   - Forest Nature Pack + quaternius ultimate-stylized-nature: árvores, arbustos, pedras e folhagem;
   - HalloweenBits: árvores secas, ossos, cercas quebradas e lanternas (Savana, Caverna e Ilha Pirata);
   - Skeletons + Character Animations: esqueletos piratas e preparação dos prefabs de invasão e do chefe (`SkinWeights = TwoBones`);
   - Medieval Hexagon: só peças que façam sentido na escala de 1ª pessoa. Não misturar peças em miniatura.
3. 100% dos modelos importados em `Jogo/Toon` com o `_BaseMap` da paleta do pacote, GPU Instancing, colisores primitivos (sem `MeshCollider` em objetos de cenário) e licenças em `Arte/Fontes/licencas/` e `CREDITOS.md`.
4. `GUIA-PACOTES.md` com a lista dos modelos que entraram em cada prefab e ilha.

**Prova:** `testar.ps1`, `fotografar.ps1`, `fotografar-ilha.ps1` e `comparar-prints.ps1`.

## FIX-02 — Navio pirata atravessando a ilha (Claude Code)

1. `SistemaIlhas` (ou `RaizIlha`) expõe, sem alocação, o centro XZ atual e o `raioExclusaoMaritima` (costa real + 25 a 30 m).
2. Ao surgir (`LogicaDiretorEncontros`), rejeitar posições dentro do círculo ou cuja reta até a jangada cruze o círculo. Preferir o mar aberto do lado oposto à ilha. Com a jangada ancorada na baía, adiar o ataque ou patrulhar fora da zona rasa.
3. Movimento (`NavioPirata`): desvio pela tangente mais curta abaixo de `raioExclusaoMaritima + 15 m`, só com contas em XZ (sem Raycast e sem alocação). Trava final: o casco nunca entra no raio da praia ou das rochas. Com a jangada colada na praia, manter distância de bombardeio ou recuar.

**Prova:** teste de lógica pura (interseção da rota e desvio) e `provar-navio.ps1` com uma ilha entre o navio e a jangada: distância mínima sempre maior que o raio da praia, 0 penetrações.

## FIX-03 — Tocha que não dá para fabricar (Claude Code)

1. Auditar a cadeia inteira: item, ferramenta equipável, receita, ingredientes, projeto alcançável antes da Caverna, HUD e clique em Fabricar. A tocha precisa ser livre ou liberada, no máximo, antes da Caverna.
2. Corrigir o elo quebrado. Revisar roupa térmica, tanque, nadadeiras, sinalizador, cartucho e farol (receita órfã, id errado ou projeto sem origem).

**Prova:** `ReceitasIntegridadeTestes`: toda receita com resultado, ingredientes existentes, quantidades > 0 e categoria; a tocha e os itens-chave dos 4 biomas fabricáveis e visíveis na lista.

## FIX-04 — Mochila e Fabricação refeitas (Antigravity + Claude Code)

1. Duas abas grandes no topo: **MOCHILA** e **FABRICAR** (ícone + texto curto em Fredoka, madeira e latão da P6, no `AtlasUI`).
2. **Mochila:** grade fixa espaçosa (4×4 ou 5×4), ícone centralizado, quantidade embaixo à direita com contorno `#24160C`, borda dourada no espaço selecionado. Rodapé fixo com nome, descrição de 1 linha e botões diretos (USAR / EQUIPAR).
3. **Fabricar (fecha a P6-05):** filtros com ícone (Ferramentas/Armas, Sobrevivência, Jangada/Estações, Materiais); o que já dá para fabricar vem primeiro, com borda destacada; o resto fica mais discreto; projetos não aprendidos só com cadeado claro, quando fizer sentido. Lista à esquerda (ícone, nome e indicador) e cartão de detalhe à direita (ícone grande, efeito em 1 linha, ingredientes em pílulas `tem/precisa` em cor clara e 1 botão grande FABRICAR).
4. Reaproveitar espaços e linhas (C0-17): nada de `Destroy`/`Instantiate` ao trocar de aba, categoria ou fabricar.

**Prova:** `testar.ps1`, `medir-lixo.ps1` (≤ 5 B por quadro abrindo, trocando e fabricando) e `fotografar.ps1` (vista 08 da Mochila e uma vista nova de Fabricação) em 1920, 2340 e 2520, com `comparar-prints.ps1`, para a aprovação visual do Arthur.
