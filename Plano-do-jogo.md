# Plano do jogo — versão 2 (plano completo)

**Versão 2.0 · 21 de novembro de 2026 · escrito pelo Claude a pedido do Arthur**

Esta versão substitui a 0.1, escrita por Codex e Claude. O que valia nela foi incorporado aqui: a regra de recuperação ao morrer, os cuidados da construção, as vistas de referência, o teste com jogadores novos e a comparação entre Vulkan e OpenGL ES.

> **O que o Arthur quer:** um jogo de sobrevivência na jangada **completo, do começo ao fim**, com a profundidade do Raft de PC, **bem feito para celular**, **bonito** e **com arte própria**. Regra dele: "não copiar é ótimo, mas fazer feio é errado".

---

## Índice

0. Como usar este plano
1. O jogo em uma página
2. Regra de ouro: o que é "pronto"
3. Orçamento de desempenho (S24 FE a 60 fps)
4. Direção de arte
5. Som, música e vibração
6. Controles e interface no celular
7. Arquitetura técnica
8. Catálogo de conteúdo
9. Progressão do começo ao fim
10. História
11. Camadas de desenvolvimento (C0 a C13) com tarefas
12. Como as IAs trabalham juntas
13. Riscos e como evitar
14. Decisões que são do Arthur
15. Estado atual do projeto
16. Glossário rápido

---

## 0. Como usar este plano

- **Quem lê este plano:**
  - o Arthur (dono do projeto);
  - o Claude no terminal;
  - o ChatGPT/Codex (chamado pelo terminal pelo plugin do Codex);
  - o Claude com controle do PC (testes visuais e o que sobrar).
- **Camadas completas.** O desenvolvimento é dividido em camadas (C0 a C13). Uma camada só termina quando tudo nela está **acabado**: código, modelo 3D, textura, som, interface, save, balanceamento e teste no celular. Não se começa uma camada nova com a anterior pela metade, exceto as tarefas marcadas com 🔀 (podem andar em paralelo).
- **Tarefas.** Cada tarefa tem um código (ex.: `C3-06`) e uma caixinha. Quem terminar marca `[x]`, escreve uma linha no NOTAS.md e faz o commit com o código no começo da mensagem (ex.: `C3-06: tubarão final`).
- **Portões de aprovação 🚦.** Algumas tarefas só fecham com o Arthur aprovando: prints do jogo ou teste no celular.
- Em caso de conflito sobre **design**, vale este plano. Sobre **regras de trabalho**, vale o AGENTS.md.
- **Exceção — expansão (22/11/2026):** **GDD.md** (raiz): design e arquitetura da **expansão**. Vale para o conteúdo da expansão e, **onde houver conflito, substitui as seções 8 a 11 do Plano-do-jogo.md** (catálogo de conteúdo, progressão, história e camadas C3 em diante). **Nenhum código da expansão** antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; depois disso, o trabalho começa pela **fase E1** (seção 25 do GDD).

---

## 1. O jogo em uma página

**Ideia.** O mar subiu e engoliu o litoral. Você acorda sozinho em quatro tábuas amarradas, no meio do oceano. Com um gancho de plástico você puxa o que passa boiando e transforma isso em casa, comida, água e ferramentas. Um rádio velho capta uma voz repetindo: *"Aqui é o Farol. Quem ouvir, siga a luz."* A viagem até lá passa por ilhas, mergulhos, lugares abandonados e muitas noites no mar.

**Pilares.**

1. **Sobreviver:** fome, sede, tubarão, tempestade. Pressão constante, mas justa.
2. **Construir:** a jangada cresce de 4 tábuas até uma casa flutuante de 3 andares que é a cara do jogador.
3. **Explorar:** cada ilha, recife e local da história traz algo que o mar não dá.
4. **Descobrir:** sem tutorial. O jogador aprende olhando, testando e lendo bilhetes do mundo.

**Feito para celular.**

- Sessões curtas funcionam: em 5 minutos dá pra fazer algo útil.
- Save automático e controles de dois polegares.
- 60 fps.
- Funciona offline.

**Duração alvo.** História de 12 a 15 horas. Depois do final, modo livre para continuar construindo e explorando.

**Identidade própria (proposta, decisão do Arthur).** Tema de **litoral brasileiro alagado**:

- vilas de palafitas e cidade alagada com casarões coloridos;
- bichos da nossa costa: atobá, fragata, baiacu, moreia, caranguejo, caititu, macaco-prego;
- comida brasileira: moqueca, tapioca, cuscuz, água de coco;
- rede de dormir na jangada.

Isso diferencia o jogo do Raft logo no primeiro olhar, sem copiar nada.

**Nome do jogo:** a decidir pelo Arthur (seção 14). O nome não pode conter "Raft".

---

## 2. Regra de ouro: o que é "pronto"

Uma funcionalidade só está **pronta** quando tem tudo isto:

1. **Código** funcionando, revisado pela outra IA, sem erros nem avisos no Console.
2. **Visual final:** modelo 3D e textura no estilo do jogo. Nada de cubo, cilindro ou cor provisória.
3. **Animação ou movimento** quando faz sentido (nada "teleporta" ou fica duro).
4. **Som** e, quando cabe, **vibração** e **partículas** (respingo, fumaça, faísca).
5. **Interface:** ícone gerado do modelo, nome, descrição curta e receita.
6. **Save:** sobrevive a fechar e abrir o app.
7. **Balanceamento** nos ScriptableObjects (nunca número fixo no código).
8. **Desempenho:** não derruba os 60 fps no S24 FE (medido, não chutado).
9. **Teste automático** quando é lógica pura (inventário, receitas, construção, save).
10. **Print do jogo** de verdade para o Arthur quando é algo visual.

---

## 3. Orçamento de desempenho (S24 FE a 60 fps)

**Aparelho de referência:** Samsung Galaxy S24 FE (tela de 120 Hz, 8 GB de RAM). O jogo roda a **60 fps**. A tela fica em 60 Hz durante o jogo, pra economizar bateria e calor.

| Item | Limite no perfil Alto | Observação |
|---|---|---|
| Tempo por quadro | 16,6 ms (CPU até ~10 ms, GPU até ~12 ms) | Medido no aparelho, nunca só no PC |
| Chamadas de desenho (draw calls) | até 150 (alvo 100) | SRP Batcher, instâncias e malhas combinadas |
| Triângulos visíveis | até 300 mil | LOD em tudo que fica longe |
| Memória total | até 1,5 GB | Texturas em ASTC |
| Lixo de memória por quadro | 0 KB no jogo normal | Nada de `new`, `string +` ou LINQ no `Update` |
| Sombras | 1 luz direcional, 1 cascata, ~30 m | Sombra suave só no Alto |
| Luzes extras em tempo real | até 4 pequenas (lanternas), só no Alto | Nos outros perfis, brilho falso (emissivo) |
| Resolução de render | 0,85 a 1,0 da tela | Cai sozinha se esquentar |
| Tamanho do app | até ~150 MB no início | Acima disso, Play Asset Delivery |
| Carregamento | até 10 s do ícone ao jogo | |

**Perfis de qualidade.**

| | Baixo | Médio | Alto |
|---|---|---|---|
| Resolução de render | 0,75 | 0,85 | 1,0 |
| Sombras | nenhuma (sombra falsa embaixo) | duras, 20 m | suaves, 30 m |
| Pós-processamento | só cor | cor + bloom leve | cor + bloom + vinheta |
| Água | sem espuma dinâmica | espuma na jangada | espuma, rastro, respingos extras |
| Distância de detalhe | curta | média | longa |
| Entulho na tela | 60% | 80% | 100% |
| Anti-serrilhado | nenhum | FXAA | MSAA 2× (se couber) |

