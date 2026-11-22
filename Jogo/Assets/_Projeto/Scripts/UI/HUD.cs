using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Jogo.UI
{
    /// <summary>
    /// Interface do jogo (feita para celular Android, tela deitada), montada por código
    /// no estilo sobrevivência: madeira, pergaminho e ícones. Barras de vida/fome/sede,
    /// avisos, lista do que foi coletado, controles de toque, barra de ferramentas,
    /// mochila, construção e pausa.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private InteracaoJogador interacao;
        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private FerramentasJogador ferramentas;
        [SerializeField] private ConstrutorJogador construtor;
        [SerializeField] private Tubarao tubarao;
        [SerializeField] private FlutuacaoJangada flutuacao;

        private enum Estilo { Madeira, Musgo, Perigo }

        private static readonly Vector2 Meio = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 CimaEsquerda = new Vector2(0f, 1f);
        private static readonly Vector2 CimaDireita = new Vector2(1f, 1f);
        private static readonly Vector2 CimaMeio = new Vector2(0.5f, 1f);
        private static readonly Vector2 BaixoEsquerda = new Vector2(0f, 0f);
        private static readonly Vector2 BaixoDireita = new Vector2(1f, 0f);
        private static readonly Vector2 BaixoMeio = new Vector2(0.5f, 0f);

        private Font fonte;
        private RectTransform raiz;

        // Status
        private Image barraVida, barraFome, barraSede;
        private Text valorVida, valorFome, valorSede;

        // Lixo zero por quadro (C0-12): só troca texto e sprite quando o valor muda.
        private int numeroVida = int.MinValue, numeroFome = int.MinValue, numeroSede = int.MinValue;
        private string ultimaFerramenta;
        private string ultimaDirecaoAlerta;
        private string direcaoFrente, direcaoAtras, direcaoDireita, direcaoEsquerda;
        private bool? ultimaAncora;
        private readonly List<string> ferramentasVisiveis = new List<string>();
        private Sprite circuloEscolhido, circuloNormal, cartaoEscolhido, cartaoNormal;
        private Image iconeVida, iconeFome, iconeSede;

        // Centro e avisos
        private GameObject caixaInteracao;
        private Text textoInteracao;
        private CanvasGroup grupoAviso;
        private Text textoAviso;
        private GameObject faixaAlerta;
        private Text textoAlerta;

        // Botões
        private Image anelForca;
        private Image iconePrincipal;
        private Text rotuloPrincipal;
        private GameObject brilhoUsar;
        private Image iconeAncora;
        private Text rotuloAncora;
        private RectTransform barraFerramentas;
        private readonly Dictionary<string, Image> espacosFerramenta = new Dictionary<string, Image>();

        // Painéis
        private GameObject painelConstrucao, painelMochila, painelMenu;
        private Text textoCusto;
        private readonly Dictionary<string, Image> cartoes = new Dictionary<string, Image>();
        private RectTransform gradeItens, listaReceitas;

        // Lista de coletas
        private RectTransform areaColetas;
        private readonly List<Coleta> coletas = new List<Coleta>();

        private readonly Queue<string> avisos = new Queue<string>();
        private float tempoAviso;

        private class Coleta
        {
            public string id;
            public int quantidade;
            public float tempo;
            public GameObject objeto;
            public CanvasGroup grupo;
            public Text texto;
        }

        // ---------- Ciclo ----------

        private void Awake()
        {
            Entrada.Bloqueado = false; // pode ter ficado ligado se a cena foi recarregada com um painel aberto
            direcaoFrente = Textos.T("hud.frente");
            direcaoAtras = Textos.T("hud.atras");
            direcaoDireita = Textos.T("hud.direita");
            direcaoEsquerda = Textos.T("hud.esquerda");
            fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (pesca == null && jogador != null) pesca = jogador.GetComponent<PescaJogador>();
            if (ferramentas == null && jogador != null) ferramentas = jogador.GetComponent<FerramentasJogador>();

            CriarEventSystem();
            CriarCanvas();
            CriarControles();
            CriarBarraFerramentas();
            CriarStatus();
            CriarBotoesTopo();
            CriarCentro();
            CriarListaColetas();
            CriarPainelConstrucao();
            CriarPainelMochila();
            CriarPainelMenu();
        }

        private void Start()
        {
            Partida partida = Partida.Instancia;
            partida.Mensagem += MostrarAviso;
            partida.Coletou += MostrarColeta;
            partida.Inventario.Mudou += AoMudarInventario;
        }

        private void OnDestroy()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            partida.Mensagem -= MostrarAviso;
            partida.Coletou -= MostrarColeta;
            partida.Inventario.Mudou -= AoMudarInventario;
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;

            AtualizarStatus(partida.Estado);
            AtualizarAcoes();
            AtualizarFerramentas();
            AtualizarAlerta();
            AtualizarAvisos();
            AtualizarColetas();
            AtualizarMochilaSeMudou();
            if (painelConstrucao.activeSelf) AtualizarConstrucao();
#if UNITY_EDITOR
            Atalhos();
#endif
        }

        // ---------- Montagem: base ----------

        private void CriarEventSystem()
        {
            if (EventSystem.current != null) return;
            var objeto = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            objeto.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private void CriarCanvas()
        {
            var objeto = new GameObject("Interface", typeof(RectTransform));
            objeto.transform.SetParent(transform, false);
            var canvas = objeto.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var escala = objeto.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 1f; // celular deitado: segue a altura, sobra largura nas telas compridas
            objeto.AddComponent<GraphicRaycaster>();

            // Tudo fica dentro da área segura (longe do entalhe da câmera).
            raiz = Novo("Area segura", objeto.transform, Meio, Vector2.zero, Vector2.zero);
            raiz.anchorMin = Vector2.zero;
            raiz.anchorMax = Vector2.one;
            raiz.gameObject.AddComponent<AreaSegura>();
        }

        // ---------- Montagem: controles de toque ----------

        private void CriarControles()
        {
            // Área de olhar (metade direita), atrás dos botões.
            RectTransform area = Novo("Area de olhar", raiz, Meio, Vector2.zero, Vector2.zero);
            area.anchorMin = new Vector2(0.4f, 0f);
            area.anchorMax = Vector2.one;
            area.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            ControlesToque.Olhar = area.gameObject.AddComponent<AreaOlhar>();

            // Joystick
            Image fundo = Imagem("Joystick", raiz, BaixoEsquerda, new Vector2(260f, 250f), new Vector2(300f, 300f),
                EstiloUI.Circulo(new Color(0.1f, 0.06f, 0.03f, 0.3f), new Color(1f, 0.95f, 0.84f, 0.55f), 6), Color.white, true);
            Image pino = Imagem("Pino", fundo.transform, Meio, Vector2.zero, new Vector2(130f, 130f),
                EstiloUI.Circulo(new Color(1f, 0.95f, 0.84f, 0.85f), EstiloUI.MadeiraBorda, 8), Color.white);
            ControlesToque.Joystick = fundo.gameObject.AddComponent<JoystickVirtual>();
            ControlesToque.Joystick.Configurar(pino.rectTransform, 150f);

            // Botão principal: faz a ação da ferramenta na mão (gancho, pescar, atacar).
            ControlesToque.Gancho = BotaoAcao("Principal", new Vector2(-220f, 230f), 240f, "gancho", Textos.T("hud.gancho"), out Image botaoPrincipal, out iconePrincipal, out rotuloPrincipal);
            anelForca = Imagem("Forca", botaoPrincipal.transform, Meio, Vector2.zero, new Vector2(240f, 240f),
                EstiloUI.Circulo(Color.clear, EstiloUI.Ouro, 14), Color.white);
            anelForca.type = Image.Type.Filled;
            anelForca.fillMethod = Image.FillMethod.Radial360;
            anelForca.fillOrigin = (int)Image.Origin360.Top;
            anelForca.fillClockwise = true;
            anelForca.fillAmount = 0f;

            ControlesToque.Interagir = BotaoAcao("Usar", new Vector2(-480f, 160f), 160f, "mao", Textos.T("hud.usar"), out Image botaoUsar, out _, out _);
            brilhoUsar = Imagem("Brilho", botaoUsar.transform, Meio, Vector2.zero, new Vector2(176f, 176f),
                EstiloUI.Circulo(Color.clear, EstiloUI.Ouro, 10), Color.white).gameObject;
            brilhoUsar.transform.SetAsFirstSibling();

            ControlesToque.Pular = BotaoAcao("Pular", new Vector2(-440f, 390f), 140f, "seta", Textos.T("hud.pular"), out _, out _, out _);
            ControlesToque.Atacar = null; // a lança agora é uma ferramenta da barra
        }

        private BotaoToque BotaoAcao(string nome, Vector2 posicao, float tamanho, string icone, string rotulo, out Image imagem, out Image imagemIcone, out Text texto)
        {
            imagem = Imagem(nome, raiz, BaixoDireita, posicao, new Vector2(tamanho, tamanho),
                EstiloUI.Circulo(new Color(0.12f, 0.07f, 0.04f, 0.6f), new Color(1f, 0.95f, 0.84f, 0.9f), 7), Color.white, true);
            imagemIcone = Imagem("Icone", imagem.transform, Meio, new Vector2(0f, tamanho * 0.1f), Vector2.one * tamanho * 0.45f,
                EstiloUI.Icone(icone), EstiloUI.Creme);
            texto = Texto("Rotulo", imagem.transform, Meio, new Vector2(0f, -tamanho * 0.27f), new Vector2(tamanho, 40f),
                rotulo, Mathf.RoundToInt(Mathf.Clamp(tamanho * 0.13f, 18f, 30f)), TextAnchor.MiddleCenter, EstiloUI.Creme);
            return imagem.gameObject.AddComponent<BotaoToque>();
        }

        private void CriarBarraFerramentas()
        {
            // Acima do botão principal: um espaço por ferramenta que o jogador tem.
            barraFerramentas = Novo("Ferramentas", raiz, BaixoDireita, new Vector2(-220f, 470f), new Vector2(360f, 110f));
            foreach (string id in FerramentasJogador.Todas)
            {
                string ferramenta = id;
                Image espaco = Imagem("Espaco " + id, barraFerramentas, Meio, Vector2.zero, new Vector2(100f, 100f),
                    EstiloUI.Circulo(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 6), Color.white, true);
                var botao = espaco.gameObject.AddComponent<Button>();
                botao.targetGraphic = espaco;
                botao.colors = CoresBotao();
                botao.onClick.AddListener(() => ferramentas.Selecionar(ferramenta));
                Imagem("Icone", espaco.transform, Meio, Vector2.zero, new Vector2(56f, 56f), EstiloUI.Icone(id), EstiloUI.Creme);
                espacosFerramenta[id] = espaco;
            }
        }

        // ---------- Montagem: status ----------

        private void CriarStatus()
        {
            Image painel = Imagem("Status", raiz, CimaEsquerda, new Vector2(235f, -105f), new Vector2(430f, 170f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda), Color.white);
            Transform t = painel.transform;
            iconeVida = LinhaStatus(t, 48f, "coracao", EstiloUI.CorVida, out barraVida, out valorVida);
            iconeFome = LinhaStatus(t, 0f, "comida", EstiloUI.CorFome, out barraFome, out valorFome);
            iconeSede = LinhaStatus(t, -48f, "gota", EstiloUI.CorSede, out barraSede, out valorSede);
        }

        private Image LinhaStatus(Transform pai, float y, string icone, Color cor, out Image barra, out Text valor)
        {
            Image imagemIcone = Imagem("Icone", pai, new Vector2(0f, 0.5f), new Vector2(45f, y), new Vector2(40f, 40f), EstiloUI.Icone(icone), cor);
            Image fundo = Imagem("Barra", pai, new Vector2(0f, 0.5f), new Vector2(232f, y), new Vector2(300f, 30f),
                EstiloUI.Painel(new Color(0f, 0f, 0f, 0.55f), new Color(0.08f, 0.05f, 0.02f, 1f), 10, 3), Color.white);
            barra = Imagem("Preenchimento", fundo.transform, Meio, Vector2.zero, Vector2.zero,
                EstiloUI.Painel(Color.white, Color.white, 8, 0), cor);
            RectTransform rect = barra.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(4f, 4f);
            rect.offsetMax = new Vector2(-4f, -4f);
            valor = Texto("Valor", pai, new Vector2(0f, 0.5f), new Vector2(395f, y), new Vector2(50f, 36f), Textos.F("hud.numero", 100), 22, TextAnchor.MiddleRight, EstiloUI.Creme);
            return imagemIcone;
        }

        // ---------- Montagem: botões do topo ----------

        private void CriarBotoesTopo()
        {
            BotaoRedondo("Menu", new Vector2(-75f, -75f), "menu", Textos.T("hud.pausa"), AlternarMenu, out _, out _);
            BotaoRedondo("Ancora", new Vector2(-200f, -75f), "ancora", Textos.T("hud.ancora"), AlternarAncora, out iconeAncora, out rotuloAncora);
            BotaoRedondo("Construir", new Vector2(-325f, -75f), "martelo", Textos.T("hud.construir"), AlternarConstrucao, out _, out _);
            BotaoRedondo("Mochila", new Vector2(-450f, -75f), "mochila", Textos.T("hud.mochila"), AlternarMochila, out _, out _);

#if UNITY_EDITOR
            Texto("Ajuda editor", raiz, BaixoMeio, new Vector2(0f, 22f), new Vector2(1500f, 36f),
                Textos.T("hud.ajuda_editor"),
                18, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.6f), false);
#endif
        }

        private void BotaoRedondo(string nome, Vector2 posicao, string icone, string rotulo, UnityAction acao, out Image imagemIcone, out Text texto)
        {
            Image imagem = Imagem(nome, raiz, CimaDireita, posicao, new Vector2(112f, 112f),
                EstiloUI.Circulo(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 7), Color.white, true);
            var botao = imagem.gameObject.AddComponent<Button>();
            botao.targetGraphic = imagem;
            botao.colors = CoresBotao();
            botao.onClick.AddListener(acao);
            imagemIcone = Imagem("Icone", imagem.transform, Meio, new Vector2(0f, 10f), new Vector2(54f, 54f), EstiloUI.Icone(icone), EstiloUI.Creme);
            texto = Texto("Rotulo", imagem.transform, Meio, new Vector2(0f, -32f), new Vector2(112f, 26f), rotulo, 16, TextAnchor.MiddleCenter, EstiloUI.Creme);
        }

        // ---------- Montagem: centro e avisos ----------

        private void CriarCentro()
        {
            Imagem("Mira", raiz, Meio, Vector2.zero, new Vector2(12f, 12f), EstiloUI.Circulo(EstiloUI.Creme, EstiloUI.Contorno, 2), Color.white);

            Image interacaoFundo = Imagem("Interacao", raiz, Meio, new Vector2(0f, -110f), new Vector2(720f, 66f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.Ouro, 22, 3), Color.white);
            Imagem("Icone", interacaoFundo.transform, new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(40f, 40f), EstiloUI.Icone("mao"), EstiloUI.Ouro);
            textoInteracao = Texto("Texto", interacaoFundo.transform, Meio, new Vector2(20f, 0f), new Vector2(640f, 60f), "", 28, TextAnchor.MiddleCenter, EstiloUI.Creme);
            caixaInteracao = interacaoFundo.gameObject;
            caixaInteracao.SetActive(false);

            Image aviso = Imagem("Aviso", raiz, CimaMeio, new Vector2(0f, -205f), new Vector2(760f, 70f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 22, 3), Color.white);
            textoAviso = Texto("Texto", aviso.transform, Meio, Vector2.zero, new Vector2(740f, 64f), "", 30, TextAnchor.MiddleCenter, EstiloUI.Creme);
            grupoAviso = aviso.gameObject.AddComponent<CanvasGroup>();
            grupoAviso.alpha = 0f;
            grupoAviso.blocksRaycasts = false;

            Image alerta = Imagem("Alerta", raiz, CimaMeio, new Vector2(-120f, -110f), new Vector2(780f, 80f),
                EstiloUI.Painel(new Color(0.55f, 0.1f, 0.08f, 0.95f), EstiloUI.Ouro, 22, 4), Color.white);
            Imagem("Icone", alerta.transform, new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(50f, 50f), EstiloUI.Icone("alerta"), EstiloUI.Ouro);
            textoAlerta = Texto("Texto", alerta.transform, Meio, new Vector2(25f, 0f), new Vector2(700f, 70f), "", 30, TextAnchor.MiddleCenter, EstiloUI.Creme);
            faixaAlerta = alerta.gameObject;
            faixaAlerta.SetActive(false);
        }

        private void CriarListaColetas()
        {
            areaColetas = Novo("Coletas", raiz, new Vector2(1f, 0.5f), new Vector2(-180f, 150f), new Vector2(330f, 400f));
        }

        // ---------- Montagem: construção ----------

        private void CriarPainelConstrucao()
        {
            // Fica entre o joystick e os botões de ação, sem cobrir nenhum dos dois.
            Image painel = Imagem("Construcao", raiz, BaixoMeio, new Vector2(-95f, 140f), new Vector2(860f, 250f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda), Color.white, true);
            Transform t = painel.transform;

            Texto("Titulo", t, CimaMeio, new Vector2(-110f, -28f), new Vector2(600f, 40f), Textos.T("hud.construir"), 26, TextAnchor.MiddleCenter, EstiloUI.Ouro);

            // Cartões em uma faixa que rola para os lados.
            CriarRolagem(t, new Vector2(-110f, -5f), new Vector2(610f, 145f), false, out RectTransform faixa);
            float x = 0f;
            foreach (OpcaoConstrucao opcao in ConstrutorJogador.Opcoes)
            {
                Cartao(faixa, opcao, new Vector2(x + 75f, -72f));
                x += 158f;
            }
            faixa.sizeDelta = new Vector2(x, 145f);

            textoCusto = Texto("Custo", t, BaixoMeio, new Vector2(-110f, 26f), new Vector2(620f, 34f), "", 21, TextAnchor.MiddleCenter, EstiloUI.Creme);
            Botao("Confirmar", t, Meio, new Vector2(315f, 38f), new Vector2(180f, 88f), Textos.T("hud.construir"), () => construtor.Confirmar(), Estilo.Musgo, 24);
            Botao("Sair", t, Meio, new Vector2(315f, -62f), new Vector2(180f, 62f), Textos.T("hud.sair"), AlternarConstrucao, Estilo.Perigo, 24);

            painelConstrucao = painel.gameObject;
            painelConstrucao.SetActive(false);
        }

        private void Cartao(Transform pai, OpcaoConstrucao opcao, Vector2 posicao)
        {
            Image cartao = Imagem(opcao.nome, pai, CimaEsquerda, posicao, new Vector2(148f, 136f),
                EstiloUI.Painel(EstiloUI.Pergaminho, EstiloUI.MadeiraBorda, 16, 4), Color.white, true);
            var botao = cartao.gameObject.AddComponent<Button>();
            botao.targetGraphic = cartao;
            botao.colors = CoresBotao();
            string id = opcao.id;
            botao.onClick.AddListener(() => construtor.Escolher(id));

            Image chip = Imagem("Chip", cartao.transform, Meio, new Vector2(0f, 16f), new Vector2(76f, 76f),
                EstiloUI.Circulo(new Color(0.24f, 0.16f, 0.1f, 1f), new Color(0.12f, 0.07f, 0.04f, 1f), 6), Color.white);
            Imagem("Icone", chip.transform, Meio, Vector2.zero, new Vector2(50f, 50f), EstiloUI.Icone(opcao.id), EstiloUI.Creme);
            Texto("Nome", cartao.transform, Meio, new Vector2(0f, -46f), new Vector2(144f, 34f), opcao.nome, 20, TextAnchor.MiddleCenter, EstiloUI.TextoEscuro, true, false);
            cartoes[opcao.id] = cartao;
        }

        // ---------- Montagem: mochila ----------

        private void CriarPainelMochila()
        {
            // Abaixo da fileira de botões do topo, para não encostar neles.
            Image painel = Imagem("Mochila", raiz, Meio, new Vector2(0f, -55f), new Vector2(1540f, 860f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 24, 6), Color.white, true);
            Transform t = painel.transform;

            Imagem("Icone", t, CimaMeio, new Vector2(-110f, -45f), new Vector2(54f, 54f), EstiloUI.Icone("mochila"), EstiloUI.Ouro);
            Texto("Titulo", t, CimaMeio, new Vector2(20f, -45f), new Vector2(300f, 60f), Textos.T("hud.mochila"), 40, TextAnchor.MiddleCenter, EstiloUI.Ouro);
            BotaoFechar(t, AlternarMochila);

            Image esquerda = Imagem("Itens", t, Meio, new Vector2(-375f, -38f), new Vector2(720f, 720f),
                EstiloUI.Painel(EstiloUI.Pergaminho, EstiloUI.MadeiraBorda, 18, 4), Color.white);
            Texto("Cabecalho", esquerda.transform, CimaMeio, new Vector2(0f, -32f), new Vector2(600f, 44f), Textos.T("hud.itens"), 28, TextAnchor.MiddleCenter, EstiloUI.TextoEscuro, true, false);
            CriarRolagem(esquerda.transform, new Vector2(0f, -30f), new Vector2(700f, 640f), true, out gradeItens);

            Image direita = Imagem("Fabricar", t, Meio, new Vector2(375f, -38f), new Vector2(720f, 720f),
                EstiloUI.Painel(EstiloUI.Pergaminho, EstiloUI.MadeiraBorda, 18, 4), Color.white);
            Texto("Cabecalho", direita.transform, CimaMeio, new Vector2(0f, -32f), new Vector2(600f, 44f), Textos.T("hud.fabricar"), 28, TextAnchor.MiddleCenter, EstiloUI.TextoEscuro, true, false);
            CriarRolagem(direita.transform, new Vector2(0f, -30f), new Vector2(700f, 640f), true, out listaReceitas);

            painelMochila = painel.gameObject;
            painelMochila.SetActive(false);
        }

        /// <summary>Área com rolagem (arrastar com o dedo). O conteúdo começa no canto de cima à esquerda.</summary>
        private void CriarRolagem(Transform pai, Vector2 posicao, Vector2 tamanho, bool vertical, out RectTransform conteudo)
        {
            RectTransform vista = Novo("Rolagem", pai, Meio, posicao, tamanho);
            vista.gameObject.AddComponent<RectMask2D>();
            var fundo = vista.gameObject.AddComponent<Image>();
            fundo.color = new Color(0f, 0f, 0f, 0f); // recebe o arrastar do dedo

            conteudo = Novo("Conteudo", vista, CimaEsquerda, Vector2.zero, tamanho);
            conteudo.pivot = new Vector2(0f, 1f);
            conteudo.anchoredPosition = Vector2.zero;

            var rolagem = vista.gameObject.AddComponent<ScrollRect>();
            rolagem.content = conteudo;
            rolagem.viewport = vista;
            rolagem.horizontal = !vertical;
            rolagem.vertical = vertical;
            rolagem.movementType = ScrollRect.MovementType.Elastic;
            rolagem.scrollSensitivity = 30f;
        }

        // ---------- Montagem: pausa ----------

        private void CriarPainelMenu()
        {
            Image painel = Imagem("Pausa", raiz, Meio, Vector2.zero, new Vector2(640f, 540f),
                EstiloUI.Painel(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 24, 6), Color.white, true);
            Transform t = painel.transform;
            Texto("Titulo", t, CimaMeio, new Vector2(0f, -60f), new Vector2(500f, 60f), Textos.T("hud.pausa"), 44, TextAnchor.MiddleCenter, EstiloUI.Ouro);
            Botao("Continuar", t, Meio, new Vector2(0f, 60f), new Vector2(420f, 90f), Textos.T("hud.continuar"), AlternarMenu, Estilo.Musgo, 30);
            Botao("Salvar", t, Meio, new Vector2(0f, -45f), new Vector2(420f, 90f), Textos.T("hud.salvar"), () =>
            {
                Partida.Instancia.Salvar();
                Partida.Instancia.Avisar(Textos.T("aviso.jogo_salvo"));
            }, Estilo.Madeira, 30);
            Botao("Novo", t, Meio, new Vector2(0f, -150f), new Vector2(420f, 90f), Textos.T("hud.novo_jogo"), () => Partida.Instancia.NovoJogo(), Estilo.Perigo, 30);
            Texto("Aviso", t, Meio, new Vector2(0f, -215f), new Vector2(560f, 30f), Textos.T("hud.apagar_progresso"), 18, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.84f, 0.6f), false);
            painelMenu = painel.gameObject;
            painelMenu.SetActive(false);
        }

        private void BotaoFechar(Transform pai, UnityAction acao)
        {
            Image imagem = Imagem("Fechar", pai, CimaDireita, new Vector2(-55f, -55f), new Vector2(80f, 80f),
                EstiloUI.Circulo(EstiloUI.Perigo, EstiloUI.Creme, 5), Color.white, true);
            var botao = imagem.gameObject.AddComponent<Button>();
            botao.targetGraphic = imagem;
            botao.colors = CoresBotao();
            botao.onClick.AddListener(acao);
            Imagem("Icone", imagem.transform, Meio, Vector2.zero, new Vector2(40f, 40f), EstiloUI.Icone("fechar"), EstiloUI.Creme);
        }

        // ---------- Painéis ----------

        public bool MochilaAberta => painelMochila.activeSelf;
        public bool ConstrucaoAberta => painelConstrucao.activeSelf;

        public void AlternarMochila()
        {
            bool abrir = !painelMochila.activeSelf;
            FecharPaineis();
            painelMochila.SetActive(abrir);
            if (abrir) AtualizarMochila();
            AtualizarBloqueio();
        }

        public void AlternarConstrucao()
        {
            bool abrir = !painelConstrucao.activeSelf;
            FecharPaineis();
            painelConstrucao.SetActive(abrir);
            construtor.Ativar(abrir);
            AtualizarBloqueio();
        }

        private void AlternarMenu()
        {
            bool abrir = !painelMenu.activeSelf;
            FecharPaineis();
            painelMenu.SetActive(abrir);
            AtualizarBloqueio();
        }

        private void AlternarAncora() => Partida.Instancia.Ancorar(!flutuacao.Ancorada);

        private void FecharPaineis()
        {
            painelMochila.SetActive(false);
            painelMenu.SetActive(false);
            painelConstrucao.SetActive(false);
            construtor.Ativar(false);
        }

        private void AtualizarBloqueio()
        {
            // Construindo, o jogador continua andando e mirando; com mochila ou pausa abertas, fica parado.
            Entrada.Bloqueado = painelMochila.activeSelf || painelMenu.activeSelf;
        }

        // ---------- Mochila ----------
        // Cada célula de item e cada linha de receita é criada uma vez e depois só atualizada
        // (C0-17: antes a mochila inteira era destruída e montada de novo a cada mudança).

        private sealed class CelulaMochila
        {
            public RectTransform caixa;
            public Text quantidade;
            public int quantidadeMostrada;
        }

        private sealed class LinhaMochila
        {
            public ReceitaDefinicao receita;
            public Text ingredientes;
            public Button botao;
            public Image fundoBotao;
            public string textoMostrado;
            public bool podeMostrado;
            public bool pintado; // o botão já recebeu a cor certa pelo menos uma vez
        }

        private readonly Dictionary<string, CelulaMochila> celulasMochila = new Dictionary<string, CelulaMochila>();
        private readonly List<LinhaMochila> linhasReceita = new List<LinhaMochila>();
        private readonly List<PilhaItem> itensMochila = new List<PilhaItem>();
        private readonly List<string> idsSumidos = new List<string>();
        private readonly System.Text.StringBuilder montador = new System.Text.StringBuilder(256);
        private GameObject textoMochilaVazia;
        private Sprite botaoMusgo, botaoMadeira;
        private bool mochilaSuja;

        private static readonly System.Comparison<PilhaItem> PorNome =
            (a, b) => string.Compare(BancoItens.Nome(a.id), BancoItens.Nome(b.id), System.StringComparison.CurrentCulture);

        private void AoMudarInventario()
        {
            // Fabricar tira vários ingredientes de uma vez: junta tudo numa atualização só (no Update).
            mochilaSuja = true;
        }

        private void AtualizarMochilaSeMudou()
        {
            if (!mochilaSuja || !painelMochila.activeSelf) return;
            mochilaSuja = false;
            AtualizarMochila();
        }

        private void AtualizarMochila()
        {
            mochilaSuja = false;
            Inventario inventario = Partida.Instancia.Inventario;

            // Itens em grade (3 colunas), em ordem de nome.
            itensMochila.Clear();
            itensMochila.AddRange(inventario.ParaSalvar());
            itensMochila.Sort(PorNome);

            // Tira as células de itens que acabaram.
            idsSumidos.Clear();
            foreach (KeyValuePair<string, CelulaMochila> par in celulasMochila)
            {
                if (inventario.Quantidade(par.Key) <= 0) idsSumidos.Add(par.Key);
            }
            foreach (string id in idsSumidos)
            {
                Destroy(celulasMochila[id].caixa.gameObject);
                celulasMochila.Remove(id);
            }

            for (int i = 0; i < itensMochila.Count; i++)
            {
                PilhaItem pilha = itensMochila[i];
                if (!celulasMochila.TryGetValue(pilha.id, out CelulaMochila celula))
                {
                    celula = CriarCelulaItem(pilha.id);
                    celulasMochila[pilha.id] = celula;
                }
                if (celula.quantidadeMostrada != pilha.quantidade)
                {
                    celula.quantidadeMostrada = pilha.quantidade;
                    celula.quantidade.text = Textos.F("hud.quantidade", pilha.quantidade);
                }
                celula.caixa.anchoredPosition = new Vector2(120f + (i % 3) * 230f, -66f - (i / 3) * 124f);
            }

            if (textoMochilaVazia == null)
            {
                textoMochilaVazia = Texto("Vazio", gradeItens, CimaEsquerda, new Vector2(350f, -60f), new Vector2(600f, 50f), Textos.T("hud.vazia"), 26,
                    TextAnchor.MiddleCenter, new Color(0.25f, 0.15f, 0.08f, 0.6f), true, false).gameObject;
            }
            textoMochilaVazia.SetActive(itensMochila.Count == 0);
            int linhas = Mathf.Max(1, (itensMochila.Count + 2) / 3);
            gradeItens.sizeDelta = new Vector2(700f, Mathf.Max(640f, linhas * 124f + 20f));

            // Receitas: as linhas são criadas na primeira vez; depois só os ingredientes e o botão mudam.
            if (linhasReceita.Count == 0)
            {
                int indice = 0;
                foreach (ReceitaDefinicao receita in BancoItens.Receitas)
                {
                    linhasReceita.Add(CriarLinhaReceita(receita, new Vector2(350f, -66f - indice * 124f)));
                    indice++;
                }
                listaReceitas.sizeDelta = new Vector2(700f, Mathf.Max(640f, indice * 124f + 20f));
            }
            foreach (LinhaMochila linha in linhasReceita) AtualizarLinhaReceita(linha, inventario);
        }

        private CelulaMochila CriarCelulaItem(string id)
        {
            ItemDefinicao item = BancoItens.Item(id);
            Image celula = Imagem("Item", gradeItens, CimaEsquerda, Vector2.zero, new Vector2(216f, 118f),
                EstiloUI.Painel(EstiloUI.PergaminhoEscuro, new Color(0.6f, 0.44f, 0.27f, 1f), 14, 3), Color.white);
            Transform t = celula.transform;
            ChipItem(t, Meio, new Vector2(-60f, 12f), 72f, item);
            Texto("Nome", t, Meio, new Vector2(48f, 26f), new Vector2(116f, 50f), BancoItens.Nome(id), 19, TextAnchor.MiddleLeft, EstiloUI.TextoEscuro, true, false);
            Text quantidade = Texto("Quantidade", t, Meio, new Vector2(48f, -8f), new Vector2(116f, 34f), "", 26, TextAnchor.MiddleLeft, EstiloUI.TextoEscuro, true, false);

            if (item != null && item.Consumivel)
            {
                Botao("Usar", t, Meio, new Vector2(0f, -38f), new Vector2(196f, 36f), item.sede > item.fome ? Textos.T("hud.beber") : Textos.T("hud.comer"),
                    () => Partida.Instancia.UsarItem(id), Estilo.Musgo, 20);
            }
            return new CelulaMochila { caixa = celula.rectTransform, quantidade = quantidade, quantidadeMostrada = int.MinValue };
        }

        private LinhaMochila CriarLinhaReceita(ReceitaDefinicao receita, Vector2 posicao)
        {
            ItemDefinicao resultado = BancoItens.Item(receita.resultado);
            Image linha = Imagem("Receita", listaReceitas, CimaEsquerda, posicao, new Vector2(680f, 118f),
                EstiloUI.Painel(EstiloUI.PergaminhoEscuro, new Color(0.6f, 0.44f, 0.27f, 1f), 14, 3), Color.white);
            Transform t = linha.transform;
            ChipItem(t, new Vector2(0f, 0.5f), new Vector2(62f, 0f), 84f, resultado);
            Texto("Nome", t, new Vector2(0f, 0.5f), new Vector2(290f, 22f), new Vector2(360f, 40f), BancoItens.Nome(receita.resultado), 26, TextAnchor.MiddleLeft, EstiloUI.TextoEscuro, true, false);

            Text texto = Texto("Ingredientes", t, new Vector2(0f, 0.5f), new Vector2(290f, -20f), new Vector2(360f, 40f), "", 18, TextAnchor.MiddleLeft, EstiloUI.TextoEscuro, false, false);
            texto.supportRichText = true;

            Button botao = Botao("Fazer", t, new Vector2(1f, 0.5f), new Vector2(-90f, 0f), new Vector2(150f, 74f), Textos.T("hud.fazer"),
                () => Partida.Instancia.Fabricar(receita), Estilo.Madeira, 24);
            return new LinhaMochila { receita = receita, ingredientes = texto, botao = botao, fundoBotao = (Image)botao.targetGraphic };
        }

        private void AtualizarLinhaReceita(LinhaMochila linha, Inventario inventario)
        {
            montador.Clear();
            Ingrediente[] ingredientes = linha.receita.ingredientes;
            for (int i = 0; i < ingredientes.Length; i++)
            {
                Ingrediente ingrediente = ingredientes[i];
                if (i > 0) montador.Append("   ");
                montador.Append(inventario.Tem(ingrediente.id, ingrediente.quantidade) ? "<color=#2f6b1f>" : "<color=#9b2a1e>");
                montador.Append(Textos.F("hud.ingrediente", ingrediente.quantidade,
                    BancoItens.Nome(ingrediente.id), inventario.Quantidade(ingrediente.id)));
                montador.Append("</color>");
            }
            string texto = montador.ToString();
            if (texto != linha.textoMostrado)
            {
                linha.textoMostrado = texto;
                linha.ingredientes.text = texto;
            }

            bool pode = inventario.TemIngredientes(linha.receita);
            if (!linha.pintado || pode != linha.podeMostrado)
            {
                linha.pintado = true;
                linha.podeMostrado = pode;
                linha.botao.interactable = pode;
                if (botaoMusgo == null)
                {
                    botaoMusgo = EstiloUI.Painel(EstiloUI.Musgo, EstiloUI.Contorno, 14, 4);
                    botaoMadeira = EstiloUI.Painel(EstiloUI.Madeira, EstiloUI.Contorno, 14, 4);
                }
                linha.fundoBotao.sprite = pode ? botaoMusgo : botaoMadeira;
            }
        }

        // ---------- Atualizações ----------

        private void AtualizarStatus(EstadoJogo estado)
        {
            float aviso = Balanceamento.Atual.avisoAbaixoDe;
            Encher(barraVida, valorVida, ref numeroVida, iconeVida, estado.vida, EstiloUI.CorVida, aviso);
            Encher(barraFome, valorFome, ref numeroFome, iconeFome, estado.fome, EstiloUI.CorFome, aviso);
            Encher(barraSede, valorSede, ref numeroSede, iconeSede, estado.sede, EstiloUI.CorSede, aviso);
        }

        private static void Encher(Image barra, Text valor, ref int numeroMostrado, Image icone, float quantidade, Color cor, float aviso)
        {
            float fracao = Mathf.Clamp01(quantidade / 100f);
            barra.rectTransform.anchorMax = new Vector2(Mathf.Max(fracao, 0.001f), 1f);
            barra.enabled = fracao > 0.01f;
            int numero = Mathf.CeilToInt(Mathf.Max(0f, quantidade));
            if (numero != numeroMostrado)
            {
                numeroMostrado = numero;
                valor.text = Textos.F("hud.numero", numero); // só quando muda (ToString cria texto novo)
            }

            // Abaixo do aviso: a barra e o ícone pulsam.
            bool critico = quantidade < aviso;
            float pulso = critico ? 0.5f + 0.5f * Mathf.Sin(Time.time * 8f) : 0f;
            barra.color = Color.Lerp(cor, Color.white, pulso * 0.5f);
            icone.color = Color.Lerp(cor, Color.white, pulso * 0.6f);
            icone.rectTransform.localScale = Vector3.one * (1f + pulso * 0.15f);
        }

        private void AtualizarAcoes()
        {
            string rotulo = interacao.Rotulo;
            caixaInteracao.SetActive(rotulo != null);
            if (rotulo != null) textoInteracao.text = rotulo;
            brilhoUsar.SetActive(rotulo != null);

            // O botão principal mostra a ferramenta na mão.
            string ferramenta = ferramentas != null ? ferramentas.Selecionada : "gancho";
            if (ferramenta != ultimaFerramenta)
            {
                ultimaFerramenta = ferramenta;
                iconePrincipal.sprite = EstiloUI.Icone(ferramenta);
                rotuloPrincipal.text = ferramenta == "vara" ? Textos.T("hud.pescar") : ferramenta == "lanca" ? Textos.T("hud.atacar") : Textos.T("hud.gancho");
            }

            if (pesca != null && pesca.Fisgado)
            {
                // Peixe mordeu: anel vermelho piscando, toque agora!
                anelForca.fillAmount = 1f;
                anelForca.color = Mathf.Repeat(Time.time, 0.25f) < 0.125f ? new Color(1f, 0.3f, 0.25f) : Color.white;
            }
            else
            {
                anelForca.color = Color.white;
                float forca = gancho.Carregando ? gancho.Forca : pesca != null && pesca.Carregando ? pesca.Forca : 0f;
                anelForca.fillAmount = forca;
            }

            bool ancorada = flutuacao.Ancorada;
            iconeAncora.color = ancorada ? EstiloUI.Ouro : EstiloUI.Creme;
            if (ultimaAncora != ancorada)
            {
                ultimaAncora = ancorada;
                rotuloAncora.text = ancorada ? Textos.T("hud.ancorado") : Textos.T("hud.ancora");
            }
            rotuloAncora.color = ancorada ? EstiloUI.Ouro : EstiloUI.Creme;
        }

        private void AtualizarFerramentas()
        {
            if (ferramentas == null) return;

            // Só aparecem as ferramentas que o jogador tem; com só o gancho, a barra some.
            List<string> visiveis = ferramentasVisiveis;
            visiveis.Clear();
            if (circuloEscolhido == null)
            {
                circuloEscolhido = EstiloUI.Circulo(EstiloUI.MadeiraEscura, EstiloUI.Ouro, 9);
                circuloNormal = EstiloUI.Circulo(EstiloUI.MadeiraEscura, EstiloUI.MadeiraBorda, 6);
            }
            foreach (string id in FerramentasJogador.Todas)
            {
                if (ferramentas.Disponivel(id)) visiveis.Add(id);
            }
            bool mostrar = visiveis.Count > 1 && !painelConstrucao.activeSelf;
            barraFerramentas.gameObject.SetActive(mostrar);
            if (!mostrar) return;

            float inicio = -(visiveis.Count - 1) * 55f;
            foreach (KeyValuePair<string, Image> par in espacosFerramenta)
            {
                int indice = visiveis.IndexOf(par.Key);
                par.Value.gameObject.SetActive(indice >= 0);
                if (indice < 0) continue;
                par.Value.rectTransform.anchoredPosition = new Vector2(inicio + indice * 110f, 0f);
                bool escolhida = par.Key == ferramentas.Selecionada;
                par.Value.sprite = escolhida ? circuloEscolhido : circuloNormal;
            }
        }

        private void AtualizarAlerta()
        {
            bool alerta = tubarao != null && tubarao.MordendoJangada;
            faixaAlerta.SetActive(alerta);
            if (!alerta)
            {
                ultimaDirecaoAlerta = null;
                return;
            }
            string direcao = DirecaoRelativa(tubarao.transform.position);
            if (direcao != ultimaDirecaoAlerta)
            {
                ultimaDirecaoAlerta = direcao;
                textoAlerta.text = Textos.F("hud.alerta_tubarao", direcao);
            }
            float pulso = 1f + 0.04f * Mathf.Sin(Time.time * 10f);
            faixaAlerta.transform.localScale = new Vector3(pulso, pulso, 1f);
        }

        private void AtualizarConstrucao()
        {
            textoCusto.text = construtor.TextoCusto;
            if (cartaoEscolhido == null)
            {
                cartaoEscolhido = EstiloUI.Painel(EstiloUI.Pergaminho, EstiloUI.Ouro, 16, 7);
                cartaoNormal = EstiloUI.Painel(EstiloUI.Pergaminho, EstiloUI.MadeiraBorda, 16, 4);
            }
            foreach (KeyValuePair<string, Image> par in cartoes)
            {
                bool escolhido = par.Key == construtor.Opcao;
                par.Value.sprite = escolhido ? cartaoEscolhido : cartaoNormal;
            }
        }

        private void MostrarAviso(string texto)
        {
            avisos.Enqueue(texto);
            while (avisos.Count > 4) avisos.Dequeue();
        }

        private void AtualizarAvisos()
        {
            tempoAviso -= Time.deltaTime;
            if (tempoAviso <= 0f && avisos.Count > 0)
            {
                textoAviso.text = avisos.Dequeue();
                tempoAviso = avisos.Count > 1 ? 1.4f : 2.4f;
            }
            grupoAviso.alpha = Mathf.Clamp01(tempoAviso / 0.35f);
        }

        private void MostrarColeta(string id, int quantidade)
        {
            // Junta com uma entrada igual que ainda está na tela.
            Coleta existente = coletas.Find(c => c.id == id && c.tempo > 0.5f);
            if (existente != null)
            {
                existente.quantidade += quantidade;
                existente.tempo = 3f;
                existente.texto.text = Textos.F("hud.coleta", existente.quantidade, BancoItens.Nome(id));
                return;
            }

            ItemDefinicao item = BancoItens.Item(id);
            Image fundo = Imagem("Coleta", areaColetas, CimaMeio, Vector2.zero, new Vector2(320f, 62f),
                EstiloUI.Painel(new Color(0.2f, 0.13f, 0.08f, 0.85f), EstiloUI.MadeiraBorda, 18, 3), Color.white);
            if (item != null)
            {
                Imagem("Icone", fundo.transform, new Vector2(0f, 0.5f), new Vector2(38f, 0f), new Vector2(44f, 44f), EstiloUI.IconeDoItem(item), item.cor);
            }
            Text texto = Texto("Texto", fundo.transform, Meio, new Vector2(28f, 0f), new Vector2(250f, 56f), Textos.F("hud.coleta", quantidade, BancoItens.Nome(id)), 26, TextAnchor.MiddleLeft, EstiloUI.Creme);
            var grupo = fundo.gameObject.AddComponent<CanvasGroup>();
            grupo.blocksRaycasts = false;

            coletas.Insert(0, new Coleta { id = id, quantidade = quantidade, tempo = 3f, objeto = fundo.gameObject, grupo = grupo, texto = texto });
            while (coletas.Count > 5)
            {
                Destroy(coletas[coletas.Count - 1].objeto);
                coletas.RemoveAt(coletas.Count - 1);
            }
        }

        private void AtualizarColetas()
        {
            for (int i = coletas.Count - 1; i >= 0; i--)
            {
                Coleta coleta = coletas[i];
                coleta.tempo -= Time.deltaTime;
                if (coleta.tempo <= 0f)
                {
                    Destroy(coleta.objeto);
                    coletas.RemoveAt(i);
                }
            }
            for (int i = 0; i < coletas.Count; i++)
            {
                var rect = (RectTransform)coletas[i].objeto.transform;
                Vector2 alvo = new Vector2(0f, -40f - i * 70f);
                rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, alvo, 1f - Mathf.Exp(-14f * Time.deltaTime));
                coletas[i].grupo.alpha = Mathf.Clamp01(coletas[i].tempo / 0.5f);
            }
        }

