using System.Collections.Generic;
using Jogo.Core;
using Jogo.Eventos;
using Jogo.Itens;
using Jogo.Jogador;
using Jogo.Progressao;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>Onde a HUD registra os controles de toque, para o EntradaJogador ler.</summary>
    public static class ControlesToque
    {
        public static JoystickVirtual Joystick;
        public static AreaOlhar Olhar;
        public static BotaoToque Pular;
        public static BotaoToque Gancho;
        public static BotaoToque Interagir;
        public static BotaoToque Atacar;

        /// <summary>Vibração leve (15 ms) ao tocar nos botões; a configuração futura pode desligar.</summary>
        public static bool VibracaoAtiva = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        private static float ultimaVibracao = -1f;
        private static AndroidJavaObject vibrador;
#endif

        public static void Vibrar()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!VibracaoAtiva || Time.unscaledTime - ultimaVibracao < 0.12f) return;
            ultimaVibracao = Time.unscaledTime;
            try
            {
                // Vibrator do Android com duração curta (o Handheld.Vibrate é longo demais para toque).
                if (vibrador == null)
                {
                    using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var atividade = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                        vibrador = atividade.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                vibrador?.Call("vibrate", 15L);
            }
            catch (System.Exception)
            {
                Handheld.Vibrate(); // reserva (também faz o Unity incluir a permissão VIBRATE)
            }
#endif
        }

        public static void CancelarGestos()
        {
            if (Joystick != null) Joystick.Cancelar();
            if (Olhar != null) Olhar.Cancelar();
            if (Pular != null) Pular.Cancelar();
            if (Gancho != null) Gancho.Cancelar();
            if (Interagir != null) Interagir.Cancelar();
            if (Atacar != null) Atacar.Cancelar();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Joystick = null;
            Olhar = null;
            Pular = Gancho = Interagir = Atacar = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            ultimaVibracao = -1f;
#endif
        }
    }

    /// <summary>Joystick de tela: arrastar a partir do círculo dá a direção (-1 a 1).</summary>
    public class JoystickVirtual : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform fundo;
        private RectTransform pino;
        private float raio = 150f;
        private int dedo = int.MinValue;

        public Vector2 Valor { get; private set; }

        public void Configurar(RectTransform pinoDoJoystick, float raioEmPixels)
        {
            fundo = (RectTransform)transform;
            pino = pinoDoJoystick;
            raio = raioEmPixels;
        }

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo != int.MinValue || Jogo.Jogador.Entrada.Bloqueado) return;
            dedo = dados.pointerId;
            OnDrag(dados);
        }

        public void OnDrag(PointerEventData dados)
        {
            if (dedo != dados.pointerId) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fundo, dados.position, dados.pressEventCamera, out Vector2 local)) return;
            Valor = Vector2.ClampMagnitude(local / raio, 1f);
            pino.anchoredPosition = Valor * raio;
        }

        public void OnPointerUp(PointerEventData dados)
        {
            if (dedo == dados.pointerId) Cancelar();
        }

        public void Cancelar()
        {
            dedo = int.MinValue;
            Valor = Vector2.zero;
            if (pino != null) pino.anchoredPosition = Vector2.zero;
        }
        private void OnDisable() => Cancelar();
        private void OnApplicationFocus(bool foco) { if (!foco) Cancelar(); }
    }

    /// <summary>Área de tela (lado direito) onde arrastar o dedo gira a câmera.</summary>
    public class AreaOlhar : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 acumulado;
        private int dedo = int.MinValue;

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo == int.MinValue && !Jogo.Jogador.Entrada.Bloqueado) dedo = dados.pointerId;
        }

        public void OnDrag(PointerEventData dados)
        {
            if (dados.pointerId == dedo) acumulado += dados.delta;
        }

        public void OnPointerUp(PointerEventData dados)
        {
            if (dados.pointerId == dedo) dedo = int.MinValue;
        }

        /// <summary>Quanto o dedo andou desde a última leitura, em pixels.</summary>
        public Vector2 ConsumirMovimento()
        {
            Vector2 valor = acumulado;
            acumulado = Vector2.zero;
            return valor;
        }

        public void Cancelar()
        {
            acumulado = Vector2.zero;
            dedo = int.MinValue;
        }
        private void OnDisable() => Cancelar();
        private void OnApplicationFocus(bool foco) { if (!foco) Cancelar(); }
    }

    /// <summary>
    /// Botão de tela que sabe se está sendo segurado e se acabou de ser tocado.
    /// M3-03: no botão Principal, sincroniza na hora ícone, rótulo, anel de estado e munição (com pulso
    /// suave na pistola sinalizadora quando há avião no céu); no botão Usar, exibe anel de disponibilidade
    /// e placa curta de 2–3 palavras acoplada ao botão. Zero alocação por quadro; elementos visuais sem raycast.
    /// </summary>
    public class BotaoToque : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private enum PapelBotao { Nenhum, Principal, Usar }

        private static readonly Vector2 Meio = new Vector2(0.5f, 0.5f);
        private static Sprite spriteAnelCache;

        private bool tocou;
        private int dedo = int.MinValue;

        // Estado de affordance (M3-03) — alocado uma vez na montagem do botão.
        private PapelBotao papel;
        private IJogadorLocal jogadorCache;
        private FerramentasJogador ferramentasCache;
        private GanchoJogador ganchoCache;
        private PescaJogador pescaCache;
        private InteracaoJogador interacaoCache;

        private Image iconeBotao;
        private TextMeshProUGUI rotuloBotao;
        private Image anelEstado;
        private Image placaMunicao;
        private TextMeshProUGUI textoMunicao;
        private Image placaPromptUsar;
        private TextMeshProUGUI textoPromptUsar;

        private string ultimoIdPrincipal;
        private string idMunicaoAtual;
        private Sprite spritePrincipalDesejado;
        private string rotuloPrincipalDesejado;
        private int versaoTextosPrincipal = -1;
        private int ultimaMunicaoMostrada = int.MinValue;
        private int estadoBadgeMunicao = -1;
        private Color ultimaCorAnel;
        private bool corAnelInicializada;
        private bool iconePulsando;
        private bool disponivelUsarMostrado;
        private bool disponivelUsarInicializado;

        public bool Segurando { get; private set; }

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo != int.MinValue || Jogo.Jogador.Entrada.Bloqueado) return;
            dedo = dados.pointerId;
            Segurando = true;
            tocou = true;
        }

        public void OnPointerUp(PointerEventData dados)
        {
            if (dedo != dados.pointerId) return;
            dedo = int.MinValue;
            Segurando = false;
        }

        /// <summary>true uma única vez a cada toque.</summary>
        public bool ConsumirToque()
        {
            bool valor = tocou;
            tocou = false;
            return valor;
        }

        public void Cancelar()
        {
            dedo = int.MinValue;
            Segurando = false;
            tocou = false;
        }

        private void OnDisable()
        {
            Cancelar();
            DefinirOverlaysAtivos(false);
        }

        private void OnDestroy()
        {
            if (anelEstado != null) Destroy(anelEstado.gameObject);
            if (placaMunicao != null) Destroy(placaMunicao.gameObject);
            if (placaPromptUsar != null) Destroy(placaPromptUsar.gameObject);
        }

        private void OnApplicationFocus(bool foco) { if (!foco) Cancelar(); }

        private void LateUpdate()
        {
            if (papel == PapelBotao.Nenhum)
            {
                if (ReferenceEquals(this, ControlesToque.Gancho))
                {
                    papel = PapelBotao.Principal;
                    MontarPrincipal();
                }
                else if (ReferenceEquals(this, ControlesToque.Interagir))
                {
                    papel = PapelBotao.Usar;
                    MontarUsar();
                }
                else
                {
                    return;
                }
            }

            SincronizarJogador();

            if (papel == PapelBotao.Principal) AtualizarPrincipal();
            else if (papel == PapelBotao.Usar) AtualizarUsar();
        }

        private void SincronizarJogador()
        {
            Partida partida = Partida.Instancia;
            IJogadorLocal atual = partida != null ? partida.Jogador : null;
            if (ReferenceEquals(atual, jogadorCache)) return;
            jogadorCache = atual;
            if (atual != null)
            {
                ferramentasCache = atual.Transform.GetComponent<FerramentasJogador>();
                ganchoCache = atual.Transform.GetComponent<GanchoJogador>();
                pescaCache = atual.Transform.GetComponent<PescaJogador>();
                interacaoCache = atual.Transform.GetComponent<InteracaoJogador>();
            }
            else
            {
                ferramentasCache = null;
                ganchoCache = null;
                pescaCache = null;
                interacaoCache = null;
            }
        }

        private void MontarPrincipal()
        {
            Transform filhoIcone = transform.Find("Icone");
            if (filhoIcone != null) iconeBotao = filhoIcone.GetComponent<Image>();
            Transform filhoRotulo = transform.Find("Rotulo");
            if (filhoRotulo != null) rotuloBotao = filhoRotulo.GetComponent<TextMeshProUGUI>();

            var rectBotao = (RectTransform)transform;
            Transform paiDinamico = ContainerDinamico(out int indice);
            if (paiDinamico == null) return;

            // Anel de estado contornando a borda do botão Principal (em dinamico, atrás dos modais, sem raycast).
            anelEstado = CriarAnel("Anel Estado Principal", paiDinamico, indice, rectBotao, 14f);

            // Selo numérico de munição no canto superior direito do botão (pistola sinalizadora, arco, besta, canhão).
            RectTransform rectPlaca = CriarRect("Municao Principal", paiDinamico, rectBotao.anchorMin, rectBotao.anchorMax,
                Meio, rectBotao.anchoredPosition + new Vector2(68f, 68f), new Vector2(62f, 36f));
            rectPlaca.SetSiblingIndex(Mathf.Min(indice + 1, paiDinamico.childCount - 1));
            placaMunicao = rectPlaca.gameObject.AddComponent<Image>();
            EstiloUI.Aplicar(placaMunicao, Superficie.Painel);
            placaMunicao.raycastTarget = false;

            RectTransform rectTexto = CriarRect("Numero", rectPlaca, Meio, Meio, Meio, Vector2.zero, new Vector2(56f, 30f));
            textoMunicao = rectTexto.gameObject.AddComponent<TextMeshProUGUI>();
            EstiloUI.Tipografia(textoMunicao, true, true);
            textoMunicao.fontSize = 22f;
            textoMunicao.color = TemaUI.TextoClaro;
            textoMunicao.alignment = TextAlignmentOptions.Center;
            textoMunicao.textWrappingMode = TextWrappingModes.NoWrap;
            textoMunicao.overflowMode = TextOverflowModes.Overflow;
            textoMunicao.raycastTarget = false;
            placaMunicao.gameObject.SetActive(false);
        }

        private void MontarUsar()
        {
            var rectBotao = (RectTransform)transform;
            Transform paiDinamico = ContainerDinamico(out int indice);
            if (paiDinamico == null) return;

            // Anel de prontidão ao redor do botão Usar quando há interação disponível.
            anelEstado = CriarAnel("Anel Usar", paiDinamico, indice, rectBotao, 12f);
            anelEstado.color = TemaUI.Latao;
            anelEstado.gameObject.SetActive(false);

            // Placa compacta de 2–3 palavras no espaço livre entre Usar (Y=189) e Pular (Y=247),
            // deslocada levemente à esquerda para manter folga do botão Principal em 16:9, 20:9 e 21:9.
            RectTransform rectPlaca = CriarRect("Prompt Usar", paiDinamico, rectBotao.anchorMin, rectBotao.anchorMax,
                Meio, rectBotao.anchoredPosition + new Vector2(-12f, 93f), new Vector2(184f, 38f));
            rectPlaca.SetSiblingIndex(Mathf.Min(indice + 1, paiDinamico.childCount - 1));
            placaPromptUsar = rectPlaca.gameObject.AddComponent<Image>();
            EstiloUI.Aplicar(placaPromptUsar, Superficie.Painel);
            placaPromptUsar.color = new Color(1f, 1f, 1f, 0.94f);
            placaPromptUsar.raycastTarget = false;

            RectTransform rectTexto = CriarRect("Texto", rectPlaca, Meio, Meio, Meio, Vector2.zero, new Vector2(166f, 32f));
            textoPromptUsar = rectTexto.gameObject.AddComponent<TextMeshProUGUI>();
            EstiloUI.Tipografia(textoPromptUsar, true, true);
            textoPromptUsar.enableAutoSizing = true;
            textoPromptUsar.fontSizeMin = 13f;
            textoPromptUsar.fontSizeMax = 19f;
            textoPromptUsar.color = TemaUI.TextoClaro;
            textoPromptUsar.alignment = TextAlignmentOptions.Center;
            textoPromptUsar.textWrappingMode = TextWrappingModes.NoWrap;
            textoPromptUsar.overflowMode = TextOverflowModes.Ellipsis;
            textoPromptUsar.raycastTarget = false;
            placaPromptUsar.gameObject.SetActive(false);
        }

        private const string IdConstruir = "martelo"; // ícone do modo construção

        private void AtualizarPrincipal()
        {
            bool noCanhao = ferramentasCache != null && ferramentasCache.Combate != null && ferramentasCache.Combate.Canhao != null;
            bool construindo = Entrada.ModoConstrucao;
            string id = construindo ? IdConstruir : noCanhao ? "canhao" : (ferramentasCache != null ? ferramentasCache.Selecionada : "gancho");
            if (construindo) noCanhao = false;
            AcaoPrincipal acao = construindo ? AcaoPrincipal.Nenhuma : noCanhao
                ? AcaoPrincipal.Distancia
                : (ferramentasCache != null ? ferramentasCache.Acao : AcaoPrincipal.Gancho);

            if (ultimoIdPrincipal != id || versaoTextosPrincipal != Textos.Versao)
            {
                ultimoIdPrincipal = id;
                versaoTextosPrincipal = Textos.Versao;
                spritePrincipalDesejado = IconeFerramentaPrincipal(id);
                rotuloPrincipalDesejado = RotuloFerramentaPrincipal(id, acao, noCanhao);
                idMunicaoAtual = IdMunicaoDaFerramenta(id, noCanhao);
                ultimaMunicaoMostrada = int.MinValue;
                estadoBadgeMunicao = -1;
            }

            // Reaplica se a HUD tiver trocado ao abrir/fechar construção (ReferenceEquals evita custo normal).
            if (iconeBotao != null && spritePrincipalDesejado != null && !ReferenceEquals(iconeBotao.sprite, spritePrincipalDesejado))
                iconeBotao.sprite = spritePrincipalDesejado;
            if (rotuloBotao != null && !string.IsNullOrEmpty(rotuloPrincipalDesejado) &&
                !ReferenceEquals(rotuloBotao.text, rotuloPrincipalDesejado) && rotuloBotao.text != rotuloPrincipalDesejado)
                rotuloBotao.text = rotuloPrincipalDesejado;

            bool usaMunicao = !string.IsNullOrEmpty(idMunicaoAtual);
            Partida partida = Partida.Instancia;
            int municao = usaMunicao && partida != null ? partida.Inventario.Quantidade(idMunicaoAtual) : 0;
            bool aviaoNoCeu = !noCanhao && acao == AcaoPrincipal.Sinalizador && HaAviaoNoCeu();

            if (placaMunicao != null)
            {
                if (placaMunicao.gameObject.activeSelf != usaMunicao)
                    placaMunicao.gameObject.SetActive(usaMunicao);

                if (usaMunicao)
                {
                    if (municao != ultimaMunicaoMostrada)
                    {
                        ultimaMunicaoMostrada = municao;
                        textoMunicao.SetText("{0}", municao);
                    }

                    int estadoBadge = municao <= 0 ? 0 : (aviaoNoCeu ? 2 : 1);
                    if (estadoBadge != estadoBadgeMunicao)
                    {
                        estadoBadgeMunicao = estadoBadge;
                        Superficie sup = estadoBadge == 0 ? Superficie.Perigo
                            : estadoBadge == 2 ? Superficie.Latao : Superficie.Painel;
                        EstiloUI.Aplicar(placaMunicao, sup);
                        bool escuro = sup == Superficie.Latao;
                        EstiloUI.Tipografia(textoMunicao, true, !escuro);
                        textoMunicao.color = escuro ? TemaUI.TextoEscuro : TemaUI.TextoClaro;
                    }
                }
            }

            if (anelEstado == null) return;
            if (!anelEstado.gameObject.activeSelf) anelEstado.gameObject.SetActive(true);

            bool bloqueado = Entrada.Bloqueado;
            float pulsoAnel = 1f;
            float pulsoIcone = 1f;
            Color corAnel = CorEstadoPrincipal(id, acao, noCanhao, municao, aviaoNoCeu, bloqueado, ref pulsoAnel, ref pulsoIcone);

            if (!corAnelInicializada || corAnel != ultimaCorAnel)
            {
                corAnelInicializada = true;
                ultimaCorAnel = corAnel;
                anelEstado.color = corAnel;
            }

            anelEstado.rectTransform.localScale = transform.localScale * pulsoAnel;

            if (iconeBotao != null)
            {
                if (pulsoIcone > 1.0005f)
                {
                    iconeBotao.rectTransform.localScale = new Vector3(pulsoIcone, pulsoIcone, 1f);
                    iconePulsando = true;
                }
                else if (iconePulsando)
                {
                    iconeBotao.rectTransform.localScale = Vector3.one;
                    iconePulsando = false;
                }
            }
        }

        private Color CorEstadoPrincipal(string id, AcaoPrincipal acao, bool noCanhao, int municao,
            bool aviaoNoCeu, bool bloqueado, ref float pulsoAnel, ref float pulsoIcone)
        {
            if (noCanhao)
                return ComAlfa(municao <= 0 ? TemaUI.Perigo : TemaUI.BarraFome, 0.90f);

            switch (acao)
            {
                case AcaoPrincipal.Sinalizador:
                    if (municao <= 0)
                        return ComAlfa(TemaUI.Perigo, aviaoNoCeu ? 0.95f : 0.85f);
                    if (aviaoNoCeu && !bloqueado)
                    {
                        float onda = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5.2f);
                        pulsoAnel = 1f + 0.045f * onda;
                        pulsoIcone = 1f + 0.055f * onda;
                        return Color.Lerp(TemaUI.Latao, TemaUI.TextoClaro, onda * 0.72f);
                    }
                    return ComAlfa(TemaUI.BarraFome, 0.78f);

                case AcaoPrincipal.Distancia:
                    if (municao <= 0)
                        return ComAlfa(TemaUI.Perigo, 0.85f);
                    float cargaArma = ferramentasCache != null && ferramentasCache.Combate != null ? ferramentasCache.Combate.Carga : 0f;
                    if (cargaArma > 0.01f)
                        return Color.Lerp(TemaUI.BarraFome, TemaUI.TextoClaro, Mathf.Clamp01(cargaArma));
                    return ComAlfa(TemaUI.BarraFome, 0.74f);

                case AcaoPrincipal.CorpoACorpo:
                    return ComAlfa(TemaUI.Perigo, 0.76f);

                case AcaoPrincipal.Vara:
                    if (pescaCache != null && pescaCache.Fisgado && !bloqueado)
                    {
                        float onda = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
                        pulsoAnel = 1f + 0.05f * onda;
                        pulsoIcone = 1f + 0.06f * onda;
                        return Color.Lerp(TemaUI.DisponivelClaro, TemaUI.TextoClaro, onda * 0.65f);
                    }
                    bool pescaAtiva = pescaCache != null && (pescaCache.Carregando || pescaCache.Fora);
                    return ComAlfa(TemaUI.BarraSede, pescaAtiva ? 0.92f : 0.62f);

                case AcaoPrincipal.Gancho:
                    bool ganchoAtivo = ganchoCache != null && (ganchoCache.Carregando || ganchoCache.Fora);
                    return ganchoAtivo ? ComAlfa(TemaUI.Latao, 0.94f) : ComAlfa(TemaUI.LataoBorda, 0.45f);

                default:
                    if (id == "tocha")
                        return ComAlfa(TemaUI.BarraFome, 0.84f);
                    return ComAlfa(TemaUI.RealceBotao, 0.58f);
            }
        }

        private void AtualizarUsar()
        {
            string rotulo = !Entrada.Bloqueado && interacaoCache != null ? interacaoCache.Rotulo : null;
            bool disponivel = !string.IsNullOrEmpty(rotulo);

            if (!disponivelUsarInicializado || disponivel != disponivelUsarMostrado)
            {
                disponivelUsarInicializado = true;
                disponivelUsarMostrado = disponivel;
                if (anelEstado != null) anelEstado.gameObject.SetActive(disponivel);
                if (placaPromptUsar != null) placaPromptUsar.gameObject.SetActive(disponivel);
            }

            if (!disponivel) return;

            if (anelEstado != null)
                anelEstado.rectTransform.localScale = transform.localScale;

            if (textoPromptUsar != null && !ReferenceEquals(textoPromptUsar.text, rotulo) && textoPromptUsar.text != rotulo)
                textoPromptUsar.text = rotulo;
        }

        private void DefinirOverlaysAtivos(bool ativo)
        {
            if (anelEstado != null && anelEstado.gameObject.activeSelf != ativo)
                anelEstado.gameObject.SetActive(ativo);
            if (placaMunicao != null && placaMunicao.gameObject.activeSelf != ativo)
                placaMunicao.gameObject.SetActive(ativo);
            if (placaPromptUsar != null && placaPromptUsar.gameObject.activeSelf != ativo)
                placaPromptUsar.gameObject.SetActive(ativo);
            if (!ativo) disponivelUsarInicializado = false;
        }

        private Transform ContainerDinamico(out int indiceInsercao)
        {
            Transform pai = transform.parent;
            Transform din = pai != null ? pai.Find("Conteudo dinamico") : null;
            if (din == null)
            {
                indiceInsercao = transform.GetSiblingIndex() + 1;
                return pai;
            }
            // Sempre antes do bloqueio modal para nunca desenhar por cima de Mochila, Menu, Diário ou Final.
            Transform bloqueio = din.Find("Bloqueio dos paineis");
            indiceInsercao = bloqueio != null ? bloqueio.GetSiblingIndex() : 0;
            return din;
        }

        private static Image CriarAnel(string nome, Transform pai, int indice, RectTransform referencia, float folgaTamanho)
        {
            RectTransform rect = CriarRect(nome, pai, referencia.anchorMin, referencia.anchorMax, referencia.pivot,
                referencia.anchoredPosition, referencia.sizeDelta + new Vector2(folgaTamanho, folgaTamanho));
            rect.SetSiblingIndex(Mathf.Clamp(indice, 0, pai.childCount - 1));
            var imagem = rect.gameObject.AddComponent<Image>();
            imagem.sprite = ObterSpriteAnel();
            imagem.type = Image.Type.Sliced;
            imagem.color = TemaUI.Latao;
            imagem.raycastTarget = false;
            return imagem;
        }

        private static RectTransform CriarRect(string nome, Transform pai, Vector2 ancoraMin, Vector2 ancoraMax,
            Vector2 pivo, Vector2 posicao, Vector2 tamanho)
        {
            var objeto = new GameObject(nome, typeof(RectTransform));
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = ancoraMin;
            rect.anchorMax = ancoraMax;
            rect.pivot = pivo;
            rect.anchoredPosition = posicao;
            rect.sizeDelta = tamanho;
            return rect;
        }

        private static bool HaAviaoNoCeu()
        {
            if (DiretorFinal.Instancia != null && DiretorFinal.Instancia.Etapa == EtapaFinal.Passagem)
                return true;

            IReadOnlyList<IAlvoBussola> alvos = RegistroBussola.Alvos;
            for (int i = 0; i < alvos.Count; i++)
            {
                IAlvoBussola alvo = alvos[i];
                if (alvo != null && alvo.Ativo && alvo.Tipo == TipoAlvoBussola.Aviao)
                    return true;
            }
            return false;
        }

        private static string IdMunicaoDaFerramenta(string id, bool noCanhao)
        {
            if (noCanhao) return "bala_canhao";
            switch (id)
            {
                case Sinalizador.IdPistola: return Sinalizador.IdCartucho;
                case "arco": return "flecha";
                case "besta": return "virote";
                default: return null;
            }
        }

        private static string RotuloFerramentaPrincipal(string id, AcaoPrincipal acao, bool noCanhao)
        {
            if (id == IdConstruir) return Textos.T("hud.construir");
            if (noCanhao) return Textos.T("combate.atirar");
            switch (acao)
            {
                case AcaoPrincipal.Gancho: return Textos.T("hud.gancho");
                case AcaoPrincipal.Vara: return Textos.T("hud.pescar");
                case AcaoPrincipal.CorpoACorpo: return Textos.T("hud.atacar");
                case AcaoPrincipal.Distancia: return Textos.T("combate.atirar");
                case AcaoPrincipal.Sinalizador: return Textos.T("combate.sinalizar");
                default: return BancoItens.Nome(id);
            }
        }

        private static readonly Dictionary<string, string> chavesIcone = new Dictionary<string, string>(16);

        private static Sprite IconeFerramentaPrincipal(string id)
        {
            if (string.IsNullOrEmpty(id)) return EstiloUI.Icone("gancho");

            TemaUI tema = EstiloUI.Tema;
            if (id == Sinalizador.IdPistola)
            {
                Sprite sinal = tema != null ? tema.Icone("ic_sinalizador") : null;
                if (sinal != null) return sinal;
            }
            else if (id == "pa")
            {
                // A7d: ícone próprio da pá (RenderizarIcones); o martelo fica só como reserva.
                Sprite pa = tema != null ? tema.Icone("ic_pa") : null;
                return pa != null ? pa : EstiloUI.Icone("martelo");
            }
            else if (id == "gancho" || id == "vara" || id == "lanca")
            {
                return EstiloUI.Icone(id);
            }

            if (tema != null)
            {
                // A chave "ic_<id>" é montada uma vez por item.
                if (!chavesIcone.TryGetValue(id, out string chave)) chavesIcone[id] = chave = "ic_" + id;
                Sprite doTema = tema.Icone(chave);
                if (doTema != null) return doTema;
            }

            ItemDefinicao item = BancoItens.Item(id);
            if (item != null && item.icone != null) return item.icone;
            return EstiloUI.Icone(id);
        }

        private static Color ComAlfa(Color cor, float alfa) => new Color(cor.r, cor.g, cor.b, alfa);

        /// <summary>Anel 9-slice vazado (128x128, borda 44, raio 40) com o mesmo contorno arredondado dos botões.</summary>
        private static Sprite ObterSpriteAnel()
        {
            if (spriteAnelCache != null) return spriteAnelCache;

            const int tamanho = 128;
            const float centro = 64f;
            const float meiaExt = 62f;
            const float raioExt = 40f;
            const float espessura = 8f;
            const float meiaInt = meiaExt - espessura;
            const float raioInt = raioExt - espessura;

            var textura = new Texture2D(tamanho, tamanho, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "AnelEstadoBotaoUI",
            };

            var cores = new Color32[tamanho * tamanho];
            for (int y = 0; y < tamanho; y++)
            {
                float py = y + 0.5f;
                float grad = Mathf.Lerp(0.88f, 1f, py / tamanho);
                byte lum = (byte)Mathf.RoundToInt(grad * 255f);
                int linha = y * tamanho;
                for (int x = 0; x < tamanho; x++)
                {
                    float px = x + 0.5f;
                    float dExt = SdfCaixaArredondada(px - centro, py - centro, meiaExt, meiaExt, raioExt);
                    float dInt = SdfCaixaArredondada(px - centro, py - centro, meiaInt, meiaInt, raioInt);
                    float alfa = Mathf.Clamp01(0.5f - dExt) * Mathf.Clamp01(0.5f + dInt);
                    cores[linha + x] = new Color32(lum, lum, lum, (byte)Mathf.RoundToInt(alfa * 255f));
                }
            }
            textura.SetPixels32(cores);
            textura.Apply(false, true);

            spriteAnelCache = Sprite.Create(textura, new Rect(0f, 0f, tamanho, tamanho), Meio, 100f, 0u,
                SpriteMeshType.FullRect, new Vector4(44f, 44f, 44f, 44f));
            return spriteAnelCache;
        }

        private static float SdfCaixaArredondada(float dx, float dy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(dx) - (hx - r);
            float qy = Mathf.Abs(dy) - (hy - r);
            float fora = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float dentro = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return fora + dentro - r;
        }
    }
}
