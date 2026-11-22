# Fase de polimento (vem antes de qualquer coisa nova)

**22 de novembro de 2026 · decisão do Arthur · escrito pelo Claude com controle do PC**

> "Eu não quero que a gente crie mais coisas. Quero que a gente comece a polir o que já foi feito. Os gráficos estão bem ruins e os botões ainda têm aquela cara de IA. Quero que a gente melhore a performance. Só depois a gente expande." — Arthur

**Regra desta fase:**
- **Proibido criar funcionalidade nova:** nada de itens, estações, criaturas ou mecânicas novas.
- **Pode e deve:** refazer o visual, a sensação e o desempenho de tudo que **já existe**.
- **Exceção:** só o que o visual precisa (shaders, modelos, texturas, partículas, pós-processamento, animação).
- **Camadas paradas:** as camadas C3 em diante do Plano-do-jogo.md ficam esperando o fim desta fase.

As tarefas daqui usam o código **P** (ex.: `P2-03`). Quando uma tarefa P cobre uma tarefa C do plano, marque as duas.

---

## 0. Diagnóstico (pelos prints de `Capturas/ultimas`, de 22/11)

| Vista | O que está ruim |
|---|---|
| 01 Convés ao meio-dia | Céu de uma cor só, sem degradê, nuvem ou sol. O brilho da água aparece como **triângulos brancos duros**. O entulho é pequeno demais e ilegível. A jangada é só tábua lisa marrom. A ilha é uma silhueta cinza (um morro em forma de cúpula com palitos de palmeira). Não aparece mão nem ferramenta. |
| 02 Ilha ao pôr do sol | Céu marrom-acinzentado e "sujo", e o **mar fica verde-escuro**: a mistura de cores está errada. O reflexo do sol são manchas laranja. Nada lembra pôr do sol. |
| 03 Noite | Céu azul-marinho chapado, sem lua nem estrelas. As tábuas parecem listras cinza. A espuma continua em polígonos duros. |
| 04 Mergulho | **Quebrado:** embaixo d'água aparece céu azul-claro, sem cor de água, sem neblina e sem superfície vista de baixo. O fundo da jangada é uma grade de vigas, sem flutuadores. Tem uma linha de emenda no meio da imagem. Objetos parecem flutuar no ar. |
| 05 Tempestade | Céu ensolarado com chuva. As gotas são riscos grossos e esparsos. O mar está calmo. |
| 06 Jangada de fora | As paredes são **caixas lisas sem textura** e o conjunto parece um caixote. Sem flutuadores, sem detalhe e sem variação. |
| Interface | Não aparece nos prints. Pelo Arthur: os botões e painéis "têm cara de IA" (formas geométricas perfeitas, ícones genéricos desenhados por código, fonte padrão, tudo com o mesmo peso). |

**Conclusão:** quase todo o visual precisa ser refeito. As maiores melhorias, em ordem, vêm do céu e da luz (P1), da água (P2), da jangada (P3) e da interface (P6).

---

## Ordem dos blocos

`P0 → P1 → P2 → (P3, P4 e P5 em paralelo, cada IA num bloco) → P6 → P7 → P8 (opcional) → P9`

**Desempenho:** é medido no S24 FE **no fim de todo bloco**, não só no P9. Nenhum bloco pode derrubar os 60 fps.

**Portões do Arthur 🚦:**
- depois de P2 (céu e mar);
- depois de P3, P4 e P5 (objetos);
- depois de P6 (interface);
- no fim (APK final da fase).

---

## P0 — Linha de base e ferramentas de comparação

- [x] **P0-01** Terminar a **C0-07**: rodar `ferramentas\teste-celular.ps1` com o S24 FE conectado e guardar o resultado como **linha de base** (fps médio, pior 1%, ms de CPU e GPU, temperatura, memória) em `Capturas/linha-de-base.md`.
- [x] **P0-02** Fotógrafo automático com **3 vistas novas**: "HUD em jogo" (com interface), "mochila aberta" e "construção com fantasma". Todas na resolução do S24 FE (2340×1080).
- [x] **P0-03** **Comparativo automático:** ao tirar os prints, gerar também uma imagem "antes | depois" lado a lado pra cada vista. Os prints aprovados viram o novo "antes".
- [x] **P0-04** Contador no APK de teste: chamadas de desenho, triângulos e lotes (batches), pra achar o que pesa.