- **Qualidade automática.** O `GerenciadorQualidade` mede o tempo de quadro. Se passar de 17,5 ms por 5 segundos, ou se o Android avisar que o aparelho está esquentando, ele baixa a resolução primeiro e depois um perfil. Quando esfria, sobe de volta devagar.
- **Pacote da Unity.** Antes de usar o pacote gratuito Adaptive Performance, verificar se ele funciona no Unity 6.3. Se não funcionar, o nosso controlador basta.
- **API gráfica.** Medir Vulkan contra OpenGL ES 3 na mesma cena (`C0-05`) e escolher pelo resultado.
- **Configurações Android:** Optimized Frame Pacing ligado, IL2CPP, ARM64, remoção de código não usado (stripping).
- **Teste de aceite de desempenho:**
  - 20 minutos jogando na cena de estresse no S24 FE, com média de 60 fps (aceitável a partir de 55);
  - sem cair abaixo de 45 por aquecimento;
  - sem travadas maiores que 100 ms.

---

## 4. Direção de arte

### 4.1 Palavras-chave
Cartoon pintado à mão · ensolarado · turquesa · formas gordinhas e arredondadas · nada perfeitamente reto · aconchegante · legível de longe.

### 4.2 Paleta base (ajustável)

| Uso | Cor |
|---|---|
| Céu ao meio-dia (topo → horizonte) | `#2FA8E8` → `#9BE7F5` |
| Mar raso → fundo | `#3FD3D0` → `#0B5C9C` |
| Espuma | `#F4FFFF` |
| Madeira clara / escura | `#D9A56A` / `#8A5A34` |
| Folha de palmeira | `#7FBF4A` / `#4E8A32` |
| Plástico (azul, vermelho, amarelo) | `#3E7BD6`, `#D9473F`, `#F2C230` |
| Pôr do sol | `#FF9A4D`, `#FF6F6F`, `#7A5CC9` |
| Noite (nunca preto) | `#1B2A55`, luar `#9FB8FF` |

Cores vivas, mas com sombras coloridas: a sombra da madeira puxa pro roxo e a da folha pro azul. Nada de cinza sujo.

### 4.3 Formas
- Proporções exageradas de 10 a 20%: barril mais gordinho, tábua mais grossa.
- Cantos chanfrados ou arredondados. Bordas com pequenas irregularidades (tábuas tortinhas, pregos aparentes).
- Silhuetas fáceis de reconhecer à distância de um arremesso do gancho: tábua comprida, barril redondo, plástico chato e colorido, folha verde em leque.

### 4.4 Shader e materiais
- **Shader `Jogo/Toon`** (padrão de tudo):
  - luz em 3 faixas suaves (rampa) e borda clara contra o céu (rim);
  - textura pintada, cor de vértice para variar sem textura nova;
  - recebe sombra e neblina.
- **Variante folhagem:** balança com o vento no vértice (palmeiras, plantas, velas, panos).
- **Variante água rasa:** pra poças e cachoeiras dos locais.
- Os materiais compartilham **atlas de texturas** por categoria. Assim muitos objetos usam o mesmo material, o que reduz chamadas de desenho.

### 4.5 Texturas pintadas
- Atlas de 512×512 (até 1024 só em casos especiais), comprimidos em ASTC 6×6.
- Estilo: pinceladas visíveis, bordas mais claras, veios da madeira desenhados. **Proibido foto ou textura realista.**
- Gerados por script (Python com Pillow ou shader de "bake" no editor), com arquivo-fonte guardado em `Arte/Fontes`.

### 4.6 Luz e céu
- **Céu:** shader de degradê com sol, lua, estrelas e **nuvens estilizadas** em camadas que andam com o vento.
- **Seis momentos do dia**, com cor do céu, da névoa, do ambiente e do sol: madrugada, manhã, meio-dia, tarde, pôr do sol e noite. O `CicloDia` interpola entre eles.
- **Névoa clara** no horizonte, que esconde o fim do mundo e dá profundidade.
- **Ilhas:** iluminação "assada" (baked) com sondas de luz (light probes) pra objetos que se movem.

### 4.7 Água
- Ondas no vértice (já existe), com cor por altura e distância. O horizonte clareia.
- Brilho do sol estilizado em manchas.
- **Espuma em volta da jangada:** máscara gerada pela grade da jangada. Nas ilhas, um anel de espuma.
- Respingos em gancho, peixe, queda e mergulho (partículas reaproveitadas).
- **Rastro** atrás da jangada quando ela anda (vela ou motor).
- Barbatana do tubarão cortando a água com espuma.

### 4.8 Embaixo d'água
- Neblina azul-turquesa, luz que vai escurecendo com a profundidade.
- Cáusticas (desenhos de luz) projetadas no fundo.
- Superfície vista de baixo, com raios de sol.
- Partículas de poeira, algas e corais estilizados balançando, cardumes.
- Som abafado (filtro) ao mergulhar.

### 4.9 Primeira pessoa
- Braço e mão modelados no estilo cartoon, com animação procedural: balanço ao andar, lançar, puxar, golpear, comer, beber, martelar e nadar.
- Cada ferramenta tem modelo próprio na mão.

### 4.10 Vistas de referência (pro "fotógrafo automático")
Seis enquadramentos fixos, capturados a cada mudança visual pra comparar antes e depois:

1. Meio-dia no convés olhando o mar com entulho.
2. Chegando na ilha ao pôr do sol.
3. Noite na jangada com lanterna.
4. Mergulho no recife.
5. Tempestade.
6. Jangada grande vista de fora (como a 6ª imagem que o Arthur mandou, mas com o nosso estilo).

### 4.11 De onde vêm os modelos 3D
1. **Modelados por IA no Blender via script** (padrão): o Blender é gratuito, e o terminal roda o Blender em segundo plano com scripts Python. Serve pra peças da jangada, estações, itens, ferramentas e props. Fonte `.blend` em `Arte/Fontes`.
2. **Pacotes gratuitos CC0** (Kenney, Quaternius, Poly Pizza com filtro CC0): pra vegetação, pedras e bichos com esqueleto. Sempre adaptados ao nosso shader e paleta, pra não parecer colagem.
3. **Geradores 3D com IA:** só com licença comercial clara, avaliada caso a caso e anotada.
4. **Proibido:** qualquer arte do Raft, modelos extraídos de jogos, ou arquivos sem licença conhecida.

Tudo que vem de fora é registrado em **CREDITOS.md** (origem, autor, licença).

### 4.12 Animação
- **Peixes, tubarão, moreia e aves:** animação no shader (onda que percorre o corpo, bater de asas). Leve e sem esqueleto.
- **Mão, ferramentas, portas, velas e estações:** animação por código (curvas).
- **Bichos de terra** (caititu, macaco, caranguejo-rei): modelo com esqueleto de pacote CC0, ou Mixamo pra humanoides, verificando a licença.

### 4.13 Visual da interface
- Madeira e pergaminho **próprios**, pintados (sprites gerados, com 9-slice).
- **Ícones dos itens renderizados dos modelos 3D**, todos com a mesma luz e ângulo, pra ficarem bonitos e coerentes.
- **Ícones de interface em SVG** desenhados pela IA e convertidos pra PNG.
- **Fontes gratuitas** (licença OFL) via TextMeshPro: uma de traço grosso pros títulos (ex.: Lilita One) e uma legível pros números e textos (ex.: Nunito).

---

## 5. Som, música e vibração

**Efeitos (lista mínima):**
- **Mar e clima:** mar contínuo (calmo, agitado, tempestade), vento, chuva, trovão.
- **Jangada:** madeira rangendo, passos por superfície (madeira, areia, pedra, água rasa).
- **Ações:**
  - gancho: arremesso, entrada na água, puxar, pegar;
  - pesca: lançar a linha, a boia, a fisgada;
  - fabricar e construir: martelar, encaixar, desmontar;
  - comer, beber, coletar.
