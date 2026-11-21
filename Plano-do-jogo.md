# RAFT-MOBILE · Plano do jogo

**Versão 0.1 · 21 de novembro de 2026 · Planejamento conjunto de Codex e Claude para Arthur**

Arthur escolheu Unity, Android, 3D cartoon e o ciclo de sobrevivência de Raft de PC/PS5 como referência. Este plano propõe como levar essa experiência ao toque com código, arte, locais e áudio próprios. O nome de trabalho identifica o projeto. Os tempos, quantidades e metas abaixo orientam os primeiros testes.

## A viagem do jogador

Você começa à deriva numa jangada de quatro fundações, com um gancho e um barril passando ao alcance. O primeiro ganho de espaço precisa ser visível: onde antes cabiam só os seus pés, agora cabem um purificador, uma grelha e o primeiro baú. A ilha no horizonte passa a importar quando tem algo que o mar não oferece.

| Etapa | O que o jogador faz | O que muda na partida |
|---|---|---|
| À deriva | Pesca tábuas, folhas, plástico e barris. Transforma folhas em corda, fabrica um copo e alimenta o purificador com madeira. | A sede cria a primeira escolha entre gastar madeira para beber ou guardar para construir. |
| Casa flutuante | Amplia o piso, pesca, cozinha, guarda excedentes e fabrica uma lança. Ouve um ataque, localiza a borda ameaçada e repara o dano. | A jangada passa a ser um lugar para morar e proteger. O ataque tem aviso e dá tempo de reagir. |
| Primeira ilha | Usa remo e âncora, desembarca e mergulha junto ao recife. Traz material para melhorar ferramentas e uma peça necessária à propulsão. | O jogador já consegue escolher onde parar. A coleta na ilha financia a próxima travessia. |
| Navegação | Constrói vela, amplia o convés em altura, instala estações, monta e abastece um motor. | A direção do vento e a reserva de combustível dão motivos para planejar a rota. |
| Segundo destino e Farol | Um segundo ponto de exploração fornece a pista de navegação. O jogador localiza o Farol e chega nele com a própria embarcação. | O Farol encerra a primeira campanha proposta. A partida continua aberta para construir e explorar. |

**Sobrevivência e recuperação.** Fome e sede caem em ritmos ajustáveis. A interface avisa antes do dano à vida. Para os primeiros testes solo, a proposta é reaparecer na jangada com um gancho básico, preservar as construções e permitir recuperar parte da carga perdida. Testar também perder o único purificador, cair longe da jangada e deixar uma ilha passar. Cada situação precisa ter uma saída jogável.

## Controles e apresentação

Jogo em primeira pessoa e na horizontal. O polegar esquerdo move o personagem. O direito arrasta para olhar. O gancho tem um botão próprio e assistência de mira leve, ajustável. Na área do botão, segurar carrega a força, arrastar ajusta a mira e soltar lança. Depois do impacto, o mesmo botão recolhe. Garantir que o polegar direito consiga corrigir a mira sem um terceiro dedo. Testar recolhimento por toque e por pressão contínua com jogadores reais. Oferecer ajuste de sensibilidade, tamanho dos botões e intensidade do balanço da câmera.

Ao construir, a peça aparece em tamanho real na borda visada, com indicação de encaixe por cor e símbolo. Girar e confirmar são ações distintas. O custo aparece junto da peça e só é debitado ao confirmar uma posição válida. A barra rápida mantém as ferramentas à mão. Inventário, receitas e baús usam uma tela própria, com seleção por toque.

A água muda do turquesa raso ao azul profundo. A espuma contorna a jangada e as pedras. Madeira, plástico e barris devem ter silhuetas diferentes à distância de arremesso. Preparar três vistas de referência para o próprio jogo: meio-dia no convés, chegada à ilha ao pôr do sol e mergulho perto do recife. O respingo indica onde o gancho caiu, o estalo da madeira aponta o lado atacado e sinais visuais equivalentes permitem jogar sem som.

## Decisões de engenharia propostas

