# AGENTS.md — Regras do projeto (leia antes de qualquer tarefa)

Este arquivo vale para todas as IAs que trabalham neste projeto (Codex, Claude e outras).
Escreva tudo em **português**: o dono do projeto (Arthur) não entende inglês e está começando a programar.

## Onde fica cada coisa

- Pasta principal (raiz do Git): `C:\RAFT-MOBILE`
- Projeto Unity: `C:\RAFT-MOBILE\Jogo` (é onde ficam `Assets`, `Packages` e `ProjectSettings`)
- Plano detalhado de design, marcos e testes: **Plano-do-jogo.md**. Este AGENTS.md resume as decisões e define as regras de trabalho. Em caso de conflito sobre design, vale o Plano-do-jogo.md (exceto o conteúdo da expansão, que segue o GDD.md). Sobre regras de trabalho, vale este arquivo.
- **GDD.md** (raiz): design e arquitetura da **expansão**. Vale para o conteúdo da expansão e, **onde houver conflito, substitui as seções 8 a 11 do Plano-do-jogo.md** (catálogo de conteúdo, progressão, história e camadas C3 em diante). **Nenhum código da expansão** antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; depois disso, o trabalho começa pela **fase E1** (seção 25 do GDD). (registrado em 22/11/2026, a pedido do Arthur.)
- **Rodada atual (30/11/2026): EVOLUÇÃO** — **Plano-evolucao.md** (fases 1 a 6). Ver a seção abaixo.
- **Rodada anterior (28/11/2026): MELHORIAS** — **Plano-melhorias.md**. A trava "nada novo até o Portão 6" não vale para o que está no Plano-evolucao.md. Continuam com o Arthur: M2-02, M2-03, M3-03 e M6-02; a M5-02 fica para a otimização final.
- Fase anterior de polimento: **Plano-polimento.md** (tarefas P0 a P9).
- Diário do que já foi feito: **NOTAS.md**. Ferramentas do terminal: **ferramentas/COMO-USAR.md**. Créditos e licenças: **CREDITOS.md**.

## Rodada atual: EVOLUÇÃO (decisão do Arthur, 30/11/2026)

- **Plano:** **Plano-evolucao.md** (fases 1 a 6). O Arthur liberou o portão do A8 e mandou executar o plano até o fim ("seu foco agora é o seguinte, terminar o plano.md (...) use vc, o agy e codex e comece"). Funcionalidade nova **deste plano** está liberada.
- **FIX-01 a FIX-04 primeiro:** `Pedido-fix-01-a-04.md` (Arthur, 30/11/2026) passa na frente das outras tarefas. O Arthur autorizou continuar sem ele, inclusive depois que o limite de uso voltar.
- **Revisão visual só no fim:** o Arthur leva os prints e os relatórios para a outra Claude. Cada fase com arte nova deixa os prints antes e depois prontos, sem parar para esperar a análise.
- **O que continua parando o trabalho:** decisões só do Arthur (seção 9 do plano), instalar programas, contas e pagamentos, e o portão de desempenho no S24 FE no fim de cada fase (pior caso ≤ 11,0 ms de GPU).
- **Como trabalhar:** várias janelas (Claude Code, Antigravity e Codex), cada uma com lista fechada de arquivos e um contrato comum. O Claude revisa o código das janelas na integração: no A8 elas exageraram na luz, na escala, na absorção da água e até apagaram cenário.
- **Falha intermitente de prova se investiga:** não vale rodar de novo até passar (lição do convés do navio, 29/11/2026).

## Rodada anterior: MELHORIAS (decisão do Arthur, 28/11/2026)

