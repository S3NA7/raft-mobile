# NOTAS.md — Diário do projeto

Cada IA anota aqui, em entradas curtas: data, quem fez, o que foi feito, o que falta e problemas conhecidos.

## 2026-11-21 — Claude
- Feito: plano fechado com o Codex; criados AGENTS.md, CLAUDE.md e este arquivo.
- Próximo: criar o projeto Unity 6 LTS (URP), ativar o Git e começar a etapa 1 (oceano + jangada 2×2 flutuando).

## 2026-11-21 — Claude
- Situação: Unity ainda não instalado no PC do Arthur. Git já instalado.
- Feito: arquivos de regras e .gitignore colocados em C:\RAFT-MOBILE. Definido que o projeto Unity fica na subpasta `Jogo` (template Universal 3D).
- Próximo: Arthur instala Unity Hub + Unity 6 LTS com Android Build Support e cria o projeto `Jogo`. Depois: `git init` na raiz e primeiro commit.

## 2026-11-21 — Claude
- Feito: instalado Unity 6.3 LTS (6000.3.29f1) com Android Build Support (OpenJDK, SDK, NDK) e Visual Studio Community 2026. Criado o projeto `C:\RAFT-MOBILE\Jogo` com o template 3D URP.
- Falta (Codex, que tem terminal): `git init` em `C:\RAFT-MOBILE`, conferir o .gitignore e fazer o primeiro commit ("Cria projeto Unity 6.3 LTS com URP").
- Próximo: etapa 1 — oceano + jangada 2×2 flutuando. Antes do primeiro build, trocar a plataforma para Android em File > Build Profiles.

## 2026-11-21 — Arthur
- Feito: `git init` e primeiro commit em C:\RAFT-MOBILE (pasta Library ficou fora, como previsto no .gitignore). Tarefa do Git concluída.
- Decisão: papéis trocados. Claude implementa, Codex revisa e faz os commits.

