using System.Collections.Generic;
using Jogo.Construcao;
using Jogo.Core;
using Jogo.Inimigos;
using Jogo.Itens;
using Jogo.Jogador;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Jogo.UI
{
    /// <summary>HUD náutica: montagem fixa, conteúdo dinâmico e as mesmas ações do jogo.</summary>
    public partial class HUD : MonoBehaviour
    {
        [SerializeField] private JogadorControle jogador;
        [SerializeField] private InteracaoJogador interacao;
        [SerializeField] private GanchoJogador gancho;
        [SerializeField] private PescaJogador pesca;
        [SerializeField] private FerramentasJogador ferramentas;
        [SerializeField] private ConstrutorJogador construtor;
        [SerializeField] private Tubarao tubarao;
        [SerializeField] private FlutuacaoJangada flutuacao;

        private static readonly Vector2 Meio = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 CimaEsquerda = new Vector2(0f, 1f);
        private static readonly Vector2 CimaDireita = new Vector2(1f, 1f);
        private static readonly Vector2 CimaMeio = new Vector2(0.5f, 1f);
        private static readonly Vector2 BaixoEsquerda = Vector2.zero;
        private static readonly Vector2 BaixoDireita = new Vector2(1f, 0f);
        private static readonly Vector2 BaixoMeio = new Vector2(0.5f, 0f);

        private RectTransform raiz, dinamico, barraFerramentas;
        private Canvas canvasRaiz;
        private Image fundoBarra, slotConstruir, slotMochila, slotAncora, iconeAncora;
        private readonly Dictionary<string, Image> espacosFerramenta = new Dictionary<string, Image>();
        private int mascaraFerramentas = -1;
        private string ultimaFerramenta;
        private bool? ultimaAncora;
        private bool ultimoModoConstrucao;
        private Image iconePrincipal, carga, realceUsar;
        private TextMeshProUGUI rotuloPrincipal;
        private Image caixaInteracao, faixaAlerta;
        private TextMeshProUGUI textoInteracao, textoAlerta, textoAviso;
        private CanvasGroup grupoAviso;
        private string ultimaInteracao, ultimaDirecaoAlerta;
        private string direcaoFrente, direcaoAtras, direcaoDireita, direcaoEsquerda;
        private readonly Queue<string> avisos = new Queue<string>(5);
        private float tempoAviso;
        private Partida partidaLigada;
        private TransicaoPainelUI painelConstrucao, painelMochila, painelMenu;
        private GameObject bloqueioModal;
        private bool bloqueioAnterior;

        private sealed class Status
        {
            public Image barra, icone;
            public TextMeshProUGUI numero;
            public Color cor;
            public float exibido = -1f;
            public int ultimoNumero = -1;
        }
        private Status vida, fome, sede;

        private void Awake()
        {
            Entrada.Bloqueado = false;
            direcaoFrente = Textos.T("hud.frente");
            direcaoAtras = Textos.T("hud.atras");
            direcaoDireita = Textos.T("hud.direita");
            direcaoEsquerda = Textos.T("hud.esquerda");
            if (pesca == null && jogador != null) pesca = jogador.GetComponent<PescaJogador>();
            if (ferramentas == null && jogador != null) ferramentas = jogador.GetComponent<FerramentasJogador>();
            CriarCanvas();
            CriarControles();
            CriarBarraFerramentas();
            CriarStatus();
            CriarNivel();
            CriarCalor(); // E4: termômetro
            CriarOxigenio(); // E8: fôlego no mergulho
            CriarCentro();
            CriarBussola();
            CriarAlvoVida();
            CriarColetas();
            // Os modais ficam acima de todos os controles e efeitos, no Canvas dinâmico.
            Image bloqueio = Imagem("Bloqueio dos paineis", dinamico, Meio, Vector2.zero, Vector2.zero, null, TemaUI.Sombra, true);
            Esticar(bloqueio.rectTransform);
            bloqueioModal = bloqueio.gameObject;
            bloqueioModal.SetActive(false);
            CriarPainelConstrucao();
            CriarPainelMochila();
            CriarPainelMenu();
            CriarPainelDiario();
            CriarPainelFinal(); // E12: tela do resgate
        }

        private void Start()
        {
            partidaLigada = Partida.Instancia;
            IniciarBussola();
            IniciarNivel();
            if (partidaLigada == null) return;
            partidaLigada.Mensagem += MostrarAviso;
            partidaLigada.Coletou += MostrarColeta;
            partidaLigada.Inventario.Mudou += AoMudarInventario;
            AtualizarFerramentas();
        }

        private void OnDestroy()
        {
            DesligarNivel();
            if (partidaLigada != null)
            {
                partidaLigada.Mensagem -= MostrarAviso;
                partidaLigada.Coletou -= MostrarColeta;
                partidaLigada.Inventario.Mudou -= AoMudarInventario;
            }
            ControlesToque.CancelarGestos();
            Entrada.Bloqueado = false;
        }

        private void Update()
        {
            Partida partida = Partida.Instancia;
            if (partida == null) return;
            AtualizarStatus(vida, partida.Estado.vida);
            AtualizarStatus(fome, partida.Estado.fome);
            AtualizarStatus(sede, partida.Estado.sede);
            AtualizarNivel();
            AtualizarCalor();
            AtualizarOxigenio();
            AtualizarFinal();
            AtualizarAcoes();
            AtualizarFerramentas();
            AtualizarAlerta();
            AtualizarAlvoVida();
            AtualizarBussola();
            AtualizarAvisos();
            AtualizarColetas();
            if (MochilaAberta && mochilaSuja) AtualizarMochila();
            if (ConstrucaoAberta) AtualizarConstrucao();
            // M4-02: voltando do segundo plano, o jogo continua pausado com o menu aberto (o jogador escolhe continuar).
            if (PausaJogo.MenuRetomadaPendente)
            {
                if (!FinalAberto && !painelMenu.Visivel) { FecharPaineis(); painelMenu.Mostrar(true); }
                PausaJogo.ConfirmarMenuRetomada();
            }
            AtualizarBloqueio();
#if UNITY_EDITOR
            Atalhos();
#endif
        }

        private void CriarCanvas()
        {
            if (EventSystem.current == null)
            {
                var sistema = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                sistema.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            RectTransform objeto = Novo("Interface", transform, Meio, Vector2.zero, Vector2.zero);
            canvasRaiz = objeto.gameObject.AddComponent<Canvas>();
            canvasRaiz.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasRaiz.sortingOrder = 10;
            var escala = objeto.gameObject.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 1f;
            objeto.gameObject.AddComponent<GraphicRaycaster>();
            raiz = Novo("Area segura", objeto, Meio, Vector2.zero, Vector2.zero);
            Esticar(raiz);
            raiz.gameObject.AddComponent<AreaSegura>();
            dinamico = Novo("Conteudo dinamico", raiz, Meio, Vector2.zero, Vector2.zero);
            Esticar(dinamico);
            // Canvas filho: isola reconstruções, mas herda a câmera do fotógrafo e a área segura.
            dinamico.gameObject.AddComponent<Canvas>().overrideSorting = false;
            dinamico.gameObject.AddComponent<GraphicRaycaster>();
        }

        private void CriarControles()
        {
            Image area = Imagem("Area de olhar", raiz, Meio, Vector2.zero, Vector2.zero, null, Color.clear, true);
            area.rectTransform.anchorMin = new Vector2(0.4f, 0f);
            area.rectTransform.anchorMax = Vector2.one;
            area.transform.SetAsFirstSibling();
            ControlesToque.Olhar = area.gameObject.AddComponent<AreaOlhar>();

            Image fundo = Placa("Joystick", dinamico, BaixoEsquerda, new Vector2(210f, 205f), new Vector2(250f, 250f), Superficie.JoystickBase, true);
            fundo.color = Transparencia(Color.white, 0.48f);
            Image pino = Placa("Pino", fundo.transform, Meio, Vector2.zero, new Vector2(100f, 100f), Superficie.JoystickPino);
            pino.color = Transparencia(Color.white, 0.72f);
            ControlesToque.Joystick = fundo.gameObject.AddComponent<JoystickVirtual>();
            ControlesToque.Joystick.Configurar(pino.rectTransform, 92f);

            ControlesToque.Gancho = BotaoAcao("Principal", new Vector2(-150f, 180f), 196f, "gancho", true, out Image principal);
            iconePrincipal = principal.transform.Find("Icone").GetComponent<Image>();
            rotuloPrincipal = Texto("Rotulo", principal.transform, Meio, new Vector2(0f, -60f), new Vector2(168f, 32f), Textos.T("hud.gancho"), 24, TemaUI.TextoEscuro, true, TextAlignmentOptions.Center, false);
            // Carga em barra fina: preserva a informação sem reintroduzir um círculo procedural.
            Image trilho = Placa("Trilho da carga", dinamico, BaixoDireita, new Vector2(-150f, 65f), new Vector2(140f, 12f), Superficie.Trilho);
            carga = Placa("Carga", trilho.transform, BaixoEsquerda, Vector2.zero, new Vector2(140f, 12f), Superficie.Preenchimento);
            carga.rectTransform.pivot = BaixoEsquerda;
            carga.color = TemaUI.Latao;
            ControlesToque.Interagir = BotaoAcao("Usar", new Vector2(-340f, 125f), 128f, "mao", false, out Image usar);
            realceUsar = Placa("Disponivel", dinamico, BaixoDireita, new Vector2(-340f, 48f), new Vector2(54f, 6f), Superficie.Preenchimento);
            realceUsar.color = TemaUI.Latao;
            ControlesToque.Pular = BotaoAcao("Pular", new Vector2(-325f, 305f), 116f, "seta", false, out _);
            ControlesToque.Atacar = null;
            BotaoIcone("Pausa", raiz, CimaDireita, new Vector2(-60f, -57f), 70f, "menu", AlternarMenu, Superficie.Madeira);
            dinamico.SetAsLastSibling();
        }

        private BotaoToque BotaoAcao(string nome, Vector2 posicao, float tamanho, string icone, bool principal, out Image imagem)
        {
            imagem = Placa(nome, raiz, BaixoDireita, posicao, Vector2.one * tamanho, principal ? Superficie.Latao : Superficie.Madeira, true, true);
            Icone("Icone", imagem.transform, Meio, principal ? new Vector2(0f, 15f) : Vector2.zero, tamanho * 0.57f, icone,
                principal ? TemaUI.TextoEscuro : TemaUI.TextoClaro);
            imagem.gameObject.AddComponent<RespostaBotaoUI>();
            return imagem.gameObject.AddComponent<BotaoToque>();
        }

        private void CriarBarraFerramentas()
        {
            fundoBarra = Placa("Barra de itens", raiz, BaixoMeio, new Vector2(0f, 90f), new Vector2(680f, 116f), Superficie.Painel, false, true);
            barraFerramentas = fundoBarra.rectTransform;
            foreach (string id in FerramentasJogador.Todas)
            {
                string ferramenta = id;
                Image slot = BotaoIcone("Ferramenta " + id, barraFerramentas, Meio, Vector2.zero, 92f, id, () => SelecionarFerramenta(ferramenta), Superficie.Slot);
                espacosFerramenta[id] = slot;
            }
            slotConstruir = BotaoIcone("Construir", barraFerramentas, Meio, Vector2.zero, 92f, "martelo", AlternarConstrucao, Superficie.Slot);
            slotAncora = BotaoIcone("Ancora", barraFerramentas, Meio, Vector2.zero, 92f, "ancora", AlternarAncora, Superficie.Slot);
            iconeAncora = slotAncora.transform.Find("Icone").GetComponent<Image>();
            slotMochila = BotaoIcone("Mochila", barraFerramentas, Meio, Vector2.zero, 92f, "mochila", AlternarMochila, Superficie.Slot);
            // Reticências indicam o acesso ao restante dos itens, sem rótulo textual.
            slotMochila.transform.Find("Icone").gameObject.SetActive(false);
            Texto("Mais", slotMochila.transform, Meio, new Vector2(0f, 9f), new Vector2(80f, 62f), "\u2026", 48, TemaUI.TextoClaro);
            dinamico.SetAsLastSibling();
        }

        private void SelecionarFerramenta(string id)
        {
            if (Entrada.Bloqueado) return;
            if (ConstrucaoAberta) AlternarConstrucao();
            if (ferramentas != null) ferramentas.Selecionar(id);
        }

        private void AtualizarFerramentas()
        {
            // A âncora só aparece com a estação na jangada: sem ela a barra se reorganiza (sem buraco).
            Partida partidaBarra = Partida.Instancia;
            bool temAncora = partidaBarra != null && partidaBarra.Jangada != null && partidaBarra.Jangada.TemAncora;
            int mascara = temAncora ? 1 << 30 : 0, total = temAncora ? 3 : 2;
            for (int i = 0; i < FerramentasJogador.Todas.Length; i++)
                if (ferramentas != null ? ferramentas.Disponivel(FerramentasJogador.Todas[i]) : i == 0) { mascara |= 1 << i; total++; }
            if (mascara != mascaraFerramentas)
            {
                mascaraFerramentas = mascara;
                float x = -(total - 1) * 51f;
                for (int i = 0; i < FerramentasJogador.Todas.Length; i++)
                {
                    Image slot = espacosFerramenta[FerramentasJogador.Todas[i]];
                    bool mostrar = (mascara & (1 << i)) != 0;
                    slot.gameObject.SetActive(mostrar);
                    if (!mostrar) continue;
                    slot.rectTransform.anchoredPosition = new Vector2(x, 0f);
                    x += 102f;
                }
                slotConstruir.rectTransform.anchoredPosition = new Vector2(x, 0f);
                slotAncora.gameObject.SetActive(temAncora);
                if (temAncora) slotAncora.rectTransform.anchoredPosition = new Vector2(x + 102f, 0f);
                slotMochila.rectTransform.anchoredPosition = new Vector2(x + (temAncora ? 204f : 102f), 0f);
                barraFerramentas.sizeDelta = new Vector2(total * 102f + 20f, 116f);
            }
            string selecionada = ferramentas != null ? ferramentas.Selecionada : "gancho";
            if (ultimaFerramenta == selecionada && ultimoModoConstrucao == ConstrucaoAberta) return;
            ultimaFerramenta = selecionada;
            ultimoModoConstrucao = ConstrucaoAberta;
            foreach (KeyValuePair<string, Image> par in espacosFerramenta)
                EstiloUI.Aplicar(par.Value, par.Key == selecionada && !ConstrucaoAberta ? Superficie.SlotSelecionado : Superficie.Slot);
            EstiloUI.Aplicar(slotConstruir, ConstrucaoAberta ? Superficie.SlotSelecionado : Superficie.Slot);
            iconePrincipal.sprite = EstiloUI.Icone(selecionada);
            rotuloPrincipal.text = selecionada == "vara" ? Textos.T("hud.pescar") : selecionada == "lanca" ? Textos.T("hud.atacar") : Textos.T("hud.gancho");
        }

        private void CriarStatus()
        {
            // Placa de madeira escura atrás do status: os números ficam legíveis contra o céu claro.
            Image placa = Placa("Status fundo", raiz, CimaEsquerda, new Vector2(196f, -93f), new Vector2(352f, 140f), Superficie.Painel);
            placa.color = new Color(1f, 1f, 1f, 0.82f);
            vida = CriarLinhaStatus(-52f, "coracao", TemaUI.BarraVida);
            fome = CriarLinhaStatus(-93f, "comida", TemaUI.BarraFome);
            sede = CriarLinhaStatus(-134f, "gota", TemaUI.BarraSede);
        }

        private Status CriarLinhaStatus(float y, string icone, Color cor)
        {
            Image moldura = Placa("Status", raiz, CimaEsquerda, new Vector2(183f, y), new Vector2(228f, 14f), Superficie.Trilho);
            Image preenchimento = Placa("Preenchimento", dinamico, CimaEsquerda, new Vector2(71f, y), new Vector2(224f, 10f), Superficie.Preenchimento);
            preenchimento.rectTransform.pivot = new Vector2(0f, 0.5f);
            preenchimento.color = cor;
            Image simbolo = Icone("Status icone", raiz, CimaEsquerda, new Vector2(45f, y), 30f, icone, TemaUI.TextoClaro);
            TextMeshProUGUI numero = Texto("Status numero", dinamico, CimaEsquerda, new Vector2(327f, y), new Vector2(52f, 30f), "", 22, TemaUI.TextoClaro, true);
            dinamico.SetAsLastSibling();
            return new Status { barra = preenchimento, icone = simbolo, numero = numero, cor = cor };
        }

        private static void AtualizarStatus(Status status, float quantidade)
        {
            float alvo = Mathf.Clamp01(quantidade / 100f);
            if (status.exibido < 0f) status.exibido = alvo;
            float exibido = Mathf.Lerp(status.exibido, alvo, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            if (Mathf.Abs(exibido - alvo) < 0.0005f) exibido = alvo;
            if (status.barra.rectTransform.sizeDelta.x != exibido * 224f)
                status.barra.rectTransform.sizeDelta = new Vector2(exibido * 224f, 10f);
            status.exibido = exibido;
            status.barra.enabled = exibido > 0.001f;
            int numero = Mathf.CeilToInt(Mathf.Max(0f, quantidade));
            if (numero != status.ultimoNumero)
            {
                status.ultimoNumero = numero;
                status.numero.SetText("{0}", numero);
            }
            bool baixo = quantidade < Balanceamento.Atual.avisoAbaixoDe;
            status.barra.color = baixo ? Color.Lerp(status.cor, TemaUI.TextoClaro, (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) * 0.3f) : status.cor;
        }

        private void CriarCentro()
        {
            Texto("Mira", raiz, Meio, Vector2.zero, new Vector2(20f, 24f), "\u00b7", 30, TemaUI.TextoClaro);
            caixaInteracao = Placa("Interacao", dinamico, Meio, new Vector2(0f, -100f), new Vector2(610f, 56f), Superficie.Painel);
            Icone("Icone", caixaInteracao.transform, Meio, new Vector2(-274f, 0f), 30f, "mao", TemaUI.TextoClaro);
            textoInteracao = Texto("Texto", caixaInteracao.transform, Meio, new Vector2(16f, 0f), new Vector2(540f, 48f), "", 24, TemaUI.TextoClaro, false);
            caixaInteracao.gameObject.SetActive(false);
            Image aviso = Placa("Aviso", dinamico, CimaMeio, new Vector2(0f, FaixaAvisoY), new Vector2(680f, 64f), Superficie.Painel);
            textoAviso = Texto("Texto", aviso.transform, Meio, Vector2.zero, new Vector2(640f, 54f), "", 26, TemaUI.TextoClaro, false);
            grupoAviso = aviso.gameObject.AddComponent<CanvasGroup>();
            grupoAviso.alpha = 0f;
            grupoAviso.blocksRaycasts = false;
            faixaAlerta = Placa("Alerta", dinamico, CimaMeio, new Vector2(0f, FaixaAlertaY), new Vector2(680f, 76f), Superficie.Perigo);
            Icone("Tubarao", faixaAlerta.transform, Meio, new Vector2(-294f, 0f), 46f, "alerta", TemaUI.TextoClaro);
            textoAlerta = Texto("Texto", faixaAlerta.transform, Meio, new Vector2(24f, 0f), new Vector2(572f, 66f), "", 26, TemaUI.TextoClaro);
            faixaAlerta.gameObject.SetActive(false);
            dinamico.SetAsLastSibling();
        }

        private void AtualizarAcoes()
        {
            string rotulo = interacao != null && !Entrada.Bloqueado ? interacao.Rotulo : null;
            if (ultimaInteracao != rotulo)
            {
                ultimaInteracao = rotulo;
                caixaInteracao.gameObject.SetActive(rotulo != null);
                realceUsar.gameObject.SetActive(rotulo != null);
                if (rotulo != null) textoInteracao.text = rotulo;
            }
            else if (rotulo == null && realceUsar.gameObject.activeSelf) realceUsar.gameObject.SetActive(false);
            float forca = gancho != null && gancho.Carregando ? gancho.Forca : pesca != null && pesca.Carregando ? pesca.Forca : 0f;
            bool fisgado = pesca != null && pesca.Fisgado;
            carga.rectTransform.sizeDelta = new Vector2(140f * (fisgado ? 1f : Mathf.Clamp01(forca)), 12f);
            carga.enabled = fisgado || forca > 0.001f;
            carga.color = fisgado ? Color.Lerp(TemaUI.Latao, TemaUI.TextoClaro, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 18f)) : TemaUI.Latao;
            var partidaAncora = Partida.Instancia;
            bool temAncora = partidaAncora != null && partidaAncora.Jangada != null && partidaAncora.Jangada.TemAncora;
            if (slotAncora.gameObject.activeSelf != temAncora) slotAncora.gameObject.SetActive(temAncora);
            bool ancorada = flutuacao != null && flutuacao.Ancorada;
            if (ultimaAncora == ancorada) return;
            ultimaAncora = ancorada;
            EstiloUI.Aplicar(slotAncora, ancorada ? Superficie.SlotSelecionado : Superficie.Slot);
            iconeAncora.color = TemaUI.TextoClaro;
        }

        private void AtualizarAlerta()
        {
            bool alerta = (tubarao != null && tubarao.MordendoJangada) || ModoFoto == ModoFotoHUD.Perigo;
            if (faixaAlerta.gameObject.activeSelf != alerta) faixaAlerta.gameObject.SetActive(alerta);
            if (!alerta) { ultimaDirecaoAlerta = null; return; }
            string direcao = tubarao != null ? DirecaoRelativa(tubarao.transform.position) : direcaoFrente;
            if (direcao != ultimaDirecaoAlerta)
            {
                ultimaDirecaoAlerta = direcao;
                textoAlerta.text = Textos.F("hud.alerta_tubarao", direcao);
            }
            faixaAlerta.color = Transparencia(Color.white, 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 8f));
        }

        private string DirecaoRelativa(Vector3 ponto)
        {
            if (jogador == null) return direcaoFrente;
            Vector3 frente = jogador.Cabeca.forward;
            frente.y = 0f;
            Vector3 direcao = ponto - jogador.Cabeca.position;
            direcao.y = 0f;
            float angulo = Vector3.SignedAngle(frente, direcao, Vector3.up);
            if (Mathf.Abs(angulo) < 45f) return direcaoFrente;
            if (Mathf.Abs(angulo) > 135f) return direcaoAtras;
            return angulo > 0f ? direcaoDireita : direcaoEsquerda;
        }

        private void MostrarAviso(string texto)
        {
            if (avisos.Count == 4) avisos.Dequeue();
            avisos.Enqueue(texto);
        }

        private void AtualizarAvisos()
        {
            tempoAviso -= Time.unscaledDeltaTime;
            if (tempoAviso <= 0f && avisos.Count > 0)
            {
                textoAviso.text = avisos.Dequeue();
                tempoAviso = avisos.Count > 1 ? 1.4f : 2.4f;
            }
            grupoAviso.alpha = Mathf.Clamp01(tempoAviso / 0.3f);
        }

        public bool MochilaAberta => painelMochila != null && painelMochila.Aberto;
        public bool ConstrucaoAberta => painelConstrucao != null && painelConstrucao.Aberto;

        public void AlternarMochila()
        {
            bool abrir = !MochilaAberta;
            FecharPaineis();
            painelMochila.Mostrar(abrir);
            if (abrir) AtualizarMochila();
            EstiloUI.Aplicar(slotMochila, abrir ? Superficie.SlotSelecionado : Superficie.Slot);
            AtualizarBloqueio();
        }

        public void AlternarConstrucao()
        {
            bool abrir = !ConstrucaoAberta;
            FecharPaineis();
            painelConstrucao.Mostrar(abrir);
            if (construtor != null) construtor.Ativar(abrir);
            if (abrir) AtualizarConstrucao();
            AtualizarBloqueio();
        }

        private void AlternarMenu()
        {
            bool abrir = !painelMenu.Aberto;
            FecharPaineis();
            painelMenu.Mostrar(abrir);
            AtualizarBloqueio();
        }

        private void AlternarAncora()
        {
            if (Partida.Instancia != null && flutuacao != null && !Entrada.Bloqueado)
                Partida.Instancia.Ancorar(!flutuacao.Ancorada);
        }

        private void FecharPaineis()
        {
            painelMochila.Mostrar(false);
            painelMenu.Mostrar(false);
            if (painelDiario != null) painelDiario.Mostrar(false);
            painelConstrucao.Mostrar(false);
            if (construtor != null) construtor.Ativar(false);
            ControlesToque.CancelarGestos();
            EstiloUI.Aplicar(slotMochila, Superficie.Slot);
        }

        private void AtualizarBloqueio()
        {
            bool pausaAtiva = painelMenu.Visivel || (painelDiario != null && painelDiario.Visivel) || FinalAberto;
            bool bloquear = painelMochila.Visivel || pausaAtiva;
            if (bloquear != bloqueioAnterior)
            {
                bloqueioAnterior = bloquear;
                bloqueioModal.SetActive(bloquear);
                ControlesToque.CancelarGestos();
            }
            Entrada.Bloqueado = bloquear;
            // Pausa real (E1a): com o menu de pausa (ou diário) aberto, fome, sede, tubarão e mundo param.
            PausaJogo.Definir(pausaAtiva);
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
            if (Entrada.Bloqueado) return;
            for (int i = 0; i < 8; i++)
            {
                // O indexador evita construir um array de teclas por quadro.
                if (!teclado[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) continue;
                if (ConstrucaoAberta)
                {
                    if (i < ConstrutorJogador.Opcoes.Length) construtor.Escolher(ConstrutorJogador.Opcoes[i].id);
                }
                else if (i < FerramentasJogador.Todas.Length) SelecionarFerramenta(FerramentasJogador.Todas[i]);
            }
            if (ConstrucaoAberta && (teclado.enterKey.wasPressedThisFrame || teclado.rKey.wasPressedThisFrame)) construtor.Confirmar();
        }
#endif
    }
}