- **Plano:** **Plano-melhorias.md** (plano técnico do Gemini, M0 a M6, com 23 tarefas e 7 portões). A **seção 0** dele (ajustes do Claude do PC) vale por cima do resto.
- **Escopo:** melhorar o que já existe. **Nenhuma funcionalidade nova até o Arthur aprovar o Portão 6** (os sons essenciais do M2-04 entram, porque os ganchos já existem).
- **Quem trabalha:** Claude Code e Antigravity, cada um no seu território de arquivos (seção 2 do plano; o `pt-BR.json` e o `EstadoJogo.cs` são só do Claude Code).
- **Sem revisão cruzada, com prova obrigatória:** a tarefa só fecha quando o critério de pronto foi provado com a ferramenta indicada, com o número medido anotado no NOTAS.md. Se a prova falhar, a tarefa continua aberta.
- **Commits:** um por tarefa, com o código (ex.: `M0-01: Ilha Vulcão montada`), e `[x]` no Plano-melhorias.md.
- **Portões:** parar em cada um e mostrar ao Arthur os prints antes e depois lado a lado e os números medidos. Medições no S24 FE: juntar tudo numa ida só e chamar o Arthur.
- **Bloco A pós-Portão 1 (29/11/2026, `Pedido-pos-portao-1.md`):** correções visuais A0–A7 (seção 2B do Plano-melhorias.md), com várias janelas do Codex e do Antigravity em paralelo, cada uma com lista fechada de arquivos e um contrato comum. O **Bloco B** virou o **Plano-evolucao.md** (sem código até o Arthur aprovar).

## Fase anterior: POLIMENTO (decisão do Arthur, 22/11/2026)

> **Atualização (22/11/2026, Arthur):** a Frente 2 foi aprovada. Agora andam **em paralelo**: o **P7** (sensação), as **otimizações do P9** (atlas da interface e malhas combinadas da jangada) e a **E1** do GDD (v1.1: E1a save/pausa/eventos/origem → E1b dano/interação/itens → E1c protótipo técnico no S24 FE). A E1 é refatoração: o jogo continua igual por fora. Cada IA trabalha só nos arquivos combinados no pedido dela.

- Depois da C0 vem a **fase de polimento** (**Plano-polimento.md**, tarefas P0 a P9), **antes de qualquer coisa nova**.
- **Proibido criar funcionalidade nova** (itens, estações, criaturas, mecânicas) até o Arthur aprovar o fim da fase. Só refazer o visual, a interface, a sensação e o desempenho do que **já existe**. Exceção: o que o visual precisa (shaders, modelos, texturas, partículas, pós-processamento, animação).
- As camadas **C3 em diante** do Plano-do-jogo.md **esperam** o fim desta fase. Quando uma tarefa P cobre uma tarefa C (ex.: P1 cobre C1-02), marcar as duas.
- Commits com o código P (`P2-01: espuma por pixel`). Toda tarefa visual gera prints de antes e depois (`ferramentas\fotografar.ps1`); quem fez avalia com olho crítico **antes** de mostrar ao Arthur e refaz se não ficou bonito.
- **Medir no S24 FE no fim de cada bloco** (`ferramentas\teste-celular.ps1` ou `desempenho.ps1`): só conferir que continua em 60 fps (ver "Desempenho nesta fase" abaixo). Linha de base: `Capturas/linha-de-base.md`.
- Portões 🚦 (parar e mostrar ao Arthur os prints de antes e depois lado a lado): depois de P2, depois de P3+P4+P5, depois de P6 e no fim (P9-04).
- **Modelos 3D (decisão do Arthur, 22/11/2026):** nada de objeto feito com cubos e cilindros por código. Usar pacotes gratuitos estilizados low-poly com licença de uso comercial: **Kenney** (kenney.nl, CC0), **Quaternius** (quaternius.com, CC0) e **Poly Pizza** (só os CC0). Pode baixar desses sites. Escolher pacotes com estilo coerente entre si e adaptar ao shader e à paleta (não pode parecer colagem). Registrar cada pacote no **CREDITOS.md**. Evitar pacotes pesados demais (detalhe de jogo de PC).
- Peças que não existem prontas (fundação, parede) podem ser modeladas no **Blender por script**. Se o Blender não estiver instalado, **perguntar ao Arthur antes de instalar**. Pacotes da **Unity Asset Store** precisam da conta do Arthur: listar quais e por quê.
- **Materiais com um estilo só:** low-poly com boa luz, sombra e as cores da paleta. Textura pintada com normal map e desgaste nas bordas **só na madeira da jangada** (fundação, parede, pilar). Shader dos objetos leve (toon suave próprio ou Simple Lit), com sombra, neblina e cor de vértice, normal map opcional e suavidade baixa. As cáusticas e os raios de sol embaixo d'água entram junto com esse shader (P3).
- **Desempenho nesta fase:** foco total no visual. Nos portões, só conferir rápido se continua em **60 fps no S24 FE** e avisar o Arthur se algo derrubar muito. A otimização fina fica toda para o **P9**.

