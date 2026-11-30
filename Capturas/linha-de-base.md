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

---

# Linha de base da rodada de MELHORIAS (M0-04)

**Medido em 28/11/2026, 18:24–18:32, no S24 FE** (Wi-Fi, Unity fechado), 2 min cada, perfil Alto, com `desempenho.ps1 -Minutos 2`. Logs: `Builds\desempenho\sessao-20261128-1824..1830.log`. Já com o combinador do M0-02.

| Medida | Estresse (jangada 10×10 + 2 andares + tempestade) | Ilha Vulcão (`-EstresseIlha vulcao`) | Navio tier 2 em combate (`-EstresseNavio 2`) | Jogo normal |
|---|---|---|---|---|
| fps médio | 59,9 | 60,0 | 60,0 | 60,0 |
| Pior segundo | 55,5 fps | 58,0 fps | 60,0 fps | 59,0 fps |
| Pior quadro | 75 ms | 50 ms | 18 ms | 42 ms |
| 1% pior (média) | 20,2 ms | 18,9 ms | 17,0 ms | 18,3 ms |
| GPU por quadro | **8,5 ms** (máx. 8,7) | 8,4 ms (máx. 9,3) | 9,2 ms (máx. 10,0) | 8,4 ms (máx. 8,7) |
| CPU por quadro | 7,0 ms | 7,8 ms | 7,8 ms | 6,3 ms |
| Chamadas de desenho | **171** (máx. 178) | 176 (máx. 274) | 173 (máx. 246) | 234 (máx. 238) |
| Triângulos | **174 mil** | 268 mil (máx.) | 256 mil (máx.) | 110 mil |
| Memória | 85 MB | 89 MB | 87 MB | 86 MB |

**M0-02 (combinador):** a cena de estresse foi de 202 chamadas / 310 mil triângulos / GPU 9,0 ms (combinador antigo em 4×4) para **171 chamadas / 174 mil triângulos / GPU 8,5 ms**. Meta: ≤ 180 chamadas, ≤ 260 mil triângulos, GPU ≤ 8,6 ms → **cumprida**.

## Portão 1 — S24 FE, 29/11/2026 (perfil Alto, 2 min cada; depois de M1-01..M1-12, M5-01, M5-02, M2-04)

| Cena | fps | GPU | CPU | Chamadas (média/pico) | Triângulos | Memória | 1% pior | Travadas >100 ms |
|---|---|---|---|---|---|---|---|---|
| Estresse + Savana | 60,0 | 8,6 ms | 8,0 ms | 134 / 276 | 261 mil | 94 MB | ≈57 fps | 0 |
| Estresse + Caverna | 60,0 | 8,8 ms | 8,0 ms | 167 / 329 | 250 mil | 94 MB | ≈53 fps | 0 |
| Estresse + Pirata (setor 60 m + LOD 60 m) | 60,0 | 10,2 ms | 7,5 ms | 139 / 300 | 271 mil | 96 MB | ≈55 fps | 0 |
| Estresse + Vulcão | 60,0 | 9,3 ms | 8,1 ms | 156 / 308 | 282 mil | 96 MB | ≈54 fps | 0 |
| Navio T2 | 60,0 | 10,4 ms | 8,2 ms | 196 / 378 | 231 mil | 92 MB | ≈58 fps | 0 |
| Estresse (tempestade) | 60,0 | 10,7 ms | 5,7 ms | 194 / 194 | 216 mil | 88 MB | ≈56 fps | 0 |

Antes (M0-04): Estresse GPU 8,5 ms / 171 chamadas; Vulcão 8,4 ms / 176; Navio T2 9,2 ms / 173; Caverna 385 chamadas (E10). A GPU subiu ~1–2 ms com a água nova (M1-12: transparência + refração em meia resolução no Alto) e as ilhas mais cheias (M1-01/M1-06), e continua ≤ 11,5 ms em todas.

## Depois dos ajustes A8 (30/11/2026, S24 FE, perfil Alto, 2 min por cena)

| Cena | fps médio (pior segundo) | GPU | CPU | Chamadas: média (pico) | Memória | Travadas > 100 ms | Aquecimento |
|---|---|---|---|---|---|---|---|
| Savana, a frio | 60,0 (59) | 8,3 ms | 7,1 ms | 135 (291) | 98 MB | 0 | 0 |
| Caverna | 60,0 (59) | 9,6 ms | 8,2 ms | 181 (346) | 101 MB | 0 | 0 |
| Pirata | 60,0 (59) | 10,3 ms | 8,1 ms | 178 (272) | 102 MB | 0 | 0 |
| Vulcão | 60,0 (60) | 9,8 ms | 6,8 ms | 201 (297) | 102 MB | 0 | 0 |
| Navio T2 | 60,0 (58) | 10,2 ms | 7,6 ms | 227 (308) | 98 MB | 0 | 0 |
| Estresse | 60,0 (58,3) | 10,3 ms | 7,9 ms | 182 (196) | 94 MB | 0 | 0 |

- As chamadas são alerta, não limite. O pior caso de GPU (10,3 ms) fica abaixo do portão de 11,0 ms por fase.
- A Savana de desenvolvimento também deu 60,0 fps e 0 travadas (GPU 10,2 ms, com o Profiler ligado).
- **Travada de 108 ms da Savana (29/11):** não apareceu nas 7 medições de hoje. O aquecimento prepara 27 variantes de 13 shaders no carregamento, em 0,5 a 0,7 s. **A causa continua sem prova:** o registro de shaders do APK de desenvolvimento ficou vazio, sem nem as 27 variantes aquecidas, então ele não serve de evidência.