#if UNITY_EDITOR
        private void Atalhos()
        {
            Keyboard teclado = Keyboard.current;
            if (teclado == null) return;
            if (teclado.tabKey.wasPressedThisFrame || teclado.iKey.wasPressedThisFrame) AlternarMochila();
            if (teclado.bKey.wasPressedThisFrame) AlternarConstrucao();
            if (teclado.escapeKey.wasPressedThisFrame) AlternarMenu();
            if (teclado.gKey.wasPressedThisFrame) AlternarAncora();

            KeyControl[] numeros = { teclado.digit1Key, teclado.digit2Key, teclado.digit3Key, teclado.digit4Key,
                teclado.digit5Key, teclado.digit6Key, teclado.digit7Key, teclado.digit8Key };
            for (int i = 0; i < numeros.Length; i++)
            {
                if (!numeros[i].wasPressedThisFrame) continue;
                if (construtor.Ativo)
                {
                    if (i < ConstrutorJogador.Opcoes.Length) construtor.Escolher(ConstrutorJogador.Opcoes[i].id);
                }
                else if (i < FerramentasJogador.Todas.Length && ferramentas != null)
                {
                    ferramentas.Selecionar(FerramentasJogador.Todas[i]);
                }
            }
            if (construtor.Ativo && (teclado.enterKey.wasPressedThisFrame || teclado.rKey.wasPressedThisFrame)) construtor.Confirmar();
        }