- **Perigos:** tubarão (aproximação, mordida, madeira quebrando, golpe, fuga), alerta de perigo.
- **Estações:** fogo, água fervendo, chiado da grelha, motor, vela batendo.
- **Ambiente:** atobás, fragatas, macacos, caititus, baleia ao longe.
- **Embaixo d'água:** bolhas, mergulhar e emergir.
- **Interface:** toque, abrir e fechar, fabricou, erro.

**Música dinâmica:**
- temas calmo do mar, ilha, noite, perigo, tempestade e mergulho;
- um tema por local da história;
- tema do final.

As trocas entre temas são suaves. Longos períodos de silêncio com só o mar também fazem parte.

**Origem do som:**
- pacotes CC0 (Kenney Audio, Freesound filtrado por CC0) e pacotes gratuitos com licença comercial;
- música com licença comercial clara (seção 14).

**Vibração:** mordida do peixe, golpe da lança, tubarão mordendo a jangada, pegar item raro, trovão perto. Pode ser desligada.

**Acessibilidade:** todo som importante tem um sinal visual equivalente: direção do ataque na tela, respingo no ponto onde o gancho caiu, ícone de trovão.

---

## 6. Controles e interface no celular

### 6.1 Tela de jogo
- **Canto de cima à esquerda:**
  - barras finas de sede, fome e vida, com ícone;
  - oxigênio só na água;
  - as barras piscam abaixo de 25.
- **Canto de cima à direita:** pausa e, quando houver receptor, a bússola.
- **Centro:**
  - mira pequena;
  - rótulo de interação ("Barril · Usar") logo abaixo;
  - faixa de alerta do tubarão com seta de direção.
- **Embaixo à esquerda:** joystick.
- **Embaixo no centro:**
  - barra de itens com 8 espaços (ferramentas, comida, peças de construção) e um botão "..." que abre a mochila;
  - tocar num espaço seleciona;
  - segurar mostra o nome e a durabilidade.
- **Embaixo à direita:**
  - botão principal, que muda conforme o item na mão (gancho, pescar, atacar, martelar, comer, beber, plantar);
  - botão Usar, que aparece quando há algo na mira;
  - botão Pular;
  - na água, Mergulhar e Subir.
- **Lateral direita:** coletas recentes (somem sozinhas).
- Tudo respeita o entalhe da câmera e funciona em telas 16:9, 20:9 e 21:9.

### 6.2 Mochila
- **Espaços:**
  - barra (8) + mochila (20);
  - mochila de pano: +5;
  - mochila de couro: +10;
  - equipamento: cabeça, corpo, pés e costas.
- **Arrastar e soltar** entre espaços. Tocar num item mostra as ações: Usar, Equipar, Dividir e Largar.
- Pilhas com limite por item; durabilidade aparece como barrinha.

### 6.3 Fabricação
- **Categorias à esquerda:** Ferramentas · Armas · Equipamento · Água e comida · Estações · Navegação · Construção · Decoração · Outros.
- **No meio,** a receita selecionada: ícone grande, nome, descrição curta e materiais como "6/6" (verde quando tem, vermelho quando falta). Botão **Fabricar**: tocar faz 1, segurar faz vários.
- **À direita,** a grade da mochila.
- **Receitas trancadas** aparecem como silhueta com "?". Elas são liberadas pela mesa de pesquisa ou pela história. Isso ensina sem tutorial.

### 6.4 Construção (martelo na mão)
- **Faixa de peças** por categoria: Base · Paredes · Andares · Escadas · Telhado · Estações · Decoração.
- **Fantasma** em tamanho real no encaixe visado: verde quando pode, vermelho com símbolo quando não pode. O custo aparece junto.
- **Girar** e **Confirmar** são botões separados. O material só é gasto ao confirmar.
- **Modos:**
  - Construir;
  - Reparar (no martelo, aponta pra peça danificada);
  - Desmontar (segurar sobre a peça devolve 100% do material e avisa se outras peças vão cair junto).

### 6.5 Baú
Tela dupla: baú à esquerda e mochila à direita, com arrastar entre elas e o botão "guardar tudo do mesmo tipo".

### 6.6 Menus
- **Tela inicial:** Continuar · Novo jogo (com dificuldade) · Configurações · Créditos.
- **3 espaços de save,** cada um com print, dia de jogo e tempo jogado.
- **Pausa:** voltar, configurações, diário, salvar e sair.
- **Diário:** bilhetes encontrados e locais descobertos. É história, não tutorial.

### 6.7 Configurações
- Sensibilidade do olhar e inversão do eixo Y.
- Botões: tamanho, transparência e **editor de posição**.
- Mira assistida do gancho: força de 0 a 100%.
- Qualidade (Automático, Baixo, Médio, Alto) e limite de fps (30 ou 60).
- Volume de música e de efeitos, vibração ligada ou desligada.
- Balanço da câmera e campo de visão.
- Modo canhoto (inverte os lados).

### 6.8 Sem tutorial, na prática
- **Os primeiros barris** passam perto da jangada, e o botão principal já está com o gancho.
- **O primeiro ataque do tubarão** tem aviso e dá tempo de reagir.
- **Receitas iniciais** já aparecem liberadas na mochila e mostram o que dá pra fazer com o que você tem.
- **A primeira ilha** aparece no horizonte por volta dos 6 minutos.
- **Bilhetes de sobreviventes** dão pistas como parte da história ("deixei a fundição montada perto do mangue...").
- **Sem mensagens de "como jogar".** Só avisos curtos do próprio mundo, como "Você está com sede!" e "Ilha à vista!".

---

## 7. Arquitetura técnica

### 7.1 O que já existe e o que muda
O código atual está descrito na seção 15. Princípios mantidos:
- estado do jogo em dados puros, separado da cena;
- jangada em coordenadas locais;
- jogador andando nas coordenadas da jangada;
- valores de equilíbrio em ScriptableObjects;
- cena montada pelo menu do editor.

**O que será refeito:** inventário (passa a ter espaços), construção (andares), HUD (nova), visual (tudo) e save (versão 2).

### 7.2 Dados de itens e receitas
- **`ItemDefinicao` ganha:**
  - categoria, pilha máxima, durabilidade e tipo de equipamento;
  - comida, água, vida e efeito temporário;
  - tempo de cozimento ou fundição e o resultado;
  - valor como combustível;
  - modelo 3D, ícone gerado e etiquetas.
- **`ReceitaDefinicao` ganha:** categoria, estação necessária (nenhuma, fundição, panela, mesa de pesquisa, refinaria) e como é liberada (inicial, pesquisa, história).
- **Tabelas de loot:** barril, caixote, baú afundado e baú de local da história.
- **Tabela de entulho por fase:** o que passa boiando muda com o progresso.

### 7.3 Inventário v2
- `EspacoItem { id, quantidade, durabilidade }`.
- **Coleções:** Barra (8), Mochila (20 + expansões), Equipamento (4) e um conjunto por Baú.
- **Funções:** `Adicionar` (devolve a sobra), `Remover`, `Mover`, `Dividir`, `Contar`, `PodeFabricar`.
- 100% coberto por testes automáticos.

### 7.4 Construção v2 (andares)
- **Encaixes:**
  - **Célula** `(x, z, andar)`: fundação, piso, estação, escada, telhado;
  - **Aresta** `(x, z, andar, lado)`: parede, meia-parede, janela, porta, cerca, grade;
  - **Quina** `(x, z, andar)`: pilar.
- **Suporte:**
  - fundação só no andar 0, encostada em outra;
  - piso no andar N precisa de pilar ou parede embaixo em pelo menos uma quina ou aresta;
  - telhado precisa de pilar ou parede.
  - Desmontar algo que segura outras peças avisa e derruba em cascata, devolvendo os materiais.
- **Vida por peça.** O tubarão só morde fundação comum da borda. A **fundação reforçada** não é mordida.
- **Movimento do jogador em vários andares:**
  - continua em coordenadas locais da jangada;
  - a altura do chão vem de um raio para baixo contra os colisores da jangada;
  - escadas e escada de mão ligam andares;
  - paredes, cercas e estações bloqueiam passagem (generalizar o `BloqueadoPorParede`).