- **Motor.** Unity 6 em uma versão LTS, C# e Universal Render Pipeline (URP). Fixar a versão do editor e dos pacotes ao começar a produção. Comparar Vulkan e OpenGL ES 3 na mesma cena, resolução, brilho e aparelho. Escolher a configuração pelo resultado visual, estabilidade e tempo de quadro.
- **Jangada e oceano.** Manter cada peça em coordenadas locais de uma grade e mover a jangada como um conjunto. Começar com balanço visual leve. Usar ondas simplificadas para alinhar detritos e superfície. Testar reembarque, escadas e colisões junto à costa antes de ampliar o catálogo de peças.
- **Mundo.** Ilhas desenhadas à mão entram por setores. Guardar a identidade e o estado de cada ilha visitada para que os recursos e a posição da jangada sobrevivam à saída do app. Reciclar detritos distantes e reduzir detalhes no horizonte.
- **Progresso.** Manter o estado serializável separado das cenas Unity. Identificadores estáveis para itens, receitas e peças. Salvar posição, inventário, construção, estações em uso e estado do mundo após ações importantes e ao pausar. Escrever uma versão nova, validar e então substituir a anterior. Ao retomar, a fome, a sede e as máquinas usam tempo de jogo.
- **Cooperativo.** O primeiro ensaio de toque pode ser solo. Se jogar com amigos for requisito de lançamento, incluir dois celulares já no protótipo seguinte: o anfitrião valida a coleta de um barril, paga o custo de uma peça uma vez e recupera o mundo após uma desconexão. Definir capacidade e infraestrutura depois desse ensaio.


## Marcos de produção e testes de aceite

| Marco | Entrega futura | Como decidir se passou |
|---|---|---|
| 1 · Mar, toque e desempenho | APK técnico com mar, iluminação, jangada de 4 e de 100 pisos, gancho e detritos. Duas configurações gráficas. | Em aparelho físico definido como mínimo, medir sessões de 20 minutos. Alvo de 30 FPS, pelo menos 95% dos quadros em até 35 ms e queda de desempenho inferior a 20% entre início e fim em condições iguais. Registrar memória, temperatura quando disponível e travadas. Ajustar primeiro reflexos, sombras e resolução da água. |
| 2 · Primeiro dia no mar | Trecho de 15 minutos com direção de arte representativa, sons do gancho e do tubarão, construção, água, comida, uma ilha e retorno. | Dar o aparelho a cinco jogadores novos. Meta inicial de quatro conseguirem, sem explicação verbal, recolher dez itens, fabricar purificador e lança, adicionar quatro pisos, reagir ao ataque e pisar na ilha. Observar onde erraram. Se o tempo apertar, ajustar recursos e ritmo antes de tornar o tutorial mais longo. |
| 3 · Viagem completa | Segunda ilha, propulsão, progressão até o Farol, exploração continuada e salvamento versionado. | Uma partida nova chega ao destino usando recursos obtidos no mundo. Reabrir durante uma travessia, depois de construir e durante o uso de uma estação. Conferir inventário, jangada, fome, sede e progresso. Interromper uma gravação e recuperar o último estado íntegro. |
| 4 · Beta Android | Perfis de qualidade, controles ajustáveis, clareza ao sol e à noite, revisão de áudio e estabilidade. | Repetir o percurso em aparelhos físicos de entrada e intermediários escolhidos, incluindo GPUs diferentes quando disponíveis. Comparar Vulkan/OpenGL ES, retomar após bloqueio de tela e concluir sessões longas com jangada grande. Registrar falhas por modelo e aprovar o perfil mínimo. |

## Decisões em aberto

1. **Aparelho mínimo real.** Arthur indica o celular disponível para o primeiro teste. O aparelho de teste e o mínimo anunciado podem ser diferentes. As metas de desempenho ainda precisam de medição.
2. **Cooperativo no lançamento.** Recomendação conjunta para o planejamento inicial: solo offline na primeira versão e estado do mundo separado da cena. Se o cooperativo for indispensável para Arthur, antecipar o ensaio em dois celulares antes de fechar inventário, construção e save.
3. **Escopo e prazo de produção.** O Farol, os dois primeiros destinos e a regra de recuperação são propostas de design. Estimar duração e quantidade final de ilhas, receitas e modelos após medir o custo real do primeiro trecho, incluindo animação, som e testes em aparelho.

**Contribuição da Claude.** A revisão trouxe o botão dedicado com mira assistida, os perfis de qualidade com meta térmica, o estado do mundo independente da cena e o Farol como destino. Também propôs os objetivos observáveis do teste de 15 minutos. A consolidação detalha os controles, o percurso, os casos de recuperação, a medição por quadro e a decisão sobre o cooperativo.

**Referência técnica.** [Configurações de Android no Unity](https://docs.unity3d.com/Manual/class-PlayerSettingsAndroid.html).
