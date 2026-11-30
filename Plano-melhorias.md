# Plano de melhorias — rodada de polimento da expansão

**28 de novembro de 2026 · decisão do Arthur**

> "Vamos melhorar os pontos que foram implementados." — Arthur

- **Origem:** o plano técnico é do Gemini (seções 1 a 4), formatado e ajustado pelo Claude com controle do PC.
- **Quem trabalha:** Claude Code (terminal) e Antigravity.
- **Os ajustes da seção 0 valem por cima do plano do Gemini.**
- **Marcação:** cada tarefa ganha `[x]` quando o critério de pronto for provado.

---

## 0. Ajustes do Claude do PC (valem por cima do resto)

1. **Escopo.** Nada de funcionalidade nova até o Portão 6. Os sons essenciais do M2-04 entram, porque os ganchos de áudio já existem, a menos que o Arthur diga o contrário.
2. **Caminhos e ferramentas.** O Gemini não viu o código, então os caminhos de arquivo dele são aproximados: valem os arquivos reais do mesmo assunto. As ferramentas citadas existem em `ferramentas/`:
   - testar, gerar-apk, teste-celular, desempenho, medir-lixo;
   - rodar-no-play, fotografar, fotografar-ilha, comparar-prints;
   - provar-combate, provar-navio, provar-final.

   Opções que não existirem (ex.: `fotografar.ps1 -Largura`) são criadas pela tarefa que precisar delas.
3. **Arquivos com dono único.** A tabela de textos pt-BR e o `EstadoJogo.cs` são do Claude Code. Quando uma tarefa do Antigravity precisar de chave de texto nova (M3-03) ou de campo novo no save (M4-01), o Antigravity descreve o que precisa e o Claude Code aplica. O resto segue os territórios da seção 2.
4. **Sem revisão cruzada, com prova obrigatória.** A tarefa só fecha quando o critério de pronto foi provado com a ferramenta indicada. A linha no NOTAS.md traz o número medido (ex.: "M0-02: 252 mil triângulos, GPU 9,4 → 8,5 ms"). Se a prova falhar, a tarefa continua aberta.
5. **M0-02: diagnosticar antes de reescrever.** Passar de 227 mil para 419 mil triângulos é quase o dobro. Primeiro, conferir no log `[Combinador] blocos= lotes= originais_ligados=` se as malhas originais continuam sendo desenhadas junto com as combinadas, porque isso dobraria os triângulos. Se for isso, desligar os renderizadores originais resolve. O particionamento por setores vem depois, se ainda for necessário.
6. **GPU Instancing (M1-01, M5-01).** Com o SRP Batcher ligado, a URP desenha os materiais compatíveis pelo SRP Batcher e não usa o GPU Instancing. Ligar a opção, sozinha, não deve trazer ganho. Para objetos repetidos e parados das ilhas, o ganho real vem de malhas combinadas por setor e material na montagem da ilha (deixando de fora os interativos, os puzzles e os saques) ou de static batching. Medir antes de contar com instancing.
7. **Downloads (seção 4).**
   - Os nomes de pacotes são sugestões do Gemini. Antes de baixar, confirmar na página que o pacote existe e que a licença é CC0 (ou CC BY, com crédito). Se não existir, usar o mais parecido e anotar.
   - Só `.fbx`.
   - Todo modelo é convertido para o `Jogo/Toon`, com material compartilhado por bioma (no máximo 4 materiais por ilha).
   - CREDITOS.md atualizado antes do commit.
8. **Celular.** As medições no S24 FE de cada portão são feitas numa ida só, para o Arthur ligar o celular uma vez. A linha de base (M0-04) só acontece depois do M0-02, para não medir com o combinador errado.
9. **Ordem do M0.** O M0-01 (Claude Code) anda em paralelo com o M0-02 e o M0-03 (Antigravity). Depois vem o M0-04 e então o Portão 0.
10. **Regras de sempre (AGENTS.md):**
    - fórmula das ondas intocável;
    - Unity Hub aberto e editor fechado enquanto o terminal usa o batchmode;
    - commit por tarefa com o código (ex.: `M0-02: combinador sem malhas duplicadas`);
    - textos só na tabela pt-BR.

11. **Chamadas de desenho viram alerta, não limite (decisão do Arthur, 29/11/2026).** "Por que limitar a 220? Eu quero que o jogo final chegue a pesar GBs."
    - O limite de 220 chamadas veio deste plano como margem de segurança, sem medição. No S24 FE, 274 chamadas deram 60 fps, GPU 10,2 ms e aquecimento 0.
    - **Critério que vale agora:** 60 fps e GPU ≤ 11,5 ms no S24 FE, 0 travadas acima de 100 ms, sem aquecer em 20 min. As chamadas continuam medidas e anotadas como alerta.
    - **Tamanho do jogo (GB) não é limite:** só o que está na tela é desenhado. Acima de ~200 MB na Google Play entra o Play Asset Delivery (conferir os limites na época do lançamento).
    - **Celulares mais fracos:** quem segura são os perfis Médio/Baixo e o teste no celular intermediário do Plano-evolucao.
    - O critério do M5-01 (≤ 220) fica como registro histórico.

---

## 1. Revisão do rascunho (faltas, ordem e riscos)

### O que falta no plano

- **Áudio mínimo nos ganchos já existentes:** O SistemaAudio.Tocar e os EventoAudio já foram criados vazios na E1a. Tentar polir sensação de jogo no M2 (chegada de navio, aviso de canhão, passagem de avião, disparo de sinalizador, acerto de combate, puzzle resolvido) completamente no mudo deixa metade do retorno de jogabilidade cego — especialmente no celular, onde o dedo tapa parte da tela. O M2 precisa popular esses ganchos com SFX CC0 leves ou assumir formalmente compensação visual/háptica.
- **Validação visual nos perfis URP Médio e Baixo:** As qualidades Média e Baixa desligam luzes extras, HDR e bloom. Quando o GerenciadorQualidade reduzir o perfil por aquecimento (teste térmico do M5), a Caverna (tocha), o Vulcão (Lava.shader / Jogo/Emissivo) e o Farol de Resgate à noite correm risco de ficarem escuros ou ilegíveis.
- **Reempacotamento do AtlasUI e cobertura de glifos TMP:** O AtlasUI.spriteatlasv2 nasceu na P9 com 41 sprites, mas a E2 e a E7 adicionaram 10 ícones novos (xp, bussola, ilha, diario, calor, navio, aviao, drop, ic_kit_reviver, ic_sinalizador). Se não entraram no atlas, a UI voltou a gerar chamadas de desenho extras. Além disso, o atlas estático da fonte Fredoka precisa ser validado contra todas as chaves novas do pt-BR.json (Vulcão, Final, Créditos) para evitar quadrados vazios (□) em acentos ou símbolos (°, —, ×).
- **Conflito da Camada 8 ("Detalhe") com puzzles e colecionáveis:** A otimização da E13 joga toda peça de ilha com tamanho ≤ 2,5 m na camada 8 (recortada a 45–90 m conforme o perfil). Sem exceção explícita em RaizIlha, alavancas, placas, engrenagens, braseiros e colecionáveis somem à distância, batendo de frente com o objetivo de legibilidade do M1.
- **Teste de foco/segundo plano no Android:** O log do S24 FE já mostrou interrupções reais (APP_CMD_LOST_FOCUS) durante uso normal. Embora o medidor já descarte a janela de FPS, falta garantir que minimizar o app durante mergulho, combate de navio ou passagem de avião pause o jogo sem matar o jogador nem perder o evento.

### O que está na ordem errada

- **O conserto do CombinadorMalhasJangada precisa sair do M5 e ir para o M0:** Hoje ele eleva os triângulos da cena de estresse de 227 mil para 419 mil e puxa a GPU de 8,6 ms para 9,4 ms por gerar blocos grandes demais sem recorte de câmera. Deixar isso para o M5 contamina todas as medições de linha de base do M0 e mascara o impacto real das trocas visuais do M1.
- **Medição rápida de GPU no fim do M1 (não esperar o M5):** Trocar modelos de script por pacotes CC0 e aumentar densidade de vegetação/partículas nas 4 ilhas e nos 2 navios sem conferir EstresseIlha logo ao fechar o M1 cria risco de retrabalho pesado no M5.

### Principais riscos desta rodada

