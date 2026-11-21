# AGENTS.md — Regras do projeto (leia antes de qualquer tarefa)

Este arquivo vale para todas as IAs que trabalham neste projeto (Codex, Claude e outras).
Escreva tudo em **português**: o dono do projeto (Arthur) não entende inglês e está começando a programar.

## Onde fica cada coisa

- Pasta principal (raiz do Git): `C:\RAFT-MOBILE`
- Projeto Unity: `C:\RAFT-MOBILE\Jogo` (é onde ficam `Assets`, `Packages` e `ProjectSettings`)
- Plano detalhado de design, marcos e testes: **Plano-do-jogo.md**. Este AGENTS.md resume as decisões e define as regras de trabalho. Em caso de conflito sobre design, vale o Plano-do-jogo.md. Sobre regras de trabalho, vale este arquivo.

## O jogo

Jogo de sobrevivência no mar para **Android**: o jogador está numa jangada em pleno oceano, coleta entulho que passa flutuando, sobrevive à fome e à sede, amplia a jangada, fabrica ferramentas, explora ilhas e se defende de um tubarão.

- Inspiração de gameplay: Raft (PC/PS5). **Proibido** usar o nome, a logo, os personagens, os sons ou a arte do Raft. Nome, ilhas, criaturas e visual são **autorais**.
- Estilo visual: **cartoon autoral**, perto do clima do Raft de PC (céu e mar turquesa, luz suave, névoa clara no horizonte, objetos com formas arredondadas e texturas pintadas à mão), mas com arte nossa. Sem texturas realistas. Preferir shaders próprios em estilo toon (como o `Jogo/Oceano`). Otimizado para celular.
- **Bonito é obrigatório.** Regra do Arthur: "não copiar é ótimo, mas fazer feio é errado". Nada de visual provisório feito de cubos e cilindros na versão final; cada coisa nova precisa ter acabamento (modelo, textura, som). Ao mostrar visual para o Arthur, usar captura de tela do jogo de verdade, não esquema desenhado.
- Conteúdo: o Arthur quer o jogo **completo**, com conteúdo à altura do Raft de PC (construção, ferramentas, estações, ilhas, criaturas, clima e história), feito em fases que terminam jogáveis no celular.
- Câmera: **primeira pessoa**.

## Decisões técnicas (não mudar sem combinar com o Arthur)

- **Unity 6.3 LTS (6000.3.29f1)**, **C#**, **URP** (Universal Render Pipeline), criado com o template "3D URP". O Unity 6.6 também está instalado no PC, mas **não** usar no projeto.
- Plataforma: **somente Android** (paisagem). Teclado/mouse só para testar no editor (`#if UNITY_EDITOR`)
- **Sem tutorial**: nada de painel de objetivos nem mensagens de "como jogar". Avisos curtos do próprio mundo (sede, tubarão, ilha à vista) podem
- Interface no estilo sobrevivência (madeira, pergaminho, ícones), feita por código em `UI/HUD.cs` + `UI/EstiloUI.cs`. Layout limpo como o do Raft de PC, adaptado ao toque: status pequeno no canto de cima à esquerda, **barra de itens embaixo no centro** (ferramentas e itens; martelo = modo construção; botão "..." abre a mochila), mira pequena no meio, joystick embaixo à esquerda, botões de ação embaixo à direita. Fabricação com categorias à esquerda, receita no meio e mochila à direita. Fonte própria de traço grosso (gratuita, licença OFL)
- Aparelho de referência: **Samsung Galaxy S24 FE** (celular do Arthur, tela de 120 Hz)
- Meta de desempenho: **60 fps estáveis no aparelho de referência** (`Application.targetFrameRate = 60`), com perfis de qualidade (baixo/médio/alto) e redução automática de qualidade quando o celular esquentar
- Controles: joystick virtual (polegar esquerdo) para andar, arrastar (polegar direito) para olhar. **Botão principal contextual** (vira gancho quando o gancho está na mão), com mira assistida ajustável
- Construção em **grade** (módulos quadrados da jangada)
- **Estado do jogo serializável e separado da cena** (classes de dados puras). Isso serve ao save e deixa o cooperativo possível no futuro
- **Save automático** quando o app é interrompido ou minimizado (`OnApplicationPause` / `OnApplicationQuit`) e a intervalos regulares
- **Cooperativo: fora da v1.** Não implementar agora, só não fazer nada que impeça depois