- **Desempenho:** a cada mudança, as malhas da jangada são **combinadas por andar e material** (poucas chamadas de desenho), com LOD pra vista de fora.

### 7.5 Mundo
- **Origem flutuante:** quando a jangada passa de 1 km da origem, o mundo inteiro é recentrado (jangada, ilhas, entulho, criaturas e deslocamento do shader do mar). Sem isso, viagens longas tremem por imprecisão de números.
- **Rota:**
  - locais da história em coordenadas fixas;
  - ilhas geradas por semente entre eles;
  - eventos no caminho.
- **Estado das ilhas visitadas** salvo: identificador, recursos coletados e quando renascem.
- **Pool de objetos:** entulho, partículas, sons e peixes são reaproveitados, nunca criados e destruídos o tempo todo.

### 7.6 Criaturas
- **Base de IA reutilizável:** máquina de estados, percepção (visão e distância) e reação a dano.
- **Na ilha:** NavMesh assado por ilha (pacote gratuito AI Navigation).
- **Na água:** movimento por direção e desvio de obstáculos.
- Cada criatura com balanceamento em ScriptableObject.

### 7.7 Clima
- `ClimaControlador` com os estados limpo, nublado, chuva, tempestade, neblina e calor, e transições suaves.
- **Cada estado mexe em:**
  - altura e velocidade das ondas (interpolando a `ConfiguracaoOndas`);
  - vento, neblina e luz;
  - partículas e sons;
  - agressividade do tubarão.
- O estado é salvo.

### 7.8 Save v2
- **Formato:**
  - campo `versao`, 3 espaços de save;
  - escrita em arquivo temporário, validação, troca;
  - cópia `.bak` do save anterior.
- **Se o save estiver corrompido,** carrega o `.bak` e avisa.
- **Antes do lançamento,** saves de versão antiga podem ser descartados com aviso. **Depois do lançamento,** toda mudança precisa de migração.
- **Save automático:** a cada 30 s, ao pausar, ao fechar, ao dormir e ao chegar num local.
- **Teste automático de ida e volta:** salvar, carregar e comparar tudo.

### 7.9 Sistemas de apoio
- **Mensagens e eventos** centralizados (coletou, fabricou, construiu, dano, local descoberto).
- **Localização:** todos os textos numa tabela (pt-BR agora; inglês e espanhol depois, pra vender fora do Brasil). Nenhum texto escrito direto no código.
- **Gerenciador de áudio** com pool e grupos (música, efeitos, ambiente).
- **Gerenciador de qualidade** (seção 3).
- **Menu de depuração** só no APK de teste: dar itens, mudar hora e clima, teleportar pra locais, ficar invencível, mostrar fps.

### 7.10 Organização
- **Assembly definitions** (compilação mais rápida e separação):
  - `Jogo.Core` (dados puros);
  - `Jogo` (scripts do jogo);
  - `Jogo.Editor`;
  - `Jogo.Testes`.
- **Pastas novas:**
  - `Scripts/Clima`, `Scripts/Historia`, `Scripts/Criaturas`, `Scripts/Audio`, `Scripts/Qualidade`;
  - `Arte/Fontes` (.blend, .svg, scripts de textura);
  - `Testes/EditMode`, `Testes/PlayMode`;
  - `ferramentas/` na raiz (scripts do terminal).

### 7.11 Testes automáticos
- **EditMode:** inventário, receitas, regras de construção, save ida e volta, tabelas de loot, balanceamento (nenhuma receita impossível).
- **PlayMode de fumaça:** a cena abre e roda 60 s sem erro.
- **Visual:** fotógrafo automático com as 6 vistas (4.10).
- **Desempenho:** cena de estresse no celular (`C0-07`).

---

## 8. Catálogo de conteúdo

> **⚠ Expansão — vale o GDD.md (decisão do Arthur, 22/11/2026):** onde esta seção conflitar com o **GDD.md**, vale o GDD.md. Ele cobre o conteúdo, a progressão, a história e as fases (E0 a E13) da expansão. Nenhum código da expansão antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; a primeira fase é a E1.

> Nomes provisórios, tudo autoral. Os números finais ficam nos ScriptableObjects.

### 8.1 Materiais

| Origem | Materiais |
|---|---|
| Mar (gancho) | tábua, plástico, folha de palmeira, sucata, pano, pneu (borracha), garrafa, barril e caixote (abrem com loot) |
| Ilha | pedra, areia, argila, cipó, coco, madeira boa (árvore), sementes, penas de atobá, ovos |
| Fundo do mar | minério de ferro, minério de cobre, alga, areia e argila do fundo, conchas, pérola (rara) |
| Bichos | carne de tubarão, carne de caititu, couro, caranguejo, mel |
| Processados | corda, lingote de ferro, lingote de cobre, prego, dobradiça, vidro, fio de cobre, óleo (combustível), tinta (6 cores) |
| Locais da história | peça de motor, placa de circuito, bateria velha, antena, chaves e peças únicas da história |

### 8.2 Ferramentas e armas

| Ferramenta | Nível 1 | Nível 2 | Para quê |
|---|---|---|---|
| Gancho | plástico | metal (mais longe e rápido) | puxar entulho |
| Vara de pesca | madeira | metal (mordida mais rápida, peixes raros) | pescar |
| Lança | madeira | metal | tubarão e bichos |
| Arpão | — | metal | ataque à distância embaixo d'água |
| Machado | pedra | metal | árvores, madeira boa |
| Martelo | madeira | — | construir, reparar, desmontar |
| Pá | madeira | metal | areia, argila, terra pra canteiro |
| Puçá (rede de mão) | — | — | peixinhos, caranguejos, alga |
| Estilingue | — | — | espantar fragatas, caçar |
| Remo | — | — | mover a jangada devagar |
| Binóculo | — | — | ver ilhas e locais longe |
| Carretilha de tirolesa | — | — | cidade alagada (cap. 4) |

Toda ferramenta tem durabilidade. Quando acaba, quebra e precisa fabricar outra (o primeiro gancho de plástico dura bastante).

### 8.3 Equipamentos
- **Pés:** nadadeiras de borracha.
- **Costas:** garrafa de oxigênio (pequena e grande), mochila de pano (+5) e mochila de couro (+10).
- **Corpo:** colete de couro (menos dano).
- **Cabeça:** chapéu de palha (menos sede no sol) e lanterna de cabeça (gasta bateria).

### 8.4 Estações e máquinas