- **Quebra de unidade visual ("colagem") e explosão de materiais no M1:** Misturar modelos de Kenney, Quaternius, KayKit e Poly Pizza mantendo os shaders/texturas originais de cada pacote gera paletas conflitantes e dezenas de SetPass extras. Regra de ferro: todo modelo importado precisa ser convertido para Jogo/Toon com materiais compartilhados por bioma/paleta.
- **Regressão silenciosa sem revisão cruzada entre IAs:** Como não há mais revisão cruzada para economizar tokens, toda alteração feita por Claude Code ou Antigravity precisa obrigatoriamente de prova objetiva (teste EditMode, prova no Play, print comparativo ou medição no S24 FE).
- **Recorte de neblina vs. silhuetas de eventos distantes:** Com neblina fechando perto de 190 m e câmera em 240 m, ilhas altas (Vulcão), navios surgindo a 120 m e o avião circulando no Final precisam ser checados para não surgirem "cortados" do nada no horizonte.

---

## 2. Plano técnico detalhado (M0 a M6)

### Divisão de território (para trabalhar em paralelo sem conflito no Git)

- **Claude Code (Núcleo, Lógica, Integração, Provas e Commits):** Scripts/Core/, Scripts/Combate/, Scripts/Jogador/, Scripts/Mundo/SistemaIlhas.cs, OrigemFlutuante.cs, RaizIlha.cs, CicloDia.cs, Scripts/Qualidade/, Scripts/Audio/, Scripts/UI/HUD.cs, HUD.Base.cs, HUD.Final.cs, Jogo.Testes/ e execução das ferramentas .ps1.
- **Antigravity (Arte, Shaders, Construtores de Cena/Ilha/Navio, Efeitos e Painéis de UI):** Shaders/, Editor/MontarIlha*.cs, Editor/GerarTerreno*.cs, Editor/MontarNavio*.cs, Editor/MontarAtlasUI.cs, Editor/MontarTemaUI.cs, Editor/MontarEfeitos.cs, Scripts/Construcao/CombinadorMalhasJangada.cs, Scripts/Eventos/ (visuais/feedbacks), Scripts/UI/HUD.* dos módulos novos e ferramentas/blender/.

### M0 — Fechar Pontas Soltas, Destravar Combinador e Linha de Base

- [x] **M0-01 — Fechar e commitar a Ilha Vulcão**
  - **Problema provável / o que olhar:** Cena escrita mas não montada; chave vulcao.pegar_nucleo ausente na tabela pt-BR; falta validação do Lava.shader em build Android e do fluxo completo com o Farol de Resgate.
  - **Melhoria técnica:** Inserir vulcao.pegar_nucleo (e auditar demais chaves vulcao.*) em Resources/Textos/pt-BR.json; rodar MontarIlhaVulcao.Montar; conferir atribuição de RaizIlha, ZonaCalor (nível 3) e PontoEstresse na cena aditiva; validar shader no build Android sem variações quebradas.
  - **Critério de pronto (medível):** testar.ps1 100% verde (incluindo teste de chaves da tabela), provar-final.ps1 passando com a estação Farol real, fotografar-ilha.ps1 -Bioma vulcao gerando vistas limpas e gerar-apk.ps1 -EstresseIlha vulcao compilando com 0 erros/avisos.
  - **Risco para os 60 fps:** Médio (Lava.shader e partículas de fumaça/cinzas podem gerar overdraw alto na cratera).
  - **Quem faz e arquivos:** Claude Code — Resources/Textos/pt-BR.json, execução de MontarIlhaVulcao, testar.ps1, provar-final.ps1, fotografar-ilha.ps1.

- [x] **M0-02 — Corrigir regressão de triângulos no CombinadorMalhasJangada (antecipado do M5)**
  - **Problema provável / o que olhar:** A jangada 10×10 combinada num único bloco por material impede frustum culling, dobrando triângulos na cena de estresse (227 mil → 419 mil) e subindo GPU de 8,6 ms para 9,4 ms.
  - **Melhoria técnica:** Particionar a combinação em setores espaciais fixos (blocos de 3×3 ou 4×4 células por material) com Bounds recalculados por setor e manter o log [Combinador] blocos= lotes= originais_ligados= para auditoria.
  - **Critério de pronto (medível):** testar.ps1 verde + teste-celular.ps1 no APK -Estresse reduzindo triângulos para ≤ 260 mil, mantendo chamadas de desenho ≤ 180 e GPU ≤ 8,6 ms no S24 FE.
  - **Risco para os 60 fps:** Positivo (reduz custo de vértices e recupera ~0,8–1,2 ms de GPU).
  - **Quem faz e arquivos:** Antigravity — Scripts/Construcao/CombinadorMalhasJangada.cs.

- [x] **M0-03 — Conferência da Ilha Pirata, AtlasUI e glifos do TextMeshPro**
  - **Problema provável / o que olhar:** Areia da Ilha Pirata ainda não remontada/fotografada após ajuste; 10 ícones da E2/E7 possivelmente fora do AtlasUI.spriteatlasv2; caracteres acentuados ou símbolos novos de pt-BR.json e creditos.txt ausentes do atlas estático da fonte Fredoka.
  - **Melhoria técnica:** Rodar MontarIlhaPirata; atualizar MontarAtlasUI para incluir todas as subpastas de ícones novos em página única 1024×1024 (ASTC 4×4, sem mipmaps); atualizar MontarTemaUI gerando conjunto de caracteres a partir de todos os caracteres únicos presentes em pt-BR.json + creditos.txt.
  - **Critério de pronto (medível):** fotografar-ilha.ps1 -Bioma pirata + comparar-prints.ps1 confirmando areia equilibrada; novo teste EditMode em testar.ps1 garantindo que todo caractere de pt-BR.json existe no TMP Font Asset e que todos os ícones ativos pertencem ao AtlasUI.
  - **Risco para os 60 fps:** Positivo (elimina quebras de batching na HUD).
  - **Quem faz e arquivos:** Antigravity — Editor/MontarAtlasUI.cs, Editor/MontarTemaUI.cs, Editor/MontarIlhaPirata.cs.

- [x] **M0-04 — Medição completa de linha de base no S24 FE**
  - **Problema provável / o que olhar:** Faltam medições reais no aparelho para cena normal atual, Navio Tier 2 e Ilha Vulcão.
  - **Melhoria técnica:** Adicionar suporte a estresse de Navio Tier 2 (se ainda não estiver no EstresseIlha/cena de estresse) e rodar a bateria no S24 FE via Wi-Fi com Unity fechado durante a coleta (evitando queda do adb), registrando tudo em Capturas/linha-de-base.md.
  - **Critério de pronto (medível):** Relatórios gerados por teste-celular.ps1 e desempenho.ps1 gravados em Capturas/linha-de-base.md com FPS médio, 1% pior, GPU ms, chamadas de desenho e memória de Normal, Vulcão e Navio Tier 2.
  - **Risco para os 60 fps:** Nenhum (medição diagnóstica).
  - **Quem faz e arquivos:** Claude Code — Scripts/Qualidade/EstresseIlha.cs, ferramentas/gerar-apk.ps1, Capturas/linha-de-base.md.


### M1 — Qualidade Visual das 4 Ilhas, Navios e Legibilidade Mobile

- [x] **M1-01 — Troca de modelos procedurais feios nas 4 ilhas por pacotes CC0 unificados**
  - **Problema provável / o que olhar:** Modelos gerados por script no Blender (árvores, pedras, ruínas, navio encalhado, baús, minérios, flora) com silhuetas geométricas repetitivas ou proporções desiguais frente à altura da câmera em 1ª pessoa (1,7 m).
  - **Melhoria técnica:** Substituir ativos orgânicos e de cenário pelos pacotes CC0 listados na Seção 4; padronizar pivô na base, escala real, colisores primitivos (Box/Capsule/Sphere, evitando MeshCollider pesado em props) e remapeamento obrigatório para materiais Jogo/Toon com Enable GPU Instancing ligado; registrar licenças no CREDITOS.md.
  - **Critério de pronto (medível):** fotografar-ilha.ps1 -Bioma savana|caverna|pirata|vulcao + comparar-prints.ps1 mostrando salto claro de composição/silhueta; testar.ps1 100% verde; CREDITOS.md atualizado com 100% dos pacotes novos.
  - **Risco para os 60 fps:** Alto se houver muitos materiais distintos ou alta contagem de vértices por prop (mitigar mantendo ≤ 4 materiais por ilha e props < 800 triângulos).
  - **Quem faz e arquivos:** Antigravity — Arte/Fontes/Pacotes/, Editor/ImportarModelos*.cs, Editor/MontarIlhaSavana.cs, MontarIlhaCaverna.cs, MontarIlhaPirata.cs, MontarIlhaVulcao.cs, CREDITOS.md.