#endif

        private string DirecaoRelativa(Vector3 ponto)
        {
            Vector3 frente = jogador.Cabeca.forward;
            frente.y = 0f;
            Vector3 paraPonto = ponto - jogador.Cabeca.position;
            paraPonto.y = 0f;
            float angulo = Vector3.SignedAngle(frente, paraPonto, Vector3.up);
            if (Mathf.Abs(angulo) < 45f) return direcaoFrente;
            if (Mathf.Abs(angulo) > 135f) return direcaoAtras;
            return angulo > 0f ? direcaoDireita : direcaoEsquerda;
        }

        // ---------- Ajudantes ----------

        private RectTransform Novo(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho)
        {
            var objeto = new GameObject(nome, typeof(RectTransform));
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = ancora;
            rect.anchorMax = ancora;
            rect.pivot = Meio;
            rect.anchoredPosition = posicao;
            rect.sizeDelta = tamanho;
            return rect;
        }

        private Image Imagem(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho, Sprite sprite, Color cor, bool recebeToque = false)
        {
            RectTransform rect = Novo(nome, pai, ancora, posicao, tamanho);
            var imagem = rect.gameObject.AddComponent<Image>();
            imagem.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) imagem.type = Image.Type.Sliced;
            imagem.color = cor;
            imagem.raycastTarget = recebeToque;
            return imagem;
        }

        private Text Texto(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho, string conteudo, int tamanhoFonte,
            TextAnchor alinhamento, Color cor, bool negrito = true, bool contorno = true)
        {
            RectTransform rect = Novo(nome, pai, ancora, posicao, tamanho);
            var texto = rect.gameObject.AddComponent<Text>();
            texto.font = fonte;
            texto.text = conteudo;
            texto.fontSize = tamanhoFonte;
            texto.fontStyle = negrito ? FontStyle.Bold : FontStyle.Normal;
            texto.alignment = alinhamento;
            texto.color = cor;
            texto.raycastTarget = false;
            texto.horizontalOverflow = HorizontalWrapMode.Wrap;
            texto.verticalOverflow = VerticalWrapMode.Overflow;
            if (contorno)
            {
                var borda = rect.gameObject.AddComponent<Outline>();
                borda.effectColor = EstiloUI.Contorno;
                borda.effectDistance = new Vector2(2f, -2f);
            }
            return texto;
        }

        private Button Botao(string nome, Transform pai, Vector2 ancora, Vector2 posicao, Vector2 tamanho, string rotulo, UnityAction acao, Estilo estilo, int tamanhoFonte)
        {
            Color fundo = estilo == Estilo.Musgo ? EstiloUI.Musgo : estilo == Estilo.Perigo ? EstiloUI.Perigo : EstiloUI.Madeira;
            Image imagem = Imagem(nome, pai, ancora, posicao, tamanho, EstiloUI.Painel(fundo, EstiloUI.Contorno, 14, 4), Color.white, true);
            var botao = imagem.gameObject.AddComponent<Button>();
            botao.targetGraphic = imagem;
            botao.colors = CoresBotao();
            if (acao != null) botao.onClick.AddListener(acao);
            Texto("Rotulo", imagem.transform, Meio, Vector2.zero, tamanho, rotulo, tamanhoFonte, TextAnchor.MiddleCenter, EstiloUI.Creme);
            return botao;
        }

        /// <summary>Ícone do item sobre um círculo escuro, para itens claros aparecerem no pergaminho.</summary>
        private void ChipItem(Transform pai, Vector2 ancora, Vector2 posicao, float tamanho, ItemDefinicao item)
        {
            Image fundo = Imagem("Chip", pai, ancora, posicao, new Vector2(tamanho, tamanho),
                EstiloUI.Circulo(new Color(0.24f, 0.16f, 0.1f, 1f), new Color(0.12f, 0.07f, 0.04f, 1f), 6), Color.white);
            if (item != null)
            {
                Color cor = item.forma == FormaItem.Estacao ? EstiloUI.Creme : item.cor;
                Imagem("Icone", fundo.transform, Meio, Vector2.zero, Vector2.one * tamanho * 0.68f, EstiloUI.IconeDoItem(item), cor);
            }
        }

        private static ColorBlock CoresBotao()
        {
            ColorBlock cores = ColorBlock.defaultColorBlock;
            cores.normalColor = Color.white;
            cores.highlightedColor = new Color(1f, 0.96f, 0.88f);
            cores.pressedColor = new Color(0.72f, 0.66f, 0.6f);
            cores.selectedColor = Color.white;
            cores.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.75f);
            cores.fadeDuration = 0.06f;
            return cores;
        }

        private static void Limpar(Transform pai)
        {
            for (int i = pai.childCount - 1; i >= 0; i--) Destroy(pai.GetChild(i).gameObject);
        }
    }
}
