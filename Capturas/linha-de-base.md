# Linha de base do polimento (P0-01)

**Medido em 22/11/2026, 11:27, no Samsung Galaxy S24 FE** (SM-S721B, Android 17), com `ferramentas\teste-celular.ps1`.
APK de teste do commit de P0 (perfil Alto, Vulkan, 60 fps).
Resultado completo: `Builds\teste-celular\20261122-112721\` (`resumo.txt`, logs e prints).

Todo bloco do polimento é comparado com esta tabela. Nenhum bloco pode derrubar os 60 fps.

| Medida | Jogo normal (2 min) | Cena de estresse a 60 fps (3 min) |
|---|---|---|
| fps médio | **60,0** | **60,0** |
| Pior segundo | 59,0 fps | 59,0 fps |
| 1% pior (média das janelas de 10 s) | 18,5 ms (≈ 54 fps) | 17,8 ms (≈ 56 fps) · pior janela 21,9 ms |
| Pior quadro | 40 ms | 38 ms |
| Travadas acima de 100 ms | 0 | 0 |
| CPU por quadro | 4,9 ms | 7,0 ms |
| GPU por quadro | 3,6 ms | 5,7 ms |
| Chamadas de desenho | 30 (pico 33) | 598 (pico 975) |
| Lotes (batches) / SetPass | 30 / 6 | 598 / 10 |
| Triângulos | 32 mil | 58 mil |
| Memória do Unity | até 72 MB | até 74 MB |
| Aquecimento (0 a 4) | 0 | 0 |
| Bateria | 38,8 °C | 38,8 → 39,2 °C |

## Vulkan × OpenGL ES 3 (cena de estresse, sem o limite de 60 fps, 2 min cada)

| Medida | Vulkan | OpenGL ES 3 |
|---|---|---|
| fps médio | 119,6 | 119,8 |
| CPU por quadro | 5,6 ms | 4,6 ms |
| GPU por quadro | **5,3 ms** | 7,9 ms |
| 1% pior | 11,6 ms | 10,3 ms |

As duas batem no teto da tela (120 Hz). O Vulkan gasta **33% menos GPU** e o OpenGL ES 3 gasta menos CPU.
Como o polimento vai pesar principalmente na GPU (céu, água, sombras e pós-processamento), o **Vulkan continua como API principal** (decisão da C0-05).

## O que já dá para ver

- **Folga grande:** o quadro de 60 fps tem 16,7 ms, e o jogo normal usa uns 5 ms de CPU e 4 ms de GPU. Sobra espaço para o visual novo.
- **A cena de estresse desenha uns 600 objetos separados por quadro, com pico de 975.** Cada entulho e cada peça é desenhado sozinho (lotes = chamadas de desenho). Instâncias, malhas combinadas e atlas (P3-07 e P9-02) devem baixar muito isso.
- O "1% pior" de uns 18 ms vem de quadros soltos de 25 a 40 ms. Vale olhar no P9.

## Depois de cada bloco

| Bloco | Jogo normal: fps · CPU · GPU · desenhos | Estresse: fps · CPU · GPU · desenhos (pico) |
|---|---|---|
| Linha de base (P0) | 60,0 · 4,9 · 3,6 ms · 30 | 60,0 · 7,0 · 5,7 ms · 598 (975) |
| P1 céu, luz, pós (22/11 12:20) | 60,0 · 5,6 · 4,6 ms · 41 | 60,0 · 7,2 · 6,5 ms · 634 (1124) |
| P2 água (22/11 12:35) | 60,0 · 5,9 · 6,7 ms · 73 | 60,0 · 7,9 · 8,2 ms · 696 (1130) |
| P3-P5 objetos e ilha (22/11 13:50, Wi-Fi) | 59,9 · 3,5 · 8,2 ms · 66 | 59,9 · 3,8 · 8,0 ms · 415 (870) |

O P1 custou cerca de **+1 ms de GPU** (céu, nuvens, bloom e vinheta) e +11 chamadas de desenho (skybox e pós-processamento).
O P2 custou cerca de **+2 ms de GPU** (água por pixel, malha mais densa perto e mar até 200 m). Ainda sobra metade do quadro (16,7 ms).

## Prints de referência ("antes")

Ficam em `Capturas\antes\`. As vistas 01 a 06 são de 22/11 08:13 e as 07 a 09 (com a interface) de 22/11 11:18.
O `ferramentas\fotografar.ps1` monta o "antes | depois" em `Capturas\comparar\`.