## P1 — Céu, luz e atmosfera (cobre C1-02, C1-05 e C1-09)

- [x] **P1-01** **Skybox próprio:**
  - degradê de 3 cores (topo, meio e horizonte);
  - disco do sol com brilho em volta, lua com halo e estrelas à noite;
  - **nuvens estilizadas** em 2 camadas que andam com o vento: textura pintada ou ruído barato no shader, com bordas fofas e sombra embaixo.
- [x] **P1-02** **Paleta dos 6 momentos do dia**, revisada contra a seção 4.2 do plano:
  - pôr do sol de verdade, com céu laranja, rosa e roxo e **mar nunca verde**;
  - noite azulada legível (nunca preta), com a lua iluminando.
- [x] **P1-03** **Neblina com a cor do horizonte** em cada hora. A ilha fica visível ao longe, suave e não cinza.
- [x] **P1-04** **Luz:** cor e intensidade do sol por hora; ambiente em degradê (céu, horizonte, chão); sombras ligadas (curtas e suaves no Alto).
- [x] **P1-05** **Pós-processamento:** tonemapping neutro, ajuste de cor (saturação e contraste), bloom leve (sol, espuma, fogo), vinheta sutil. Medir o custo no celular.
- [x] **P1-06** **Tempestade** usando só o que já existe (chuva e ondas): céu escuro e pesado, ondas maiores, chuva fina e densa (sem riscos grossos), relâmpago clareando o céu de vez em quando.

## P2 — Água (cobre C1-03 e C1-04)

- [x] **P2-01** **Acabar com os triângulos brancos:**
  - espuma e brilho calculados **por pixel**, não por vértice;
  - espuma vinda de uma textura de ruído que desliza, recortada pela crista da onda (bordas orgânicas e macias);
  - brilho do sol em **pequenos pontos cintilantes** estilizados.
- [x] **P2-02** **Detalhe fino:** 2 mapas de normal estilizados deslizando em direções diferentes (marolas pequenas e baratas).
- [x] **P2-03** **Cor:**
  - degradê por ângulo de visão e altura da onda;
  - fresnel puxando pra cor do horizonte;
  - turquesa mais claro perto da ilha (água rasa);
  - a cor de cada hora vem da paleta do P1.
- [x] **P2-04** **Malha do mar** mais densa perto da câmera e mais leve longe (anéis), pra a onda não ficar facetada.
- [x] **P2-05** **Espuma em volta da jangada e do entulho** (anel macio) + **rastro** quando a jangada anda.
- [x] **P2-06** **Respingos** (partículas reaproveitadas) para gancho caindo, item caindo, jogador entrando na água e tubarão.
- [x] **P2-07** **Embaixo d'água (hoje quebrado):** *(cáusticas e raios de sol entraram com o Jogo/Toon no P3)*
  - neblina turquesa que escurece com a profundidade;
  - **superfície vista de baixo** com reflexo e raios de sol;
  - cáusticas no fundo da jangada e na areia;
  - partículas em suspensão;
  - a transição ao cruzar a superfície não pode mostrar o céu.
- [x] **P2-08** Corrigir a **linha de emenda** que aparece no meio da imagem (vista 04).

🚦 **Portão:** prints das vistas 01 a 05 antes e depois, aprovados pelo Arthur, e medição no S24 FE.

## Diretrizes do Arthur para P3, P4 e P5 (22/11/2026)