## O jogo

Jogo de sobrevivência no mar para **Android**: o jogador está numa jangada em pleno oceano, coleta entulho que passa flutuando, sobrevive à fome e à sede, amplia a jangada, fabrica ferramentas, explora ilhas e se defende de um tubarão.

- Inspiração de gameplay: Raft (PC/PS5). **Proibido** usar o nome, a logo, os personagens, os sons, a arte ou o código do Raft (inclusive código extraído/descompilado, como o repositório `raft_vita`). Nome, ilhas, criaturas e visual são **autorais**.
- Estilo visual: **cartoon autoral**, perto do clima do Raft de PC (céu e mar turquesa, luz suave, névoa clara no horizonte, objetos com formas arredondadas e texturas pintadas à mão), mas com arte nossa. Sem texturas realistas. Preferir shaders próprios em estilo toon (como o `Jogo/Oceano`). Otimizado para celular.
- **Bonito é obrigatório.** Regra do Arthur: "não copiar é ótimo, mas fazer feio é errado". Nada de visual provisório feito de cubos e cilindros na versão final; cada coisa nova precisa ter acabamento (modelo, textura, som). Ao mostrar visual para o Arthur, usar captura de tela do jogo de verdade, não esquema desenhado.
- **Sem "cara de IA":** o Arthur achou a interface atual feia e genérica (22/11/2026). O plano novo é o **Plano-polimento.md** (bloco P6 para a interface): formas irregulares pintadas, fontes OFL, ícones que parecem objetos, poucos textos e animações curtas.
- Conteúdo: o Arthur quer o jogo **completo**, com conteúdo à altura do Raft de PC (construção, ferramentas, estações, ilhas, criaturas, clima e história), feito em fases que terminam jogáveis no celular.
- Câmera: **primeira pessoa**.

## Decisões técnicas (não mudar sem combinar com o Arthur)

- **Unity 6.3 LTS (6000.3.29f1)**, **C#**, **URP** (Universal Render Pipeline), criado com o template "3D URP". O Unity 6.6 também está instalado no PC, mas **não** usar no projeto.
- Plataforma: **somente Android** (paisagem). Teclado/mouse só para testar no editor (`#if UNITY_EDITOR`).
- **Sem tutorial**: nada de painel de objetivos nem mensagens de "como jogar". Avisos curtos do próprio mundo (sede, tubarão, ilha à vista) podem.
- Interface no estilo sobrevivência (madeira, pergaminho, ícones), feita por código em `UI/HUD.cs` + `UI/EstiloUI.cs`. Layout limpo como o do Raft de PC, adaptado ao toque: status pequeno no canto de cima à esquerda, **barra de itens embaixo no centro** (ferramentas e itens; martelo = modo construção; botão "..." abre a mochila), mira pequena no meio, joystick embaixo à esquerda, botões de ação embaixo à direita. Fabricação com categorias à esquerda, receita no meio e mochila à direita. Fonte própria de traço grosso (gratuita, licença OFL).
- Aparelho de referência: **Samsung Galaxy S24 FE** (celular do Arthur, SM-S721B, Android 17, tela de 120 Hz).
- **Chamadas de desenho são alerta, não limite** (decisão do Arthur, 29/11/2026: "eu quero que o jogo final chegue a pesar GBs"). Vale o que se mede no celular: 60 fps, GPU ≤ 11,5 ms, 0 travadas acima de 100 ms e sem aquecer em 20 min no S24 FE. O tamanho do jogo em GB também não é limite (acima de ~200 MB, Play Asset Delivery).
- Meta de desempenho: **60 fps estáveis no aparelho de referência** (`ConfiguracaoQualidade.fpsAlvo`), com perfis de qualidade Baixo/Médio/Alto (`Configuracoes/Qualidade/URP_*`) e qualidade automática (`GerenciadorQualidade`) que baixa quando fica lento ou esquenta. **Vulkan** como API principal e OpenGL ES 3 de reserva (medido na C0-05). Optimized Frame Pacing ligado.
- Controles: joystick virtual (polegar esquerdo) para andar, arrastar (polegar direito) para olhar. **Botão principal contextual** (vira gancho quando o gancho está na mão), com mira assistida ajustável.
- Construção em **grade** (módulos quadrados da jangada).
- **Estado do jogo serializável e separado da cena** (classes de dados puras em `Core/Dados`, assembly `Jogo.Core`). Isso serve ao save e deixa o cooperativo possível no futuro.
- **Save v2** (`Core/Dados/ArmazemSave.cs`): 3 espaços, arquivo temporário conferido, cópia `.bak`, recuperação com aviso. **Save automático** a cada 30 s, ao pausar/fechar, ao dormir e ao chegar num local.
- **Origem flutuante** (`Mundo/OrigemFlutuante.cs`): passou de 1 km, o mundo é recentrado.
- **Cooperativo: fora da v1.** Não implementar agora, só não fazer nada que impeça depois.

