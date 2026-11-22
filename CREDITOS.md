# CREDITOS.md — de onde vem cada coisa do jogo

Todo arquivo que **não foi feito por nós** (modelo 3D, textura, som, música, fonte, código) entra aqui **antes** de ser usado no jogo. Sem linha aqui, o arquivo não entra.

## Regra de licenças (seção 4.11 do plano)

| Pode usar | Como |
|---|---|
| **CC0** (domínio público) | Livre. Ex.: Kenney, Quaternius, Poly Pizza filtrado por CC0, Freesound filtrado por CC0. Anotar mesmo assim. |
| **CC-BY** | Pode, **dando crédito** no jogo (tela de créditos) e aqui. |
| **OFL** (fontes) | Pode. Ex.: Lilita One, Nunito. Guardar a licença junto da fonte. |
| **MIT, Apache 2.0, BSD** (código) | Pode, guardando o aviso de licença. |
| Pacotes da Unity (Unity Asset Store com licença padrão, pacotes oficiais) | Pode, dentro da licença da Unity. Pacote **pago** só com aprovação do Arthur. |
| Gerador 3D/imagem/som com IA | Só com **licença comercial clara**, avaliada caso a caso e anotada aqui. |

| **Não pode** | Por quê |
|---|---|
| Qualquer coisa do **Raft** (nome, logo, personagens, sons, arte) | Regra do projeto (AGENTS.md). |
| Licenças **NC** (não comercial) ou **ND** (sem alterações) | O jogo vai ser vendido e tudo passa pelo nosso shader e paleta. |
| Modelos/sons tirados de outros jogos, ou sem licença conhecida | Risco de direito autoral. |

## Tabela de créditos

| Arquivo no projeto | O que é | Origem (link) | Autor | Licença | Alterado? |
|---|---|---|---|---|---|
| `Jogo/Assets/_Projeto/Modelos/Kenney/survival-kit/` | Modelos 3D low-poly (Survival Kit 2.0): barris, colchonete, balde, fogueira, peixe, tábuas, pedras, ferramentas, lona | https://kenney.nl/assets/survival-kit | Kenney (kenney.nl) | CC0 1.0 | Sim: shader Jogo/Toon, escala e combinação nas estações |
| `Jogo/Assets/_Projeto/Modelos/Kenney/pirate-kit/` | Modelos 3D low-poly (Pirate Kit): barril, caixote, garrafa, mastro, bandeira, palmeiras, pedras com areia, remo | https://kenney.nl/assets/pirate-kit | Kenney (kenney.nl) | CC0 1.0 | Sim: shader Jogo/Toon e escala |
| `Jogo/Assets/_Projeto/Modelos/Kenney/nature-kit/` | Modelos 3D low-poly (Nature Kit): arbustos, capim, flores, pedras grandes, folhas | https://kenney.nl/assets/nature-kit | Kenney (kenney.nl) | CC0 1.0 | Sim: shader Jogo/Toon e escala |
| `Jogo/Assets/_Projeto/Modelos/Kenney/food-kit/` | Modelos 3D low-poly (Food Kit): peixe, carne crua e assada, coco, copo | https://kenney.nl/assets/food-kit | Kenney (kenney.nl) | CC0 1.0 | Sim: shader Jogo/Toon e escala |

Itens da própria Unity usados hoje (cobertos pela licença do Unity, não precisam de linha acima): pipeline URP, fonte `LegacyRuntime.ttf` da interface atual, cena e arquivos do modelo "3D URP".

## Como registrar um asset novo

1. Confira a licença na página de origem e salve um print ou cópia do texto da licença em `Arte/Fontes/licencas/`.
2. Acrescente uma linha na tabela acima (caminho no projeto, origem com link, autor, licença, se foi alterado).
3. Se a licença for CC-BY, acrescente também o crédito na tela de créditos do jogo (C2-08).