## Conteúdo, progressão e ordem de trabalho

Tudo isso está no **Plano-do-jogo.md (versão 2)**:
- catálogo de conteúdo: seção 8;
- progressão do começo ao fim, com o objetivo final de religar o Farol: seção 9;
- história: seção 10;
- **camadas C0 a C13**, com tarefas numeradas e caixinhas: seção 11.

Trabalhar sempre na ordem das camadas e marcar `[x]` ao terminar cada tarefa.

Testes de aceite fixos:
- [ ] Teste com 5 jogadores novos (tarefa C3-14 do plano)
- [ ] 20 minutos jogando sem parar no S24 FE: média de **60 fps** (aceitável a partir de 55), sem cair abaixo de 45 por aquecimento
- [ ] Fechar o app e reabrir: itens, jangada, fome e sede voltam **idênticos**

## Estrutura de pastas

```
Jogo/Assets/
  _Projeto/
    Scripts/
      Core/        (estado do jogo, save, eventos)
      Jogador/     (movimento, câmera, controles mobile)
      Sobrevivencia/ (fome, sede, vida)
      Itens/       (inventário, crafting, receitas)
      Construcao/  (grade e módulos da jangada)
      Mundo/       (oceano, entulho, ilhas)
      Inimigos/    (tubarão)
      UI/
    Cenas/
    Prefabs/
    Materiais/
    Modelos/
    Audio/
```

Pastas novas (Clima, Historia, Criaturas, Audio, Qualidade, Testes, `Arte/Fontes` e `ferramentas/` na raiz): ver a seção 7.10 do Plano-do-jogo.md.

## Como as IAs trabalham juntas

- **Papéis (desde 21/11/2026, decisão do Arthur):**
  - **Claude no terminal:** organiza a fila, implementa, integra, compila, testa, gera build e faz os commits.
  - **ChatGPT/Codex, chamado pelo terminal via MCP:** implementa as partes de código pesado que receber e **revisa tudo** que o Claude escreve.
  - **Claude com controle do PC:** testes visuais no Unity e termina o que os outros não conseguirem.
  - O Arthur pode trocar isso quando quiser. Detalhes na seção 12 do Plano-do-jogo.md.
- **Quem escreve não revisa o próprio código.** A revisão aponta bugs, riscos de desempenho no celular e código feio ou provisório.
- **Uma tarefa por vez por IA.** Nunca duas IAs mexendo no mesmo arquivo ao mesmo tempo.
- **Unity fechado** enquanto o terminal usa o Unity em batchmode (compilar, testar, gerar APK). Com o editor aberto, ler o `Editor.log` em vez de abrir outra instância.
- Ao terminar cada tarefa que funciona: **commit no Git** com o código da tarefa e mensagem em português (ex.: `C1-03: água v2`). No fim de cada camada, tag (ex.: `camada-1`) e APK pro Arthur testar no S24 FE.
- Registre no **NOTAS.md**: o que foi feito, o que falta e problemas conhecidos (entradas curtas, com data).
- Mudanças em decisões deste arquivo só com aprovação do Arthur.

## Como falar com o Arthur

- Português simples, sem jargão sem explicação.
- Quando ele precisar fazer algo no Unity, dê **passo a passo clicável** (qual menu, qual botão, onde arrastar cada coisa).
- Quando der erro, peça a mensagem completa do Console do Unity e corrija **um problema por vez**.
- Antes de cada tarefa, diga em uma frase o que vai fazer. Depois, diga como testar.

## Regras de código

- Scripts pequenos, um assunto por script, comentários em português.
- Valores de equilíbrio (fome, sede, dano, preços de crafting) em **ScriptableObjects**, não fixos no código.
- Nada de pacotes pagos sem aprovação do Arthur. Arte de terceiros só com licença que permita uso comercial.