## Conteúdo, progressão e ordem de trabalho

> **Expansão (22/11/2026):** **GDD.md** (raiz): design e arquitetura da **expansão**. Vale para o conteúdo da expansão e, **onde houver conflito, substitui as seções 8 a 11 do Plano-do-jogo.md** (catálogo de conteúdo, progressão, história e camadas C3 em diante). **Nenhum código da expansão** antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; depois disso, o trabalho começa pela **fase E1** (seção 25 do GDD). Para a expansão, a ordem de trabalho são as fases **E0 a E13** do GDD, no lugar das camadas C3 em diante.

Tudo isso está no **Plano-do-jogo.md (versão 2)**:
- catálogo de conteúdo: seção 8;
- progressão do começo ao fim, com o objetivo final de religar o Farol: seção 9;
- história: seção 10;
- **camadas C0 a C13**, com tarefas numeradas e caixinhas: seção 11.

Trabalhar sempre na ordem das camadas e marcar `[x]` ao terminar cada tarefa. Tarefa que depende de outra pode trocar de ordem (anotar no NOTAS.md o motivo).

Testes de aceite fixos:
- [ ] Teste com 5 jogadores novos (tarefa C3-14 do plano)
- [ ] 20 minutos jogando sem parar no S24 FE: média de **60 fps** (aceitável a partir de 55), sem cair abaixo de 45 por aquecimento (`ferramentas\desempenho.ps1 -Minutos 20`)
- [ ] Fechar o app e reabrir: itens, jangada, fome e sede voltam **idênticos**

## Estrutura de pastas

```
Jogo/Assets/_Projeto/
  Scripts/                (assembly Jogo — Scripts/Jogo.asmdef)
    Core/                 (Partida, pool de objetos, eventos)
      Dados/              (assembly Jogo.Core: estado, save, balanceamento — lógica pura, sem cena)
    Jogador/  Sobrevivencia/  Construcao/  Mundo/  Inimigos/  UI/
    Itens/                (assembly Jogo.Core, por .asmref: inventário, itens, receitas)
    Qualidade/            (medidor de fps, qualidade automática, cena de estresse, fotógrafo, menu de depuração)
      Logica/             (assembly Jogo.Core, por .asmref: contas puras de desempenho e qualidade)
    Editor/               (assembly Jogo.Editor: menus Jogo > ..., build, ferramentas do editor)
  Testes/EditMode/        (assembly Jogo.Testes)
  Cenas/  Prefabs/  Materiais/  Resources/  Configuracoes/  Shaders/  Dados/
Arte/Fontes/              (fontes da arte: blender, svg, texturas, audio, licencas — fora do Unity)
ferramentas/              (scripts do terminal — ver ferramentas/COMO-USAR.md)
Builds/  Capturas/        (APKs e prints — fora do Git)
```

Pastas futuras (Clima, Historia, Criaturas, Audio): ver a seção 7.10 do Plano-do-jogo.md.

## Ferramentas do terminal (C0)