- [x] **M1-02 — Polimento visual dos Navios Piratas Tier 1 e Tier 2**
  - **Problema provável / o que olhar:** Casco, mastros, velas, tombadilho e canhões feitos por script podem parecer blocos retos à distância ou no embarque; atiradores do Tier 2 precisam de leitura clara de postura (abaixado vs. exposto).
  - **Melhoria técnica:** Combinar peças do Kenney Pirate Kit já existente no projeto (canhões, velas, mastros, barris, baús, amuradas, prancha) sobre a estrutura do casco, mantendo intactas as caixas de piso do PlataformaNavio e os PontoDeSubida; diferenciar visualmente Tier 1 (vela clara/remendada, 1 mastro) de Tier 2 (velas escuras com emblema, 2 mastros, tombadilho destacado); aplicar material Jogo/Toon unificado.
  - **Critério de pronto (medível):** provar-navio.ps1 -Tier 1 e -Tier 2 passando sem erro de embarque/escorregamento + prints comparativos de aproximação e convés via fotografar.ps1 / comparar-prints.ps1.
  - **Risco para os 60 fps:** Médio (evitar múltiplas luzes ou transparências nas velas; usar recorte alpha-clip se houver vela rasgada).
  - **Quem faz e arquivos:** Antigravity — Editor/MontarNavio.cs, Editor/MontarNavio.Tier2.cs, Modelos/Navio/.

- [x] **M1-03 — Paleta por bioma, transição de atmosfera, praia/espuma e fallback Médio/Baixo**
  - **Problema provável / o que olhar:** Transição brusca de neblina ao se aproximar da ilha; contraste baixo na Caverna ou Vulcão quando o jogo cai para URP Médio/Baixo (sem HDR/bloom/luzes extras); praia sem transição úmida/espuma convincente.
  - **Melhoria técnica:** Calibrar cores lineares (respeitando conversão sRGB→Linear já corrigida no CicloDia) nos BiomaDefinicao (Savana quente dourada, Caverna frio-rochoso, Pirata tropical saturado, Vulcão cinza-âmbar); adicionar tintura de areia molhada perto de y = 0 no terreno das ilhas e calibrar raio de espuma costeira em AguaGlobais; garantir que Jogo/Emissivo, Lava.shader e a tocha global no Jogo/Toon continuem perfeitamente legíveis sem bloom e sem luzes extras nos perfis URP_Medio e URP_Baixo.
  - **Critério de pronto (medível):** fotografar-ilha.ps1 nas 4 ilhas nos perfis Alto e Baixo + medição no S24 FE (gerar-apk.ps1 -EstresseIlha para as 4 ilhas) mantendo GPU ≤ 11,5 ms antes de avançar para o M2.
  - **Risco para os 60 fps:** Baixo a médio (neblina e cores globais são gratuitas; cuidado apenas com instruções de fragmento no Lava.shader).
  - **Quem faz e arquivos:** Claude Code — Scripts/Mundo/BiomaDefinicao.cs, Scripts/Mundo/SistemaIlhas.cs, Scripts/Mundo/CicloDia.cs, Scripts/Mundo/AguaGlobais.cs, Shaders/Lava.shader (revisão de fallback).

- [x] **M1-04 — Legibilidade de puzzles e colecionáveis à distância + exceção da Camada 8**
  - **Problema provável / o que olhar:** RaizIlha pode jogar peças interativas ≤ 2,5 m na camada 8 (sumindo a 45–60 m nos perfis mais baixos); colecionáveis e gatilhos se misturam com pedras/arbustos em telas pequenas de celular.
  - **Melhoria técnica:** Em RaizIlha, excluir explicitamente da camada 8 qualquer hierarquia contendo Colecionavel, ControladorPuzzle, InteragivelPuzzle ou contêiner de saque; padronizar código visual legível a 30–40 m (base/pedestal contrastante, brilho pulsante leve no Jogo/Emissivo sem depender de bloom, e cor de estado "inativo vs. ativado" distinta para daltonismo — forma + brilho, não só cor).
  - **Critério de pronto (medível):** Novo teste EditMode em testar.ps1 garantindo que 0 objetos de puzzle/colecionável das 4 cenas aditivas estão na camada 8 + prints das 4 ilhas confirmando identificação clara de gatilhos a média distância.
  - **Risco para os 60 fps:** Muito baixo (poucos objetos por ilha).
  - **Quem faz e arquivos:** Claude Code — Scripts/Mundo/RaizIlha.cs, Scripts/Puzzles/Colecionavel.cs, Scripts/Puzzles/InteragivelPuzzle.cs.


### M1 (acréscimo do Portão 0, 28/11/2026) — análise visual do Claude do PC e do Gemini

> **Portão 0 aprovado:** as capturas de `Capturas/para-analise` viraram a nova base (`Capturas/antes` = 9 vistas, `Capturas/antes-ilhas` = 40 fotos das ilhas). No M1, **começar pelo M1-05**, que é a base das outras. GPU Instancing: vale a seção 0 (com o SRP Batcher ligado, medir antes de contar com ele). Tarefas que cruzam os territórios: combinar antes os nomes das propriedades; cada um faz o seu lado.
>
> **Pacotes CC0** (além do Kenney Nature Kit e Survival Kit em `Arte/Fontes/Pacotes`): KayKit Dungeon Remastered, KayKit Resource Bits, Quaternius Ultimate Stylized Nature Pack. Confirmar CC0 na página e registrar no CREDITOS.md; se o itch.io não deixar baixar pelo terminal, o Arthur baixa.

- [x] **M1-05 — Costa de todas as ilhas (base)**
  - **Problema:** o anel de espuma flutua descolado da areia e a beira da praia tem pontas triangulares duras.
  - **Montagem (GerarTerreno\*):** suavizar o ruído da borda (sem bicos); assar por ilha uma máscara 128×128 R8 (linear, clamp, bilinear) com a altura do terreno perto do nível do mar (y de −4 a +2 m → 0..1); pintar areia molhada (cor de vértice mais escura) entre y −0,3 e +0,6 m.
  - **Oceano.shader + AguaGlobais:** enviar a máscara da ilha mais próxima (`_MascaraIlhaTex` + `_MascaraIlhaBounds`, respeitando a OrigemFlutuante) e usar 1 leitura dela para a água rasa (turquesa → mar fundo) e para a faixa de espuma seguindo o contorno real. Sem textura de profundidade. Fallback limpo para ilha sem máscara.
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).
  - **Quem faz:** Antigravity (GerarTerreno\*, Oceano.shader) + Claude Code (AguaGlobais).

