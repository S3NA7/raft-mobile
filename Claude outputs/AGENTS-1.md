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
- Estilo visual: **cartoon autoral**, cores vivas e saturadas, formas simples, luz suave e sem texturas realistas. Preferir shaders próprios em estilo toon (como o `Jogo/Oceano`) e cores chapadas. Otimizado para celular.
- Câmera: **primeira pessoa**.

## Decisões técnicas (não mudar sem combinar com o Arthur)

- **Unity 6.3 LTS (6000.3.29f1)**, **C#**, **URP** (Universal Render Pipeline), criado com o template "3D URP". O Unity 6.6 também está instalado no PC, mas **não** usar no projeto.
- Plataforma: **somente Android** (paisagem). Teclado/mouse só para testar no editor (`#if UNITY_EDITOR`)
- **Sem tutorial**: nada de painel de objetivos nem mensagens de "como jogar". Avisos curtos do próprio mundo (sede, tubarão, ilha à vista) podem
- Interface no estilo sobrevivência (madeira, pergaminho, ícones), feita por código em `UI/HUD.cs` + `UI/EstiloUI.cs`
- Meta de desempenho: **30 fps estáveis em Android médio**, com perfis de qualidade (baixo/médio/alto) e água simples no perfil baixo
- Controles: joystick virtual (polegar esquerdo) para andar, arrastar (polegar direito) para olhar. **Gancho com botão próprio e mira assistida**
- Construção em **grade** (módulos quadrados da jangada)
- **Estado do jogo serializável e separado da cena** (classes de dados puras). Isso serve ao save e deixa o cooperativo possível no futuro
- **Save automático** quando o app é interrompido ou minimizado (`OnApplicationPause` / `OnApplicationQuit`) e a intervalos regulares
- **Cooperativo: fora da v1.** Não implementar agora, só não fazer nada que impeça depois

## Primeira fatia jogável (meta: ~15 minutos de jogo)

Jangada, coleta com gancho, fome e sede, crafting básico, ampliação da jangada, tubarão e primeira ilha.

## Progressão completa (do começo ao fim)

1. Jangada 2×2 no meio do mar
2. Coletar entulho com o gancho (madeira, plástico, folhas)
3. Água e comida: purificador de água e grelha
4. Ampliar a jangada e fabricar ferramentas (lança, rede de coleta)
5. Ilha 1: explorar e achar peças de motor
6. Tubarão passa a atacar a jangada (o jogador repele com a lança)
7. Montar motor e navegar com direção
8. Ilha 2
9. **Objetivo final: chegar ao Farol**

## Teste de aceite da primeira fatia

Num Android médio, um jogador novo e **sem ajuda**, em até 15 minutos:
- [ ] coleta 10 itens
- [ ] fabrica a lança e o purificador
- [ ] amplia a jangada em 4 módulos
- [ ] repele o tubarão
- [ ] pisa na ilha 1

Desempenho e save:
- [ ] 20 minutos jogando sem parar: média de **30 fps ou mais**, com queda por aquecimento **menor que 20%**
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

## Como as IAs trabalham juntas

- **Papéis:** o **Claude implementa** as tarefas. O **Codex revisa** o código antes do commit e cuida do Git (o Claude não tem terminal no PC do Arthur). O Arthur pode trocar isso quando quiser.
- Revisão do Codex: ler o que mudou, apontar bugs e riscos de desempenho no celular, e anotar no NOTAS.md. Correções grandes voltam para o Claude.
- **Uma tarefa por vez.** Nunca duas IAs mexendo no mesmo arquivo ao mesmo tempo.
- Ao terminar cada tarefa que funciona: **commit no Git** com mensagem em português (ex.: `Adiciona coleta com gancho`).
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