- **Deixe o Unity Hub aberto** (pode minimizar) e o **editor do Unity fechado**. O Hub deste PC é um app empacotado do Windows e guarda a licença numa pasta só dele: sem o Hub aberto, o Unity do terminal diz que não tem licença (código 198).
- Tudo pelo PowerShell na pasta `C:\RAFT-MOBILE`: `compilar.ps1`, `testar.ps1`, `gerar-apk.ps1` (`-Estresse`, `-Comparacao vulkan|gles3`, `-Desenvolvimento`), `instalar.ps1`, `desempenho.ps1`, `fotografar.ps1`, `medir-lixo.ps1`, `rodar-no-unity.ps1`, `rodar-no-play.ps1`, `teste-celular.ps1` (sessão completa no S24 FE), `comparar-prints.ps1` (antes | depois; `-Aprovar` depois de um portão), `revisar-antigravity.ps1`. Detalhes em **ferramentas/COMO-USAR.md**. Códigos de saída: 0 certo · 1 erro · 2 só avisos · 3 não deu para saber · 4 falta algo no celular.
- Scripts `.ps1` são salvos em **UTF-8 com BOM** (o PowerShell 5.1 estraga os acentos sem isso).
- **Blender 4.5.16 LTS** (instalado com aprovação do Arthur em 22/11/2026, versão portátil): `ferramentas\externaslender-4.5.16-windows-x64lender.exe --background --factory-startup --python <script>` (dentro do projeto, fora do Git, para o Codex também conseguir rodar). Scripts de modelagem em `ferramentas/blender/`; os FBX saem em `Jogo/Assets/_Projeto/Modelos/`.
- **Pacotes de modelos CC0** baixados em `Arte/Fontes/Pacotes/` (fora do Git; licenças em `Arte/Fontes/licencas/`). `Jogo > Importar modelos dos pacotes` (`ImportarModelos.Importar`) copia os escolhidos para `Modelos/Kenney/` e cria os prefabs em `Resources/Modelos/<Categoria>/`.
- **Não abrir o Unity (nem em batchmode) enquanto o celular mede:** ao abrir o projeto com alvo Android, o Unity reinicia o adb e a gravação do `desempenho.ps1` cai (visto em 22/11). Medir primeiro, compilar depois.

## Como as IAs trabalham juntas

- **Papéis (desde 21/11/2026, decisão do Arthur; o Arthur pode trocar quando quiser):**
  - **Claude no terminal:** organiza a fila, implementa, integra, compila, testa, gera build e faz os commits.
  - **ChatGPT/Codex:** implementa as partes de código pesado que receber e **revisa tudo** que o Claude escreve.
  - **Antigravity (Gemini):** desde 22/11/2026, pedido do Arthur, revisa o que o Claude ou o Codex escrevem e, quando o Codex está sem limite, também implementa as partes pesadas (`revisar-antigravity.ps1 -Escrever`, dizendo no pedido quais arquivos ele pode criar ou mudar e que **não rode comandos**).
  - **Claude com controle do PC:** testes visuais no Unity e termina o que os outros não conseguirem.
- **Como chamar o Codex** (o MCP do Codex não existe mais desde o Codex CLI 0.154; usa-se o plugin oficial do Claude Code):
  - revisão (só leitura): `node "<pasta do plugin>/scripts/codex-companion.mjs" task --model gpt-6-astra "<pedido>"`
  - implementação (com escrita): o mesmo com `--write`; continuar uma conversa: `--resume-last`.
  - O `gpt-6.2-sol` do `~/.codex/config.toml` não funciona com conta ChatGPT: passar `--model gpt-6-astra` (não mexer no config, ele vale para outros projetos do Arthur).
  - No pedido ao Codex, dizer **quais arquivos ele pode mexer** e que **ele não roda o Unity** (quem compila e testa é o Claude). Revisões em bloco economizam o limite dele.
  - Se o limite do Codex acabar, continuar e anotar no NOTAS.md o que ficou **sem revisão**, para revisar depois.
- **Como chamar o Antigravity** (CLI `agy`, sem janela): escrever o pedido num arquivo de texto e rodar
  `powershell -ExecutionPolicy Bypass -File ferramentas\revisar-antigravity.ps1 -Arquivo pedido.txt -ComDiff`.
  - Modelo padrão `gemini-4-neon-high` (`agy models` lista os outros). Modo `plan` (só lê); `-Escrever` deixa editar.
  - Sem janela ele **não pode rodar comandos** (nem `git diff`): o `-ComDiff` junta o diff e os arquivos novos ao pedido.
  - O pedido vai pela entrada padrão (o PowerShell 5.1 estraga aspas duplas passadas como argumento).