- [x] **M1-06 — Ilhas planas e vazias** (pranchas e `ilha-*-20_ilha_de_dentro`)
  - **Problema:** por fora são "panquecas" de areia de uma cor; por dentro parecem cena de teste.
  - **Relevo:** dunas e desníveis na Savana, falésias e rochas na beira da Pirata, encosta irregular no Vulcão; na Caverna, quebrar o anel simétrico de pedras iguais em volta do cone (paredões mais altos atrás e dos lados, frente aberta em enseada, corredor livre de 12–15 m da água até a boca).
  - **Chão variado:** areia → cascalho úmido → terra (cor de vértice), manchas de grama, trilhas. Nada de chão liso de uma cor.
  - **Densidade e escala:** grupos (1 objeto principal + 2–3 médios + detalhes), vegetação de costa, pedregulhos e uma referência de escala humana legível do mar a 80–120 m (ex.: estrutura de mina ou cais quebrado na Caverna; equivalente nas outras).
  - **Camada 8:** decoração pequena vai para ela; puzzles, braseiros, engrenagens, saques e colecionáveis NUNCA (com teste).
  - **Topo da troca por CC0** (tudo no Jogo/Toon, 3–4 materiais por ilha, colisores primitivos, folhas sólidas ou alpha-clip): ruínas da Pirata (muros cinza lisos), totens da Savana (parecem lixeiras), pilares de basalto e escadaria do Vulcão (caixas), rochas da Caverna (bolhas escuras iguais).
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-07 — Entrada da Caverna** (`ilha-caverna-20`)
  - Fechar a fresta à esquerda do arco com rochedos e emoldurar a boca com vigas de mina.
  - Remover os cones escuros e os blocos verdes quadrados sob as tochas; usar tochas e braseiros do KayKit.
  - Luz quente barata, sem Point Light nem bloom: cor de vértice âmbar com queda em 3,5–4,5 m nas rochas e no chão perto de cada tocha + billboard aditivo suave pulsando, sem alocação.
  - Manter os cristais e cogumelos emissivos.
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-08 — Luz do entardecer e sombras**
  - No contra-luz a ilha vira uma massa quase preta: levantar a cor ambiente (equador e chão) do entardecer em espaço linear, para um roxo-azulado suave; se couber, rim light sutil no Jogo/Toon com a cor do sol.
  - Água rasa do entardecer mais dessaturada e quente, não turquesa.
  - Sombras serrilhadas na areia: URP_Alto com 2 cascatas (a 1ª nos primeiros 18–22 m), depth bias ~1,0, normal bias ~1,5–2,0, soft shadows; decoração pequena sem sombra. Conferir Médio e Baixo.
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-09 — Fumaça do Vulcão:** hoje são cubos pretos flutuando sobre a cratera. Trocar por fumaça de partículas macias (pool, poucas partículas). Rios de lava mais largos e brilhantes, legíveis sem bloom.
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-10 — Embaixo da jangada** (`jogo-04`): ainda parece ferro-velho. No máximo 1 flutuador a cada 2 células, perto das bordas e quinas, em 2 materiais apagados (madeira e plástico desbotado).
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-11 — Tempestade** (`jogo-05`): faixa escura dura logo acima do horizonte. Suavizar céu, neblina e horizonte (mesma cor da neblina no horizonte).
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M1-12 — Água nova no estilo da referência** (`Arte/Referencias/delta-force-agua/README.md` + os 6 quadros). Hoje é ciano de piscina, uniforme e opaca (`jogo-01`, `06` e `07`). Estilizada, pelo caminho barato:
  - cor funda (azul-petróleo) na média e longa distância; turquesa só no raso (máscara do M1-05) e bem perto;
  - transparência perto da câmera SEM textura de profundidade: água semitransparente perto (alpha por distância e ângulo) + no Jogo/Toon os objetos abaixo da superfície recebem tinta de absorção pela profundidade sob a onda (mesma fórmula das ondas num include compartilhado; o vermelho some primeiro), assim flutuadores, peixes e tubarão aparecem por baixo e vão ficando azuis com a profundidade; refração com a textura opaca da câmera só no perfil Alto, em meia resolução, se couber;
  - reflexos: céu + sonda de reflexo (cubemap) da jangada e da ilha; reflexo planar só no Alto, em meia resolução, se couber;
  - espuma e respingo onde a água encosta (jangada, ilhas, entulho) + faixa molhada;
  - linha d'água na tela ao nadar: pós-processamento que compara cada pixel do plano próximo da câmera com a altura das ondas (em cima a superfície, embaixo o mundo submerso, a linha ondulando);
  - embaixo d'água: absorção e visibilidade de ~15–25 m, mantendo as cáusticas e os raios de sol atuais;
  - **fórmula das ondas intocável**;
  - vistas novas no fotógrafo: "nadando na linha d'água" e "embaixo da jangada de perto".
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).


### M2 — Sensação de Jogo (Game Feel) e SFX Essenciais