| Grupo | Estações |
|---|---|
| Água | purificador simples ✅ · purificador grande · coletor de chuva + caixa d'água · dessalinizador elétrico · cantil (item) |
| Comida | grelha simples ✅ · grelha grande (2 espaços) · panela de barro (receitas) · espremedor (sucos) |
| Produção | mesa de pesquisa · fundição · refinaria de óleo |
| Fazenda | canteiro pequeno · canteiro grande · regador · irrigador · espantalho · colmeia de jataí · cercado (galinha-d'angola, cabra) · horta ✅ |
| Navegação | vela ✅ · remo · âncora · motor · leme · tanque de combustível · receptor de rádio + antenas |
| Defesa | fundação reforçada · isca de tubarão |
| Conforto | cama ✅ · rede de dormir · cadeira · mesa · tapete · lanternas · vasos · quadros · bandeira · troféus |
| Guardar | baú pequeno (10) · baú grande (20) · rede de coleta ✅ |
| Elétrica (fim do jogo) | bateria · cata-vento · lâmpadas · irrigador e dessalinizador elétricos |

✅ = já existe na versão atual (será refeito com visual final).

### 8.5 Peças de construção
Fundação, fundação reforçada, piso, pilar, parede, meia-parede, parede com janela, porta, cerca de corda, grade de madeira, escada, escada de mão, telhado reto, telhado inclinado, borda/acabamento. Variações de aparência: madeira crua, madeira pintada (6 cores) e plástico colorido.

### 8.6 Comida e bebida
- **Crus:**
  - peixes: sardinha, tainha, garoupa e dourado (raro, só em lua cheia);
  - carnes e bichos: caranguejo, carne de tubarão, carne de caititu;
  - de bicho ou colmeia: ovo, leite, mel;
  - frutas e raízes: coco, banana, abacaxi, melancia, caju, batata, mandioca, milho.
- **Na grelha:** peixe assado, carne assada, batata assada, milho assado, mandioca cozida.
- **Na panela de barro (receitas que enchem mais e dão um efeito curto):**

| Receita | Ingredientes (base) | Efeito extra |
|---|---|---|
| Moqueca | peixe + coco + ... | fome cai mais devagar por 10 min |
| Caldo de peixe | peixe + água | mata fome e sede |
| Tapioca | mandioca | energia (corre mais) por 5 min |
| Cuscuz com ovo | milho + ovo | fome cai mais devagar |
| Ensopado de carne | carne + batata | vida regenera por 5 min |
| Salada de frutas | 3 frutas | sede cai mais devagar |
| Mingau de milho | milho + leite | vida máxima +10 por 10 min |
| Peixe com banana | peixe + banana | fome e vida |

- **Bebidas:** copo de água, água de coco, suco (espremedor), cantil (4 goles).

### 8.7 Plantas

| Planta | Onde acha a semente | Tempo | Colheita |
|---|---|---|---|
| Batata ✅ | entulho e ilha | 3 min | 3 batatas |
| Mandioca | ilha de mata | 5 min | 2 mandiocas + muda |
| Milho | caixote | 4 min | 2 espigas + semente |
| Abacaxi | ilha de coqueiros | 6 min | 1 abacaxi + muda |
| Melancia | ilha de mata | 6 min | 1 melancia + semente |
| Caju | local da história | 8 min (árvore pequena) | 3 cajus, colheita repetida |

As plantas precisam de água (chuva, regador ou irrigador). As fragatas roubam: espantalho e estilingue resolvem.

### 8.8 Criaturas

| Onde | Criatura | Comportamento |
|---|---|---|
| Mar | tubarão ✅ | circula, morde fundação da borda, caça quem nada; mais agressivo na tempestade |
| Mar | baiacu | perto de recifes, infla e espeta quem chega perto |
| Mar | moreia | mora em tocas no recife, morde quem passa perto |
| Mar | cardumes, arraias, tartarugas | só ambiente (os cardumes podem ser pegos com o puçá) |
| Mar | baleia | evento raro, passa longe; momento "uau" |
| Ar | fragata | rouba comida da grelha e da horta |
| Ar | atobá | ninhos na ilha rochosa: ovos e penas |
| Ilha | caranguejo | fácil, comida |
| Ilha | caititu | anda em bando, ataca se provocado; carne e couro |
| Ilha | macaco-prego | rouba item largado ou baú aberto na ilha e foge |
| Ilha | galinha-d'angola, cabra | capturáveis com corda pro cercado |
| Chefe | caranguejo-rei | cap. 2 (vila de palafitas) |
| Chefe | moreia gigante | cap. 6 (recife das moreias) |

### 8.9 Ilhas e biomas

| Bioma | Tamanho | O que tem |
|---|---|---|
| Banco de areia | pequeno | areia, conchas, caranguejo; parada rápida |
| Ilha de coqueiros | médio (a primeira) | coco, folha, pedra, batata, abacaxi, recife raso |
| Ilha rochosa | médio | pedra, minério raso, atobás e ninhos, recife fundo |
| Manguezal | grande | argila, caranguejos, cipó, galinha-d'angola |
| Ilha de mata | grande | frutas, mel, madeira boa, caititus, macacos, cabras, sementes |

Cada ilha é montada por módulos (terreno, vegetação e props) a partir de uma semente. Assim nenhuma fica igual, e todas têm recife ao redor com minérios. Há também 2 ilhas especiais feitas à mão.

### 8.10 Locais da história
Ver a seção 10.

### 8.11 Clima e eventos
- **Chuva:** enche coletores e rega a horta.
- **Tempestade:** ondas maiores, vento forte, raios, tubarão agressivo.
- **Neblina:** visibilidade curta, clima de mistério.
- **Calor:** ao meio-dia a sede sobe 30% sem sombra ou chapéu.
- **Lua cheia:** pesca melhor e dourado.
- **Eventos no mar:**
  - campo de destroços (muito entulho de uma vez);
  - cardume;
  - garrafa com mensagem (pista da história);
  - baleia ao longe;
  - barco abandonado pequeno (loot).

---

## 9. Progressão do começo ao fim

> **⚠ Expansão — vale o GDD.md (decisão do Arthur, 22/11/2026):** onde esta seção conflitar com o **GDD.md**, vale o GDD.md. Ele cobre o conteúdo, a progressão, a história e as fases (E0 a E13) da expansão. Nenhum código da expansão antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; a primeira fase é a E1.

| Tempo de jogo | O que o jogador faz | O que libera | Novidades |
|---|---|---|---|
| 0–10 min | gancho, corda, copo, purificador, grelha | jangada 3×3 | sede e fome |
| 10–30 min | lança, vara, rede de coleta; primeira ilha (coqueiros) | machado de pedra, remo, âncora, sementes | 1º ataque do tubarão, ilha à vista aos ~6 min |
| 30–90 min | baú, cama, telhado, canteiro, vela; mergulho raso, pedra, areia e argila | fundição, mesa de pesquisa | noite, fragatas, chuva |
| 1,5–3 h | **Cap. 1:** barco pesqueiro encalhado | receptor de rádio; ferramentas de metal, nadadeiras e oxigênio; 2º andar | baiacu, moreia, tempestade |
| 3–5 h | **Cap. 2:** vila de palafitas | motor, leme, tanque, refinaria | caititus, macacos, chefe caranguejo-rei |
| 5–7 h | **Cap. 3:** cargueiro tombado | arpão, panela de barro e receitas, mochila de couro | mergulho em interiores |
| 7–9 h | **Cap. 4:** cidade alagada | elétrica (bateria, cata-vento, lâmpadas), tirolesa | navegação entre prédios |
| 9–11 h | **Cap. 5:** plataforma-estufa | dessalinizador e irrigador elétricos, cercado de animais, frequência do Farol | fazenda avançada |
| 11–13 h | **Cap. 6:** recife das moreias | a peça que falta pro Farol | chefe moreia gigante |
| 13–15 h | **Cap. 7:** travessia final e o Farol | final do jogo + modo livre | tempestade final |

---

## 10. História

> **⚠ Expansão — vale o GDD.md (decisão do Arthur, 22/11/2026):** onde esta seção conflitar com o **GDD.md**, vale o GDD.md. Ele cobre o conteúdo, a progressão, a história e as fases (E0 a E13) da expansão. Nenhum código da expansão antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; a primeira fase é a E1.

**Tom:** esperança, solidão que vira comunidade, humor leve. A história é contada por **bilhetes**, **gravações de rádio** e pelo **próprio ambiente**: o que ficou para trás em cada lugar. Sem cenas longas.

**Premissa:** "a Cheia" subiu o mar em poucos anos. As pessoas se espalharam. Um velho faroleiro, **seu Damião**, transmite pelo rádio as coordenadas de um refúgio no Farol.

| Cap. | Local | O que acontece | O que o jogador ganha |
|---|---|---|---|
| 1 | Barco pesqueiro encalhado num banco de areia | O rádio do barco ainda funciona e capta a voz do Farol. Bilhetes do pescador que tentou chegar lá. | receita do receptor, a 1ª coordenada |
| 2 | Vila de palafitas abandonada | Moradores saíram às pressas; macacos tomaram conta; o caranguejo-rei vive embaixo do píer. | motor e leme |
| 3 | Cargueiro tombado | Interior alagado: contêineres, corredores, um quebra-cabeça de válvulas. Diário do capitão. | arpão, panela de barro, mochila de couro |
| 4 | Cidade alagada | Casarões coloridos com água até o 2º andar; tirolesas entre telhados; mergulho nas ruas. Rádio da prefeitura. | elétrica, tirolesa |
| 5 | Plataforma-estufa | Uma comunidade tentou viver numa plataforma transformada em fazenda e falhou. Por quê? | dessalinizador, irrigação, frequência exata do Farol |
| 6 | Recife das moreias | O sinal do Farol para. A peça que falta (a lente) está no fundo, guardada pela moreia gigante. | a lente do Farol |
| 7 | O Farol | Travessia numa tempestade enorme. O Farol está apagado; a neta de seu Damião espera. Você religa a luz, e barcos de sobreviventes começam a chegar. | final + modo livre |

---

## 11. Camadas de desenvolvimento

> **⚠ Expansão — vale o GDD.md (decisão do Arthur, 22/11/2026):** onde esta seção conflitar com o **GDD.md**, vale o GDD.md. Ele cobre o conteúdo, a progressão, a história e as fases (E0 a E13) da expansão. Nenhum código da expansão antes de o Arthur aprovar o GDD e responder as decisões da seção 27 dele; a primeira fase é a E1. As camadas C3 em diante abaixo continuam como referência do que o GDD não cobrir.

> **⏸ Agora vem a FASE DE POLIMENTO (decisão do Arthur, 22/11/2026).** Depois da C0, o trabalho segue pelo **Plano-polimento.md** (P0 a P9): refazer o visual, a interface e o desempenho do que já existe, **sem funcionalidade nova**. As camadas **C3 em diante esperam** o Arthur aprovar o fim dessa fase. As tarefas da C1 e da C2 cobertas por tarefas P são marcadas junto com elas.

Ordem: C0 → C1 + C2 (🔀 em paralelo) → C3 → C4 a C9 (várias podem andar juntas, cada IA num assunto) → C10 → C11 → C12. C13 fica pra depois do lançamento.

Tamanho de cada camada: **P** (poucos dias), **M** (1 a 2 semanas) ou **G** (3 semanas ou mais), com as IAs trabalhando. É estimativa e vai ser ajustada depois de C0 e C1.

### C0 — Base de trabalho e desempenho · M
**Objetivo:** antes de qualquer conteúdo novo, as IAs conseguem compilar, testar, gerar APK, instalar no S24 FE, medir fps e tirar prints sozinhas.

- [x] **C0-01** Compilar pelo terminal: script `ferramentas/compilar.ps1` (Unity em batchmode, com o editor fechado) que mostra erros e avisos em português; com o editor aberto, ler o `Editor.log`.
- [x] **C0-02** Gerar APK por comando: menu `Jogo > Gerar APK de teste` + método `ConstrutorBuild.GerarApkTeste` (IL2CPP, ARM64); saída em `Builds/` (fora do Git).
- [x] **C0-03** Instalar no celular: script `ferramentas/instalar.ps1` usando o `adb` que vem com o Unity. Passo a passo pro Arthur ativar a Depuração USB no S24 FE.
- [x] **C0-04** Medidor de desempenho no APK de teste: fps, ms, memória e estado térmico na tela; resumo no logcat a cada 10 s; script que lê o logcat e resume a sessão.
- [x] **C0-05** Configuração de 60 fps: `targetFrameRate`, Optimized Frame Pacing, perfis Baixo/Médio/Alto no URP, comparação medida entre Vulkan e OpenGL ES 3.
- [x] **C0-06** `GerenciadorQualidade` com perfil automático (seção 3).
- [x] **C0-07** Cena de estresse (`Jogo > Montar cena de estresse`): jangada 10×10 com 2 andares de peças provisórias, 60 entulhos, tubarão, ilha à vista e chuva.
- [x] **C0-08** Fotógrafo automático: as 6 vistas de referência (4.10) viram PNG em `Capturas/` (menu e batchmode), pras IAs avaliarem o visual.
- [x] **C0-09** Testes automáticos (Unity Test Framework) + script `ferramentas/testar.ps1`. Primeiros testes: inventário, receitas e save.
- [x] **C0-10** Assembly definitions (7.10).
- [x] **C0-11** Save v2: versão, 3 espaços, `.bak`, recuperação (7.8).
- [x] **C0-12** Pool de objetos para entulho, partículas e sons; zero lixo por quadro (conferido no Profiler).
- [x] **C0-13** Origem flutuante (7.5), com teste: viajar 10 km sem tremer.
- [x] **C0-14** Tabela de textos (localização pt-BR), tirando todos os textos do código.
- [x] **C0-15** Menu de depuração no APK de teste (7.9).
- [x] **C0-16** `CREDITOS.md`, pasta `Arte/Fontes` e regra de licenças.
- [x] **C0-17** Pendências antigas: a HUD reconstrói a mochila a cada mudança (atualizar só o que mudou); apagar `MontarCenaEtapa1.cs` e `CameraTesteOrbita.cs`, se ainda existirem.

**Pronto quando:** um comando gera e instala o APK, o fps aparece no celular, os testes rodam e os prints saem sozinhos. 🚦 Arthur confirma que o APK abriu no S24 FE.

### C1 — Identidade visual · G · 🔀 com C2
**Objetivo:** o jogo passa a ter a "cara" final.

- [x] **C1-01** Shader `Jogo/Toon` + variante folhagem (4.4).
- [x] **C1-02** Céu com nuvens, sol, lua e estrelas + seis momentos do dia no `CicloDia` (4.6).
- [ ] **C1-03** Água v2: cores, horizonte, espuma na jangada e nas ilhas, respingos, rastro (4.7), com versão leve no perfil Baixo.
- [x] **C1-04** Embaixo d'água (base) (4.8).
- [x] **C1-05** Pós-processamento leve, com custo medido no S24 FE.
- [x] **C1-06** Gerador de texturas pintadas (madeira, plástico, folha, pano, metal enferrujado, pedra, areia).
- [x] **C1-07** Jangada nova: tábuas irregulares, barris e garrafões boiando por baixo, bordas chanfradas, variações pra não repetir.
- [x] **C1-08** Braço e mão em primeira pessoa + animações procedurais + modelos das ferramentas atuais (gancho, vara, lança).
- [ ] **C1-09** Iluminação (sombras, ambiente, noite azulada legível, sondas de luz).
- [ ] **C1-10** 🚦 Prints das 6 vistas, antes e depois, aprovados pelo Arthur.

**Pronto quando:** o Arthur aprova os prints e o perfil Alto roda a 60 fps no S24 FE.

### C2 — Interface completa nova · M · 🔀 com C1
- [ ] **C2-01** Kit visual de UI pintado: madeira, pergaminho, botões, espaços, estados e animações curtas.
- [ ] **C2-02** Fontes OFL com TextMeshPro.
- [ ] **C2-03** Gerador de ícones: renderiza cada item 3D em 256×256 com fundo transparente; ícones de interface em SVG convertidos pra PNG.
- [ ] **C2-04** Inventário v2 em dados (7.3), com testes.
- [ ] **C2-05** HUD nova (6.1).
- [ ] **C2-06** Mochila e fabricação com categorias, arrastar e soltar, e fabricar vários (6.2, 6.3).
- [ ] **C2-07** Tela do baú (6.5).
- [ ] **C2-08** Tela inicial, espaços de save, novo jogo com dificuldade, tela de carregamento, créditos.
- [ ] **C2-09** Pausa + configurações completas + editor de posição dos botões (6.7).
- [ ] **C2-10** Diário (bilhetes e locais).
- [ ] **C2-11** Conferir em 16:9, 20:9 e 21:9; zero lixo de memória na UI.
- [ ] **C2-12** Remover a HUD antiga.

**Pronto quando:** o jogo inteiro é jogado só com a interface nova. 🚦 O Arthur testa no celular e aprova.

### C3 — Primeira hora completa (fatia vertical final) · G
**Objetivo:** a primeira hora de jogo fica com cara de jogo pronto de loja. É a prova de que o resto vai ficar bonito.

- [ ] **C3-01** Entulho com modelos finais (tábua, plástico, folha, barril, caixote, pneu, pano, garrafa, sucata), boiando de forma convincente; tabela de entulho por fase.
- [ ] **C3-02** Gancho final: modelo, linha desenhada, sons, vibração, mira assistida ajustável.
- [ ] **C3-03** Pesca final: boia, mordida com som, peixes por tipo e hora.
- [ ] **C3-04** Fome, sede e vida com retorno: borda da tela, sons do personagem, comer e beber com animação da mão.
- [ ] **C3-05** Purificador, grelha, copo e cantil modelados e animados (fogo, vapor, fumaça, chiado).
- [ ] **C3-06** Tubarão final: modelo, nado por shader, barbatana com espuma, mordida com madeira quebrando, reação aos golpes, fuga, morte e carne; isca de tubarão.
- [ ] **C3-07** Morte e renascer: acorda na cama (ou na jangada), construções preservadas, uma bolsa com parte dos itens fica onde morreu por 10 min de jogo.
- [ ] **C3-08** Construção básica com martelo: fundação, fundação reforçada, reparar e desmontar.
- [ ] **C3-09** Remo e âncora como itens construídos (o botão de âncora sai).
- [ ] **C3-10** Ilha de coqueiros final: vegetação balançando, praia com espuma, árvores cortáveis com o machado de pedra, caranguejos, recife raso.
- [ ] **C3-11** Sons do mundo (mar, vento, aves, passos por superfície, ranger da madeira).
- [ ] **C3-12** Música: temas do mar, da ilha e do perigo.
- [ ] **C3-13** Revisão do "aprender sem tutorial" (6.8).
- [ ] **C3-14** 🚦 Teste com 5 pessoas que nunca jogaram, sem ajuda. Meta: 4 de 5, em 15 minutos, coletam 10 itens, fabricam lança e purificador, ampliam a jangada em 4 fundações, espantam o tubarão e pisam na ilha. Anotar onde travaram e ajustar.

**Pronto quando:** a primeira hora parece de loja, roda a 60 fps e passa no teste com pessoas. **Marco: demo jogável.**

### C4 — Construção completa · G
- [ ] **C4-01** Construção v2 em dados (encaixes célula, aresta e quina com andares), com testes.
- [ ] **C4-02** Jogador em vários andares: altura por raio, escada e escada de mão.
- [ ] **C4-03** Peças: piso, pilar, parede, meia-parede, janela, porta, cerca de corda, grade, telhado reto e inclinado, escada, escada de mão.
- [ ] **C4-04** Suporte, desmontar em cascata com aviso, devolução de 100%.
- [ ] **C4-05** Aparências: madeira crua, pintada (6 cores de tinta) e plástico colorido.
- [ ] **C4-06** Decoração livre (encaixe de 0,25 m, giro de 15°): rede de dormir, cadeira, mesa, tapete, vasos, lanternas, quadros, bandeira.
- [ ] **C4-07** Baús pequeno e grande.
- [ ] **C4-08** Malhas combinadas por andar + LOD.
- [ ] **C4-09** Interface de construção final (6.4).

**Pronto quando:** dá pra montar uma casa flutuante bonita de 3 andares numa jangada 12×12 a 60 fps.

### C5 — Mergulho, minérios e tecnologia · G
- [ ] **C5-01** Natação 3D completa (mergulhar, subir, nadadeiras).
- [ ] **C5-02** Oxigênio + garrafas.
- [ ] **C5-03** Fundo do mar perto das ilhas: recifes por módulos, algas, cardumes, minérios, areia, argila, conchas, caixas afundadas.
- [ ] **C5-04** Baiacu e moreia.
- [ ] **C5-05** Fundição, pá, machado de metal, gancho de metal, lança de metal, arpão, vara de metal.
- [ ] **C5-06** Mesa de pesquisa: estudar materiais libera receitas; receitas trancadas como silhueta.
- [ ] **C5-07** Durabilidade em todas as ferramentas, com aviso antes de quebrar.

**Pronto quando:** o ciclo ilha → mergulho → fundição → ferramenta melhor está fechado e gostoso.

### C6 — Navegação · M
- [ ] **C6-01** Vela revisada (força e rumo coerentes com o vento) + remo.
- [ ] **C6-02** Motor, combustível, refinaria de óleo, tanque e leme; jangadas maiores precisam de mais motores.
- [ ] **C6-03** Receptor de rádio + antenas: direção e distância dos locais; bússola na HUD.
- [ ] **C6-04** Âncora construída.
- [ ] **C6-05** Rota do mundo: locais da história em coordenadas fixas e ilhas por semente entre eles.

**Pronto quando:** dá pra escolher um destino e chegar até ele.

### C7 — Fazenda, cozinha e conforto · M · 🔀
- [ ] **C7-01** Canteiros, 6 plantas, rega, estágios de crescimento visíveis.
- [ ] **C7-02** Fragata ladra, espantalho, estilingue.
- [ ] **C7-03** Panela de barro com 8 receitas, espremedor, cantil.
- [ ] **C7-04** Captura de galinha-d'angola e cabra; cercado, ovos, leite.
- [ ] **C7-05** Colmeia de jataí (mel).
- [ ] **C7-06** Cama e rede de dormir revisadas; efeitos das receitas.

**Pronto quando:** a jangada vira uma fazenda autossuficiente.

### C8 — Ilhas e criaturas · G · 🔀
- [ ] **C8-01** Gerador de ilhas por módulos com os 5 biomas + 2 ilhas especiais feitas à mão.
- [ ] **C8-02** NavMesh por ilha.
- [ ] **C8-03** Caranguejo, atobá (ninhos), caititu (bando), macaco-prego (ladrão).
- [ ] **C8-04** Estado das ilhas visitadas salvo; recursos renascem depois de alguns dias de jogo.
- [ ] **C8-05** Eventos no mar (8.11).

**Pronto quando:** cada ilha nova é diferente e vale a parada.

### C9 — Clima completo · M · 🔀
- [ ] **C9-01** `ClimaControlador` com estados e transições.
- [ ] **C9-02** Tempestade: ondas maiores, vento, raios, chuva leve pro celular, tubarão agressivo.
- [ ] **C9-03** Chuva enche coletores e rega a horta; calor aumenta a sede (chapéu e telhado dão sombra).
- [ ] **C9-04** Noite: lanternas, estrelas, lua cheia, sons noturnos.

**Pronto quando:** o tempo muda o jeito de jogar, é bonito de ver e a tempestade roda a 60 fps.

### C10 — História e locais · G (a maior camada)
- [ ] **C10-01** Sistema de história: bilhetes, gravações de rádio, diário, gatilhos, progresso salvo.
- [ ] **C10-02** Cap. 1: barco pesqueiro.
- [ ] **C10-03** Cap. 2: vila de palafitas + chefe caranguejo-rei.
- [ ] **C10-04** Cap. 3: cargueiro tombado.
- [ ] **C10-05** Cap. 4: cidade alagada + tirolesa.
- [ ] **C10-06** Cap. 5: plataforma-estufa.
- [ ] **C10-07** Cap. 6: recife das moreias + chefe moreia gigante.
- [ ] **C10-08** Cap. 7: travessia, Farol, final e modo livre.
- [ ] **C10-09** Música própria de cada local + tema do final.

Cada capítulo tem modelagem do local, um quebra-cabeça simples, bilhetes, recompensa e música. 🚦 O Arthur joga cada capítulo no celular.

**Pronto quando:** dá pra ir do começo ao fim sem ajuda.

### C11 — Modos e longevidade · M
- [ ] **C11-01** Dificuldades:
  - **Tranquilo:** o tubarão não ataca a jangada e a fome cai devagar.
  - **Normal.**
  - **Difícil:** menos entulho, e você perde a bolsa de itens se não recuperar.
- [ ] **C11-02** Modo criativo (tudo liberado, sem fome).
- [ ] **C11-03** Conquistas e save na nuvem (Google Play Games, gratuito).
- [ ] **C11-04** Estatísticas e troféus de chefes.
- [ ] **C11-05** Balanceamento geral: planilha de "quanto tempo leva cada coisa", conferida jogando.

### C12 — Lançamento · M
- [ ] **C12-01** Polimento final e caça a bugs.
- [ ] **C12-02** Teste em celulares mais fracos pra definir o mínimo anunciado (perfil Baixo).
- [ ] **C12-03** Tamanho do app (AAB; Play Asset Delivery se precisar).
- [ ] **C12-04** Ícone do app, tela de abertura, trailer e prints da loja.
- [ ] **C12-05** Política de privacidade (página simples), classificação indicativa (questionário IARC), ficha da loja em pt-BR.
- [ ] **C12-06** Conta de desenvolvedor do Google Play (taxa única, paga pelo Arthur). Contas pessoais novas precisam de um teste fechado com testadores por alguns dias antes de publicar; conferir a regra atual na época.
- [ ] **C12-07** Monetização (seção 14).
- [ ] **C12-08** Tradução pra inglês e espanhol (mais gente pode comprar).
- [ ] **C12-09** Como lançar atualizações sem quebrar saves (migração).

### C13 — Futuro: cooperativo online
Só depois do lançamento. O estado do jogo já é separado da cena pensando nisso.

---

## 12. Como as IAs trabalham juntas

**Quem faz o quê**

| Quem | Papel |
|---|---|
| **Claude no terminal** | Organiza a fila de tarefas, implementa, integra os sistemas, cuida das ferramentas do editor e do montador de cena, roda compilação, testes e build, faz os commits |
| **ChatGPT/Codex (plugin do terminal)** | Implementa as partes de código pesado que receber (ex.: construção v2, inventário v2, origem flutuante, IA das criaturas, geradores de ilha) e **revisa tudo** que o Claude escreve |
| **Claude com controle do PC** | Testa o jogo no Unity olhando a tela, avalia o visual pelos prints, faz o que exige clicar no editor e termina o que os outros não conseguirem |
| **Arthur** | Decide (seção 14), aprova os portões 🚦 e testa no S24 FE |

**Regras:**
- **Quem escreve não revisa o próprio código:** se o Claude escreveu, o ChatGPT revisa, e vice-versa.
- **Um arquivo, uma IA por vez.** Duas IAs podem trabalhar ao mesmo tempo só em assuntos e arquivos diferentes (tarefas 🔀).
- **O Unity fica fechado** enquanto as IAs do terminal compilam, testam ou geram build pelo batchmode, porque o Unity não abre o mesmo projeto duas vezes. Pra jogar, o Arthur abre o editor.

**Ciclo de cada tarefa:**
1. Pegar a próxima tarefa livre deste plano e dizer em uma frase o que vai fazer.
2. Implementar seguindo o AGENTS.md (português, scripts pequenos, balanceamento em ScriptableObjects).
3. Compilar sem erros nem avisos e rodar os testes automáticos.
4. Se for visual, tirar os prints com o fotógrafo automático e avaliar se está bonito de verdade.
5. Revisão da outra IA, corrigindo o que ela apontar.
6. Commit com o código da tarefa (`C1-03: água v2`), marcar `[x]` aqui e escrever uma linha no NOTAS.md.
7. No fim da camada, criar uma tag no Git (`camada-1`), gerar o APK e mandar pro Arthur testar.

**Quando parar e chamar o Arthur:**
- decisão de design ou de gasto;
- portão 🚦;
- algo que só dá pra testar no celular;
- erro que as IAs não resolveram em 3 tentativas.

---

## 13. Riscos e como evitar

| Risco | Como evitar |
|---|---|
| Escopo enorme, projeto nunca termina | Camadas completas; a demo jogável (C3) já é um jogo apresentável; cada camada termina com APK |
| Visual ficar feio | Regra de ouro (seção 2), prints a cada mudança, portões 🚦 do Arthur, shader e paleta únicos pra tudo |
| Cair de 60 fps ou esquentar | Orçamento (seção 3) medido no aparelho a cada camada, cena de estresse, qualidade automática |
| Uma IA quebrar o código da outra | Um arquivo por IA por vez, revisão cruzada, testes automáticos, commit por tarefa, tags por camada |
| Save quebrar com mudanças | Versão no save, teste de ida e volta, migração obrigatória depois do lançamento |
| Problema de direitos autorais | Nada do Raft, CREDITOS.md com licença de tudo, nome sem "Raft" |
| Imprecisão em viagens longas | Origem flutuante (C0-13) |
| Unity aberto x terminal | O Unity fica fechado enquanto o terminal usa o batchmode |
| Modelos de pacote não combinarem | Sempre passar pelo shader `Jogo/Toon` e pela paleta; preferir modelagem própria no Blender |

---

## 14. Decisões que são do Arthur

1. **Nome do jogo** (sem "Raft"). Ideias pra começar: *À Deriva*, *Maré Alta*, *Depois da Cheia*.
2. **Tema de litoral brasileiro alagado** (seção 1): sim ou não.
3. **Como ganhar dinheiro com o jogo:**
   - pago (preço único);
   - grátis até a primeira ilha, com compra única pra liberar o resto;
   - grátis com anúncios recompensados.
   Pode decidir perto da C12.
4. **Gastos:** conta de desenvolvedor do Google Play (taxa única) e, se quiser, música ou sons pagos.
5. **Idiomas no lançamento:** só pt-BR ou já com inglês e espanhol.
6. **Cooperativo** depois do lançamento: sim ou não.

---

## 15. Estado atual do projeto (21/11/2026)

**Já funciona** (testado no editor, com visual provisório):
- mar com ondas toon e jangada boiando, com o jogador andando nela;
- gancho, pesca, lança e barra de ferramentas;
- inventário e fabricação (corda, copo, vara, lança, purificador, grelha, rede, horta, vela, cama);
- construção de fundação, parede e estações;
- purificador, grelha, horta, rede de coleta, vela com vento, cama;
- fome, sede e vida;
- dia e noite;
- tubarão com vida, ataque, fuga, morte e carne;
- primeira ilha com cocos e peças de motor;
- save automático;
- HUD em madeira e pergaminho com ícones por código.

**Será refeito pelas camadas:** todo o visual (C1), a HUD (C2), o inventário (C2-04), a construção (C4) e o save (C0-11). A lógica atual serve de base sempre que der.

**Ainda não testado:** controles de toque num celular de verdade e o APK. Isso entra logo na C0.

---

## 16. Glossário rápido

- **APK:** o arquivo que instala o jogo no celular.
- **fps:** quadros por segundo. 60 fps é a imagem trocando 60 vezes por segundo (bem liso).
- **Shader:** programa que diz como a superfície é desenhada (cor, luz, brilho).
- **Textura:** a "pintura" aplicada no modelo 3D.
- **LOD:** versões mais simples de um modelo, usadas quando ele está longe.
- **Draw call:** cada pedido de desenho que o processador faz pra placa de vídeo. Quanto menos, melhor.
- **Batchmode:** o Unity rodando sem janela, controlado pelo terminal.
- **Pool:** reaproveitar objetos em vez de criar e destruir o tempo todo.
- **CC0:** licença que deixa usar de graça, até em jogo vendido.
- **Plugin do Codex:** a ponte que deixa o Claude chamar o ChatGPT/Codex pelo terminal (antes era o MCP, que foi removido do Codex CLI 0.154).