- **Quem escreve não revisa o próprio código.** Se o Claude escreveu, o Codex ou o Antigravity revisa; se o Codex escreveu, o Claude ou o Antigravity revisa. A revisão aponta bugs, riscos de desempenho no celular e código feio ou provisório.
- **Uma tarefa por vez por IA.** Nunca duas IAs mexendo no mesmo arquivo ao mesmo tempo (duas IAs podem trabalhar juntas em arquivos diferentes).
- **Unity fechado** enquanto o terminal usa o Unity em batchmode (compilar, testar, gerar APK). Com o editor aberto, o `compilar.ps1` lê o log do editor em vez de abrir outra instância.
- Ao terminar cada tarefa que funciona: **commit no Git** com o código da tarefa e mensagem em português (ex.: `C1-03: água v2`). No fim de cada camada, tag (ex.: `camada-1`) e APK pro Arthur testar no S24 FE.
- Registre no **NOTAS.md**: o que foi feito, o que falta e problemas conhecidos (entradas curtas, com data).
- Mudanças em decisões deste arquivo só com aprovação do Arthur.

## Como falar com o Arthur

- Português simples, sem jargão sem explicação.
- **Diagnóstico com provas:** antes de afirmar a causa de um problema, comprovar (log, caminho, comando) e explicar em português simples antes de pedir qualquer coisa.
- Quando ele precisar fazer algo no Unity ou no celular, dê **passo a passo clicável** (qual menu, qual botão, onde tocar).
- Quando der erro, corrija **um problema por vez**.
- Antes de cada tarefa, diga em uma frase o que vai fazer. Depois, diga como testar.

## Regras de código

- Scripts pequenos, um assunto por script, comentários e nomes em português.
- Valores de equilíbrio (fome, sede, dano, preços de crafting) e de ajuste técnico (fps, limites de qualidade, origem flutuante) em **ScriptableObjects** (`Balanceamento`, `ConfiguracaoQualidade`), não fixos no código.
- **Lógica pura** (sem cena) vai para o assembly `Jogo.Core` e ganha **teste automático** (`Testes/EditMode`, rodar com `ferramentas\testar.ps1`). O `Jogo.Core` não pode usar nada do assembly `Jogo`.
- **Zero lixo de memória por quadro:** nada de `new`, LINQ, `string +`, `ToString()` ou funções anônimas no `Update`; reaproveitar listas e textos e só trocar texto/sprite quando o valor muda. Conferir com `ferramentas\medir-lixo.ps1` (lê o Profiler; a meta é 0 B/quadro no "lixo do código do jogo").
- **Pool:** entulho e itens soltos usam `ItemFlutuante.Criar(...)` e `item.Devolver()` — nunca `Instantiate`/`Destroy` neles. Partículas e sons novos usam o `Core/PoolObjetos`.
- **Textos que o jogador vê** ficam na tabela de textos (C0-14: `Resources/Textos/pt-BR.json`, `Textos.T("chave")`), nunca escritos no código. Ferramentas de teste (menu de depuração, medidor) e mensagens de `Debug.Log` podem ter texto no código.
- **Save:** campo novo no `EstadoJogo` precisa de valor padrão que funcione para saves antigos; depois do lançamento, toda mudança precisa de migração em `ArmazemSave.Migrar`.
- **Origem flutuante:** quem guarda posição do mundo num campo precisa se ajustar no evento `OrigemFlutuante.Recentrou`.
- Cenas de teste (estresse, fotógrafo, testes no Play) **não usam o save** do jogador (`Partida.usarSave` desligado).
- Nada de pacotes pagos sem aprovação do Arthur. Arte, som e código de terceiros só com licença que permita uso comercial (CC0, CC-BY com crédito, OFL, MIT/Apache) e registrados no **CREDITOS.md**. Proibido: qualquer coisa do Raft, licenças NC/ND, GPL (obrigaria abrir o código do jogo) e arquivos sem licença conhecida.