- [x] **M2-01 — Polimento de sensação do combate (armas, mira assistida e retorno de acerto)**
  - **Problema provável / o que olhar:** Golpes de lança/espada e disparos de arco/besta/canhão podem parecer "leves" no toque; mira assistida pode brigar com o dedo ao mirar pontos fracos móveis do navio ou atiradores que se abaixam.
  - **Melhoria técnica:** Adicionar flash breve de material (propriedade em MaterialPropertyBlock no Jogo/Toon, zero alocação) no alvo atingido; partículas leves de impacto via PoolObjetos; impulso sutil de recuo na mão + micro-tremida em SensacaoCamera diferenciada (corpo a corpo vs. canhão); vibração curta graduada (15 ms acerto comum, 30 ms canhão/ponto fraco); ajustar suavização e prioridade de alvo na LogicaMiraAssistida (priorizar atirador exposto e ponto fraco dentro do cone central).
  - **Critério de pronto (medível):** provar-combate.ps1 e provar-navio.ps1 -Tier 1|2 verdes com taxa de acerto mantida ou superior + medir-lixo.ps1 ≤ 5 B/quadro durante disparos contínuos.
  - **Risco para os 60 fps:** Baixo (usar MaterialPropertyBlock e pool pré-aquecido evita alocação e quebra de batching permanente).
  - **Quem faz e arquivos:** Claude Code — Scripts/Combate/*, Scripts/Jogador/SensacaoCamera.cs, Scripts/Jogador/FerramentasJogador.cs.

- [ ] **M2-02 — Leitura dramática do Navio Pirata (chegada, canhão, rendição e abordagem)**
  - **Problema provável / o que olhar:** Anel de aviso do canhão pode sumir contra a espuma branca da água ou na tempestade; momento exato em que o navio se rende e libera a abordagem pode passar despercebido no calor do combate; brilho no cano do atirador Tier 2 pode ser pequeno demais no celular.
  - **Melhoria técnica:** Anel de aviso do CanhaoPirata com preenchimento progressivo (tempo exato do impacto) e contraste duplo (borda escura + centro âmbar/vermelho) seguindo Ondas.AlturaEm; efeito visual inequívoco na rendição (bandeira branca subindo no mastro + coluna fina de fumaça cinza nos pontos fracos destruídos + destaque sutil na prancha/escada); telegráfico do AtiradorPirata com brilho/faísca clara 0,6–0,8 s antes do tiro.
  - **Critério de pronto (medível):** provar-navio.ps1 -Tier 1 e -Tier 2 passando com captura de quadros dos estados (aviso de canhão, brilho do atirador, rendição, abordagem) aprovados visualmente.
  - **Risco para os 60 fps:** Baixo (efeitos curtos reaproveitados do pool).
  - **Quem faz e arquivos:** Antigravity — Scripts/Eventos/NavioPirata.cs, Scripts/Eventos/CanhaoPirata.cs, Scripts/Eventos/AtiradorPirata.cs.

- [ ] **M2-03 — Sensação de Aviões, Sinalizador, Drop, Mergulho, Puzzles, Calor e Final**
  - **Problema provável / o que olhar:** Jogador pode não perceber a janela útil para disparar o sinalizador nem entender se o avião viu o tiro; drop pode se perder entre ondas; puzzles em sequência podem dar pouco retorno ao acertar ou errar um passo; Farol + 3 sinalizadores no final precisam de clímax claro.
  - **Melhoria técnica:**
    - **Avião/Sinalizador:** fumaça/rastro de alto contraste no SinalLuminoso (visível contra céu claro e à noite); balanço de asas + clarão/sinal de confirmação imediato no Aviao ao reconhecer o disparo; coluna de fumaça vertical alta e fina no SupplyDrop (com Billboard simples, sem overdraw excessivo).
    - **Mergulho e Calor:** transição suave de FOV/distorção leve ao mergulhar e pulso sutil nas bordas da tela em calor nível 3 ou fôlego < 25%.
    - **Puzzles e Progressão:** feixe/partícula curta saindo do gatilho acionado em direção à porta/recompensa (ou pulso de erro distinto ao errar Sequência); efeito sutil de partículas/brilho na tela ao subir de nível.
    - **Final:** feixe volumétrico leve (cone aditivo único, 1 draw call) girando no Farol de Resgate à noite e luz de sinalização no bote de resgate.
  - **Critério de pronto (medível):** provar-final.ps1 verde + testar.ps1 verde + verificação visual de sequência no S24 FE via menu de depuração.
  - **Risco para os 60 fps:** Médio nas colunas de fumaça e feixe do farol (limitar partículas simultâneas ≤ 12 por emissor e usar malha simples no feixe).
  - **Quem faz e arquivos:** Antigravity — Scripts/Eventos/Aviao.cs, SinalLuminoso.cs, SupplyDrop.cs, DiretorFinal.cs, Scripts/Puzzles/ControladorPuzzle.cs, Scripts/Construcao/EstacaoVisual.cs.

- [x] **M2-04 — Preenchimento dos ganchos do SistemaAudio com SFX essenciais (CC0)**
  - **Problema provável / o que olhar:** SistemaAudio.Tocar está ligado no código mas sem clipes em Resources/Audio, deixando avisos críticos (avião se aproximando, canhão disparando, tubarão mordendo, acerto, puzzle resolvido, falta de ar) totalmente mudos.
  - **Melhoria técnica:** Implementar pool fixo de AudioSource (ex.: 8 canais 2D/3D, variação leve de pitch ±8% para não soar robótico, zero alocação no Update) e popular os 15–20 EventoAudio mais críticos com clipes curtos CC0 (Kenney Audio / Freesound CC0 em Vorbis mono, comprimidos para manter APK leve); adicionar controle simples de volume/mudo no menu de pausa (já existente) e registrar no CREDITOS.md.
  - **Critério de pronto (medível):** Teste EditMode em testar.ps1 verificando que todo EventoAudio crítico aponta para um AudioClip válido; medir-lixo.ps1 mantendo 0 B/quadro no áudio; aumento de APK ≤ 3 MB no gerar-apk.ps1.
  - **Risco para os 60 fps:** Muito baixo (pool fixo de 8 canais Vorbis/Decompress on Load para SFX curtos).
  - **Quem faz e arquivos:** Claude Code — Scripts/Audio/SistemaAudio.cs, Resources/Audio/, CREDITOS.md.


- [x] **M2-05 — Braços e nado em primeira pessoa** (braçadas do vídeo de referência) — *reaberta em 29/11 pelo Portão 1: continua na A6 do Bloco A*
  - Braços com modelo e animação de verdade (ossos + clipes de nado, ou procedural com curvas bem feitas), alternando estica e puxa, com a câmera balançando no ritmo e afundando um pouco a cada puxada.
  - A mão atual parece de brinquedo (dedos em bloco): melhorar o braço e a mão.
  - Na `jogo-09`, uma forma laranja enorme tampa o canto esquerdo: descobrir o que é (mão ou martelo perto demais da câmera?) e corrigir.
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).


### M3 — Interface dos Sistemas Novos e Coerência Multi-Tela

- [x] **M3-01 — Coerência visual de Bússola, Diário, Termômetro, Fôlego e Barra do Alvo**
  - **Problema provável / o que olhar:** Elementos adicionados da E2 à E12 (bússola, diário, termômetro de calor, barra de oxigênio, barra de vida de alvo/navio, avisos de XP/nível) podem destoar da estética madeira/latão/Fredoka aprovada na P6 ou usar formas cruas.
  - **Melhoria técnica:** Unificar todos os widgets novos sob TemaUI (placas 9-slice do AtlasUI, borda latão/madeira, fonte Fredoka com contorno #24160C e sombra); dar estados visuais claros ao termômetro (0–3 com mudança progressiva de ícone/cor) e à barra de fôlego (só aparece embaixo d'água); barra de vida do alvo (tubarão, ponto fraco, atirador) compacta e com nome/ícone da facção apenas durante engajamento ativo; organizar o Diário com abas limpas (Biomas/Ilhas, Pistas/Puzzles, Progresso).
  - **Critério de pronto (medível):** fotografar.ps1 + comparar-prints.ps1 mostrando todos os elementos novos integrados à paleta P6 sem aumento de chamadas de desenho da UI (tudo no AtlasUI).
  - **Risco para os 60 fps:** Baixo (evitar LayoutGroup sendo reconstruído todo quadro; atualizar barras apenas quando o valor mudar).
  - **Quem faz e arquivos:** Antigravity — Scripts/UI/HUD.Calor.cs, HUD.Oxigenio.cs, HUD.Bussola.cs, HUD.Diario.cs, HUD.Alvo.cs (ou módulos equivalentes de painéis novos).

- [x] **M3-02 — Layout à prova de sobreposição em 16:9, 20:9 e 21:9 + Higiene de Raycast**
  - **Problema provável / o que olhar:** Avisos no topo, bússola, barra de fôlego (y -222), alerta de tubarão/navio e botão DEPURAR podem se sobrepor em telas 16:9 ou sofrer corte do entalhe da câmera em 20:9/21:9; elementos decorativos com raycastTarget = true roubam toques da câmera/joystick.
  - **Melhoria técnica:** Estabelecer faixas verticais exclusivas sob AreaSegura (topo centro: bússola compacta → logo abaixo: avisos temporários → abaixo: barra de alvo ou oxigênio com prioridade mútua); garantir raycastTarget = false em todos os textos, ícones, barras de status, vinhetas e fundos não clicáveis; estender FotografoVistas com 2 vistas extras de UI (ex.: HUD com bússola + calor + alvo + oxigênio e Diário aberto) para prova automática.
  - **Critério de pronto (medível):** fotografar.ps1 -Largura 1920, padrão (2340) e -Largura 2520 sem nenhuma sobreposição visual + teste EditMode em testar.ps1 checando ausência de raycastTarget indevido em elementos não-interativos.
  - **Risco para os 60 fps:** Positivo (menos raycastTarget reduz custo do GraphicRaycaster a cada toque).
  - **Quem faz e arquivos:** Claude Code — Scripts/UI/HUD.cs, Scripts/UI/HUD.Base.cs, Scripts/UI/HUD.Final.cs, Scripts/Qualidade/FotografoVistas.cs.

- [ ] **M3-03 — Descobrimento sem tutorial (Affordance pura no botão principal e no Usar)**
  - **Problema provável / o que olhar:** Sem tutorial, o jogador precisa entender sozinho como disparar o sinalizador, usar a tocha nos braseiros, abordar o navio, vestir/usar a roupa térmica e ligar o Farol de Resgate à noite.
  - **Melhoria técnica:** Garantir troca imediata do ícone e anel de estado no botão principal conforme a ferramenta na mão (ex.: pistola sinalizadora mostra munição restante no próprio botão e pulsa suavemente quando há avião no céu); prompts curtos de 2–3 palavras no botão Usar vindos do pt-BR.json (ex.: "Acender braseiro", "Subir no navio", "Abrir saque", "Ligar farol"); quando uma ação exige item/condição (ex.: farol de dia, fechadura sem chave), feedback de 1 linha objetiva sem tom didático.
  - **Critério de pronto (medível):** testar.ps1 (todas as chaves novas na tabela pt-BR.json) + validação prática no Portão 3 pelo Arthur sem nenhuma explicação verbal externa.
  - **Risco para os 60 fps:** Nenhum.
  - **Quem faz e arquivos:** Antigravity — Scripts/UI/HUD.Controles.cs (ou ControlesToque.cs), Resources/Textos/pt-BR.json (revisão de microcopy de ação).


- [x] **M3-04 — Ícone do gancho:** no botão principal e na barra ainda parece fogos de artifício; trocar por um gancho claro (`jogo-07`, `jogo-09`).
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).

- [x] **M3-05 — Custo dos materiais:** ainda aparece "2/14"; mostrar "2 (14)", com o que precisa em destaque e o que tem pequeno, em verde quando dá e vermelho quando falta (mochila e construir).
  - **Prova:** prints antes e depois das vistas citadas (`fotografar.ps1` / `fotografar-ilha.ps1 -Bioma`, no perfil Alto e conferindo no Baixo) + checagem no S24 FE no portão do bloco (60 fps, GPU ≤ 11,5 ms, sem aquecer; chamadas de desenho medidas como alerta — regra de 29/11, item 11 da seção 0).


### M4 — Robustez, Save/Load, Segundo Plano e Origem Flutuante

- [x] **M4-01 — Corrigir determinismo visual de barril e caixote no entulho**
  - **Problema provável / o que olhar:** Hoje barril e caixote alternam por um contador global; ao salvar e recarregar, um entulho que era barril pode virar caixote.
  - **Melhoria técnica:** Substituir o contador global por um identificador de variante persistido no dado do item flutuante (ou hash determinístico baseado no ID único / posição inicial salva), mantendo retrocompatibilidade com saves v3 antigos que tenham variante = 0.
  - **Critério de pronto (medível):** Novo teste EditMode em testar.ps1 salvando e recarregando 20 entulhos e provando 100% de identidade visual antes e depois do load.
  - **Risco para os 60 fps:** Nenhum.
  - **Quem faz e arquivos:** Antigravity — Scripts/Mundo/ItemFlutuante.cs, Scripts/Mundo/GeradorEntulho.cs, Scripts/Core/Dados/EstadoJogo.cs (campo opcional compatível).

- [x] **M4-02 — Matriz de Save/Load v3 em estados extremos + Volta do segundo plano**
  - **Problema provável / o que olhar:** Recarregar save feito em cima do navio pirata, embaixo d'água, com avião/drop ativo ou no meio do Final pode deixar o jogador afogando, preso na água longe da jangada, duplicar o avião ou perder o estado do Farol. Além disso, minimizar o app no Android (OnApplicationPause / OnApplicationFocus) pode deixar o jogador sofrendo dano ou perder a janela do avião.
  - **Melhoria técnica:** Auditar Partida.Salvar/Carregar e ArmazemSave para todos os 7 cenários críticos (navio ativo/abordado, mergulho com oxigênio parcial, avião em voo, drop na água, puzzle parcialmente resolvido em sequência, ciclo do Farol/Final, migração v2 → v3); ao perder foco no Android, pausar automaticamente via PausaJogo e disparar save seguro apenas se o estado já estiver carregado (Carregado == true), restaurando o foco com pausa aberta para o jogador não tomar dano surpresa; corrigir eventual resquício de timers que não respeitem Time.timeScale == 0.
  - **Critério de pronto (medível):** Suíte nova RobustezSaveTestes no testar.ps1 cobrindo os 7 cenários de ida e volta + migração v2 → v3, 100% verde sem exceções nem perda de inventário/progresso.
  - **Risco para os 60 fps:** Nenhum (evitar salvar durante frames de combate pesado; usar gravação atômica já existente).
  - **Quem faz e arquivos:** Claude Code — Scripts/Core/Partida.cs, Scripts/Core/PausaJogo.cs, Scripts/Core/Dados/ArmazemSave.cs, Scripts/Testes/RobustezSaveTestes.cs.

- [x] **M4-03 — Origem Flutuante + Ciclo de vida do Pool sob estresse prolongado**
  - **Problema provável / o que olhar:** Recentralizar o mundo a cada 1 km com navio pirata navegando, avião no céu, drop caindo de paraquedas, projéteis em voo e cena aditiva de ilha aberta pode desalinhar trajetórias, descolar o jogador da prancha/convés ou deixar objetos órfãos fora do pool.
  - **Melhoria técnica:** Garantir que NavioPirata, Aviao, SupplyDrop, projéteis/flechas/balas de canhão e SinalLuminoso estejam inscritos em OrigemFlutuante (incluindo pontos de destino/alvos guardados em memória local no evento Recentrou); auditar PoolObjetos garantindo devolução obrigatória no OnDisable/despawn e capacidade máxima controlada para evitar crescimento infinito de memória após múltiplos encontros.
  - **Critério de pronto (medível):** Estender TesteViagem (rodar-no-play.ps1) para 10 km com ilha aditiva + navio + avião + drop ativos simultaneamente (0 erros de posição, 0 exceções, delta de memória ≤ 2 MB após 5 ciclos de spawn/despawn de navio e drop); provar-navio.ps1 -Tier 2 e provar-final.ps1 verdes.
  - **Risco para os 60 fps:** Positivo (evita vazamento de memória e picos de GC em sessões longas).
  - **Quem faz e arquivos:** Claude Code — Scripts/Mundo/OrigemFlutuante.cs, Scripts/Core/PoolObjetos.cs, Scripts/Qualidade/TesteViagem.cs, ajustes pontuais de assinatura Recentrou nos controladores de encontro.


### M5 — Desempenho, Overdraw e Teste Térmico no S24 FE

- [x] **M5-01 — LOD, GPU Instancing e orçamento de chamadas nas 4 ilhas e Navios**
  - **Problema provável / o que olhar:** Após a troca de modelos no M1, a Caverna já batia 385 chamadas de desenho e a Pirata 275; o Vulcão e o Navio Tier 2 junto à jangada 10×10 podem estourar o teto de ~11,5 ms de GPU no S24 FE.
  - **Melhoria técnica:** Ativar GPU Instancing nos materiais Jogo/Toon repetidos (árvores, pedras, arbustos, tábuas); adicionar LODGroup (ou troca para malha simplificada + cull a 120 m) nos props mais densos das ilhas; combinar malhas estáticas não-interativas de cada ilha por setor/material no momento da montagem (MontarIlha*, preservando objetos interativos/puzzles fora da malha combinada); calibrar distâncias da camada 8 em GerenciadorQualidade.AjustarCamera por perfil.
  - **Critério de pronto (medível):** gerar-apk.ps1 -EstresseIlha savana|caverna|pirata|vulcao e estresse de Navio Tier 2 no S24 FE com chamadas de desenho ≤ 220 em todas as ilhas, 60 fps estáveis e GPU ≤ 11,5 ms.
  - **Risco para os 60 fps:** Positivo (principal ganho de CPU/GPU do M5).
  - **Quem faz e arquivos:** Antigravity — Editor/MontarIlha*.cs, Editor/MontarNavio*.cs, Materiais/.

- [ ] **M5-02 — Auditoria de Overdraw (transparências) e Lixo de Memória (GC)**
  - **Problema provável / o que olhar:** Partículas sobrepostas (chuva da tempestade + fumaça do vulcão/drop + fogo/vapor das estações + respingos + espuma da água) matam a largura de banda de GPU mobile por overdraw; combates intensos e aberturas de mochila/diário podem reintroduzir alocações por quadro.
  - **Melhoria técnica:** Auditar todos os ParticleSystem em MontarEfeitos e nas cenas de ilha (reduzir tamanho de quad transparente, trocar quads com muita área vazia por malha/recorte justo, impor Max Particles estrito por efeito e reduzir taxa de emissão em 50% nos perfis Médio/Baixo); eliminar alocações residuais encontradas pelo Profiler (como eventual cópia desnecessária em Inventario.ParaSalvar() se acionada durante loot rápido).
  - **Critério de pronto (medível):** medir-lixo.ps1 registrando ≤ 5 B/quadro no código do jogo em cena de estresse + combate ativo; redução mensurável de GPU ms no S24 FE na tempestade + Vulcão.
  - **Risco para os 60 fps:** Positivo (reduz picos de GPU em cenas de chuva/fumaça e zera travadas de GC).
  - **Quem faz e arquivos:** Claude Code — Editor/MontarEfeitos.cs, Scripts/Qualidade/MedidorLixo.cs, Scripts/Qualidade/GerenciadorQualidade.cs.

- [x] **M5-03 — Bateria completa no S24 FE + Teste Térmico de 20 Minutos**
  - **Problema provável / o que olhar:** Medições curtas de 1–2 minutos escondem thermal throttling do Exynos no S24 FE após 10–15 minutos jogando, além de possíveis travadas no momento em que o GerenciadorQualidade troca de perfil de renderização.
  - **Melhoria técnica:** Rodar bateria completa de teste-celular.ps1 nas 4 ilhas, Navio Tier 2 e cena do Final, seguida de uma captura contínua de 20 minutos com desempenho.ps1 -Minutos 20 simulando uso intenso (tempestade + ilha/navio); calibrar histerese de degraus de resolução/perfil em DecisorQualidade para privilegiar escala de resolução antes de trocar o asset URP (que causou as únicas 2 travadas no protótipo E1c).
  - **Critério de pronto (medível):** CSV e resumo do desempenho.ps1 -Minutos 20 no S24 FE com FPS médio ≥ 59,5, 1% pior ≥ 52 fps, 0 travadas > 100 ms por código do jogo, GPU ≤ 11,5 ms nas cenas de estresse em Alto e memória estável (variação < 15 MB em 20 min).
  - **Risco para os 60 fps:** Positivo (valida estabilidade real de longa duração).
  - **Quem faz e arquivos:** Claude Code — Scripts/Qualidade/Logica/DecisorQualidade.cs, Resources/ConfiguracaoQualidade.asset, Capturas/linha-de-base.md.


### M6 — Balanceamento e Polimento de Ritmo de Campanha

- [x] **M6-01 — Auditoria matemática da curva de XP, economia e combate**
  - **Problema provável / o que olhar:** O teto de XP por janela de 10 minutos (ConfigProgressao) pode frear demais um jogador ativo ou deixar níveis 12–20 arrastados; custo de pólvora/cartuchos de sinalizador pode travar o evento dos aviões e o Final (que exige 3 sinalizadores); dano dos canhões Tier 2 pode destruir a jangada mais rápido do que o jogador consegue reagir.
  - **Melhoria técnica:** Criar um teste de simulação determinística em Jogo.Testes (sem cena) que projeta ganho de XP, consumo de fome/sede/calor, tempo até nível 20, economia de cartuchos de sinalizador (produção na Caverna + saque de navios vs. gasto em aviões + Final) e TTK (tempo para matar) de cada arma contra tubarão, navio Tier 1 e Tier 2; calibrar Balanceamento e ConfigProgressao com base nos gargalos encontrados.
  - **Critério de pronto (medível):** Teste de simulação em testar.ps1 validando: progressão coerente do nível 1 ao 20 sem parede de grind, saldo positivo de munição de sinalizador antes do Final, e provar-combate.ps1 / provar-navio.ps1 -Tier 1|2 dentro das faixas-alvo de tempo.
  - **Risco para os 60 fps:** Nenhum.
  - **Quem faz e arquivos:** Claude Code — Scripts/Core/Dados/Balanceamento.cs, Scripts/Progressao/ConfigProgressao.cs, Resources/Balanceamento.asset, Scripts/Testes/BalanceamentoSimulacaoTestes.cs.

- [ ] **M6-02 — Ajuste fino de tabelas de saque, receitas e intervalos de encontros**
  - **Problema provável / o que olhar:** Encontros sobrepostos (navio pirata + tempestade + avião no mesmo minuto) geram frustração no celular; saques de navios Tier 1/2 e drops de aviões Tier 1–3 podem parecer parecidos demais, tirando a emoção da progressão.
  - **Melhoria técnica:** Ajustar intervalos mínimos e janela de respiro entre encontros no LogicaDiretorEncontros (ex.: não iniciar ataque de navio logo após desmaio ou durante os primeiros minutos numa ilha); diferenciar claramente as tabelas de saque por tier (Navio Tier 1 focado em suprimentos/cartuchos, Tier 2 com metais/blueprints avançados; Avião Tier 1→3 escalando qualidade de comida/água/bônus ao lado do Kit de Reviver); revisar custos das receitas finais (receita_farol, roupa_termica, tanque_oxigenio, besta).
  - **Critério de pronto (medível):** testar.ps1 verde (incluindo testes de espaçamento de encontros) + campanha acelerada completa (nível 1 → 4 ilhas → Navios Tier 1/2 → 3 aviões → Final) rodando sem travas via menu de depuração.
  - **Risco para os 60 fps:** Nenhum.
  - **Quem faz e arquivos:** Antigravity — Resources/Receitas/, Scripts/Eventos/Logica/LogicaDiretorEncontros.cs, definições de loot em Resources/ / Editor/Preparar*.cs.

---

## 2B. Bloco A pós-Portão 1 (29/11/2026, Pedido-pos-portao-1.md)

- **Portão 1 aprovado com ajustes.** As capturas daquele dia viram a base: `Capturas/base-bloco-a/`.
- **Trabalho em paralelo (pedido do Arthur: "abra mais janelas"):** 3 janelas do Codex e 5 do Antigravity, cada uma com uma lista fechada de arquivos e um contrato comum (`ferramentas/externas/pedidos/bloco-a-contrato.txt`). O Claude junta, compila, testa, fotografa, mede e faz os commits.
- **Prova do bloco:** prints antes e depois de jogo-10, jogo-11, das 4 ilhas (de fora e de dentro), dos navios e da Caverna com a tocha na mão + catálogo `Arte/Fontes/Pacotes/USO-DOS-MODELOS.md` + uma prancha por pacote + 60 fps no S24 FE no fim.

- [x] **A0 — LOD de detalhes nas 4 ilhas** (Claude): `CombinadorIlha` com LOD de 60 m na Savana, Caverna e Vulcão, como na Pirata. **Prova:** 60 fps e GPU ≤ 11,5 ms no S24 FE nas 4 ilhas (as chamadas no pior ângulo ficam registradas como alerta; regra de 29/11, item 11 da seção 0).
- [x] **A1 — Paletas e rochas.**
  - **Causa provada:** o importador gerava cópias "calibradas" da paleta do KayKit por ilha que desbotavam tudo (madeira, laranja e vermelho viravam cinza-azulado), e os materiais puxavam a sombra para o azul.
  - **A1a** (Codex 1): atlas com as paletas originais, material `Rocha_<Bioma>` por ilha, normais suavizadas nas formas orgânicas.
  - **A1b** (Antigravity 3): Caverna sem anel simétrico, vegetação por fora, cores quentes por dentro.
  - **A1c** (Antigravity 4): terreno de todas as ilhas com normais suavizadas; Pirata com folhagem no lugar dos triângulos; pedras enterradas.
  - **A1d** (Antigravity 2): pedras do Vulcão.
- [x] **A2 — Tochas** (Antigravity 5): `MontarTochas` com chama de partículas, halo âmbar sem Point Light, tochas apagadas que se acendem e tocha da mão do RPG Tools.
- [x] **A3 — Linha d'água ao nadar e vista 11 embaixo da jangada** (Codex 2).
- [x] **A4 — Navios T1 e T2** (Antigravity 1): casco do Kenney Pirate Kit e convés de madeira pintada. O bug da foto da chegada do T1 fica com o Claude.
- [x] **A5 — Vulcão** (Antigravity 2): relevo, areia preta, lava visível e reenquadramento da vista de dentro (`PontoFotoDentro`).
- [x] **A6 — Braços** (Codex 3): reabre a M2-05.
- [x] **A7 — Pacotes inteiros.**
  - **A7a** (Codex 1): importação dos 8 pacotes KayKit, teste de modelos sem uso e pranchas.
  - **A7b** (Claude): catálogo `USO-DOS-MODELOS.md`.
  - **A7c** (Antigravity 1–5): modelos nas ilhas e nos navios.
  - **A7d** (Codex 3, depois da A7a): itens na mão e ícones da mochila.

## 2C. Ajustes do Bloco A (A8, 29/11/2026, Pedido-ajustes-bloco-A.md, parte 1)

- **Bloco A aprovado com estes ajustes.** O "antes" está em `Capturas/base-a8/`. Parar no portão; a fase 1 do Plano-evolucao.md só começa quando o Arthur liberar.
- **Janelas em paralelo:** 2 do Codex e 3 do Antigravity, com lista fechada de arquivos e contrato comum (`ferramentas/externas/pedidos/a8-contrato.txt`). O Claude cuida do tingidor por ilha, do importador, dos fotógrafos, da vitrine, do aquecimento dos shaders, da integração e das provas.
- **Prova:** prints antes e depois das vistas citadas no pedido, `HudLayoutTestes` verde, 60 fps e GPU ≤ 11,5 ms no S24 FE.

- [x] **A8-01 — Tocha presa à mão** (Codex 1 no jogo, Claude nas fotos). **Causa provada:** o fotógrafo prendia a tocha na câmera e desligava os braços. A "mão branca" da foto era uma pedra de salitre do cenário. No jogo, o prefab da tocha não tinha o ponto de encaixe ("Pega") dos outros itens.
- [x] **A8-02 — Item na mão fora dos botões** (Codex 1): posição e campo de visão próprios; `HudLayoutTestes` projeta o item na tela em 3 proporções e exige 0 sobreposição.
- [x] **A8-03 — Savana de dentro** (Antigravity 2): reenquadrar, tirar o que tampa a vista, muralha cinza só em puzzle, árvores secas cinza-bege.
- [x] **A8-04 — Arbustos no tom da ilha** (Antigravity 2 na Savana e na Pirata; Antigravity 3 na Caverna) com o `TingidorBioma` (Claude): cor de vértice numa cópia da malha, no mesmo material da ilha.
- [x] **A8-05 — Pedras da Caverna** (Antigravity 3 + importador do Claude). **Causa provada:** a textura das pedras já é escura (sRGB 0,41–0,54) e o material multiplicava por 0,55 em espaço linear, o que dá ~0,22 (quase preto).
- [x] **A8-06 — Casco dos navios** (Antigravity 1): tábuas pintadas, faixa na linha d'água, friso e portinholas com canhões.
- [x] **A8-07 — Água** (Codex 2; a câmera da vista 11 é do Claude): tom submerso no braço, gradiente, feixes, poeira e bolhas no Médio e no Alto; emenda da vista 11.
- [x] **A8-08 — Vitrine dos pacotes acima da água** (Claude).
- [x] **A8-09 — Pequenos:** A7d completa (Codex 1 + catálogo do Claude), enquadramento do aviso do canhão no T2 (Claude), gotas na lente (Codex 2; espera nas fotos, Claude), travada de 108 ms na Savana (aquecimento de shaders, Claude).

- **Prova de 30/11/2026 (S24 FE, Alto, 2 min por cena):** 60,0 fps, GPU de 8,3 a 10,3 ms, 0 travadas acima de 100 ms e aquecimento 0 nas 6 cenas.
- **Retorno do Arthur que fica para o próximo pedido** (não corrigido; `Capturas/para-analise/OBSERVACOES-DO-ARTHUR.md`): a tocha está pequena; a mão está feia (deformada, polegar para cima) e deve vir de um modelo 3D pronto; e os braços se deformam ao entrar na água, o que já acontecia antes do A8.
- **Decisão em aberto:** travessa de madeira embaixo das juntas da jangada (emenda da `jogo-11`).

## 3. Portões do Arthur (aprovação e teste no celular)

Para você não perder tempo testando coisas pela metade e manter o controle de qualidade sem revisão cruzada entre IAs, você só entra em 6 portões objetivos:

- **Portão 0 — fim do M0**
  - **O Arthur confere:** Prints das 4 ilhas (Savana, Caverna, Pirata com areia corrigida e Vulcão) + teste rápido no S24 FE dos efeitos da P7 (fogo, fumaça, folhas, tremidas, mão).
  - **Para aprovar e avançar:** Aprovar prints base (comparar-prints.ps1 -Aprovar) e apontar quais modelos procedurais estão mais feios para entrar no topo do M1.
- **Portão 1 — fim do M1**
  - **O Arthur confere:** Comparativos ANTES | DEPOIS das 4 ilhas e dos Navios Tier 1/2 + checagem rápida no celular na Caverna e no Vulcão (inclusive forçando perfil Baixo no menu de depuração).
  - **Para aprovar e avançar:** Aprovar visual unificado (-Aprovar) e confirmar se puzzles/colecionáveis são visíveis de longe na tela do celular.
- **Portão 2 — fim do M2**
  - **O Arthur confere:** Sessão guiada de ~15 min no S24 FE (com menu de depuração): testar combate, navio Tier 1/2, sinalizador + avião + drop, mergulho, 1 puzzle e o Final (com som ligado).
  - **Para aprovar e avançar:** Aprovar se o jogo "responde bem na mão", se os avisos (canhão, avião, acerto) são claros e anotar o que parece duro ou confuso.
- **Portão 3 — fim do M3**
  - **O Arthur confere:** Prints de fotografar.ps1 em 16:9, 20:9 e 21:9 com HUD cheia (bússola, calor, oxigênio, alvo, diário) + 5 min de toque no S24 FE sem ler nenhuma instrução.
  - **Para aprovar e avançar:** Confirmar zero sobreposição, estética alinhada à P6 e clareza dos botões contextuais sem tutorial.
- **Portão 4 — fim do M4**
  - **O Arthur confere:** Teste de "caos" de 10 min no S24 FE: minimizar o jogo, puxar barra de notificação, fechar o app à força e reabrir estando no navio, mergulhado e com drop ativo.
  - **Para aprovar e avançar:** Confirmar que nenhum estado quebra, o save volta íntegro e barril/caixote não trocam de aparência.
- **Portão 5 — fim do M5**
  - **O Arthur confere:** Revisão do relatório térmico de 20 min no S24 FE (apenas deixar o celular rodar o script e conferir sensação de temperatura + fluidez).
  - **Para aprovar e avançar:** Confirmar 60 fps estáveis, ≤ 11,5 ms GPU nas cenas de estresse e aquecimento confortável na mão.
- **Portão 6 — fim do M6**
  - **O Arthur confere:** Sessão real de jogador (30–45 min sem depuração) + corrida acelerada até os créditos finais no S24 FE.
  - **Para aprovar e avançar:** Aprovar ritmo de XP, dificuldade dos encontros e selar a tag da rodada de melhorias.

---

## 4. Guia de substituição de modelos CC0 (para o M1)

### O que NÃO vale trocar por pacote externo

- Terrenos esculpidos das 4 ilhas (já moldados para as praias, cavernas e cratera).
- Fundações, paredes, pilares e flutuadores da jangada (já pintados, aprovados e integrados ao combinador).
- Mão em 1ª pessoa e ferramentas já aprovadas na Frente 2/E4 (só retocar se alguma arma nova da E6 destoar).

### O que VALE trocar por pacotes CC0 (tudo convertido para o shader Jogo/Toon e registrado no CREDITOS.md)

- **Ilha Savana**
  - **Trocar:** Baobás, acácias, capim seco, pedras quentes, ossadas/totens.
  - **Onde buscar:** Quaternius (Ultimate Stylized Nature Pack / Savanna/Desert Nature — CC0) e Kenney (Nature Kit, que você já tem).
  - **Cuidado na importação:** Conferir contagem de triângulos nas copas das árvores (< 1.000 tris); remover folhas com transparência alpha-blend e usar geometria sólida ou alpha-clip no Jogo/Toon.
- **Ilha Caverna**
  - **Trocar:** Rochas de entrada/arco, estalactites, cogumelos, veios de minério, engrenagens, braseiros/tochas.
  - **Onde buscar:** KayKit (Dungeon Remastered / Resource Bits — CC0) para braseiros, tochas, portas, alavancas, rochas e minérios; Quaternius (Cave/Rock Packs).
  - **Cuidado na importação:** Os pacotes do KayKit têm silhueta estilizada muito limpa e já vêm com leitura excelente para celular; usar 1 textura/paleta compartilhada para manter 1 material só na caverna.
- **Ilha Pirata & Navios (T1/T2)**
  - **Trocar:** Navio encalhado, baús de tesouro, canhões, mastros, âncoras, palmeiras, ruínas costeiras, barris, cordames, piratas atiradores.
  - **Onde buscar:** Kenney (Pirate Kit — já no projeto) + KayKit (Skeletons / Adventurers ou Pirate Pack se CC0) + Quaternius (Modular Pirate/Tropical Assets).
  - **Cuidado na importação:** Unificar escala dos canhões e baús com a grade de 1,5 m da jangada; nos atiradores do Navio Tier 2, manter modelo com 1 material e poucos ossos (como validado na E1c).
- **Ilha Vulcão**
  - **Trocar:** Pilares de basalto, cristais/veios de obsidiana e titânio, válvulas/selos antigos, portão da cratera.
  - **Onde buscar:** KayKit (Resource Bits para cristais/minérios; Dungeon para portões/selos) + Poly Pizza (filtrar estritamente por licença CC0, buscando "low poly volcano rock", "low poly crystal", "low poly valve").
  - **Cuidado na importação:** No Poly Pizza, vários modelos são CC-BY ou têm malha suja/muitos materiais — sempre checar licença, zerar pivô e limpar sub-malhas antes de colocar no projeto.
- **Puzzles e Colecionáveis (4 ilhas)**
  - **Trocar:** Alavancas, placas de pressão, chaves, fechaduras, estátuas/símbolos, artefatos colecionáveis.
  - **Onde buscar:** KayKit (Dungeon Remastered e Mystery/Props) + Kenney (Fantasy/Dungeon/Platformer Kits).
  - **Cuidado na importação:** Escolher peças com silhueta grossa e bem diferente do cenário ao redor (evitar objetos finos demais que desaparecem na resolução mobile).
- **Aviões, Paraquedas e Drop**
  - **Trocar:** Modelos dos 3 tiers de avião, caixa de suprimentos militar/náutica e bote de resgate.
  - **Onde buscar:** Poly Pizza (filtro CC0: "low poly airplane", "cargo plane", "crate", "lifeboat") + Quaternius (Ultimate Vehicles / Boats).
  - **Cuidado na importação:** Garantir que a hélice venha como sub-objeto separado para girar barato via Transform.Rotate, e que o pivô da caixa de drop fique no centro de flutuação da onda.