- **Modelos 3D (decisão do Arthur, 22/11/2026):** nada de objeto feito com cubos e cilindros por código. Usar pacotes gratuitos estilizados low-poly com licença de uso comercial: **Kenney** (kenney.nl, CC0), **Quaternius** (quaternius.com, CC0) e **Poly Pizza** (só os CC0). Pode baixar desses sites. Escolher pacotes com estilo coerente entre si e adaptar ao shader e à paleta (não pode parecer colagem). Registrar cada pacote no **CREDITOS.md**. Evitar pacotes pesados demais (detalhe de jogo de PC).
- Peças que não existem prontas (fundação, parede) podem ser modeladas no **Blender por script**. Se o Blender não estiver instalado, **perguntar ao Arthur antes de instalar**. Pacotes da **Unity Asset Store** precisam da conta do Arthur: listar quais e por quê.
- **Materiais com um estilo só:** low-poly com boa luz, sombra e as cores da paleta. Textura pintada com normal map e desgaste nas bordas **só na madeira da jangada** (fundação, parede, pilar). Shader dos objetos leve (toon suave próprio ou Simple Lit), com sombra, neblina e cor de vértice, normal map opcional e suavidade baixa. As cáusticas e os raios de sol embaixo d'água entram junto com esse shader (P3).
- **Desempenho nesta fase:** foco total no visual. Nos portões, só conferir rápido se continua em **60 fps no S24 FE** e avisar o Arthur se algo derrubar muito. A otimização fina fica toda para o **P9**.

## P3 — Jangada e construção (cobre C1-06 e C1-07)

- [x] **P3-01** **Shader `Jogo/Toon`** (C1-01): luz em 3 faixas, borda clara, textura pintada, cor de vértice, sombra, neblina. Tudo passa a usar ele.
- [x] **P3-02** **Texturas pintadas** (gerador por script): madeira, corda, plástico, pano, metal enferrujado, pedra, areia.
- [x] **P3-03** **Fundação nova:**
  - tábuas irregulares, amarradas com corda, bordas chanfradas;
  - **flutuadores por baixo** (barris, galões de plástico, blocos de isopor), visíveis de lado e de baixo;
  - 3 ou 4 variações sorteadas por célula;
  - emendas entre células escondidas.
- [x] **P3-04** **Parede nova:** tábuas com frestas, postes nas pontas, amarração de corda (nunca uma placa lisa).
- [x] **P3-05** **Estações refeitas,** cada uma com acabamento (fogo, vapor, folhas balançando, tecido da vela):
  - purificador;
  - grelha;
  - horta;
  - rede de coleta;
  - vela (mastro, pano animado com o vento, bandeira);
  - cama.
- [x] **P3-06** **Fantasma da construção:** material translúcido com contorno e brilho suave (verde ou vermelho), mostrando o encaixe.
- [ ] **P3-07** **Malhas combinadas** da jangada e atlas de texturas compartilhado (poucas chamadas de desenho).

## P4 — Entulho, itens, mão, ferramentas e tubarão (cobre C1-08 e a parte visual de C3-01, C3-02 e C3-06)

- [x] **P4-01** **Modelos novos do entulho:**
  - tábua com veio;
  - plástico (garrafas, galões e placas coloridas);
  - folha de palmeira em leque;
  - barril gordinho com aros.

  Todos **~30% maiores** pra ler de longe, balançando com a onda e girando devagar.
- [x] **P4-02** **Modelos dos itens da ilha e da comida:** pedra, batata, coco, peça de motor, peixe, carne, copo e corda.
- [x] **P4-03** **Braço e mão em primeira pessoa**, com animação por código: balanço ao andar, lançar, puxar, golpear, comer e beber.
- [x] **P4-04** **Ferramentas na mão:** gancho, vara (com linha e boia) e lança; a corda do gancho desenhada em curva.
- [x] **P4-05** **Tubarão novo:** silhueta forte, barriga clara, olho, nado ondulando pelo shader, barbatana cortando a água com espuma, mordida e reação ao golpe.

## P5 — Ilha (cobre a parte visual de C3-10)

- [x] **P5-01** **Terreno esculpido** (não mais cúpula): faixa de areia, grama em cima, pedras, desníveis suaves.
- [x] **P5-02** **Palmeiras** com tronco curvo e folhas em leque balançando; arbustos e plantinhas.
- [x] **P5-03** **Anel de espuma** na beira e água rasa mais clara em volta.
- [ ] **P5-04** **Recursos no chão** com os modelos do P4; LOD e iluminação assada.