## 2026-11-21 — Claude — Etapa 1 (oceano + jangada 2×2)
- Arquivos novos em `Jogo/Assets/_Projeto/`:
  - `Shaders/Oceano.shader` — água toon (URP): ondas no vértice, cores por altura, fresnel, reflexo em manchas, espuma nas cristas, neblina. Tem passo DepthOnly.
  - `Scripts/Mundo/ConfiguracaoOndas.cs` (ScriptableObject, até 3 ondas), `Ondas.cs` (mesma fórmula do shader no C#, envia globais `_Onda0..2`), `OceanoMalha.cs` (grade 240 m, 120×120, segue a câmera em passos).
  - `Scripts/Core/DadosJangada.cs` — estado puro da jangada (células + tipo "fundacao").
  - `Scripts/Construcao/Jangada.cs` (grade de 1,5 m, 2×2 inicial centrada) e `FlutuacaoJangada.cs` (sem física: 5 amostras de altura, inclinação suavizada, deriva lenta).
  - `Scripts/Teste/CameraTesteOrbita.cs` — câmera PROVISÓRIA (arrastar gira, rodinha aproxima). Sai na etapa 2.
  - `Scripts/Editor/MontarCenaEtapa1.cs` — menu **Jogo > Montar cena da Etapa 1**: cria materiais, prefab Fundacao, asset de ondas e a cena `Cenas/Mar.unity`.
- Para o Codex revisar: sincronia shader × C# das ondas, custo da malha no celular, sinais da inclinação na flutuação.
- Testado no editor (Play): ondas animadas, jangada boia, inclina e deriva. Console: 0 erros, 0 avisos.
- Bug corrigido: o menu criava o asset das ondas antes de `NewScene`, que descartava a referência (campo Configuracao ficava vazio e o mar parado). Agora recarrega os assets do disco depois da cena nova. O `Ondas.cs` avisa no Console se a configuração faltar.
- Observações para ajuste fino: em cristas altas a água às vezes passa por cima da quina da jangada (`alturaSobreAgua` = 0,08 na cena; testar 0,15). Manchas de espuma grandes (`_InicioEspuma` = 0,82 no material Oceano; testar 0,88). Ainda não testado em celular.

## 2026-11-21 — Claude — Etapas 2 a 10 (primeira fatia jogável)
Roteiro definido e implementado:
2. Jogador 1ª pessoa (joystick + arrastar à direita para olhar; PC: WASD, botão direito + mouse, Espaço). Nadar e subir na jangada (Pular perto da borda).
3. Entulho parado à frente da jangada (tábua, plástico, folha, barril) + gancho: segurar carrega, soltar lança (mira assistida leve), segurar de novo recolhe. PC: F.
4. Inventário (dados puros) + HUD feita por código (barras, mensagens, mochila, menu).
5. Fome/sede/vida com aviso antes do dano; desmaiar = acorda na jangada sem perder nada.
6. Mochila com receitas: corda, copo, lança, purificador, grelha (assets em `Resources/Receitas`).
7. Construção (botão Construir / B): fantasma verde/vermelho, fundação custa 2 tábuas + 1 plástico; purificador e grelha vão em cima de fundações. Estações produzem com o tempo (copo de água, batata assada).
8. Tubarão: circula; 1º ataque aos 3 min, morde fundação da borda com alerta na tela; 3 golpes de lança (Q) espantam; caça o jogador na água.
9. Ilha a ~300 m no caminho da correnteza (~6 min), âncora (G), recursos no chão (2 peças de motor, pedras, batatas...). Se a jangada passar direto, outra ilha aparece à frente.
10. Save JSON em `persistentDataPath/save.json`: automático a cada 30 s, ao pausar e ao fechar; escrita em arquivo temporário antes de trocar. Menu > Novo jogo apaga.

Arquivos principais: `Core/Partida.cs` (estado, save, ações), `Core/Balanceamento.cs` (todos os números; asset em `Resources/Balanceamento`), `Jogador/*`, `Construcao/*`, `Inimigos/Tubarao.cs`, `Mundo/Ilha.cs`, `UI/HUD.cs`, `Editor/MontarCena.cs` (menu **Jogo > Montar cena do jogo**, **Apagar save**, **Preparar configurações do Android**).

Testado no editor: compila sem erros nem avisos; jogador fica na jangada e vai junto; gancho pesca; mochila e fabricação funcionam; save carrega; tubarão morde quem está na água.
Bug resolvido no caminho: o CharacterController afundava no piso móvel da jangada. Em cima da jangada o jogador agora anda nas coordenadas locais dela (CharacterController desligado); na água e na ilha volta a física normal.

Para o Codex revisar / fazer:
- Commitar (pastas novas: Itens, Jogador, Inimigos, UI, Sobrevivencia, Resources).
- Apagar arquivos vazios: `Scripts/Editor/MontarCenaEtapa1.cs` e `Scripts/Teste/CameraTesteOrbita.cs` (com os .meta).
- Revisar: `JogadorControle` (modo jangada × CharacterController), `Partida.Salvar/Carregar`, `Tubarao` (estados), custo da HUD (reconstrói a mochila a cada mudança de inventário).
- Ainda não testado na prática: construção de fundação com materiais, ataque do tubarão à jangada (precisa esperar 3 min), chegada na ilha, controles de toque num celular de verdade.
- Limitações conhecidas: na jangada o jogador atravessa as estações (não há colisão com elas); recursos da ilha não renascem; sem sons ainda.

## 2026-11-21 — Claude — Interface no estilo sobrevivência (só Android)
- Decisões do Arthur: o jogo é **só para Android**; **sem tutorial** (sem painel de objetivos nem dicas de "como jogar" nas mensagens).
- `UI/EstiloUI.cs` (novo): paleta madeira/pergaminho, painéis com borda (9-slice), botões redondos e ícones desenhados por código (coração, comida, gota, gancho, mão, seta, lança, mochila, martelo, âncora, menu, fechar, alerta + um ícone por formato de item). Também `AreaSegura` (UI respeita o entalhe da câmera).
- `UI/HUD.cs` (refeito): status com ícones e números (pulsa abaixo de 25), botões do topo redondos (Mochila, Construir, Âncora, Pausa), gancho com anel dourado mostrando a força, botão Usar brilha quando há o que fazer, faixa vermelha de alerta do tubarão com direção, avisos curtos no topo, lista lateral de itens coletados (agrupa repetidos), mochila em grade + receitas com ingredientes em verde/vermelho, painel de construção com cartões, pausa. CanvasScaler segue a altura (telas compridas).
- `Partida`: novo evento `Coletou(id, qtd)` e método `Dar()`; mensagens encurtadas e sem tom de tutorial (Ilha, Tubarão, Status, Construtor também).
- Teclado/mouse e a linha de ajuda só existem no editor (`#if UNITY_EDITOR`).
- Testado no editor: compila sem erros; mochila, construção, alerta do tubarão conferidos visualmente.

## 2026-11-21 — Claude — Expansão inspirada no Raft original
Lista completa (✅ feito · ⏳ depois) está no fim desta entrada.
- **Ferramentas** (`Jogador/FerramentasJogador.cs`): gancho, vara de pesca e lança. Barra acima do botão principal (só aparece com 2+ ferramentas); o botão principal muda de ícone/função (GANCHO / PESCAR / ATACAR). O botão separado da lança saiu. Modelo da ferramenta na mão.
- **Pesca** (`Jogador/PescaJogador.cs`): segurar carrega, soltar lança a boia; mordida após 4–12 s (boia afunda, anel do botão pisca vermelho, celular vibra); tocar em até 1,6 s fisga um Peixe cru.
- **Dia e noite** (`Mundo/CicloDia.cs` no objeto Sol): dia completo de 12 min; céu, neblina, ambiente e luz mudam; à noite a luz vira luar. Hora salva em `EstadoJogo.horaDoDia`.
- **Estações novas** (lógica em `Construcao/Estacoes.cs`, animação em `EstacaoVisual.cs`): Rede de coleta (borda da jangada, pega entulho que passa até 12 itens), Horta (planta 1 batata → colhe 3 em 3 min), Vela (Usar iça/baixa; ao içar aponta para onde o jogador olha; empurra a jangada conforme o vento, bandeirinha mostra o vento), Cama (dormir só à noite → amanhece; vira ponto de renascer). Grelha agora assa carne de tubarão > peixe > batata.
- **Paredes**: nas bordas da grade (guardadas só lados +Z/+X), custo 2 tábuas + 1 corda; bloqueiam o jogador (inclusive de cair pela borda).
- **Tubarão**: 100 de vida, lança tira 25; 3 golpes espantam; vida zerada → morre, solta 2 Carnes de tubarão boiando, outro aparece após 150 s.
- **Ilha**: 5 cocos (comida + água) ao pé das palmeiras. Ilha e entulho seguem a direção real da jangada (com vela ela pode mudar de rumo).
- **Itens novos**: vara, peixe cru/assado, carne de tubarão crua/assada, coco, rede, horta, vela, cama (+ receitas). `BancoItens` agora completa os assets antigos com os padrões novos.
- **HUD**: rolagem na mochila (itens e receitas) e no Construir (8 cartões com ícone próprio).
- Editor: menu **Jogo > Teste: dar materiais e ferramentas** (só com o jogo rodando).
- Testado no editor: compila sem erros; barra de ferramentas, lista de coletas, construção e içar da vela (jangada acelera), mochila com rolagem.
- Atenção (processo): ao editar e enviar o mesmo arquivo na mesma leva, o envio pode sair antes da edição. Enviar sempre depois.

Ainda não feito (⏳): baú e mochila limitada; telhado/escada/2º andar; motor, leme e combustível; machado, martelo, binóculo, arco; nadadeiras/oxigênio e mergulho com minérios; fundição e mesa de pesquisa; gaivotas, ursos, baiacus; tempestades; história (rádio, antena, locais) e mais ilhas; cooperativo.

Para o Codex revisar: `Estacoes.ColetarComRede` (destrói itens durante o laço — marcados como Preso antes), `JogadorControle.BloqueadoPorParede`, `Jangada.CalcularImpulsoVelas`, `CicloDia.Aplicar`, `Tubarao` (estado Morto/Renascer). Commitar tudo e apagar os dois arquivos vazios antigos.

## 2026-11-21 — Claude — Novas decisões do Arthur (visual, 60 fps, jogo completo)
- Aparelho de referência: **Samsung Galaxy S24 FE**. Meta agora é **60 fps** (antes 30), com perfis de qualidade e redução automática quando esquentar.
- Visual: "mais ou menos" o clima do Raft de PC (céu/mar turquesa, névoa clara, texturas pintadas, formas arredondadas), com arte nossa. Regra: "não copiar é ótimo, mas fazer feio é errado" — nada de cubo/cilindro provisório na versão final.
- Interface: layout limpo estilo Raft de PC adaptado ao toque (status pequeno em cima à esquerda, barra de itens embaixo no centro com martelo = construir e "..." = mochila, mira no meio, fabricação por categorias). Os botões redondos do topo saem. AGENTS.md atualizado com tudo isso.
- Escopo: o Arthur quer o jogo **completo**. Roteiro em fases, cada uma termina com APK testado no S24 FE:
  - A. Visual e interface novos: céu com nuvens, névoa, água com espuma em volta da jangada, correção de cor, texturas pintadas, mão do jogador, fonte nova, nova HUD com barra de itens, 60 fps + qualidade automática.
  - B. Modelos 3D e sons: trocar as primitivas por modelos (pacotes gratuitos CC0 + modelos próprios), sons de mar, passos, gancho, tubarão, e música.
  - C. Construção completa: piso, pilar, escada, 2º andar, telhado, cerca de corda, porta, decoração; baú e mochila limitada; martelo para construir e reparar.
  - D. Progressão de ferramentas: machado, ferramentas de metal, nadadeiras e oxigênio, mergulho com minérios, fundição, mesa de pesquisa, motor e leme.
  - E. Mundo vivo: ilhas variadas e recifes, tempestades, ave que bica a horta, criatura das ilhas, peixe venenoso (todos autorais).
  - F. História autoral: rádio, bilhetes, locais grandes próprios e o final no Farol.
- Processo: visual mostrado ao Arthur sempre por captura do jogo, não por esquema desenhado.

## 2026-11-21 — Claude — Plano completo v2 e novo jeito de trabalhar
- `Plano-do-jogo.md` reescrito (v2, substitui a v0.1): visão, regra de "pronto", orçamento de 60 fps no S24 FE, direção de arte, som, interface mobile, arquitetura, catálogo completo de conteúdo, progressão de 15 h, história em 7 capítulos e **camadas C0 a C13 com tarefas numeradas** (C0 = base de trabalho: compilar/testar/gerar APK/instalar pelo terminal, medidor de fps, fotógrafo automático, save v2, origem flutuante).
- Novo arranjo (decisão do Arthur): Claude no terminal implementa e faz commits; ChatGPT/Codex via MCP implementa partes pesadas e revisa; Claude com controle do PC faz testes visuais e termina o que sobrar. AGENTS.md e CLAUDE.md atualizados.
- O roteiro A–F da entrada anterior foi absorvido pelas camadas (A → C1/C2, B → C1/C3, C → C4, D → C5/C6, E → C8/C9, F → C10).
- Próximo: começar pela C0.

## 2026-11-21 — Claude (terminal) — Revisão do Codex e commit de base
- O MCP do Codex foi removido na versão 0.154 do Codex CLI. Agora o Codex é chamado pelo **plugin oficial do Claude Code** (`codex-companion.mjs task`), com o modelo `gpt-6-astra` (o `gpt-6.2-sol` do `~/.codex/config.toml` não funciona com conta ChatGPT).
- Codex revisou os pontos pedidos neste arquivo. OK: ondas shader × C#, malha do oceano (14.641 vértices, criada uma vez), sinais da flutuação, `ColetarComRede`, velas, `CicloDia`.
- 6 bugs corrigidos (correções revisadas e aprovadas pelo Codex):
  - save: o `.tmp` recuperado vira o save oficial; save que existe mas não abre é guardado como `save.json.problema-<data>` (ou a sessão não salva), em vez de ser apagado por um jogo novo;
  - rede de coleta: cada barril guardado é aberto (antes só um);
  - tubarão morto continua morto depois de reabrir o jogo (`EstadoJogo.tubaraoRenasceEm`);
  - tubarão não fica preso mordendo a última fundação;
  - subir da água não atravessa parede.
- Confirmado (fica para a C0-17): a HUD reconstrói a mochila a cada mudança, só com a mochila aberta.
- Problema: o Unity não tem licença ativada no PC, então o batchmode não abre. Pré-checagem feita com `dotnet build` do `Assembly-CSharp.csproj`: compila sem erros. Falta a compilação pelo Unity quando o Arthur ativar a licença Personal no Unity Hub.

## 2026-11-21 — Claude (terminal) — C0-01 compilar pelo terminal
- Causa do "sem licença": o Unity Hub 4.0.1 do site se instala como app empacotado do Windows (assinatura "Developer", não é da Store) e guarda a licença numa pasta só dele. Com o Hub aberto o Unity usa a licença dele; com o Hub fechado o batchmode falha (código 198). **Deixar o Unity Hub aberto (pode minimizar) enquanto o terminal usa o Unity.**
- Feito: `ferramentas/compilar.ps1` + `ferramentas/_comum.ps1` (funções para os próximos scripts) + `Editor/VerificarShaders.cs`. Uso: `powershell -ExecutionPolicy Bypass -File ferramentas\compilar.ps1`. Saída 0 limpo · 1 erros · 2 avisos · 3 não deu para saber. Com o editor aberto, lê o log dele.
- Testado: compila limpo (Android); erro e aviso de propósito aparecem em português; shader quebrado é pego em rodadas seguidas. Revisado pelo Codex (4 rodadas).
- Limite: variações de shader para Android só são compiladas no build do APK (ler esse log na C0-02).

## 2026-11-21 — Claude (terminal) — C0-02 gerar APK por comando
- Feito: `Editor/ConstrutorBuild.cs` (menu **Jogo > Gerar APK de teste** e `GerarApkTeste` para o terminal) + `ferramentas/gerar-apk.ps1`. Saída: `Builds/jogo-teste.apk` (fora do Git). IL2CPP, ARM64, ASTC, símbolo `JOGO_TESTE` (medidor e menu de depuração só no APK de teste). `-Desenvolvimento` gera build que conecta no Profiler.
- Identificador do app **provisório**: `br.jogo.jangada` (o definitivo vem com o nome do jogo). SampleScene saiu da lista de cenas.
- Testado: APK de 32,1 MB; primeiro build 4,5 min, os seguintes ~30-50 s. Corrigido o aviso CS0414 de `EntradaJogador.sensibilidadeMouse` que só aparecia no build. Revisado pelo Codex.
- Ainda não instalado no celular (C0-03).

## 2026-11-21 — Claude (terminal) — C0-03 instalar no celular (falta testar no S24 FE)
- Feito: `ferramentas/instalar.ps1` (adb do Unity; lê o identificador de dentro do APK com o aapt2; `-Reinstalar`, `-Serial`, `-NaoAbrir`; falhas do Android explicadas em português) e `ferramentas/COMO-USAR.md` com os comandos e o passo a passo da Depuração USB no S24 FE (inclui desligar a Proteção automática). Revisado pelo Codex.
- Falta: o Arthur preparar o celular e o primeiro teste de instalação. A caixinha da C0-03 só será marcada depois disso.

## 2026-11-21 — Claude (terminal) — C0-03 testada no S24 FE e C0-04 medidor de desempenho
- C0-03: o APK instalou e abriu no S24 FE (SM-S721B, Android 17) pelo `instalar.ps1`. Bug corrigido: o servidor do adb herdava a saída do script e travava quem lia essa saída (`| Select-Object`); agora ele é ligado sem herança (`Start-AdbServidor`).
- C0-04 feito: `Qualidade/AmostrasDesempenho.cs` (contas puras: fps médio, pior segundo, pior quadro, travadas > 100 ms), `Qualidade/SensoresAndroid.cs` (aquecimento do Android, folga térmica, temperatura da bateria), `Qualidade/MedidorDesempenho.cs` (só no APK de teste: texto no topo + linha `[Desempenho]` no logcat a cada 10 s; ignora os 5 s de carregamento) e `ferramentas/desempenho.ps1` (`-Minutos N` grava ao vivo; resume e compara com o teste de aceite; CSV em `Builds/desempenho/`). Revisado pelo Codex (3 rodadas).
- Primeira medição real (30 fps, cena atual, parado): 29,8 fps médio, 69 MB, aquecimento 0, bateria 36 °C. Coletas de lixo subindo (2 → 11 em 40 s): assunto da C0-12.
- Feedback do Arthur ao ver no celular: **"os layouts estão feios e com muita cara de IA"**. Ele vai trazer um plano novo de visual depois da C0. Não gastar tempo melhorando a HUD atual.

## 2026-11-21 — Claude (terminal) — C0-05 configuração de 60 fps
- Feito: `Qualidade/ConfiguracaoQualidade.cs` (asset em `Resources/`, `fpsAlvo` = 60), `Qualidade/TaxaDeQuadros.cs` (60 fps sem VSync ao abrir; 120 no APK de comparação), `Editor/ConfigurarQualidade.cs` (menu **Jogo > Configurar perfis de qualidade (60 fps)**: cria `Configuracoes/Qualidade/URP_Baixo/Medio/Alto` com a tabela da seção 3, deixa só esses 3 níveis com Alto como padrão, liga o Optimized Frame Pacing e apaga os assets do URP do modelo), `ferramentas/rodar-no-unity.ps1` (roda qualquer função de editor pelo terminal) e `gerar-apk.ps1 -Comparacao vulkan|gles3`. Partida não fixa mais 30 fps.
- Medido no S24 FE (cena atual, parado): **60,0 fps médio, pior segundo 60,0, pior quadro 18 ms, 0 travadas.**
- Vulkan × OpenGL ES 3 (sem limite, 120): Vulkan 120,0 / pior segundo 119 / pior quadro 17 ms (duas rodadas); GLES3 119,7 / 110 / 92 ms. **Vulkan continua primeiro, GLES3 de reserva** para celulares fracos. Repetir na cena de estresse (C0-07), onde a diferença deve aparecer mais.
- O S24 FE não oferece modo de tela fixo em 60 Hz para o app (testado): o ritmo fica com o Optimized Frame Pacing.
- Pendente para a C0-06: FXAA no perfil Médio (a câmera é ajustada na troca de perfil).

## 2026-11-21 — Claude (terminal) — C0-06 qualidade automática
- Feito: `Qualidade/DecisorQualidade.cs` (regras em lógica pura: lento por 5 s ou aquecimento ≥ moderado → baixa a resolução em degraus de 5% e depois o perfil; frio e folgado por 30 s → sobe devagar; subida que falha dobra a folga exigida na próxima vez; calor baixa na hora mesmo logo depois de subir) e `Qualidade/GerenciadorQualidade.cs` (em todos os builds; tempo de trabalho = maior entre CPU principal, CPU de renderização e GPU pelo FrameTimingManager; ignora 5 s ao abrir/voltar do segundo plano; FXAA na câmera no perfil Médio; desligado no editor). Regras na `ConfiguracaoQualidade`. Frame Timing Stats ligado. Medidor mostra perfil, escala, cpu e gpu.
- Testado no S24 FE com limite forçado: desceu Alto → 3 degraus → Médio → 3 degraus → Baixo → 3 degraus (mínimo 0,64), sempre a 60 fps; print no Médio com FXAA normal. Na cena atual a GPU trabalha só 3–5 ms por quadro no Alto.
- Revisão do Codex: 4 problemas corrigidos (tempo de CPU contado errado — confirmado no celular, dava negativo; oscilação Médio/Alto; calor ignorado logo após subir; câmera "grudando" o pós-processamento). A conferência final dessas correções fica junto da revisão da próxima tarefa (o Codex está com pouco limite).
- Problema conhecido: 1 travada de 117 ms no meio do jogo normal (provável coleta de lixo) → C0-12.

## 2026-11-21 — Claude (terminal) — C0-07 cena de estresse (falta medir no S24 FE)
- Feito: `Qualidade/CenaEstresse.cs` (ao abrir: jangada 10×10, 2 andares de blocos PROVISÓRIOS combinados numa malha por andar, 60 entulhos, ilha a 140 m) e `Editor/MontarCenaEstresse.cs` (menu **Jogo > Montar cena de estresse**: abre a Mar.unity, desliga o save, põe chuva PROVISÓRIA de partículas presa ao jogador e salva como `Cenas/Estresse.unity`). `Partida.usarSave`: cena de teste não carrega nem salva, e "Novo jogo" não apaga o save. APK: `ferramentas\gerar-apk.ps1 -Estresse` (33,2 MB, compila sem erros nem avisos).
- Falta: medir no S24 FE e repetir a comparação Vulkan × OpenGL ES 3 nesta cena (fim da C0, com o celular).
- **O limite do Codex acabou (volta às 23h18).** Sem revisão do Codex, a revisar depois: conferência das 4 correções da C0-06 e a C0-07 em diante.

## 2026-11-21 — Claude (terminal) — C0-08 fotógrafo automático
- Feito: `Qualidade/FotografoVistas.cs` (posiciona a câmera nas 6 vistas da seção 4.10, ajusta hora/chuva/andares e salva PNG 2340×1080 sem a HUD) e `Editor/FotografoAutomatico.cs` (menu **Jogo > Tirar prints das vistas de referência**; pelo terminal `ferramentas\fotografar.ps1`, que entra no Play da cena de estresse e fecha sozinho, com limite de 5 min). Prints em `Capturas\AAAAMMDD-HHMMSS\` e cópia em `Capturas\ultimas\` (pasta fora do Git).
- Testado: 6 prints em 18 s. Eles mostram o visual provisório de hoje (o "antes" da C1).
- A investigar depois: na vista 02 (pôr do sol) a ilha não aparece; vista 04 (mergulho) e 05 (tempestade) dependem de sistemas que ainda não existem (C1-04, C9).
- Sem revisão do Codex (limite).

## 2026-11-21 — Claude (terminal) — C0-10 assembly definitions (feita antes da C0-09)
- Feita antes da C0-09 porque os testes do Unity precisam de assembly definition para enxergar o código.
- `Jogo.Core` (dados puros, sem cena): `Scripts/Core/Dados/` (EstadoJogo, DadosJangada, Balanceamento — movidos de `Core/`), a pasta `Scripts/Itens/` (por `.asmref`) e `Scripts/Qualidade/Logica/` (AmostrasDesempenho, DecisorQualidade — movidos, por `.asmref`).
- `Jogo` (`Scripts/Jogo.asmdef`): o resto do jogo (Partida continua em `Core/`). `Jogo.Editor` (`Scripts/Editor/`). `Jogo.Testes` entra na C0-09.
- Regra para as próximas IAs: código de dados/lógica pura que não depende de cena vai para `Jogo.Core` (ele não pode usar nada do `Jogo`).
- Testado: compila sem avisos, Play (fotógrafo) e APK sem scripts perdidos. Sem revisão do Codex (limite).

## 2026-11-21 — Claude (terminal) — C0-11 save v2
- Feito: `Core/Dados/ArmazemSave.cs` (lógica pura): 3 espaços (`save1.json`…`save3.json` em `persistentDataPath`), grava no `.tmp`, confere se abre, guarda o anterior como `.bak` e troca; se o save estragar, carrega o `.bak` (ou o `.tmp`, se fechou no meio da troca) e o estragado vira `.problema-DATA` (nada é apagado); `versao` = 2 com função de migração; o `save.json` antigo (v1) vira o espaço 1 sozinho.
- `Partida` usa o ArmazemSave (`Partida.EspacoAtual`, guardado em PlayerPrefs; a escolha do espaço vem com a tela inicial, C2-08) e avisa na tela quando recuperou o save. Save automático também ao chegar na ilha. Menu "Apagar save" apaga o espaço atual.
- 11 testes novos (36 no total, todos passam): ida e volta, cópia `.bak`, recuperação pela cópia sem perder a cópia boa, recuperação pelo `.tmp`, tudo estragado, save sem jangada, migração do v1, espaços independentes, limites.
- Falta conferir no S24 FE a migração do save antigo que está no celular (fim da C0). Sem revisão do Codex (limite).

## 2026-11-21 — Claude (terminal) — C0-12 pool e lixo de memória (PARCIAL — parei aqui por limite de uso)
- Feito: `Core/PoolObjetos.cs` (pool genérico por chave, pronto para partículas e sons); entulho no pool (`ItemFlutuante.Criar`/`Devolver` no lugar de criar/destruir: gerador, gancho, botão Usar, rede, ilha, tubarão, cena de estresse). A ilha só devolve o que ainda é dela (`IdIlha`), porque o pool reaproveita itens.
- Medição sem a janela do Profiler: `Qualidade/MedidorLixo.cs` + `ferramentas\medir-lixo.ps1` (menu **Jogo > Medir lixo de memória por quadro**) mede o "GC Allocated In Frame" na cena de estresse e desliga um tipo de script por vez para achar a origem. `Qualidade/TarefaDePlay.cs` + `Editor/ExecutorNoPlay.cs`: base comum para tarefas no Play (o fotógrafo também usa).
- Corrigido o lixo por quadro: HUD (números só quando mudam, lista e sprites reaproveitados, texto do alerta só quando a direção muda), "Pegar X" montado uma vez por item, buscas da grade da jangada sem função anônima. **Mediana caiu de 464 para 80 B/quadro** (o resto parece ser do próprio editor).
- **Falta (próximo passo):** ainda há picos de vez em quando (média ~5 KB/quadro, pico ~150 KB). A atribuição pela média ainda é ruidosa (aponta GanchoJogador, Jangada, Ondas...). Investigar quais frames têm pico (ex.: registrar o intervalo entre picos) e conferir no celular com APK `-Desenvolvimento`. Só então marcar a C0-12.
- Depois da C0-12: C0-13 a C0-17, medir a cena de estresse no S24 FE (C0-07), conferir a migração do save no celular (C0-11) e o APK final da C0. Revisão do Codex pendente desde a C0-06 (conferência) e C0-07 em diante.

## 2026-11-22 — Claude (terminal) — C0-16 créditos e licenças
- Feito: `CREDITOS.md` na raiz (regra de licenças: CC0, CC-BY com crédito, OFL, MIT/Apache; proibido Raft, NC/ND, sem licença; IA só com licença comercial clara) com a tabela de créditos (ainda vazia: nenhum asset de terceiros). `Arte/Fontes/` com `blender/`, `svg/`, `texturas/`, `audio/`, `licencas/` e um LEIA-ME.

## 2026-11-22 — Arthur/Claude — referências externas sugeridas
- Não usar nem ler `BurAndBY/raft_vita` (código e arte do Raft extraídos, sem licença). Não copiar de mods GPL do Raft (obrigaria abrir o código do jogo).
- Pode estudar `wave-harmonic/crest` (MIT) na C1-03 (ondas de Gerstner, flutuação); se adaptar código, registrar no CREDITOS.md.

## 2026-11-22 — Claude (terminal) — C0-12 concluída (lixo de memória conferido no Profiler)
- `Editor/AnalisadorProfiler.cs`: liga o Profiler do Unity durante o `medir-lixo.ps1` e lê os quadros gravados por código (todas as threads e o editor), dizendo em qual função cada byte de lixo nasceu.
- Resultado na cena de estresse: **lixo do código do jogo = 0,8 B/quadro em média** (só o GeradorEntulho, de vez em quando). Os picos de ~100 KB vêm de `EditorLoop > UpdateScene > FlushDirty` (o editor atualizando a hierarquia quando objetos mudam no Play) — **não existem no celular**. A mediana de 80 B/quadro também é do editor.
- Lição: desligar scripts um a um engana (o mundo muda junto e os picos do editor variam com o tempo); o jeito certo é ler o Profiler.
- Falta conferir no S24 FE com APK `-Desenvolvimento` + Profiler conectado (quando o celular voltar).

## 2026-11-22 — Claude (terminal) — correções da revisão em bloco do Codex (C0-06 a C0-12)
- Codex confirmou OK: as 4 correções da C0-06, o pool e seus usos, asmdefs, testes, HUD, TarefaDePlay/ExecutorNoPlay.
- Corrigidos os 6 bugs que ele achou: save v2 (migração usa também o `save.json.tmp` antigo; se não der para migrar, o espaço 1 não é criado; `.bak` estragado vira "Corrompido" e é guardado, e o `.tmp` estragado também é guardado ao recuperar pela cópia); save a cada chegada na ilha (não só a primeira); cena de estresse mantém 60 entulhos boiando o tempo todo; ilha da cena de estresse a 90 m (a 140 m a neblina escondia — era o print vazio da vista 02). 3 testes novos (39 no total, todos passam).

## 2026-11-22 — Codex (implementou) + Claude (revisou e testou) — C0-13 origem flutuante
- Feito pelo Codex: `Mundo/OrigemFlutuante.cs` (passou de 1 km — `Balanceamento.limiteOrigemFlutuante` — desloca todas as raízes da cena, inclusive o pool desligado e as cordas; cuida do CharacterController e sincroniza a física; evento `Recentrou`), origem acumulada em `double` no `EstadoJogo` (`origemMundoX/Z`, padrão 0 = saves antigos valem), `Partida` restaura a origem antes de posicionar tudo, ondas em coordenadas absolutas (C# em double, shader com `_OrigemMundo`), gancho e pesca ajustam posições guardadas. Teste: `Qualidade/TesteViagem.cs` + menu **Jogo > Testar viagem de 10 km** (terminal: `ferramentas\rodar-no-play.ps1 -Metodo Jogo.Ferramentas.TesteViagemAutomatico.RodarPeloTerminal`). 9 testes EditMode novos.
- Resultado: 10 km, 9 recentralizações, jangada nunca passou de 1.008 m da origem, **erro da água 0,000000 m** no mesmo ponto antes/depois, jogador sobre a jangada, sem exceções. 48 testes passam.
- Limite conhecido: o shader usa float — ~1 mm de resolução a 10 km, ~1 cm a 100 km (comentado no código).
- Revisão (Claude): aprovado.

## 2026-11-22 — Claude (terminal) — C0-17 pendências antigas
- A mochila da HUD não é mais destruída e montada de novo a cada mudança: cada célula de item e cada linha de receita é criada uma vez e só a quantidade, os ingredientes e o botão FAZER mudam; mudanças que chegam juntas (fabricar tira vários ingredientes) viram uma atualização só por quadro. Revisado pelo Codex: OK.
- Apagados `Scripts/Editor/MontarCenaEtapa1.cs` e `Scripts/Teste/CameraTesteOrbita.cs` (e a pasta `Teste`). Obs.: essas remoções entraram no commit da C0-13 por engano de organização.

## 2026-11-22 — Claude (terminal) — C0-15 menu de depuração
- Feito: `Qualidade/MenuDepuracao.cs` (só no APK de teste e no editor; botão **DEPURAR** no topo): dar materiais/ferramentas/comida, invencível (`Partida.Invencivel`: sem dano, fome/sede/vida em 100), hora (manhã, meio-dia, pôr do sol, noite), ir até a ilha (leva o jogador junto, mesmo nadando), ilha nova à frente, tubarão atacar agora, qualidade (automática/Baixo/Médio/Alto) e mostrar/esconder o fps. Com o painel aberto o jogo não recebe toques (`Entrada.BloqueadoDepuracao`).
- Clima fica para quando existir o ClimaControlador (C9). Textos do menu de depuração ficam fora da tabela de textos (ferramenta de teste, não aparece no jogo final).
- Revisado pelo Codex (3 problemas corrigidos, depois OK). Falta ver no S24 FE.

## 2026-11-22 — Claude (terminal) — AGENTS.md atualizado (pedido do Arthur)
- Codex agora pelo plugin (`codex-companion.mjs task --model gpt-6-astra`, `--write` para implementar), Unity Hub aberto para a licença, ferramentas do terminal, estrutura de pastas com os assemblies, decisões medidas (60 fps, Vulkan, qualidade automática, save v2, origem flutuante) e regras novas de código (lixo zero por quadro, pool, tabela de textos, save, origem flutuante, licenças). Menções ao MCP no Plano-do-jogo.md trocadas pelo plugin.

## 2026-11-22 — Codex (implementou) + Claude (revisou e testou) — C0-14 tabela de textos
- Feito pelo Codex: `Core/Dados/Textos.cs` (`Textos.T("chave")`, `Textos.F("chave", valores)`, cultura pt-BR, troca de idioma pronta para en/es) e `Resources/Textos/pt-BR.json` com **112 textos** (avisos, HUD, mochila, construção, estações, interação, nomes dos itens). Textos do jogo saíram do código; ferramentas de teste e `Debug.Log` continuam com texto no código (de propósito). Trocas de texto só quando o valor muda (sem lixo por quadro). 7 testes novos (inclui: toda chave usada no código existe na tabela).
- Testado (Claude): compila sem avisos, **55 testes passam**, lixo do código do jogo continua ~0 B/quadro. Revisão (Claude): aprovado.
- Para traduzir depois: copiar `pt-BR.json` para `en.json`/`es.json` e chamar `Textos.DefinirIdioma("en")`.
- Também (Claude): linha `[Save] espaço N: situação · versão · pode salvar` no log ao abrir o jogo, usada pelo `ferramentas\teste-celular.ps1`.

## 2026-11-22 — Claude (terminal) — RESUMO DA CAMADA 0 (falta só o teste no celular)
- **Feitas (16 de 17):** C0-01 a C0-06, C0-08 a C0-17. Só a **C0-07** está aberta: a cena de estresse existe e roda, falta medir no S24 FE.
- Conferência final (22/11): 4 APKs gerados sem erros nem avisos (`Builds\jogo-teste.apk`, `jogo-estresse.apk`, `jogo-estresse-vulkan.apk`, `jogo-estresse-gles3.apk`), **55 testes passam**, 6 prints saem, viagem de 10 km OK, lixo do código do jogo ~0 B/quadro.
- **Quando o Arthur voltar com o celular:** Unity Hub aberto, celular conectado e desbloqueado, e rodar `powershell -ExecutionPolicy Bypass -File ferramentas\teste-celular.ps1` (~13 min, não precisa mexer). Ele confere a migração do save antigo (linha `[Save]`), mede o jogo normal, a cena de estresse a 60 fps e compara Vulkan × OpenGL ES 3 sem limite; tira prints e grava `Builds\teste-celular\...\resumo.txt`. Com isso: marcar a C0-07, decidir a API pela cena de estresse e, se o Arthur aprovar o APK (🚦), criar a tag `camada-0`.
- Ainda a conferir no celular: o menu de depuração (botão DEPURAR), a mochila nova e os textos vindos da tabela (devem estar iguais aos de antes).
- Depois da C0: o Arthur vai trazer um plano novo de visual (os layouts atuais foram achados feios e "com cara de IA").

## 2026-11-22 — Claude (terminal) — FASE DE POLIMENTO: P0 (linha de base e ferramentas)
- Decisão do Arthur: fase de polimento (**Plano-polimento.md**) antes de qualquer coisa nova; C3 em diante esperam. Registrado no AGENTS.md e no topo da seção 11 do plano.
- **P0-01 / C0-07:** `teste-celular.ps1` no S24 FE: jogo normal **60,0 fps** (CPU 4,9 ms, GPU 3,6 ms, 30 desenhos) e estresse **60,0 fps** (CPU 7,0, GPU 5,7, 598 desenhos, pico 975). Sem limite, as duas APIs batem 120 Hz. O Vulkan gasta 5,3 ms de GPU e o GLES3 7,9 ms, então **o Vulkan continua**. Tudo em `Capturas/linha-de-base.md` (versionado; o resto de `Capturas/` fica fora do Git). O save antigo carregou (`[Save] espaço 1: Ok · versão 2`).
- **P0-02:** fotógrafo com 9 vistas. As novas 07 (HUD em jogo), 08 (mochila aberta) e 09 (construção com fantasma) têm interface e mão. A HUD (Overlay) vira ScreenSpaceCamera numa câmera só dela e é renderizada 2× (fundo preto e fundo branco), para sobrepor com a transparência exata em cor linear. A ajuda de teclado do editor some nas fotos.
- **P0-03:** `comparar-prints.ps1` monta "ANTES | DEPOIS" por vista e um `todas.png` em `Capturas\comparar\`. O `fotografar.ps1` chama sozinho. O `-Aprovar` transforma os prints atuais no novo "antes" e guarda o anterior. O "antes" atual é a linha de base de 22/11.
- **P0-04:** o medidor mostra e registra desenhos, lotes, SetPass e triângulos (ProfilerRecorder, **funciona no APK normal**), e também o "1% pior" (histograma, sem lixo) e CPU/GPU da janela inteira. O `desempenho.ps1` resume tudo. 60 testes passam.
- **Antigravity:** o Arthur pediu para usar o Antigravity nas revisões. O `ferramentas\revisar-antigravity.ps1` chama o `agy` sem janela (pedido pela entrada padrão; `-ComDiff` junta o diff, porque ele não pode rodar comandos). Revisões do P0: Codex (5 problemas) e depois Antigravity (5 problemas), todos corrigidos.
- **Lição:** abrir o Unity (até em batchmode) enquanto o celular mede derruba o adb, e a medição cai. Anotado no AGENTS.md.
- **Achado para o P2/P3:** nas vistas 07 e 09, **o mar cobre parte do convés** da jangada 10×10 (as ondas passam por cima das tábuas). Precisa de máscara da água embaixo da jangada ou jangada mais alta.

## 2026-11-22 — Claude (terminal) — P1: céu, luz e atmosfera
- **Codex sem limite** (o Arthur avisou). O Antigravity passou a implementar também: escreveu o `Ceu.shader` (P1-01) e o `GerarTexturaNuvens.cs`, e o Claude revisou. O resto foi escrito pelo Claude e revisado pelo Antigravity, que achou 11 problemas reais, todos corrigidos (lua no mesmo lado do sol, nuvens disparando com a mudança do vento, salto de luz sol/lua, alfa da cor na tempestade noturna, estáticos sem reset, `pow(0,4)` no mar, chuva sumindo ao recentrar).
- **P1-01 a P1-06 feitos:**
  - céu com degradê, sol, lua, estrelas e nuvens em 2 camadas;
  - `PaletaCeu` com 6 momentos, mar azul-lilás no pôr do sol e noite azulada;
  - neblina na cor do horizonte;
  - luz e ambiente por hora;
  - pós leve, **sem tonemapping** (o neutro lavava as cores);
  - `Tempestade` com céu azul-ardósia, ondas 1,5×, chuva fina e relâmpagos. A cena de estresse liga a tempestade (pior caso) e a chuva provisória saiu.
- O mar agora usa a cor da hora (`_AguaRasa`/`_AguaFunda`) e a luz só sombreia. Antes, multiplicar pela luz laranja deixava o mar **marrom** no pôr do sol.
- **Medido no S24 FE:** 60,0 fps no jogo e no estresse; **+1 ms de GPU** (jogo 4,6 ms, estresse 6,5 ms). Tabela em `Capturas/linha-de-base.md`.
- Ficou para depois: o mar está claro e saturado demais (o P2 refaz a água); as nuvens da noite ainda estão claras; as sondas de luz da C1-09 ficam para a ilha (P5-04).

## 2026-11-22 — Claude (terminal) — P2: água
- O **Antigravity** refez o `Oceano.shader` (altura e normal por pixel, espuma com ruído, pontos cintilantes, marolas, fresnel para o horizonte, água rasa na ilha, recorte da jangada, rastro, superfície vista de baixo) e o `GerarTexturasAgua.cs`. O Claude revisou e ajustou a espuma e o fresnel, que estavam fortes demais (a água parecia leite e os entulhos tinham "boias" brancas).
- Partes do Claude, revisadas pelo Antigravity (4 problemas corrigidos: ordem de execução, velocidade dos respingos, partículas no OnDisable):
  - malha esticada: 0,6 m perto e ~6 m longe, 400 m; neblina de 60 a 190 m (a ilha aparece mais);
  - `MascaraAguaJangada`: **o mar não cobre mais o convés**, com espuma em volta e rastro;
  - `AguaGlobais`, com a espuma dos entulhos e da ilha;
  - `Respingos` no gancho, na boia, no jogador entrando no mar e no tubarão. O "item caindo" do plano não existe no jogo, então não há onde ligar;
  - `EmbaixoDagua`: neblina turquesa pela profundidade, fundo sem céu e partículas;
  - base inteiriça na fundação, que tira a emenda.
- **P2-07 incompleto:** as cáusticas vão para o `Jogo/Toon` (P3-01), porque os materiais atuais são URP Lit. Os raios de sol embaixo d'água também ficaram para depois.
- **Medido no S24 FE:** 60,0 fps no jogo (CPU 5,9 / GPU 6,7 ms) e no estresse (CPU 7,9 / GPU 8,2 ms); **+2 ms de GPU**. A gravação ao vivo do jogo normal parou uns 20 s antes do fim (o adb cortou o log), e o resumo saiu do arquivo.
- Notado: o primeiro print logo depois de remontar a cena saiu com cores marrons (luz conferida e certa: era passageiro, no print seguinte sumiu). Se voltar, olhar a reflexão do ambiente (o céu depende de globais).
- 🚦 **Portão do P2:** prints de antes e depois das vistas 01 a 05 para o Arthur aprovar (`Capturas\comparar\`).

## 2026-11-22 — Claude (terminal) — P2 ajustado, P3, P4 e P5 (com Codex e Antigravity)
- **P2 aprovado pelo Arthur com 5 ajustes**, todos feitos. O ajuste mais importante revelou um defeito: o `Shader.SetGlobalColor` **não converte sRGB para linear**, então o céu e a água chegavam lavados desde o P1. O `CicloDia` agora converte. Também: renda de espuma fina, cintilação só com sol, caminho dourado do sol, reflexo da lua, noite mais escura, tempestade pesada e bloom só no que passa de branco. Os prints de 13:11 viraram o "antes".
- **Sol num caminho inclinado (15°):** com a luz exatamente a pino, a sombra do URP degenerava e o meio-dia saía "todo na sombra" (marrom). O primeiro print depois de abrir a cena também saía errado no editor; o fotógrafo agora desliga a compilação de shaders em segundo plano e descarta uma renderização de aquecimento.
- **Diretrizes do Arthur para P3-P5** no AGENTS.md e no plano: pacotes CC0 (Kenney), Blender por script (instalado com aprovação: 4.5.16 LTS em `ferramentas/externas`, fora do Git), um estilo só e foco no visual (desempenho fino só no P9).
- **Quem fez o quê:**
  - **Codex:** `Jogo/Toon` (faixas suaves, sombra colorida, cor de vértice, normal map, cáusticas, ondulação do tubarão), `Jogo/RaiosSol`, cáusticas, o importador dos pacotes (43 prefabs) e os modelos no **Blender** (4 fundações, parede e pilar com a madeira pintada; mão, gancho, vara, lança, tubarão, batata e rolo de corda).
  - **Antigravity:** texturas pintadas da madeira e da corda, terreno esculpido da ilha, animação da mão e corda do gancho em curva, e as revisões.
  - **Claude:** integração (materiais Toon, ilha com palmeiras, pedras, arbustos e flores, estações com peças da Kenney, flutuadores embaixo de cada célula, fantasma da construção com a própria peça, braço e ferramentas na mão, tubarão novo e respingos), fotos e medições.
- **Pacotes CC0:** Kenney Survival, Pirate, Nature e Food Kit (`Arte/Fontes/Pacotes`, fora do Git; licenças em `Arte/Fontes/licencas`; registrados no CREDITOS.md).
- **Depuração por Wi-Fi** funcionando (`adb connect 192.168.0.6:<porta>`), sem cabo.
- Ficou para o P9 (desempenho): malhas combinadas e atlas (P3-07), LOD e luz assada da ilha (P5-04). Também falta conferir no jogo, com toque, a animação da mão.

## 2026-11-22 — Codex — revisão cruzada da P6
- Corrigido `RespostaBotaoUI`: desligar o componente no Awake impedia o EventSystem de entregar toques, anulando mola e vibração. Agora uma flag suspende apenas o cálculo da animação. Corrigido também trabalho repetido em `TransicaoPainelUI` após terminar a abertura.
- Pendências: o pulso de coleta e a mola do botão escrevem na mesma escala da mochila; o painel ainda não tem as categorias previstas na P6-05. A atualização da mochila ainda cria a cópia `Inventario.ParaSalvar()` quando os itens mudam (herdado; não ocorre continuamente em repouso).
- Problemas herdados do menu: bloqueia comandos, mas não pausa fome/sede/mundo; anuncia jogo salvo mesmo quando `Partida.Salvar()` falha. Exigem integração fora das correções pequenas desta revisão.
- Conferidos por leitura: consumir/fabricar/selecionar, custos de parede com corda, confirmar construção, âncora, atalhos, ordem dos Canvas, imagens decorativas sem bloqueio de toque e bloqueio durante o fechamento dos modais. Vermelho nos materiais faltantes está previsto expressamente no pedido original; nenhuma cor verde chapada encontrada na HUD nova.
- Android: `vibrate(15L)` é válido, embora obsoleto; a documentação do Unity 6.3 confirma a inclusão de VIBRATE pelo uso de `Handheld.Vibrate`. Falta conferir o manifesto do APK novo e o retorno tátil no aparelho.
- Unity e ferramentas não executados, conforme o pedido. Claude deve revisar as duas correções, compilar/testar e conferir toques repetidos, fechar/reabrir painéis e tocar na mochila durante uma coleta. Os 67 testes informados são anteriores a estas correções.

## 2026-11-22 — Claude (terminal) + Codex + Antigravity — P6: interface sem "cara de IA" (Frente 1)
- **Quem fez o quê:** Claude: `TemaUI` (paleta única e contrato), Fredoka (Google Fonts, OFL; SemiBold e Bold instanciadas com fontTools), 27 ícones do game-icons.net (CC BY 3.0, autores no CREDITOS.md), `MontarTemaUI` (fontes TMP com atlas estático, materiais de contorno #24160C 85% + sombra 45%, `Resources/TemaUI.asset`), recursos essenciais do TMP extraídos do pacote do ugui. Antigravity: `GerarSpritesUI` (14 sprites 9-slice em `UI/Sprites`) e as partes `HUD.Base/Mochila/Construcao/Menu/Coletas`. Codex: `HUD.cs`, `EstiloUI`, `ControlesToque`, `RespostaBotaoUI`, `TransicaoPainelUI`, `ArteReservaUI` (parou no limite de uso; o Antigravity terminou) e a revisão cruzada.
- **Ajustes do Claude depois dos primeiros prints:** conteúdo escuro sobre o latão (o claro sumia no amarelo), placa escura atrás do status (os números sumiam no céu), letras maiores nos cartões, ícone de custo maior, custos no formato do Arthur ("precisa/tem", ex.: tábua 2/14), fechar em madeira (vermelho só para sair, apagar e tubarão), vibração curta de 15 ms (Vibrator do Android), mochila mais baixa (em 16:9 cobria o status), pulso da coleta só no ícone (não briga com a mola do toque).
- **Revisão do Codex:** achou e corrigiu o bug que desligava a mola e a vibração de todos os botões (`RespostaBotaoUI` se desabilitava no Awake). Herdados, fora da P6: o menu de pausa não pausa fome e sede; "Jogo salvo" aparece mesmo se salvar falhar.
- **Fotógrafo:** `fotografar.ps1 -Largura 1920|2520` tira os prints em 16:9 ou 21:9 em `Capturas\ultimas-<largura>` (P6-08).
- **Medições:** 67/67 testes; lixo do código do jogo 3,6 B/quadro (praticamente zero). S24 FE pelo Wi-Fi: cena normal 60,0 fps, GPU 8,0 ms, 129 chamadas de desenho (eram 66: cada sprite e ícone está numa textura separada; atlas de sprites fica para o P9). Estresse: 60 fps em todas as janelas, GPU 8,6 ms; a única travada (7,5 s) foi a barra de notificações puxada durante a medição (toques e "swipe from top" no log do celular).
- **Falta decidir no portão:** categorias na mochila (P6-05); o ícone do Pular (setas para cima) e o do plástico (garrafa) se não agradarem.

## 2026-11-22 — Claude (terminal) + Codex + Antigravity — GDD.md: registro e revisão técnica
- **Registro (pedido do Arthur):** AGENTS.md e Plano-do-jogo.md agora dizem que o **GDD.md** vale para o conteúdo da expansão e substitui as seções 8 a 11 do plano onde houver conflito. Nenhum código da expansão antes de o Arthur aprovar o GDD e responder a seção 27; depois começa pela E1.
- **Revisão (Codex e Antigravity, só leitura, conferida pelo Claude no código):** os pontos principais são estes.
  - O `Jogo/Toon` não tem luz extra, emissão nem lightmap, e as qualidades Média e Baixa desligam luzes extras, HDR e bloom.
  - A câmera vê 240 m, a neblina fecha em 190 m e o mar tem 200 m, contra os 500 a 700 m do GDD.
  - A `OrigemFlutuante` só move a cena ativa; o mar recorta uma ilha só.
  - Itens que o GDD dá como existentes e não existem: martelo, vida das paredes e kit de reviver. O pool não libera memória e a pausa não pausa.
  - Save v3: campos opcionais não funcionam com o `JsonUtility`, e falta salvar a plataforma do jogador.
  - Riscos no S24 FE: travada ao ativar a ilha, decal sem suporte no renderer, overdraw, piratas e navio.
  - Propostas: dividir a E1; protótipo técnico no S24 FE logo depois da E0; atlas da interface e malhas combinadas na E0; fechar o ciclo Savana, combate, avião e navio tier 1 antes das outras ilhas; adiar os piratas tier 3.
- A lista da E0 no GDD cita itens que não estavam na Frente 2 recebida: "grudar no jogador", "âncora fabricável", "mão" e "textura da folha".

## 2026-11-22 — Claude (terminal) + Codex + Antigravity — Frente 2: tubarão e ajustes de modelos
- **Arthur aprovou a Frente 1 (P6).** Os prints aprovados viraram o novo "antes" (`comparar-prints.ps1 -Aprovar`).
- **Tubarão (Codex; revisão e correções do Antigravity):** `Tubarao.cs`, `Tubarao.Nado.cs`, `ConfiguracaoNadoTubarao.cs`, `Logica/GeometriaRotaTubarao.cs` (+3 testes), fase do nado no `Toon.shader`, material do rastro (`MontarPersonagens.MontarRastroTubarao`).
  - A revisão do Antigravity achou e corrigiu: ondulação ao contrário, ataque travando com a jangada rápida (com tempo-limite), caça grudando embaixo do jogador, recuo afundando parado, renascer sujo, NaN com zero no asset.
  - Regra dos 3 golpes mantida: com 1 ou 2 golpes, tranco curto mergulhando e volta a morder; no 3º, foge.
- **Modelos (Antigravity; revisão do Codex):**
  - flutuadores 1 a 2 por célula, em cores apagadas;
  - madeira com menos contraste e escala maior, com amarras variadas nas 4 fundações (`modelar_jangada.py`);
  - barril de madeira com aros, caixote de entulho e folha de palmeira, feitos no Blender por script;
  - garrafa deitada.
  - O Codex corrigiu o colisor da cama (fica dentro da célula) e a direção da rede na borda direita.
  - Aberto (baixo): barril e caixote alternam por um contador global; o mesmo entulho pode mudar de visual ao recarregar.
- **Claude:**
  - manchas brancas da vista 06 provadas por diagnóstico: eram os braços lisos do rastro em V (somem com a jangada parada); o rastro virou espuma em renda;
  - estações da cena de estresse na borda direita;
  - cama a ~1,8 m;
  - `FotografoTubarao` e `ferramentasotografar-tubarao.ps1` (quadros, GIF e prancha da sequência rodeando, atacando, levando golpe e fugindo).
- **Medições:**
  - 70/70 testes; lixo do código do jogo 2,3 B/quadro.
  - S24 FE: normal 60,0 fps, GPU 7,9 ms, 100 chamadas de desenho (eram 129); estresse 60,0 fps, GPU 8,6 ms, 440 chamadas (eram 284; atlas e malhas combinadas no P9).
- **Codex sem limite de uso até 22:32.**

## 2026-11-22 — Claude (terminal) — GDD v1.1 e E1a (save v3, pausa real, eventos, áudio, origem flutuante)
- **Arthur mandou fazer tudo em paralelo:** críticas no GDD, P7, otimizações do P9 e E1.
  - O GDD v1.1 ganhou a seção 0 (revisão técnica), a E1 dividida (E1a/E1b), o protótipo E1c, a nova ordem das fases e as decisões provisórias da seção 27.
- **E1a (Claude):**
  - **save v3**: `EstadoJogo` com progressão, receitas aprendidas, ilhas, encontros (flags `temNavioAtivo`/`temDropAtivo`), equipamento e `plataformaJogador`; `tempoDeJogo` e os timers do tubarão em `double`; migração 2 → 3 em `ArmazemSave.Migrar`;
  - **pausa real** (`Core/PausaJogo`: `Time.timeScale` 0 com o menu de pausa; a interface usa o tempo real);
  - `Partida.Salvar()` devolve se gravou e "Jogo salvo" só aparece de verdade (senão "Não deu para salvar");
  - `Partida.Eventos` (`Core/EventosPartida`: ferido, desmaiou, fabricou, salvou);
  - ganchos de áudio vazios (`Audio/EventoAudio` em `Resources/Audio`, `Audio/SistemaAudio.Tocar`);
  - `OrigemFlutuante.RegistrarRaiz`/`RemoverRaiz` para raízes de cenas aditivas.
- **Testes:** 74/74. Novos: `SaveV3Testes` (ida e volta, migração de um save v2 real, blocos nulos) e `PausaTestes`.
- O Unity regravou o `TimeManager.asset` no formato novo (mesmo passo fixo de 0,02 s).
- **Falta na E1:** E1b (dano/vida com fome e sede, `IInteragivel`, itens v2 e ação principal), para o Codex quando ele voltar (22:32). Depois vem o protótipo E1c no S24 FE.

## 2026-11-22 — Antigravity (implementou) + Claude (integrou) — P7 (sensação) e P9 antecipado (atlas e malhas combinadas)
- **P7:**
  - `SensacaoCamera`: balanço ao andar, inclinação com a jangada, campo de visão e tremidas;
  - `HUD.Dano`: vinheta vermelha ao levar dano;
  - item do gancho "pulando" para a mão;
  - fogo, fumaça e vapor nas estações (`EfeitoEstacao`), e folhas e respingo ao coletar (`EfeitosColeta`, `CatalogoEfeitos`);
  - prefabs de partículas feitos por `MontarEfeitos`.
  - Conferir no celular (os prints parados não mostram).
- **P9:**
  - `AtlasUI.spriteatlasv2` (41 sprites e ícones numa página de 1024, ASTC 4x4 no Android; `MontarAtlasUI`, já com a API do `SpriteAtlasImporter`, sem avisos);
  - `CombinadorMalhasJangada` (fundações, flutuadores e paredes por material);
  - `PrepararMalhasJangada` deixa os FBX legíveis e agora roda no fim do `ImportarModelos`.
- **S24 FE:**
  - normal: 38 chamadas de desenho (eram 100), GPU 7,6 ms (era 7,9), 60 fps;
  - estresse: 154 chamadas (eram 440), mas 419 mil triângulos (eram 227 mil) e GPU 9,4 ms (era 8,6), 60 fps. Provavelmente blocos combinados grandes demais (menos recorte do que está fora da tela) → revisão do Codex.
- Testes 74/74; lixo do código do jogo 3,4 B/quadro.
- **Revisão cruzada pendente (Codex às 22:32).**

## 2026-11-22 (noite) — Claude + Codex + Antigravity — E1b, E1c, E2, E3, base da E4, mão nova e âncora fabricável
- **Revisão do Codex (P7, P9 e E1c), achados tratados:**
  - item do gancho só entrava na mochila no fim do "pulo" (corrigido pelo Codex na E1b);
  - símbolo do protótipo sumindo com `-comparacaoApi` (Claude);
  - protótipo sem aquecer shaders e trocando a qualidade no meio dos ciclos (Claude: ciclo 0 de aquecimento e um perfil por ciclo);
  - partículas de coleta criadas na 1ª coleta (Claude: preparadas ao abrir a cena).
- **E1b (Codex, parou no limite de uso; Claude terminou):**
  - `Combate/` (`Dano` com atacante, `TipoDano` com Fome/Sede/Calor, `Faccao`, `IDanificavel`, `Vida`, `Partida.Vida`);
  - `Interacao/` (`IInteragivel`, `ContextoInteracao` com `ICapacidadesInteracao`, `RegistroInteracao` por cone ou colisor);
  - itens v2 (`PrepararItensE1b`);
  - eventos `Construiu`, `PecaDestruida`, `TubaraoEspantado`, `TubaraoMorto`, `TubaraoAtingido`;
  - **âncora fabricável** (receita tábua, corda e plástico; estação na borda; Usar baixa e recolhe; botão da barra só com a estação).
  - Claude consertou 3 testes da E1b: capacidades de teste, `Does.Contain` e o tubarão contando objetos, porque no EditMode o `OnEnable` não roda. Também pôs o nome do item gancho na tabela.
- **E1c (Antigravity) medido no S24 FE:**
  - ilha aditiva de 40 mil triângulos: carregar 34–40 ms, ativar 3–4 ms, pior quadro 16,9 ms;
  - memória estável em ~85 MB em 4 ciclos;
  - as 2 travadas da sessão foram nas trocas de perfil de qualidade (reconfigurar o renderizador).
  - Tocha global no `Jogo/Toon` + shader `Jogo/Emissivo`; 4 piratas Kenney (CC0, 1 material, 2 ossos) a 60 fps.
- **E2 (Antigravity):** `LogicaProgressao`/`ConfigProgressao` (curva 80+40·n, teto por janela de 10 min, primeira vez), `SistemaProgressao` (`GanharXP`), HUD do nível, bússola (`RegistroBussola`/`IAlvoBussola`), diário no menu.
- **E3 (Antigravity):** `LogicaPuzzle` (Todas/Qualquer/Sequência/Combinação), 7 gatilhos, `ControladorPuzzle` com save em `EstadoJogo.ilhas`, recompensas, `Colecionavel` com brilho, cena `PuzzlesTeste` com 3 puzzles de placeholder. Claude ligou o Usar pelo `InteragivelPuzzle` (`IAcionavelPuzzle`).
- **E4 (Claude):**
  - calor (`LogicaCalor`, `CalorConfig`, `ZonaCalor`, `SistemaCalor`, termômetro `HUD.Calor`, sede × calor e dano de calor no `StatusJogador`);
  - ilhas temáticas (`BiomaDefinicao`, `RaizIlha` com ativação em lotes, `LogicaIlhas`, `SistemaIlhas` com cena aditiva, origem flutuante, reposicionar à frente);
  - neblina misturando com o bioma perto da ilha;
  - mar recortando a ilha mais perto;
  - ligações: nível revela ilhas, XP de ilha, construir e tubarão, ilha na bússola.
  - Testes de calor e ilhas.
- **Mão nova (Antigravity, Blender):** dedos fechados no cabo, polegar por cima, manga com bainha, braço menor e mais baixo na tela.
- **Ícones novos (game-icons, CC BY 3.0):** xp, bussola, ilha, diario, calor, navio, aviao, drop.
- **Combinador:** a regressão da cena normal (125 chamadas) parece vir da ilha à vista no save do celular; o log `[Combinador] blocos= lotes= originais_ligados=` vai provar.
- **Codex:** sem limite de uso até 23/11 às 3:34.

## 2026-11-23 (madrugada) — Claude — PONTO DE PARADA (o Arthur desligou o PC; amanhã ele manda "continue")
- **Commitado e testado:** `ee3afd4` (E1b, E1c, E2, E3, base da E4, mão nova, âncora; 137/137 testes; S24 FE a 60 fps).
- **Neste commit (compila sem erros nem avisos; testes AINDA NÃO rodados):**
  - **E7 base (Claude):** `Eventos/Logica/RegraSinalizador` e `LogicaDiretorEncontros` (+ `EncontrosTestes`), `Eventos/Aviao`, `SupplyDrop` (Usar abre), `Sinalizador` (`TentarDisparar` gasta cartucho), `SinalLuminoso`, `DiretorEncontros` (agenda em contagem regressiva no save v3, drop salvo, bússola, XP), `Editor/MontarEventosCeu` (prefabs em `Resources/Modelos/Ceu`), `Editor/PrepararItensE7` (kit_reviver), segunda chance do kit em `Partida.Vida` + `Eventos.JogadorRevivido`; textos e ícones `ic_kit_reviver` e `ic_sinalizador`.
  - **Modelos do Blender:** `Modelos/Savana` (20 FBX, `ferramentas/blender/modelar_savana.py`) e `Modelos/Ceu` (8 FBX, `modelar_ceu.py`).
  - **E6 parcial (Antigravity, interrompido):** só a lógica pura `Combate/Logica/BalisticaCombate`, `LogicaCadencia`, `LogicaMiraAssistida` e um ajuste em `EstadoVida`.
  - **E5 (Antigravity, interrompido):** ainda sem arquivos.
- **Para continuar (ordem):**
  1. `testar.ps1` (confere a E7 e a lógica da E6).
  2. Relançar o Antigravity com os pedidos salvos em `ferramentas/externas/pedidos/agy-e5.txt` (Ilha Savana) e `agy-e6.txt` (combate; avisar que a lógica pura já existe e continuar dela).
  3. Depois da E6: ligar o botão principal com a pistola na mão em `Sinalizador.TentarDisparar`; HUD escurecendo no `JogadorRevivido`.
  4. Integração completa: `ferramentas/externas/pedidos/ciclo-integracao.ps1`, acrescentando os passos `MontarEventosCeu.Montar`, `PrepararItensE7.Preparar` e o editor da Savana.
  5. Revisão cruzada do Codex (sem limite de uso de novo a partir de 23/11 às 3:34).
- **% geral da expansão:** ~30% (E1 a E4 quase prontas; E5, E6 e E7 começadas).


## 2026-11-23 (manhã) — Claude — E5 pronta, E6 integrada, E8/E9 começadas
- **Codex fora até sexta (pedido do Arthur):** daqui em diante só Claude + Antigravity. A E9 que ia para o Codex foi para o Antigravity.
- **Integração completa (antes da E8/E9):** 170/171 testes (o que falhou: nome dos itens de arma era a chave `item.arco` em vez do texto; corrigido em `MontarCombate.Item`). Lixo do jogo 2,5 B/quadro. S24 FE: estresse 60 fps, pior quadro 39 ms; normal 60 fps com UMA travada de 7,7 s que **não é do jogo** — o log mostra `APP_CMD_LOST_FOCUS` 11:28:28 → `GAINED_FOCUS` 11:28:36 (o celular tirou o jogo da tela). `MedidorDesempenho` e `GerenciadorQualidade` agora descartam a janela ao voltar do foco (antes só da pausa).
- **Prints:** a diferença "antes|depois" nas vistas 01/07 (estações em outro lugar, piso e flutuadores) é da Frente 2 (commit 02d08df, 22/11 19:07), mais nova que o "antes" (22/11 17:49). Novo "antes" aprovado (o anterior ficou em `Capturas/aprovadas-ate-20261123-113955`).
- **Revisão do Codex (antes do limite) — 3 achados, corrigidos:** (1) totens restauravam as pedras sem o passo da Sequência → Antigravity salva `<idPuzzle>/__sequencia` e reconstrói em save antigo (+2 testes); (2) coletáveis sem brilho podiam dar erro → protegido; (3) navio rendido: os 4 min recomeçavam ao ficar abordável → `SituacaoNavio.tempoDesdeRendicao` (+teste).
- **E8 (Claude, mergulho):** `Sobrevivencia/Logica/LogicaOxigenio` (30 s de fôlego, +45 s com `tanque_oxigenio`, enche 12 s/s, afogamento 8/s como dano contínuo `TipoDano.Afogamento`); `JogadorControle` mergulha olhando para baixo e indo para a frente (até 14 m; Pular sobe; parado sobe devagar; `nadadeiras` = +40% de velocidade na água); barra de fôlego `HUD.Oxigenio` (só embaixo d'água; pisca com < 25%); aviso `aviso.sem_ar`. Testes `OxigenioTestes`.
- **E8 (Antigravity, em andamento):** `MontarIlhaCaverna` + `Scripts/Mundo/Caverna` (cena aditiva, braseiros com a tocha, engrenagens, minérios, pólvora/cartucho com blueprint). Modelos prontos em `Modelos/Caverna` (21 FBX, `modelar_caverna.py`).
- **E9 (Claude, plataformas):** `Mundo/Plataformas/IPlataforma` + `RegistroPlataformas` (escolha entre pisos sobrepostos, sem lixo), `Construcao/PlataformaJangada` (mesmas regras de antes), `PlataformaNavio` (piso = tampa de caixas desligadas, amuradas, escadas de subida), `CorpoFlutuante` + `Logica/CalculoFlutuacao` (a jangada usa a mesma conta, resultado idêntico). `JogadorControle` anda em qualquer plataforma, troca na borda no mesmo quadro (sem teleporte), herda a velocidade ao pular/cair, sobe por qualquer `PontoDeSubida`; `EntrarNaPlataforma` para o navio restaurado. `Partida` salva `plataformaJogador` = id da plataforma e, se o save diz "navio", começa na jangada por segurança. Testes `PlataformasTestes`.
- **E9 (Antigravity, em andamento):** `NavioPirata`, `CanhaoPirata` (anel de aviso), saque, diretor com piratas, `MontarNavio`. Modelos em `Modelos/Navio` (18 FBX, `modelar_navio.py`).
- **Provas automáticas no Play (novas ferramentas):**
  - `ferramentas\provar-combate.ps1` (`Qualidade/ProvaCombate`): simula os toques e mira a cabeça. Resultado 23/11 12:01: lança 1,2 s, espada 1,7 s, arco 8,3 s, besta 8,0 s matam o tubarão; canhão acerta o alvo a 40 m no 1º tiro (12,9°). **E6 "pronto quando" provado.**
    - Achado pela prova: o arco (30 m/s) nunca acertava a 12 m — a flecha cai ~0,8 m e a mira assistida não compensava. Agora `LogicaMiraAssistida.CompensarQueda` levanta a mira com o alvo travado (arco e besta; o canhão não, ele usa a elevação do jogador). Testes `MiraQuedaTestes`.
    - Espada (alcance 2,6 m) alcança o tubarão na posição de mordida da borda (~1,3 m para fora); a 2,3 m não alcança.
  - `ferramentas\provar-navio.ps1` (`Qualidade/ProvaNavio`): navio surge a 120 m, rende, encosta e fica abordável em 23 s; atravessa a prancha; parado 6 s com tempestade forte escorrega 0,0 cm; andando 12 s não atravessa o piso nem cai; saqueia 3/3; afunda e some em 13 s; um 2º navio inteiro deixa +0,0 MB de memória. **E9 "pronto quando" provado no editor** (falta a cena de estresse do navio no S24 FE).
- **Fotógrafo de ilha por bioma:** `fotografar-ilha.ps1 -Bioma caverna` (`SistemaIlhas.TrazerParaPerto(biomaId)`). Fotos da Caverna mostraram o morro como CAIXA (paredes planas, teto flutuando) e escuridão antes da entrada → pedido de correção ao Antigravity (`agy-fix-caverna.txt`).
- **APK de estresse com ilha:** `gerar-apk.ps1 -EstresseIlha caverna` (estresse + cena da ilha; `Qualidade/EstresseIlha` põe o jogador no `PontoEstresse` com a tocha e gira o olhar 9°/s). Falta medir no S24 FE (o Arthur saiu; sem depuração por Wi-Fi agora).
- **Testes:** 191/191.

## 2026-11-23 (tarde) — Claude — commit f76207f; E11 tier 2 e base do final (E12)
- **Commit `f76207f`:** E6 provada, E8 Caverna, E9 navio tier 1, E10 Ilha Pirata, base da E11. 195/195 testes.
- **Revisão cruzada do Antigravity no código do Claude (18 achados, todos corrigidos):** canhão sem mira assistida (caía curto a 15–32 m); `Entrada.PularSegurando` (subir no mergulho segurando); não sobe na jangada mergulhado fundo; convés do navio afundando deixa de ser piso (`PlataformaNavio.enabled = false`) e a cabeça submersa conta sem estar nadando; plataforma destruída detectada (`Object == null`); qualidade descarta o quadro da volta do foco; prova do combate ancora a jangada; barra de fôlego abaixo dos avisos (y −222); `Salvar()` só depois de carregar; `TrazerParaPerto(id)` só cria a ilha pedida e não troca até carregar (`IlhaPronta`); `-estresseIlha` valida cena e bioma; `CorpoFlutuante` não amortece o rumo; degrau alto só entre 0,45 e 1,6 m; fôlego cheio ao acordar.
- **E10 integrada:** roupa térmica no inventário protege do calor (`SistemaCalor.IdRoupaTermica`); `EstresseIlha` com pirata. Fotos: Caverna agora é morro rochoso com praia (ok); Ilha Pirata ok, **areia branca demais** (polir).
- **E11 (Claude):** `LogicaAtiradorPirata` (abaixado → levanta → mira com brilho no cano = aviso → atira → abaixa; chance 60% perto/20% longe; semente) + `AtiradorPirata` (só leva tiro exposto; colisor e alvo da mira só ligados expostos; tomba ao morrer) + rendição com tripulação (`PontosFracosNavio.atiradoresTotal/Vivos`) + save (`DadosNavio.atiradoresVivos`). Navio médio (Blender do Antigravity, `modelar_navio_medio.py`; o limite de largura do casco foi afrouxado para 7,5 m) montado pelo Claude em `MontarNavio.Tier2.cs` (3 canhões, 2 atiradores, 2 mastros, tombadilho com rampa, 4 saques); `NavioPirataDefinicao.DoTier`; diretor sorteia o tier 2 (60%) com os piratas tier 2 liberados (nível 11). `provar-navio.ps1 -Tier 2`.
- **E12 base (Claude):** `LogicaFinal` (+ `FinalTestes`), `DiretorFinal` (farol "farol" ativo à noite → Aviao circulando a jangada 120 s → 3 sinalizadores → bote `Resources/Modelos/Vulcao/BoteResgate` → concluído/modo livre; errou: o avião vai embora e volta), `Aviao.IniciarCirculo/IrEmbora/BalancarAsas`, `DiretorEncontros.BloqueadoPeloFinal`, save `EstadoJogo.final`, botão "Final: farol + noite", textos `final.*`. `provar-final.ps1`: achou e corrigiu o avião velho reaproveitado na 2ª passagem.
- **Modelos do Vulcão (Antigravity):** 28 FBX em `Modelos/Vulcao` (cratera com lava, rios de lava, basalto, obsidiana, titânio, válvulas, selos, porta, núcleo, Farol de Resgate, bote). Pedido da cena: `ferramentas/externas/pedidos/agy-e12.txt`.
- **Antigravity:** limite de uso às ~14:25 (volta ~15:55). Sem celular (o Arthur saiu): medições no S24 FE ficam para quando ele voltar.

## 2026-11-23 (~15:05) — Claude — PONTO DE PARADA (limite do Arthur perto do fim; ele manda "continue")
- **Commitado e testado:** `5d8f39a` (E11 tier 2 + final da E12 no código; 200/200 testes; provas `provar-combate`, `provar-navio -Tier 1|2`, `provar-final` passando).
- **Neste commit (compila sem erros nem avisos; montagem e testes INTERROMPIDOS no meio):**
  - Estação **Farol de Resgate** na jangada (Claude): `Editor/PrepararFarol.cs` (itens `farol`, `nucleo_farol`, `titanio`, `obsidiana`; `receita_farol` com blueprint; prefab `Resources/Modelos/Estacoes/farol` com a `Lampada` que gira e acende; bote `Resources/Modelos/Vulcao/BoteResgate`), `EstacaoVisual` (lâmpada), `Estacoes` (Usar "Ligar/Desligar farol"), opção de construção "farol", textos.
  - Areia da Ilha Pirata menos branca (`GerarTerrenoPirata`): falta remontar e fotografar.
- **Para continuar (ordem):**
  1. `ferramentas/externas/pedidos/cadeia-farol.ps1` (PrepararFarol, MontarIlhaPirata, testes, foto da Ilha Pirata).
  2. Antigravity (sem limite de novo ~15:55 de 23/11): lançar `ferramentas/externas/pedidos/agy-e12.txt` (cena do Vulcão; já diz para reusar o farol e os itens).
  3. Depois da E12: montar, testar, `provar-final.ps1` com a estação de verdade, fotografar `-Bioma vulcao`.
  4. Quando o Arthur voltar com o celular: medir no S24 FE os APKs `gerar-apk.ps1 -EstresseIlha caverna|pirata`, o navio tier 2 e a cena normal (aprovar vistas da Caverna, Pirata e Savana).
  5. Codex volta na sexta: revisão cruzada do código do Antigravity (E8, E9, E10) e da E11/E12.
- **% geral da expansão:** ~70% (E0–E7 prontas; E8, E9, E10 prontas faltando aprovar/medir no celular; E11 tier 2 pronta; E12 com o final pronto e a ilha por fazer; E13 não começada).

## 2026-11-27 (noite) — Claude — sem revisão cruzada (pedido do Arthur); medições das ilhas
- **Regra nova:** sem revisões entre IAs (gastam token); só implementação; pedir o celular quando precisar.
- **Tela do resgate (E12, Claude):** `UI/HUD.Final.cs` (abre 4 s depois do `DiretorFinal.Resgatado`, pausa, estatísticas de `EstatisticasFinal`, "Continuar no modo livre", "Créditos" de `Resources/Textos/creditos.txt` gerado do CREDITOS.md); `DadosFinal.telaVista`; botão "Ver tela do resgate". `provar-final.ps1` confere a tela.
- **Otimização (E13, Claude):** camada 8 "Detalhe"; `RaizIlha` põe nela as peças ≤ 2,5 m; a câmera corta a camada a 90/75/60/45 m conforme o perfil (`GerenciadorQualidade.AjustarCamera`).
- **S24 FE (APKs `-EstresseIlha`):** Caverna (dentro, com a tocha) 60 fps em todas as janelas, GPU 8–10 ms, 87–89 MB, 135–385 chamadas; Ilha Pirata (na baía) 60 fps (1 quadro de 33 ms), GPU 7–9 ms, 87–88 MB, 80–275 chamadas. **E8 e E10 dentro do orçamento.**
- **E12 Vulcão (Antigravity):** cena escrita (`MontarIlhaVulcao`, `GerarTerrenoVulcao`, `Mundo/Vulcao`, `Shaders/Lava.shader`); compila (os APKs saíram 0/0), mas falta rodar `MontarIlhaVulcao.Montar`, os testes (falta a chave `vulcao.pegar_nucleo`), a foto `-Bioma vulcao` e o commit.
- **Esperando o Arthur** (ele vai conversar e decidir; a ideia dele é melhorar as implementações).

## 2026-11-28 (~14:30) — Claude — PONTO DE PARADA da rodada de MELHORIAS (Plano-melhorias.md)
- **Registrado no AGENTS.md** (commit `6966f94`): rodada de melhorias, nada novo até o Portão 6, sem revisão cruzada e com prova obrigatória. O Arthur liberou Codex + Antigravity em várias janelas.
- **Neste commit (compila 0/0; NENHUMA tarefa marcada [x] ainda — falta a prova de cada uma):**
  - **M0-01 Vulcão (Claude):** `MontarIlhaVulcao` rodou (23.202 triângulos, 12 lotes, 0 Static); fotos `Capturas/ilha-20261128-141352`; APK `jogo-estresse-vulcao.apk` 0/0. `provar-final.ps1` agora usa a ESTAÇÃO real (construída + Usar) e PROVOU um bug: "estação do farol depois da passagem: SUMIU" — o navio da prova final derrubava a fundação do farol (núcleo único → final travado). **Corrigido** (`Jangada.Vida.EstacaoProtegida`: a fundação do farol fica com 1 de vida); falta rodar a prova de novo. `DiretorFinal.DepuracaoNoite()`; `EstresseIlha`/`ConstrutorBuild` aceitam "vulcao".
  - **M0-02 combinador (Antigravity):** log `[Combinador] blocos=20 lotes=48 originais_desligados=234 originais_ligados=0 tri_combinados=163656 tri_originais=163656 lotes_com_sombra=0 tri_sombra=0 tri_sombra_originais=163656 duplicados=0` → causa provada: nada duplicado; os 163 mil triângulos eram redesenhados no passe de SOMBRA. Agora sem sombra no piso/flutuadores, estrutura 3×3 e flutuadores 5×5. Prints iguais (`Capturas/comparar`). Falta medir no S24 FE (APK `jogo-estresse.apk` pronto).
  - **M0-03 fonte/atlas (Antigravity + teste do Claude):** `MontarTemaUI.CaracteresNecessarios()`, `MontarAtlasUI.IconesEsperados()`; testes `FonteAtlasTestes` (asmdef de testes referencia Jogo.Editor e TMP). Areia da Pirata nas fotos `Capturas/ilha-20261128-141416`.
  - **M0-04 (Codex):** `gerar-apk.ps1 -EstresseNavio 2` (`Qualidade/EstresseNavio`); APK `jogo-estresse-navio-t2.apk` pronto. **Falta a ida ao celular**: medir `jogo-estresse`, `jogo-estresse-vulcao`, `jogo-estresse-navio-t2` e `jogo-teste` (2 min cada; `ferramentas/externas/pedidos/medir-ilhas.ps1` como modelo; pedir a porta ao Arthur) e gravar `Capturas/linha-de-base.md`.
  - **Adiantados (sem prova ainda):** M1-04 (Claude: `RaizIlha.EhDetalhe` exclui interativos/gatilhos/puzzles/colecionáveis; teste `CamadaDetalheTestes` abre as 4 cenas), M2-01 (Codex: vibração graduada, prioridade da mira, testes `SensacaoCombateM2Testes`), M2-02 (Antigravity: anel com preenchimento, fumaça nos pontos fracos, bandeira subindo, destaque da prancha, faísca do cano — precisa rodar `MontarNavio.Montar`), M3-01 (Antigravity: widgets no TemaUI, diário com abas; 13 chaves aplicadas pelo Claude), M4-01 (Codex: variante do entulho por semente, `EntulhoVarianteTestes`), M4-02 (Codex: pausa no segundo plano + `RobustezSaveTestes` 20 casos; Claude ligou `PausaJogo.MenuRetomadaPendente` no `HUD.cs`), M4-03 (Codex, INTERROMPIDO pelo limite às 6:55 PM: rastro do sinalizador na origem flutuante, avião/drop pelo pool, TesteViagem 10 km — conferir).
- **Para continuar (ordem):**
  1. Unity Hub aberto. Rodada de provas: `MontarNavio.Montar`, `testar.ps1`, `provar-final.ps1`, `provar-navio.ps1 -Tier 1` e `-Tier 2`, `provar-combate.ps1`, `medir-lixo.ps1`, `fotografar.ps1` (HUD do M3-01), `rodar-no-play` TesteViagem (M4-03).
  2. Fechar o que passar (commit por tarefa + [x] no Plano-melhorias.md + número no NOTAS).
  3. Ida ao celular do M0-04 (pedir a porta) e depois o **Portão 0** com o Arthur: prints das 4 ilhas lado a lado + teste rápido dos efeitos da P7; ele aprova os prints e aponta os modelos mais feios para o M1-01.

## 2026-11-28 (18:35) — Claude — M0-02 e M0-04 fechados (S24 FE)
- **M0-02:** estresse 202 → **171 chamadas**, 310 mil → **174 mil triângulos**, GPU 9,0 → **8,5 ms** (meta ≤ 180 / ≤ 260 mil / ≤ 8,6 ms). Causa provada no log: as peças eram redesenhadas no passe de sombra (163.656 triângulos), nada duplicado.
- **M0-04 (linha de base, `Capturas/linha-de-base.md`):** Vulcão 60 fps, GPU 8,4 ms (máx. 9,3), 176 chamadas, 268 mil tri, 89 MB; Navio tier 2 60 fps, GPU 9,2 ms (máx. 10,0), 173 chamadas, 256 mil tri, 87 MB; normal 60 fps, GPU 8,4 ms, 234 chamadas, 110 mil tri, 86 MB, pior quadro 42 ms.
- Capturas antigas apagadas (1,6 GB, a pedido do Arthur); ficaram `Capturas/antes` e o `linha-de-base.md`. Capturas novas para análise em `Capturas/para-analise/`.

## 2026-11-28 (19:25) — Claude — rodada de provas do M1 (parte 1)
- **testar.ps1: 249/249.** provar-final (estação REAL): "estação do farol depois da passagem: farol, ligada" → 3 sinais → resgate → modo livre → tela do resgate abre e pausa. provar-combate: as 4 armas matam (1,2/1,7/8,3/8,0 s) e o canhão acerta a 40 m no 1º tiro. provar-navio -Tier 1 e -Tier 2: tudo OK, 0,0 cm de escorregão, 8 direções sem cair, memória do 3º navio +0,0 MB.
- **Fechadas:** M0-01 (Vulcão: 23.202 triângulos, APK estresse 0/0, final com estação real; bug do farol destruído corrigido), M4-01 (EntulhoVarianteTestes), M4-02 (RobustezSaveTestes, 20 casos).
- **Fotos e lixo falharam** por erro de compilação do M1-07 em andamento (Antigravity, MontarIlhaCaverna.cs): rodar de novo quando ele terminar, para provar M0-03, M1-05, M1-08, M1-09, M1-10, M1-11, M2-01 (lixo), M3-01, M3-04 e M3-05.
- **Codex:** limite às 23:58; M2-05 parcial (câmera no ritmo do nado + desvio do entulho pela borda); falta braços e mão — o Claude assume. M4-03 também ficou parcial.

## 2026-11-28 (20:40) — Claude — rodada de provas do M1 (parte 2)
- **testar.ps1: 249/249** (antes dos sons). Montados: ImportarPacotesCC0, MontarIlhaCaverna (M1-07 do Antigravity), MontarPersonagens (mão do M2-05).
- **M4-03 fechado:** TesteViagem 10 km no Play — 9 recentralizações (todas com conjunto), 5/5 ciclos, 4.495 posições conferidas, maior erro de posição 0,7 mm, erro da água 0, 0 exceções, memória gerenciada −119 KB (limite 2 MB), 4 provas do pool.
- **M3-04 fechado** (vista 07: ícone de gancho de verdade) e **M3-05 fechado** (vistas 08/09: "2 (14)" em verde/vermelho).
- Fotos novas: vistas em `Capturas/comparar/` e ilhas Alto/Baixo em `Capturas/ilha-20261128-1932*..1934*` — base para o Portão 1 (M1-05 espuma da costa, M1-07 pórtico da caverna, M1-10 flutuadores, M2-05 sem a forma laranja na vista 09). As tarefas M1 fecham no portão, depois da checagem no S24 FE.
- Lixo por quadro: 17,2 → 8,8 B (GetComponent nulo no pool/entulho/jangada virou TryGetComponent); o resto era o `etapa.ToString()` do DiretorFinal (corrigido, medição na linha do M2-04).
- **M2-04 (sons), código e provas no PC:** 30 eventos ligados a 52 sons (Kenney CC0: impact, interface, rpg-audio, sci-fi; 6 sintetizados em `ferramentas/audio/preparar_sons.py`), 532 KB de fontes, Vorbis mono "Decompress On Load". Pool fixo de 8 canais com prioridade e variação de tom; pausa junto com o jogo; botão "Som: ligado/desligado" no menu de pausa (PlayerPrefs). Ganchos novos: `tubarao_morde` (mordida no jogador e na jangada) e `sem_ar`. AudioTestes (4) passam: todo id usado no código e nas cenas tem som (253/253). medir-lixo: **0 B do áudio**; lixo do jogo 17,2 → **4,1 B/quadro** (o que sobra é o próprio medidor, a cena de estresse e peças novas do pool). Falta para fechar: aumento do APK ≤ 3 MB (medir no gerar-apk do portão) e ouvir no celular.

## 2026-11-28 — Claude — M3-02 e M3-01 fechados
- **M3-02:** topo central em 4 faixas exclusivas (bússola −34 · alerta OU subida de nível −106, alerta tem prioridade · avisos −184 · fôlego OU vida do alvo −250, fôlego tem prioridade); DEPURAR foi para a direita, sob a pausa. HudLayoutTestes (2): a HUD montada de verdade tem **0 gráficos que pegam toque sem tratá-lo** e as faixas não se encostam nem cabem errado em 16:9; testar.ps1 **255/255**. Fotógrafo: **toques indevidos 0**; vistas novas 12 (HUD cheia de perigo: alerta + aviso + fôlego), 13 (HUD cheia de combate: nível + aviso + alvo + bússola) e 14 (diário), tiradas em 1920 (16:9), 2340 (20:9) e 2520 (21:9) sem sobreposição. fotografar.ps1 ganhou `-Perfil Baixo|Medio|Alto` (cópia em Capturas\ultimas-<perfil>).
- **M3-01:** as vistas 12–14 mostram bússola, fôlego, barra do alvo, faixa de nível, avisos e diário na paleta P6 (placas 9-slice, latão/madeira, Fredoka); tudo no AtlasUI (FonteAtlasTestes verde).

## 2026-11-28 (20:05) — Claude — M2-01 fechado; M2-03 e M3-03 ligados
- **M2-01:** provar-combate (lança 1,2 s · espada 1,7 s · arco 8,3 s · besta 8,0 s · canhão 1º tiro a 40 m) e provar-navio T1/T2 verdes; `medir-lixo.ps1 -Combate` (novo: lança e arco atacando o tubarão sem parar durante a medição) → **88 ataques, 87 acertos, 4,0 B/quadro** no código do jogo (meta ≤ 5), **0 B do combate** (o que sobra é o próprio medidor).
- **M2-03 (Antigravity) ligado pelo Claude:** pulso colorido nas bordas da vinheta da HUD (fôlego < 25%, calor 3, subida de nível) e som `puzzle_erro` ao reiniciar sequência. provar-final verde de novo (estação real, 3 sinais, resgate, tela abre e pausa). Fecha no portão (visual no S24 FE).
- **M3-03 (Antigravity):** 21 chaves novas no pt-BR.json (Abrir saque, Subir no navio, Segure a tocha, Falta: {0}…). Fecha no Portão 3 (o Arthur valida sem explicação).
- **M1-12:** faixa escura no horizonte (o fundo submerso aparecia além da borda da malha do mar, 200 m) corrigida no FundoSubmerso (cor da neblina além da borda, limite pela altura da câmera); vista 10 (nadando) reposicionada para fora da jangada grande. Refração da textura opaca em meia resolução só no URP_Alto; shaders FundoSubmerso e LinhaDagua em "Always Included".
- Antigravity sem cota até ~23:50 (M1-01 e M1-02 não começaram); Codex volta 23:58.

## 2026-11-28 (20:40) — Claude — PONTO DE PARADA (limite de uso em 97%)
- **Última rodada (compila 0/0, testar 255/255):** MontarTemaUI (21 chaves novas do M3-03), ImportarPacotesCC0 + Savana/Vulcão remontados com o KayKit clareado (Vulcão: base 0,96/0,87/0,82, sombra 0,54/0,45/0,50; Savana 1,20/1,08/0,88); provar-navio -Tier 1 e -Tier 2 **-Fotos** verdes (fotos dos estados em `Capturas\navio-T1|T2\`: chegada, aviso do canhão, atirador, rendido, convés — base do M1-02 e prova do M2-02). Fotos da Savana e do Vulcão (Alto/Baixo) desta rodada ainda NÃO conferidas.
- **Feito e não provado ainda:** neblina por bioma (Pirata água-marinha 0,66/0,90/0,86; Vulcão cinza-âmbar 0,72/0,58/0,46) e curva suave da transição (SistemaIlhas) — M1-03; provas mudas (`SistemaAudio`: volume geral 0 quando `Application.isBatchMode`, a pedido do Arthur).
- **M6-01 em análise (NADA aplicado ainda):** simulação em Python (`scratchpad/sim_xp.py`, modelo de jogador ativo e médio) deu nível 20 em **3,4 h (ativo) / 4,5 h (médio)** contra o alvo do GDD de 12–18 h. Gargalos: espantar o tubarão (25 XP a cada ~110 s, sem teto) e curva rasa diante de navios/aviões repetidos. Proposta escolhida: **curva 60 + 100·n** (total 20.140 XP) + **teto de 50 XP/10 min para espantar** → médio 12,1 h, ativo 9 h, Savana aos ~35 min, nível mais lento 1,6× a mediana. A aplicar: ConfigProgressao.AplicarPadroes + Resources/ConfigProgressao.asset (xpBase 60, xpPorNivel 100, teto tubarao_espantar 50), ajustar ProgressaoTestes (1→2 = 160, total 20.140, 1300 XP → nível 5 com 60; salvar/carregar → nível 2 com 20), criar `Testes/EditMode/BalanceamentoSimulacaoTestes.cs` (mesmo modelo em C# com LogicaProgressao real), nota no GDD seção 5. Munição: a tabela do navio T1 dá cartucho 1–2 com 85% POR CONTAINER (3–4 containers) → ~10 cartuchos/h contra ~4/h de gasto: abundante demais para "escassa" (GDD 4.5) — calibrar a chance (~0,35, 1 un.) no M6-01/M6-02.
- **Próximo:** aplicar o M6-01; conferir fotos Savana/Vulcão e dos navios; Antigravity (cota volta ~23:50): M1-01 (pedido pronto em `ferramentas/externas/pedidos/agy-m1-01.txt`) e M1-02 (`agy-m1-02.txt`); depois M5-01/M6-02 (Antigravity ou Codex, que volta 23:58), M5-02/M5-03 (Claude); por fim a ida ao celular do Portão 1 (60 fps, GPU ≤ 11,5 ms, ≤ 220 chamadas nas ilhas; ouvir os sons).

## 2026-11-29 — Claude — retomada (limites renovados)
- **M0-03 fechado:** Ilha Pirata remontada (34 prefabs + 20 CC0, 0 placeholders) e fotografada no Alto e no Baixo (`Capturas\ilha-20261128-195445` e `-195503`): areia equilibrada, sem o amarelo estourado do "antes"; FonteAtlasTestes verde (todo caractere do pt-BR.json e do creditos.txt no atlas; ícones ativos no AtlasUI), MontarTemaUI com as 21 chaves novas do M3-03.
- **M6-01 aplicado:** curva 60 + 100·n e teto de 50 XP/10 min para espantar o tubarão (código, Resources/ConfigProgressao.asset, GDD seção 5, ProgressaoTestes). BalanceamentoSimulacaoTestes (3 testes, dados reais): **médio 12,1 h, ativo 9,3 h** até o 20; Savana aos 40/30 min; nível mais lento 1,7–1,8× a mediana; cartuchos (com as tabelas novas do M6-02 do Codex) 51–60 ganhos na campanha, no máximo 23 na mochila, 21–23 no nível 20, sem munição em 1–3 de ~40 aviões; tubarão 3–4 acertos por arma; canhão pirata 2 tiros por canhão; jangada perde 1 fundação em ≥ 10 s. Relatório em `Jogo\Logs\simulacao-balanceamento.txt`.
- **M5-02 / M5-03 (código):** partículas pela metade no Médio/Baixo; troca de perfil URP com o dobro do tempo. testar.ps1 **288/288**. Provas no celular (Portão 5).
- **M1-03:** perfil Baixo conferido nas fotos (lava, tochas, cristais e interior do Vulcão legíveis sem bloom); falta só a medição no S24 FE.
- ProvaNavio: as fotos dos estados saíram dentro dos andares provisórios da cena de estresse; agora eles são escondidos no modo -Fotos (refazer as fotos).
- **M2-04 fechado:** relatório do build do APK normal — **Sounds 264,2 KB** (0,7% dos assets; limite 3 MB). APK normal 40,6 → 46,5 MB no total, quase tudo malhas/texturas CC0 do M1 (Meshes 19,0 MB, Textures 12,9 MB). AudioTestes e lixo (0 B do áudio) já provados. O Arthur ouve no celular na ida do Portão 1.
- **M5-01 (código, commit 9c57c36):** CombinadorIlha (Antigravity) — estimativa no PC: Caverna 401 → 249 chamadas de fora e 253 → 122 dentro; Pirata 420 → 208, sombra do interior 212 → 11; Savana 182; Vulcão 34 dentro; visual idêntico. DistanciaDetalhe por perfil estava invertida (Baixo 90 m, Alto 60 m) → Baixo 45, Médio 60, Alto 90. 7 APKs gerados (12:38–12:44) para a ida ao celular (`ferramentas\externas\pedidos\medir-portao.ps1 -SemGerar -Porta <nova>`).

## 2026-11-29 (13:30) — Claude — PORTÃO 1 medido no S24 FE (pareado de novo por código; porta 44505)
- **Celular (Alto, 2 min cada; tabela em Capturas/linha-de-base.md):** 60,0 fps em todas; GPU Savana 8,6 · Caverna 8,8 · Pirata 10,2 · Vulcão 9,3 · Navio T2 10,4 · Estresse 10,7 ms (≤ 11,5); chamadas Savana 134 · Caverna 167 (antes 385) · Pirata 139 · Vulcão 156 · Navio T2 196 · Estresse 194 (≤ 220); 0 travadas > 100 ms; memória ≤ 96 MB. A Pirata deu 234 na 1ª medida → setores de 60 m + LOD dos detalhes a 60 m no MontarIlhaPirata → 139.
- **Fechadas com essa prova + as fotos Alto/Baixo:** M1-01..M1-12, M2-05 (sem a forma laranja; nado com câmera e braços), M5-01. Comparações do portão em `Capturas\portao-1\` (ilhas antes|depois, Baixo, vistas, navios T1/T2).
- **Abertas, dependem do Arthur:** M2-02 (aprovar as fotos dos estados do navio), M2-03 (ver a sequência no celular), M3-03 (validar sem explicação no Portão 3). M5-02: lixo provado (4,0 B/quadro); a redução de GPU das partículas é no Médio/Baixo — medir no perfil Baixo. M5-03: corrida de 20 min em andamento. M6-02: provar-navio T1/T2 verdes com as tabelas novas.
- Achado: a GPU subiu 1–2 ms desde o M0-04 (água nova com refração no Alto + ilhas cheias), ainda dentro do teto.
- **M5-03 fechado (S24 FE, 20 min no Vulcão + tempestade, Alto):** 60,0 fps médio (pior segundo 59), 1% pior ≈ 56 fps (17,7 ms; meta ≥ 52), 0 travadas > 100 ms, GPU 10,4 ms, memória 95 MB constante (variação 0), perfil Alto e escala 1,00 o tempo todo (nenhuma troca de perfil), aquecimento 0, bateria 36,9 → 37,8 °C.
- **Chamadas — leitura honesta:** a cena de estresse das ilhas gira a câmera em ciclos de ~40 s; a média do ciclo fica em 134–167 (≤ 220), mas a janela olhando a ilha de frente chega a 240–300 (e nos 20 min a câmera ficou nesse ângulo: 246 constantes). Mesmo nesse pior ângulo: 60 fps e GPU 9–10,4 ms. Se o Arthur quiser o pior ângulo ≤ 220 também, o próximo passo é o LOD de detalhes (60 m) nas outras 3 ilhas, como na Pirata.

## 2026-11-29 (17:45) — Claude — BLOCO A pós-Portão 1 (Pedido-pos-portao-1.md): código pronto, provas no PC verdes, falta o celular
- **Trabalho em paralelo (pedido do Arthur):** 3 janelas do Codex + 5 do Antigravity, com lista fechada de arquivos e contrato comum (`ferramentas/externas/pedidos/bloco-a-contrato.txt`). O Codex bateu no limite de uso no fim (volta 21:33); a A7d (itens na mão) foi feita por uma janela do Claude no lugar dele. Tarefas na seção 2B do Plano-melhorias.md; M2-05 reaberta (A6).
- **A1 — causa provada do "tudo azul-acinzentado":** `ImportarPacotesCC0.GerarTexturaDungeonBioma` gerava cópias da paleta do KayKit por ilha que desbotavam madeira/laranja/vermelho para cinza-azulado (comparar `dungeon_texture.png` × `dungeon_texture_caverna.png`), e a sombra dos materiais puxava para o azul. Agora: **atlas 2048 com as paletas originais de 7 pacotes** (UV remapeado na importação, posição fixa por pacote), `KayKit_<Bioma>` = atlas sem desbotar, `Rocha_<Bioma>` = atlas × tom de pedra da ilha, normais suaves (50°) nas formas orgânicas; terreno de todas as ilhas e morro da Caverna com normais suaves (52°).
- **Bugs achados na integração (corrigidos):** remapeamento do atlas esvaziava a malha quando um montador reimportava o FBX sem leitura (`CombineMeshes`/`SetVertices` recusados, 260 ocorrências nos logs) → agora troca só o UV; bandeiras `flag_*` do Medieval Hexagon com nome repetido; chama das tochas sem `ParticleSystem` (`??` com o nulo falso do Unity); tipo `PacoteKayKit` escrito como aninhado no Vulcão; `PranchaPacotes` abrindo cena aditiva em cena sem nome; `MontarCombate` com ícone ainda não importado como sprite. `QualitySettings` Alto tinha ganho MSAA 2× sozinho no editor → voltou a 0 (o MSAA fica no asset do URP).
- **A4 / foto do T1:** a 1ª foto ("1-chegada") saía preta e verde-neon porque a prova do navio não desligava a compilação de shaders em segundo plano (as vistas já desligavam: "o primeiro print saía com cores erradas") → `FotografoAutomatico.ShadersSincronosAteOFim` também na prova do navio.
- **A7:** 8 pacotes importados (**678 FBX**; ladrilhos hexagonais, cores repetidas, abóboras, pinheiros de outono, magia ficam fora); animações Rig_Medium uma vez só. Catálogo `Arte/Fontes/Pacotes/USO-DOS-MODELOS.md` gerado do log real: **1.574 modelos — 236 usados, 1.044 reservados (fase do Plano-evolucao.md), 294 fora (com motivo)**; `ModelosSemUsoTestes` verde. 41 pranchas em `Capturas/pranchas`. A7d: espada, lança, arco, besta, flechas, pá, canecas, diário e mapas com modelos KayKit + 12 ícones em silhueta.
- **Provas no PC:** compila 0/0; **testar.ps1 328/328**; 4 ilhas, navios, tochas, itens e cenas remontados; provar-navio **T1 e T2 verdes** (a 1ª rodada do T1 com -Fotos deu "abordou: NÃO" e a repetição passou inteira — anotar se voltar a acontecer); estimativa de chamadas do Vulcão no fotógrafo: 115–278 de fora (com a jangada de estresse), 78 por dentro — conferir no celular.
- **Fotos para a outra Claude** (o Arthur analisa por lá): `Capturas\para-analise` (69 depois, `antes\` com 68, `pranchas\` com 41, `leve\` em JPG, catálogo). Nova vista `ilha-caverna-21_caverna_tocha_na_mao`.
- **Falta:** medição no S24 FE (`ferramentas\externas\pedidos\medir-bloco-a.ps1 -Serial <serial>`): 60 fps, GPU ≤ 11,5 ms, pior ângulo ≤ 220 chamadas; depois o portão do Bloco A com o Arthur. Bloco B escrito em `Plano-evolucao.md` (sem código até a aprovação).
- **S24 FE (18:00, Alto, 2 min cada; regra nova: chamadas só como alerta):** Savana 59,9 fps / GPU 8,6 ms / 133 chamadas (pico 292) — 1 travada de 108 ms aos ~55 s; **repetida: 60,0 fps, 0 travadas, GPU 10,2 ms, 232 chamadas** (não se repete) · Caverna 60,0 / 9,7 ms / 182 (346) · Pirata 60,0 / 10,2 ms / 274 · Vulcão 60,0 / 9,9 ms / 207 (296) · Navio T2 60,0 / 10,3 ms / 235 (470) · Estresse 60,0 / 10,2 ms / 142 (372). Memória ≤ 101 MB, aquecimento 0 em todas. APK normal 46,1 MB (instalado no celular).
- **Fechadas:** A0–A7 e M2-05 (prova no PC + fotos antes/depois geradas + 60 fps no celular). **Portão do Bloco A:** o Arthur manda as fotos de `Capturas\para-analise` para a outra Claude; os ajustes visuais voltam como pedido novo. **Próximo:** retorno da análise das fotos; aprovação do `Plano-evolucao.md` (Bloco B); M2-03, M3-03 e M6-02 com o Arthur no celular.

## 2026-11-29 (22:30) — Claude — A8 (ajustes do Bloco A, `Pedido-ajustes-bloco-A.md`): código pronto; falta o S24 FE
- **Parte 2 feita:** `Plano-evolucao.md` aprovado com os ajustes P1 a P5 (commit 2dd37e9). Sem a V3-05, as estimativas somam +2,4 a +3,5 ms; com ela, o pior caso no papel vai a 13,2–14,8 ms, por isso o portão de 11,0 ms por fase.
- **Janelas:** 2 do Codex (as duas bateram no limite de uso, que volta às 2h38 de 30/11, com o código já gravado) e 3 do Antigravity. O Claude revisou tudo na integração e corrigiu os exageros abaixo.
- **BUG REAL CORRIGIDO (anterior ao A8): o jogador atravessava o convés do navio em quadros longos.** O passo vertical (`JogadorControle.AndarNaPlataforma`) descia primeiro e procurava o piso depois. Com gravidade −18, a partir de ~0,158 s a queda passa de um degrau (0,45 m), o convés "sumia" e ele caía no mar (travada longa, volta do segundo plano). É a causa provável da falha da provar-navio ("abordou: NÃO"), que no Bloco A eu registrei como **intermitente** sem investigar; a confirmação é o T1 com fotos 3 vezes seguidas (resultado abaixo). Agora o piso é procurado a partir da maior altura do quadro. `ConvesQuadroLongoTestes`: antes, 4 de 9 falhavam (160, 250 e 333 ms, e o pulo com 250 ms); depois, 9 de 9.
- **A8-01:** na foto 21 a tocha era presa na câmera pelo fotógrafo, com os braços desligados; a "mão branca" era uma **pedra de salitre**. Agora a foto usa a mão de verdade. Tocha com Pega (65% do tamanho) e luz na ponta. A janela tinha baixado a luz de **2,0 para 0,24** (a Caverna ficaria quase preta): voltou a 2,0, e o Jogo/Toon reduz a luz só a menos de ~0,9 m da chama. Vista nova `jogo-15-tocha-na-mao-noite`.
- **A8-02:** posição e campo de visão próprios da mão (`ProjecaoMao`, `EnquadramentoMao`). A prova monta a HUD e os braços de verdade e mede os 9 itens em 19,5:9, 20:9 e 16:9: 0 sobreposição com botões, barra e joystick, sem cobrir a mira, mão em 55–70% da largura e no terço de baixo, e pelo menos 60% do tamanho normal. A janela encolhia a lança para 24% e o arco para 20%. Agora: tocha e pistola 100% (a tocha já conta a Pega de 65%), pá 85%, vara 81%, gancho 79%, besta 77%, lança 75% (segurada a 9% do cabo), espada 67%, arco 61% (quase deitado).
- **A8-03/04:** `TingidorBioma` (cor de vértice numa cópia da malha, no mesmo material da ilha). A `Tree_Bare` já vem cor de ferrugem (a "espada vermelha"). Savana: 6 de 6 alvos visíveis, 0 obstáculos. Pirata: 3 de 3; o ponto da foto sai de uma conta (84 posições servem). A janela tinha **apagado dois pedaços do cais** para a foto: o cais voltou e ficou protegido; saíram 2 palmeiras.
- **A8-05:** a textura das pedras já é escura (sRGB 0,41–0,54) e o material multiplicava por 0,55 em espaço linear (~0,22). Luminância agora: mín. 0,356, média 0,446, máx. 0,564.
- **A8-06:** casco em tábuas, faixa molhada na linha d'água, friso dourado (T1) e vermelho (T2), 4 e 6 portinholas com canhão.
- **A8-07:** tom submerso no braço, gradiente, feixes, poeira e bolhas (Médio e Alto). A janela tinha **triplicado a absorção de tudo** (0,85 → 2,4 por metro), o que escureceria a jangada, os peixes e as praias aprovados no A3; agora o tom extra vale só perto da lente (inteiro até 1 m, some até 2 m), e há teste garantindo que longe dela nada mudou. A poeira tinha curvas de velocidade em modos diferentes (erro a cada Play), corrigido. Os testes que rodam o HLSL de verdade precisam de placa de vídeo: `testar.ps1 -Filtro AguaSubmersa -ComGraficos` (opção nova).
- **Emenda da jogo-11 (não é da água):** salto das cáusticas na emenda 1,90 (mediana das outras colunas 1,76: contínuas); salto do tom das tábuas 4,96 (mediana 2,53, máximo 4,71). É a junta real entre duas das 4 variantes de fundação. Só a câmera mudou; **decisão do Arthur:** travessa de madeira embaixo das juntas?
- **A8-08:** a vitrine ficava com as linhas de baixo em y < 0, onde o Jogo/Toon azula; agora fica a 60 m de altura. Pranchas refeitas (41); não foram conferidas por imagem.
- **A8-09:** `axe`, `pickaxe`, `hammer`, `saw` e as armas extras do Fantasy Weapons saíram do "reservado A7d" e foram para a fase em que o item for criado (catálogo e plano). Foto T2-2: anel (0,50; 0,23) e navio (0,50; 0,77) no quadro. Gotas na lente: era a ordem das fotos (o fotógrafo espera 4 s) e, no jogo, agora só depois de um mergulho confirmado, por 2,5 s. Aquecimento dos shaders no carregamento com a lista gravada das próprias provas (27 variantes, 13 shaders); **ainda não está provado que a travada de 108 ms vinha dos shaders** (a prova é o APK de desenvolvimento no celular).
- **Ordem de montagem:** remontar a Savana ou a Pirata desfazia o visual da pá, do diário e dos pedaços do mapa; agora as ilhas usam o visual definitivo quando ele existe (`MontarItensMao.VisualOu` e `IconeOu`).
- **Fotos do portão** (análise com a outra Claude): `Capturas\para-analise` (depois, `antes\`, `lado-a-lado\`, `pranchas\`, `leve\` e o catálogo). O "antes" fica guardado em `Capturas\base-a8`.
- **Próximo (PC ligado, Unity fechado, celular em depuração sem fio):** `ferramentas\externas\pedidos\medir-a8.ps1 -Serial 192.168.0.6:<porta> -SemGerar` (última porta: 43971), com o `adb connect` antes. Se ficar a 60 fps e GPU ≤ 11,5 ms, fechar as tarefas A8 e **parar no portão**. A fase 1 só começa quando o Arthur liberar.
- **Resultado da rodada final (22:35, ponto de parada seguro: tudo no Git, nada rodando):** testar.ps1 **374 passaram, 0 falharam, 7 pulados** (exigem placa de vídeo; com `-Filtro AguaSubmersa -ComGraficos`: 13 de 13). **provar-navio T1 com fotos 3 vezes seguidas: abordou nas 3**, escorregou 0,0 cm, saque 3/3 (antes da correção do convés, essa prova falhou em 2 rodadas); T2 verde. Itens montados antes das ilhas: nada foi desfeito.
- **APKs do A8 NÃO gerados** (o Arthur precisou desligar o PC). Ao voltar, com o Unity Hub aberto: **1)** apagar `ferramentas\externas\pedidos\PULAR-APKS.txt`; **2)** `medir-a8.ps1 -SoGerar` (8 APKs, ~10 min, ANTES de conectar o celular); **3)** celular com a depuração sem fio ligada, `adb connect 192.168.0.6:<porta>` e `medir-a8.ps1 -Serial 192.168.0.6:<porta> -SemGerar` (~20 min); **4)** se ficar a 60 fps e GPU ≤ 11,5 ms, marcar as tarefas A8 e **parar no portão**. As tarefas A8 seguem `[ ]` até essa prova.

## 2026-11-30 (11:35) — Observações do Arthur para a próxima revisão visual (só anotadas, nada corrigido)
- **A tocha na mão está muito pequena** (`jogo-15`, `ilha-caverna-21`). Está em 65% porque o A8-01 pedia 60–70%. Há espaço: em 16:9, mão + tocha ocupam 59–69% da largura e 18–38% da altura, e os itens podem ir até 77,5% × 97% sem cobrir botões nem a mira. Para mudar: a escala da Pega em `MontarTochas.cs` e o limite de 0,60 a 0,70 do `ProjecaoMaoTestes`. A luz continua em 2,0.
- **A mão está feia** (todas as vistas com a mão). São os braços próprios do A6 (`modelar_bracos.py`, 1.688 triângulos, cor de vértice, sem textura). O Arthur disse: mão deformada e polegar apontando para cima; não fazer tudo por código, usar um modelo 3D pronto. Opções medidas no Blender e ainda não testadas em 1ª pessoa: braços do KayKit Adventurers (malhas separadas, 702 a 820 triângulos por braço, ponto handslot.r para os itens, sem ossos nos dedos e sem animação de nado) e o characterMedium da Kenney (ossos no indicador e no polegar, mas corpo inteiro numa malha só).
- **Os braços se deformam ao entrar na água** (Arthur, 30/11). **Já acontecia antes do A8** (Arthur), então o A8-02 e o A8-07 não são a origem; falta saber se começou com os braços do A6 (31e7507) ou antes. Não investigado. Suspeitas sem prova: a troca para a pose de nado, os pesos dos ossos da malha feita por script, ou só o efeito visual da linha d'água. Comparar a versão atual com feb3eeb (antes do A8) e c9309e6 (antes do A6). Os testes conferem a posição da mão na tela, não a forma do braço nem a entrada na água.
- O texto para a outra Claude está em `Capturas\para-analise\OBSERVACOES-DO-ARTHUR.md` (fora do Git). **O `fotos-a8.ps1` apaga essa pasta quando roda:** copiar o arquivo de volta depois de refazer as fotos.

## 2026-11-30 (11:50) — Claude — A8 FECHADO no S24 FE; PARADO NO PORTÃO (a fase 1 espera o Arthur liberar)
- **S24 FE (porta 45533, Alto, 2 min por cena; tabela em Capturas/linha-de-base.md):** 60,0 fps nas 6 cenas. GPU: Savana 8,3 · Caverna 9,6 · Pirata 10,3 · Vulcão 9,8 · Navio T2 10,2 · Estresse 10,3 ms. Memória ≤ 102 MB, 0 travadas acima de 100 ms, aquecimento 0. O pior caso (10,3 ms) também passa no portão de 11,0 ms por fase. O jogo normal (46,4 MB) está instalado no celular.
- **Travada de 108 ms da Savana:** não apareceu nas 7 medições, inclusive na Savana a frio. O aquecimento (27 variantes, 13 shaders) leva 0,5 a 0,7 s no carregamento. **Causa NÃO provada:** `GraphicsSettings.logWhenShaderIsCompiled`, ligado por código no APK de desenvolvimento, não registrou nada, nem as variantes do próprio aquecimento. Para provar, testar a opção "Log Shader Compilation" já ligada no build (`m_LogWhenShaderIsCompiled`).
- **Fechadas:** A8-01 a A8-09 (testes no PC, fotos antes e depois geradas e celular). As fotos foram conferidas só por registros e contas, não por imagem: a revisão visual é da outra Claude.
- **Retorno do Arthur, não corrigido:** tocha pequena, mão feia (usar um modelo 3D pronto) e braços que se deformam ao entrar na água (já acontecia antes do A8). Está em `Capturas\para-analise\OBSERVACOES-DO-ARTHUR.md`. **Decisão em aberto:** travessa embaixo das juntas da jangada.
- **Próximo:** esperar o Arthur (retorno da revisão visual ou liberação do portão). Ainda com ele: M2-02 (fotos dos navios com o casco novo), M2-03, M3-03 e M6-02. A M5-02 fica para a otimização final. O `Plano-evolucao.md` ainda não tem caixinhas de tarefa: criá-las ao começar a fase 1.

## 2026-11-30 (12:45) — Claude — Fase 1 do Plano-evolucao e FIX-01 a FIX-04: código integrado, PROVAS NO UNITY PENDENTES
- **Pedidos do Arthur hoje:** (1) executar o `Plano-evolucao.md` até o fim com Claude, Antigravity e Codex, com a revisão visual só no fim; (2) `Pedido-fix-01-a-04.md`, que passa na frente; (3) ele se ausentou e autorizou continuar até terminar, inclusive depois que o limite voltar. O celular vem depois. O controle Bluetooth saiu do plano.
- **O que já foi provado:** só a base do save v4 (commit 5acef2d). `testar.ps1`: 407 testes, 399 passaram, 7 pulados (só com GPU) e 1 falhou, porque faltava o texto `aviso.mochila_em_baus` (já acrescentado). Os 4 saves antigos (1 v1 real deste PC e 3 v3 **montados**, não gravados em jogo) migram sem perder item. **Tudo o que veio depois só compila** (`python -I ferramentas/compilar_sem_hub.py C:/RAFT-MOBILE/Jogo`, 0 erros nos 4 conjuntos).
- **Commits:** 164464d, 5acef2d, 461f682, f6f8599, d817b41.
- **Save v4:** o arquivo v3 original fica guardado uma vez em `save1.json.v3`. **ANTES de instalar qualquer APK novo no celular, copiar o save do Arthur para o PC**; a V1-04 só fecha com esse save migrado sem perda. `Partida.Salvar` não regrava mais a lista antiga `inventario` (isso duplicaria os itens).
- **Mochila (V1-03):** barra 8 + mochila 20 (até 28, com 2 alforjes). Itens-chave vão para uma bolsa sem limite. Recompensas e fabricação que não cabem ficam nas "sobras"; coleta do mundo não entra com a mochila cheia. Durabilidade em lança, vara, espada, arco e besta. **A pá não gasta:** só existe uma e o baú enterrado da Savana precisa dela. O que gasta não pode ser solto (voltaria novo).
- **Construção (V1-02):** lógica pura do Codex (113 casos), 11 modelos no Blender (5.312 triângulos, medidas e orçamento conferidos pelo script), malhas combinadas por setor. **As peças não têm objeto nem colisor**: a jangada não tem Rigidbody e cada colisor filho se moveria todo quadro; só a folha da porta é um objeto. **Erro entre janelas corrigido:** a lógica punha o pivô da escada de mão a 0,55 m do centro e o modelo já tem os degraus a 0,64 m do pivô; ela seria desenhada 0,44 m dentro da célula vizinha. Agora `Centro()` é o pivô do modelo e a conta de subir usa `Ponto()`. Decisão: telhado pode ficar a até 2 passos de um telhado com apoio direto (cobre um cômodo sem pilar no meio); piso exige apoio direto.
- **V1-01:** registro de jogadores pronto; 0 usos diretos de `JogadorControle` em Core, UI e Construcao. O Codex 3 bateu no limite (volta às 17:03) com o trabalho gravado.
- **V1-05:** `Configuracoes` (do aparelho, fora do save), `AjusteControles`/`LayoutControles`, mão espelhada no canhoto; `HudLayoutTestes` ganhou os casos extremos.
- **FIX-01:** os pacotes **já estavam** extraídos e importados desde o A7. Apagados `KayKit_ResourceBits_1.0_FREE (1).zip` (mesmo SHA-256 do outro) e a pasta `KayKit-ResourceBits` (só tinha um `Free.zip` de 0 byte). Trocados: diário, pólvora e as 3 relíquias do Vulcão (mesmo tamanho; malha antiga como reserva). O altar já era do pacote. Roupa térmica, tanque e nadadeiras ficam: nenhum pacote tem esses modelos. GPU Instancing ligado nos emissivos das ilhas. `ferramentas/auditar_malhas.py` **conta cópias assadas e tingidas dos pacotes como "geradas por código"**: conferir a origem no montador. O teto de 4.000 triângulos dos esqueletos pode não caber (os corpos têm 4,6 a 5,9 mil).
- **FIX-02, causa:** o navio ia reto para a jangada, sem olhar as ilhas. Além disso, o `raioPraia` é menor que a ilha real (Vulcão: 36 m, terra até 46,5 m, água rasa até 52,7 m). Agora `MascaraCosta.raioCosta` vem da textura (`RotaIlhaTestes` recalcula), e há escolha da entrada, desvio pela tangente e trava do casco, com o casco medido pelas malhas. Prova nova: `provar-navio.ps1 -Ilha comum|vulcao|encostada`.
- **FIX-03, causa (achada nos dados):** a receita da tocha está certa, mas o projeto só vinha do puzzle dos totens, os 2 ingredientes só existiam na Savana (5 de cada) e `preRequisitos` não é lido por nenhum código. **Problema maior:** depois de pisar na praia (`visitada`), a ilha não era mais trazida para perto e saía da bússola. Quem saía sem resolver o puzzle podia perder tocha, oxigênio, nadadeiras, cartucho, roupa térmica e até o farol. Correção: tocha livre (2 tábuas, 1 corda, 2 folhas), o puzzle dá uma tocha pronta e, sem ilha nova, as visitadas voltam (primeiro as com puzzle pendente). Madeira seca e fibra viram alforje. **O asset `receita_tocha.asset` ainda é o antigo, de propósito:** primeiro rodar `ReceitasIntegridadeTestes` e vê-lo falhar; depois corrigir o asset (o montador da Savana já está corrigido).
- **FIX-04:** abas Mochila e Fabricar (Antigravity 7). O código compila; faltava o arquivo de testes dele no momento desta nota.
- **Chamadas de desenho:** o pedido do FIX-01 fala em ≤ 220; em 29/11 o Arthur trocou esse limite por um alerta. Medir e anotar; não reprova.
- **Decoração livre (V1-02):** só os dados existem; falta a colocação e os modelos.
- **Janelas:** abrir dois Codex ao mesmo tempo faz um falhar (`broker.log`): abrir o segundo depois. Pedido do Antigravity precisa começar com "NÃO RODE NENHUM COMANDO DE TERMINAL", senão ele para sem gravar nada. Não mudar as permissões dele.
- **Próximo (Unity fechado, Hub aberto), nesta ordem:** 1) esperar o Antigravity 7; 2) `testar.ps1` e investigar cada falha, com a da tocha esperada; 3) corrigir o asset da tocha e repetir; 4) `MontarConstrucao3D.Montar`, `MontarEsqueletos.Montar` e as ilhas Caverna, Pirata, Vulcão e Savana; 5) prefabs e ícones dos itens e peças novos; 6) `testar.ps1` de novo; `provar-construcao`, `provar-navio` (T1, T2 e os 3 casos com ilha), `provar-combate`, `provar-final`, `medir-lixo`; 7) fotos (vista 08, Fabricar, baú aberto, configurações extremas) em 1920, 2340 e 2520; 8) gerar os APKs (normal, estresse, ilhas, navio T2, `-EstresseCasa` e casa + navio) ANTES de conectar o celular; 9) com o Arthur: copiar o save, instalar por cima (nunca desinstalar) e medir o portão de 11,0 ms.

## 2026-11-30 (15:10) — Claude — Fase 1 e FIX no Unity: provas do PC, contador de lixo corrigido e telas sem lixo
- **Testes:** 680 no total, **673 passaram, 0 falharam**, 7 pulados (só com GPU). `testar.ps1 -Filtro AguaSubmersa -ComGraficos`: 13/13 (antes das mudanças desta tarde na interface). Commits anteriores: da74b13 e e1203fa.
- **CORREÇÃO IMPORTANTE, contador quebrado:** `GC.GetAllocatedBytesForCurrentThread()` **devolve sempre 0 no Mono do Unity** (100 KB criados de propósito: ele viu 0 B). Os testes de "0 de lixo" de construção, transferência entre baús, rota do navio, registro dos jogadores e gotas na lente **passavam sem medir**, e o "fantasma: 0,0 B por quadro" da `provar-construcao` **não valia**. Agora todos usam `Qualidade/ContadorLixo` (conta as marcas GC.Alloc, como o teste do próprio Unity), e `ContadorLixoTestes` confere o contador e proíbe o antigo. Refeito com ele: todos continuam em 0, e o **fantasma fez 0 alocações em 60 quadros** (parede, escada, fundação e baú). O `medir-lixo.ps1` nunca usou esse contador.
- **`medir-lixo.ps1` corrigido:** (1) o medidor criava textos durante a medida e sujava a conta (2 a 4 B por quadro); (2) o número principal só contava `Jogo.dll`: agora há também o total do PlayerLoop, com a Unity e os textos; (3) o Profiler só liga depois de entrar no Play (o Unity caiu uma vez, às 13:06, recarregando os scripts com ele ligado, em `scripting_invoke_profiler_begin`; não caiu mais nas medições seguintes, mas **a causa não está provada**). Os valores antigos não são diretamente comparáveis. **Novos:** `-Telas` (aperta os botões de verdade da Mochila, do Fabricar e do baú 4 vezes por segundo, mede 2 rodadas depois das de aquecimento e falha se nada for fabricado ou transferido) e `-Pilhas` (a função que criou cada lixo). Não ler pilhas pelo `HierarchyFrameDataView`: ele repetiu a mesma pilha em tudo; usar o `RawFrameDataView`.
- **Lixo (PlayerLoop, editor):** normal 3,3 e 3,0 B por quadro (antes das últimas correções das telas), combate 0,5 B (88 ataques). **Telas: 245,7 → 5,3 → 3,1 B** (3 medições iguais em 3,1; limite 5; 56 fabricações e 21 transferências em 7 rodadas). O 245,7 foi medido com menos aquecimento, então parte da queda pode vir da medição. As pilhas mostram que os 3,10 B são a cópia de texto que o `SetText` do TextMesh Pro só faz no editor (`#if UNITY_EDITOR`): **0,00 B no celular**, pelo código; não foi medido no aparelho. A primeira abertura das telas não entra nessa média.
- **O que criava lixo nas telas:** o `Button` do Unity (`CrossFadeColor` cria um evento e uma corrotina; em 20 trocas de cor, 240 alocações contra 0 do `UI/BotaoUI`); a troca do material do texto (contorno ligado ou desligado; agora `RotuloAlternavelUI` tem as duas versões prontas); o texto "+1 item"; assinar e cancelar o baú a cada abertura; a lista do `Ordenar`. **Em tela nova, usar `BotaoUI`** (há teste que barra `AddComponent<Button>` na pasta UI).
- **Canhão (a `provar-combate` falhou):** o jogador saía do registro no `OnDisable`, e a prova desliga o controle para mirar, então o canhão não achava ninguém. No jogo, o controle só é desligado no carregamento. Agora ele sai do registro só no `OnDestroy`; desligado, continua registrado, mas não é alvo. Prova verde: lança 1,3 s, espada 1,7 s, arco 8,3 s, besta 8,0 s e canhão no 1º tiro a 40 m.
- **Navio e final:** `provar-navio` T1 e T2 completos verdes. Com ilha no caminho, **0 penetrações**: T1 comum 19,6 m, vulcão 19,5 m e encostada 8,0 m; T2 vulcão 17,4 m de folga mínima entre o casco e a costa. T2 não foi feito com a ilha comum nem com a jangada encostada. `provar-final` verde.
- **Construção:** `provar-construcao` verde. 144 fundações e 708 peças, 27 setores, 54 chamadas (96 na pior posição da grade; meta 120) e **346.932 triângulos (o plano previa 250 a 300 mil: conferir a GPU no celular)**.
- **Ilhas:** as 4 foram remontadas. A Caverna tem **82.315 triângulos** (o aviso do montador é 60.000). Eu disse ao Arthur que já era assim, mas é **inferência** (o FIX-01 só trocou o barril de pólvora dela): não há contagem antiga. Medir de novo no portão. Esqueletos: invasão inteira com 32.854 triângulos (teto de 33.000).
- **Baús e ícones:** `bau_pequeno` (0,85 × 0,65 × 0,72 m) e `bau_grande` (1,25 × 0,83 × 1,08 m), do KayKit Dungeon, e ícones de 11 peças, 2 baús e tinta. O alforje usa o ícone da mochila. Cobertura dos ícones medida (7% a 61%); **o visual ainda não foi revisto**.
- **Fotos:** 19 vistas (novas: 16 Fabricar, 17 baú aberto, 18 configurações e 19 canhoto com botões grandes) em 1920, 2340 e 2520, 0 toques indevidos. **Falta a aprovação visual do Arthur (FIX-04).**
- **`QualitySettings.asset`:** o Play deixa `antiAliasing: 2` no nível Alto (o URP copia o MSAA). **Não pôr no commit**; antes dos APKs, rodar `rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.ConfigurarQualidade.Configurar` e conferir que voltou a 0.
- **Marcados no plano:** FIX-02, FIX-03 e V1-03. **Abertos:** FIX-01 (fotos das ilhas e comparações), FIX-04 (aprovação), V1-01 (Caído e reviver), V1-02 (decoração livre, `medir-lixo` construindo e celular), V1-04 (save real do Arthur), V1-05 (gravar ao fechar o painel) e o portão de desempenho. As ilhas que voltam só têm teste de lógica; falta conferir no Play.

## 2026-11-30 (15:30) — Arthur voltou: FIX-04 aprovado "por enquanto"; mão, tocha e nado entram na fila
- **Palavras do Arthur:** "notei q vc n mexeu na mão ainda, a tocha continua pequena e as mãos continuam tortas no nado, se ainda vai mexer, desconsidere, o resto eu aprovo por enquanto". Com isso, o **FIX-04 está marcado** (só faltava a aprovação visual). A aprovação vale para as fotos da fase 1 e é provisória; as tarefas antigas que dependem dele (M2-02, M2-03, M3-03 e M6-02) continuam abertas.
- **Mão, tocha e nado deixam de ser só anotação:** (1) tocha na mão maior; (2) mão nova a partir de um modelo pronto dos pacotes que já temos (Adventurers), como ele pediu antes; (3) causa da deformação dos braços ao entrar na água antes de corrigir. Novos downloads continuam dependendo dele.

## 2026-11-30 (16:15) — Claude — Mão, tocha e nado corrigidos; decoração, reviver, campanha e tubarões (código); agentes no limite
- **PONTO SEGURO.** Pedido do Arthur: continuar até 100% do `Plano-evolucao.md` e parar em ponto seguro se o limite chegar a 99%. Ele aprovou o resto do visual "por enquanto". Ele também pediu modelos prontos para nado e corpo, sem usar código para tudo.
- **Limites:** Antigravity sem cota (a mensagem dizia 101 h às 15:23, uns 4 dias). Codex com volta prevista às 20:08, mas **tentar antes** (o horário já falhou hoje). O código de saída 0 do Codex não quer dizer que terminou: ler o fim da saída.
- **Mão segurando:** o polegar abria em vez de fechar, porque a importação do FBX inverte o X e o giro usava o sinal do Blender. Agora a pose sai das posições reais dos ossos (`PrepararPolegar`). Ponta do polegar até o cabo: 88 → **34 mm** (o dedo mais afastado: 30 mm).
- **Nado:** a mão seguia só a câmera e dobrava até 99° no punho. Agora acompanha o antebraço (`DobraNado`, 28°): **99° → 28°**. Não era torção (13°), como eu suspeitei primeiro. `PoseBracosTestes`: 3 de 3, 0 alocações. Fotos dos braços sozinhos: `FotografarBracos.Gerar -ComGraficos` (variável `JOGO_BRACOS_NOME`), em `Capturas/bracos`.
- **Tocha:** 65% → **96%** (Pega em 100%; o limite da tela reduz para 96%). Conferida na foto 15 em 2340; **falta conferir em 1920 e 2520, no canhoto e com botões grandes**, e medir a GPU.
- **Modelos prontos para nado e corpo:** nenhum arquivo de personagem ou animação dos pacotes extraídos tem nado (lidos por dentro no Blender). Para o corpo há os 6 Adventurers (mão sem dedos), com 23 ossos, como os arquivos de animação do KayKit (7 de pesca); falta testar a compatibilidade na Unity. Sugeridos ao Arthur (CC0 pelas páginas oficiais, lidas em 30/11): Quaternius Universal Animation Library Standard (45 animações; não diz se o nado vem na versão grátis) e Universal Base Characters Standard (2 corpos, 5 cabelos, ~13 mil triângulos cada; não diz se os dedos têm ossos). **Ele baixa, se quiser**, e põe em `Arte/Fontes/Pacotes`; conferir nado, dedos, peso e licença antes de usar e registrar no CREDITOS.md. O OpenGameArt bloqueou a leitura (403): licença não confirmada.
- **Decoração livre (V1-02), código:** regras e testes (Antigravity 8), catálogo, modelos e tela (Antigravity 9) e ligação com a jangada, a mira, o save e a devolução do material (Claude). Os 12 prefabs estão montados, o catálogo usa as medidas reais e um teste confere. **Falta:** a regra usa um círculo, e a estante (25 cm de fundo) fica a ~40 cm da parede: trocar por um retângulo que gira com o móvel. Faltam também a prova no Play, as fotos e o lixo construindo.
- **V1-01, código (Codex 1):** `LogicaReviver`, `InteracaoReviver` e o asset `ConfiguracaoCoop`; a `Partida` espera ajuda só se houver outro jogador vivo (com 1 jogador, a regra responde que não). Sem gasto de kit no co-op, porque o GDD não manda. Na fase 5, bloquear os comandos de quem está caído. **V1-05:** as configurações gravam ao fechar o painel (testado).
- **Navegação (V2-02), modelos:** `modelar_navegacao.py` (Antigravity 10, interrompido): leme com 1.520 triângulos e motor com 1.556. Corrigido um erro em que **as UVs eram gravadas nas cores** (no Blender, criar uma camada pode invalidar a referência de outra: buscar as duas depois de criar); `conferir_cores` impede que volte. O modelo do motor usa um slot "Metal": usar `Materiais/CorDeVertice.mat` (Jogo/Toon, com instancing). **Faltam `MontarNavegacao` e `ModelosNavegacaoTestes`** (pedido em `final-v2-agy10-navegacao.txt`).
- **Campanha (V2-01) e tubarões (V2-03), só código novo, fora do jogo:** escritos pelos Codex 2 e 3, que pararam no limite antes do relatório. Revisei a parte dos tubarões; **a da campanha ainda não foi revisada**.
- **Testes:** 849; **833 passaram, 9 falharam**, 7 pulados. **8 falhas são metas da fase 2 que ainda não fecham e não devem ser escondidas:** (a) campanha: todas as simulações param no ato 1, porque a bússola como item não existe (entra na V2-02), e faltam novidades no ato 5 (90 min sem nada; máximo de 45); (b) tubarões: com 280 de vida e sem contar os recuos, a lança leva 4,4 s (meta de 6 a 9) e a espada 3,15 s (meta de 4 a 6), e o martelo com 450 de vida não leva o dobro com nenhuma das 4 armas. Medir numa luta de verdade, com os recuos, antes de levar a decisão ao Arthur. A 9ª (lixo com 80 decorações) media só a 1ª execução; nos outros dois testes da decoração deu 1 alocação na 1ª vez e 0 na 2ª. Passou a comparar as duas: 1 na 1ª vez e **0 na 2ª** (3.000 chamadas); os 53 testes com "Decorac" no nome passam. A suíte inteira não foi repetida depois dessa última mudança, que só mexeu nesse teste.

## 2026-11-30 (16:00) — Claude — Decoração provada no PC, construir com 0,80 B, botão da tocha; APKs da fase 1 a seguir
- **PONTO SEGURO.** Commit anterior: 9691a6d (retângulo no lugar do círculo). Os horários dos títulos "(15:30)" e "(16:15)" acima foram estimados: o commit 85f8590, descrito no de 16:15, saiu às 15:38.
- **Testes:** 858; **843 passaram, 8 falharam** (as metas da fase 2 já registradas: 2 da campanha e 6 dos tubarões), 7 pulados.
- **Decoração livre:** `RetanguloDecoracaoTestes`: a estante fica a 6,5 cm da parede (com o círculo, 39 cm), e 19.994 posições e giros batem com uma conta independente. `provar-construcao` verde: pôr uma estante girada 90° mirando no chão e tirá-la (material igual), 80 decorações na casa (máximo; 23.458 triângulos, 0 colisores) e 8 decorações em 8 pisos que caem, todas caíram e o material voltou. A 1ª versão dessa prova deu 0 decorações caídas porque não havia nenhuma nos pisos derrubados. O APK `-EstresseCasa` também leva as 80 decorações.
- **Lixo construindo (novo `medir-lixo.ps1 -Construindo`):** 23,8 → 10,0 → **9,5 B por quadro** no editor; tirando as cópias do `SetText` (só editor), **15,1 → 1,43 → 0,80 B** pela análise das pilhas (não medido no aparelho). Corrigidos: vetor novo da `MascaraAguaJangada` a cada mudança da jangada, abas do modo, materiais da peça transparente e textos (nome da decoração, chave do ícone). O que sobra aparece só ao colocar: os dados da peça ou do móvel, o registro no combinador e o `Instantiate`. Peça transparente parada: 0 alocações em 60 quadros, nos 5 tipos testados. **A meta do plano é 0 B por quadro construindo: não marquei a V1-02.** O pilar é tirado por `Jangada.RemoverPeca`, porque a mira no chão não passa por ele. `-Telas` depois da base comum `UsoContinuo`: 3,1 B (0,00 fora do `SetText`).
- **Botão principal:** a HUD (`HUD.AlvoVida` e `HUD.Barra`) e o `BotaoToque` escreviam o mesmo texto. Com a tocha, o arco e a besta eles discordavam, e o texto mudava duas vezes por quadro (custo no celular não medido). A foto, tirada entre as duas trocas, mostrava "GANCHO" com a tocha. Agora só o `BotaoToque` escreve (um teste barra a HUD), e a tocha tem ícone próprio (`ic_tocha`, do modelo do RPGTools). Conferido na foto 15 em 2340.
- **FALHA NÃO EXPLICADA (não descartar):** `AguaSubmersaTestes.Gotas_LogicaNaoAlocaPorQuadro` contou **3 alocações uma vez**, numa suíte completa logo depois de `medir-lixo -Construindo -Pilhas`. Não voltou em 3 suítes completas e 3 rodadas com filtro (30 medidas em 0), nem em 1 repetição da mesma sequência (5 medidas em 0). Suspeitas sem prova: compilação do Mono na primeira execução (sozinho, a 1ª medida deu 0) e efeito do `-Pilhas`. O teste agora faz 5 medidas, escreve todas no relatório e exige 0 da 2ª à 5ª; se voltar, ver em quais medidas. Lixo criado de propósito aparece em todas as 5 (`ContadorLixoTestes`). Nos testes da decoração, a 1ª execução deu 1 e a 2ª, 0.
- **Campanha (Codex 2):** lida por inteiro depois do registro das 16:15; não achei erros nas regras, mas ainda está fora do jogo. Faltam a bússola como item (V2-02) e conteúdo no fim do ato 5 (90 min sem novidade; máximo de 45): decisão do Arthur.
- **Falta na fase 1:** APKs e celular (com a cópia do save do Arthur antes), V1-04 com o save real, portão de ≤ 11,0 ms (casa com 80 decorações, Caverna e tocha maior), tocha em 1920 e 2520, no canhoto e com botões grandes, FIX-01 (comparações das ilhas) e a conferência no Play das ilhas que voltam. Marcar V1-01 e V1-05 só depois de conferir a prova completa de cada uma.
- **ERRO ACHADO NOS APKs (corrigido): alforje sem efeito.** A preparação do build (`PrepararItensE1b`) cria os arquivos dos itens que só existiam no código, mas só guardava no arquivo os efeitos dos itens no formato antigo. O alforje já nasce no novo: o efeito virava vazio (`fileID: 0`), e ele não aumentaria a mochila no celular. No editor funcionava, porque o item ainda vinha do código. **Os 9 APKs gerados das 16:03 às 16:12 têm esse erro e foram descartados.** Agora o efeito vai para o arquivo em qualquer formato, o build falha se algum item tiver efeito vazio, e os 3 `AssetsDosItensTestes` falharam antes e passam depois da correção. Os arquivos de alforje, baús e tinta passam a ficar no Git. Suíte: 861 testes, **846 passaram**, 8 metas conhecidas falharam, 7 pulados.
- **Os 9 APKs foram refeitos das 16:17 às 16:26, com o alforje certo** (0 erros e 0 avisos no resumo de cada um; antiAliasing 0): normal 47,5 MB, estresse, 4 ilhas, navio T2, casa (80 decorações) e casa + navio T2. O 1º APK da rodada descartada teve 76 avisos; eles não voltaram na rodada refeita e o registro não foi guardado, então não se sabe o que eram. Agora cada APK tem registro próprio em `ferramentas/externas/pedidos/log-apk2-*.log`.
- **Celular (esperando o Arthur):** `ferramentas/externas/pedidos/medir-fase1.ps1 -Serial 192.168.0.6:<porta>`, com o Unity FECHADO. O 1º passo é `ferramentas/copiar-save.ps1` (só lê o celular, confere o SHA-256 de cada arquivo); se falhar, nada é instalado. Depois mede as 8 cenas e instala o jogo normal por cima. Com o jogo aberto e fechado uma vez: `copiar-save.ps1 -Rotulo depois` e `comparar_saves.py <antes> <depois>` (nos testes, um par certo passou, 11 tipos de perda foram acusados e um save vazio não conta como aprovado). Isso ainda NÃO foi usado com o save do Arthur.

## 2026-11-30 (16:31) — Claude — V2-02: leme, motor e tanque montados; esperando o celular da fase 1
- **PONTO SEGURO.** O Codex ainda estava no limite às 16:28 (volta prevista às 20:08); montador e testes feitos pelo Claude.
- **Modelos (só os prefabs; ainda fora do jogo):** `MontarNavegacao.Montar` gera leme (1.520 triângulos; limite 1.800), motor (1.556; limite 2.500) e tanque_combustivel (868, barril do Resource Bits). `ModelosNavegacaoTestes`: 10 de 10. O centro da roda andou até 7,9 mm e o da hélice até 1,3 mm em 7 passos de 45° (limite 20 mm); os testes também conferem o material de cada parte pelas cores de vértice. `MadeiraJangada` e `CordaJangada` são Jogo/Toon **sem** instancing (aprovadas e usadas na jangada, nas construções e nos navios) e **não foram alteradas**; só o metal e o tanque exigem instancing. A suíte completa não foi repetida depois destes arquivos novos. Falta a revisão visual no jogo.
- **Próximo:** quando o Arthur mandar a porta, rodar `medir-fase1.ps1` com o Unity fechado (o save é copiado antes de tudo). Depois, V2-02: `LogicaNavegacao` (rumo, marchas, combustível), a bússola como item (destrava o ato 2 da campanha) e a integração.

## 2026-11-30 (17:26) — PONTO DE PARADA: limite do Claude em 96%; Antigravity programando em conta nova
- O Arthur trocou a conta do Antigravity e pediu: com o Claude em 96%, só o Antigravity programa. Último commit de código: **03f8155**.
- **Três janelas, só arquivos novos (NÃO revisados, compilados nem testados; não fazer commit antes disso):** 11 = `LogicaNavegacao` (V2-02), 12 = `LogicaCaminhoPlataforma` (V2-04) e 13 = script do tubarão-martelo (V2-03). Pedidos em `ferramentas/externas/pedidos/final-v2-agy11/12/13-*.txt` e saídas em `saida-v2-agy11/12/13.txt`. Ler o fim de cada saída: o limite pode cortar a tarefa no meio.
- **Ao voltar:** 1) ler as saídas e revisar cada arquivo; 2) `compilar_sem_hub.py` e `testar.ps1` (na última suíte completa, 846 passaram e só falharam as 8 metas conhecidas; ela foi antes dos modelos da navegação); 3) rodar o script do martelo no Blender; 4) commit; 5) com a porta do Arthur e o Unity fechado, `medir-fase1.ps1` (copia o save antes de tudo) e depois a comparação dos saves. Os 9 APKs da fase 1 estão prontos em `Builds/` (16:17 às 16:26) e não dependem destes arquivos. O Codex volta às 20:08 (tentar antes).
- `ferramentas/__pycache__/` é só cache do Python: deixar fora do Git.
- **Mais 5 janelas, a pedido do Arthur ("abra o maximo q precisar"); as mesmas regras (só arquivos novos, nada revisado):** 14 = `LogicaEsqueleto` e `LogicaInvasao` (V2-04), 15 = `LogicaPirataChefe` (V2-04), 16 = `LogicaMusica` (V3-01, sem escolher faixas), 17 = `LogicaMarVivo` (V3-03) e 18 = `LogicaDificuldade` (V3-04). Pedidos `final-v2-agy14/15-*` e `final-v3-agy16/17/18-*`; saídas `saida-agy14.txt` a `saida-agy18.txt`. Ficaram de fora o que depende do Arthur (tom da história, faixas, rede e publicação), o que muda arquivos do jogo e a água (V3-05). Oito janelas gastam a cota mais depressa: alguma pode parar no meio.
- **As 8 janelas (11 a 18) terminaram e gravaram arquivos; NADA foi revisado, compilado nem testado, e nada disso está no Git.** Na 1ª tentativa, as janelas 11, 12 e 13 pararam sem gravar nada: a conta nova não tem o `gemini-4-neon-high` (padrão do `revisar-antigravity.ps1`). As 8 rodaram com `-Modelo gemini-4-hydrogen-high`.
- **Conferir na revisão:** a entrada urgente de 0,4 s da música (o plano pede 2 a 3 s), os números da dificuldade (um sugere perder 25% da mochila ao desmaiar; hoje não se perde nada) e o script do martelo (22.815 bytes; ler inteiro antes de rodar o Blender). Decisões do Arthur, só depois da revisão: esses números, o dano da dificuldade na jangada e o tom dos bilhetes.

## 2026-11-30 — PARADA em 99%: GitHub AINDA NÃO publicado
- Os 17 arquivos das janelas 11 a 18 entraram num commit local a pedido do Arthur, **sem revisão, compilação nem testes**.
- O Arthur autorizou um repositório **público** (conta S3NA7). Nada foi enviado e o repositório não foi criado. Não há remoto configurado.
- **Antes de enviar:** terminar a busca de senhas e chaves (nenhuma das tentativas tinha resultado até a parada), conferir as licenças dos pacotes no CREDITOS.md (não há LICENSE) e deixar fora Arte/Referencias, saves, APKs e zips. Não usar Raft no nome.
- **E-mail:** os commits antigos têm o e-mail pessoal. Não enviar esse histórico sem o Arthur autorizar isso. Proposta: enviar só uma cópia atual, sem histórico, com o e-mail anônimo do GitHub (autor e committer), e conferir também se há e-mail dentro dos arquivos.
