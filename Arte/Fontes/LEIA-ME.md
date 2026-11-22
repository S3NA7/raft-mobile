# Arte/Fontes — arquivos-fonte da arte

Aqui ficam os **arquivos de origem** da arte (o que gera o que vai para dentro do Unity). Fica fora de `Jogo/Assets` de propósito: o Unity não importa nada daqui, então não pesa no projeto nem no APK.

| Pasta | O que guardar |
|---|---|
| `blender/` | Modelos `.blend` e os scripts Python que o terminal usa para gerar modelos no Blender (seção 4.11). |
| `svg/` | Ícones de interface desenhados em SVG (seção 4.13), antes de virar PNG. |
| `texturas/` | Scripts que geram as texturas pintadas (Python com Pillow ou shader de bake, seção 4.5) e as imagens-fonte em alta resolução. |
| `audio/` | Projetos e gravações originais de sons e músicas (antes de cortar e comprimir). |
| `licencas/` | Cópia do texto de licença de cada asset de terceiros listado no `CREDITOS.md`. |

Regras:
- O que vai para o jogo (FBX, PNG, OGG...) fica em `Jogo/Assets/_Projeto/...`. Aqui fica só a **fonte** para dar para refazer.
- Todo asset de terceiros também é anotado no `CREDITOS.md` da raiz, com licença.
- Arquivos muito grandes (`.blend` pesado, gravações): avisar no `NOTAS.md`; se o repositório começar a pesar, passar para Git LFS.