🚦 **Portão:** prints das 9 vistas aprovados e medição no S24 FE.

## P6 — Interface sem "cara de IA" (cobre a parte visual de C2)

**Por que parece IA hoje:**
- formas perfeitas desenhadas por código;
- ícones genéricos;
- fonte padrão do sistema;
- tudo do mesmo tamanho e peso;
- muitas caixas e textos;
- nenhuma textura;
- nenhuma animação.

**Direção:** madeira pintada à mão, corda e pergaminho com bordas irregulares, poucos textos, ícones que parecem objetos.

- [x] **P6-01** **Kit visual:**
  - sprites pintados com borda irregular, textura de pincel e desgaste: placa de madeira, pergaminho, botão de madeira com corda, espaço de item;
  - estados normal, pressionado, selecionado e indisponível;
  - nada de círculo perfeito com contorno uniforme.
- [x] **P6-02** **Fontes** (C2-02): uma de traço grosso pros títulos e uma legível pros números, com licença OFL e via TextMeshPro, com contorno e sombra leve. Menos texto na tela.
- [x] **P6-03** *(trocado pelo Arthur em 22/11: ícones do game-icons.net, CC BY 3.0, brancos e tingidos no Unity)* **Ícones dos itens renderizados dos modelos 3D do P4** (C2-03), com a mesma luz e ângulo e um contorno leve. Os ícones de interface (mochila, martelo, pausa, âncora) passam a ser desenhos com traço de pincel, não formas geométricas.
- [x] **P6-04** **Novo layout da tela de jogo** (AGENTS.md), **só com o que já existe:**
  - status pequeno em cima à esquerda;
  - barra embaixo no centro com as ferramentas atuais, o martelo (abre o modo construir que já existe) e o "..." (abre a mochila);
  - botão principal, Usar e Pular embaixo à direita;
  - os botões redondos do topo saem;
  - o joystick fica discreto e meio transparente.
- [ ] **P6-05** *(feito: cartões, "precisa/tem" com ícone, vermelho quando falta, Fabricar em latão. Falta: categorias — decidir no portão)* **Mochila e fabricação redesenhadas** com os dados de hoje: categorias, materiais "x/y" em verde e vermelho, botão Fabricar.
- [x] **P6-06** **Painel de construção e menu de pausa redesenhados.**
- [x] **P6-07** **Animações curtas:**
  - botão afunda ao tocar;
  - painéis abrem deslizando;
  - item coletado "voa" até a barra;
  - barras de status descem suaves;
  - vibração leve nos botões (configurável).
- [x] **P6-08** Conferir em 16:9, 20:9 e 21:9. A interface em telas separadas (as que mudam e as que ficam paradas), pra não redesenhar tudo a cada quadro.
- [ ] **P6-09** **Se o desenho por IA não ficar bom o bastante,** o Arthur pode gerar texturas pintadas (madeira, pergaminho) e ícones no gerador de imagens do ChatGPT, seguindo a paleta e o estilo. Antes de usar, conferir os termos de uso e registrar no CREDITOS.md.

🚦 **Portão:** o Arthur testa a interface nova no celular e aprova.

## Frente 2 — Tubarão e ajustes de modelos (pedido do Arthur no portão de P3–P5, 22/11/2026)

**A) Tubarão** (modelo do Blender e ondulação do Jogo/Toon mantidos; vida, dano, 3 golpes, caça, morte, carne, renascer e save intactos)
- [x] **F2-A1** Nado ligado à velocidade (fase acumulada em C#, por MaterialPropertyBlock).
- [x] **F2-A2** Patrulha orgânica em volta da jangada (barbatana visível, inclina nas curvas, acompanha a onda, raio cresce com a jangada).
- [x] **F2-A3** Nunca passa por baixo da jangada perto da superfície (contorna ou mergulha fundo).
- [x] **F2-A4** Ataque: escolhe fundação da borda, recua, acelera em linha reta, trava e morde sacudindo; respingo em cada mordida e vibração com o jogador na jangada.
- [x] **F2-A5** Recuo: mergulha, some, nada para longe e volta a patrulhar (com menos de 3 golpes, tranco curto e volta a morder; no 3º, foge). Caça a quem nada sem grudar no jogador.
- [x] **F2-A6** Rastro branco curto atrás da barbatana, só na superfície.

**B) Ajustes de modelos**
- [x] **F2-B1** Flutuadores: 1 a 2 por célula, cores apagadas (vista 04).
- [x] **F2-B2** Piso: menos contraste, amarras em posições diferentes nas 4 variantes, escala maior (vistas 03 e 07).
- [x] **F2-B3** Estações: cama na escala do jogador (~1,8 m); na cena de estresse, na borda direita (o mastro tapava a vista 01 e havia objetos enormes perto da câmera na vista 09).
- [x] **F2-B4** Entulho: barril de madeira com aros, caixote de madeira com ripas, garrafa deitada e folha de palmeira (antes pareciam barquinhos e cacos).
- [x] **F2-B5** Manchas brancas da vista 06: eram os braços do rastro em V da jangada (provado: somem com a jangada parada); o rastro virou espuma em renda.

🚦 **Portão:** antes e depois das vistas afetadas + sequência do tubarão (`ferramentasotografar-tubarao.ps1`) + 60 fps no S24 FE.

## P7 — Sensação (game feel)

- [x] **P7-01** Câmera: balanço suave ao andar (configurável), leve inclinação junto com a jangada, campo de visão ajustado.
- [x] **P7-02** Retorno das ações: tremida curta ao golpear ou ser mordido, borda da tela avermelhada no dano, item puxado pelo gancho "pulando" pra mão.
- [x] **P7-03** Partículas de fogo, fumaça e vapor nas estações; folhas e respingos ao coletar.

## P8 — Som das ações que já existem (opcional, decisão do Arthur)

- [ ] **P8-01** Mar e vento contínuos, gancho, coleta, passos na madeira e na areia, purificador, grelha, tubarão, sons de interface (sons CC0, registrados no CREDITOS.md).

## P9 — Passe final de desempenho

- [ ] **P9-01** Comparar com a linha de base do P0. Meta: **60 fps estáveis no perfil Alto no S24 FE, por 20 minutos**, sem cair abaixo de 45 por aquecimento.
- [ ] **P9-02** *(antecipado em 22/11: atlas da interface e malhas da jangada combinadas feitos; o resto continua)* Conferir:
  - SRP Batcher e instâncias para entulho e pedras;
  - lotes estáticos e LOD na ilha;
  - malhas da jangada combinadas;
  - distância de sombra;
  - texturas ASTC com mipmaps;
  - excesso de transparência (chuva, espuma, partículas);
  - telas de interface separadas;
  - nada de `Find`, `GetComponent` ou alocação no `Update`.
- [ ] **P9-03** Perfis Médio e Baixo bonitos também (simplificam, mas não ficam feios).
- [ ] **P9-04** APK final da fase para o Arthur. 🚦

---

## Pronto quando

- As 9 vistas parecem de um jogo que se compraria na loja, aprovadas pelo Arthur.
- Não sobra nenhuma forma provisória (cubo, cilindro, cor lisa) visível.
- A interface foi aprovada no celular.
- 60 fps no S24 FE no perfil Alto por 20 minutos.

Depois disso, o Arthur decide quando voltar a expandir (camadas C3 em diante).

## Como trabalhar nesta fase

- O mesmo ciclo do AGENTS.md: implementar, compilar, testar, revisão cruzada com o Codex, commit (`P2-01: espuma por pixel`), marcar `[x]` aqui e escrever no NOTAS.md.
- **Toda tarefa visual** gera prints antes e depois. A IA que fez avalia com olho crítico se está bonito **antes** de mostrar ao Arthur. Se não estiver, refaz.
- O Claude com controle do PC pode ser chamado pelo Arthur pra conferir o visual jogando no editor.
