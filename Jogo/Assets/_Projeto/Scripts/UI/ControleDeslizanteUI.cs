using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Superficie = Jogo.UI.EstiloUI.Superficie;

namespace Jogo.UI
{
    /// <summary>
    /// Controle deslizante no estilo náutico (P6/V1-05): trilho escuro, preenchimento em latão e pino grande
    /// com alvo de toque de 88 px. Separa arrasto horizontal (deslizar) de arrasto vertical (rolar o painel),
    /// sem brigar com o ScrollRect pai nem deixar o toque vazar para a câmera.
    /// </summary>
    public sealed class ControleDeslizanteUI : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public const float AlturaToque = 88f;
        public const float MargemTrilho = 36f;
        private const float AlturaTrilho = 18f;
        private const float TamanhoPino = 64f;
        private const float FatorVerticalRolagem = 1.15f;

        private enum ModoArrasto { Nenhum, Indeciso, Deslizando, Rolagem }

        private RectTransform areaTrilho;
        private RectTransform preenchimento;
        private RectTransform pino;
        private ScrollRect rolagemPai;
        private bool buscouRolagem;

        private int dedo = int.MinValue;
        private Vector2 inicioTela;
        private ModoArrasto modo;

        public float Minimo { get; private set; }
        public float Maximo { get; private set; } = 1f;
        public float Passo { get; private set; }
        public float Valor { get; private set; }
        public float Fracao => FracaoDeValor(Valor, Minimo, Maximo);

        public RectTransform AreaTrilho => areaTrilho;
        public RectTransform Pino => pino;

        public event Action<float> Mudou;

        /// <summary>Cria o controle deslizante completo no estilo do tema e devolve o componente pronto.</summary>
        public static ControleDeslizanteUI Criar(
            string nome,
            Transform pai,
            Vector2 ancora,
            Vector2 posicao,
            float largura,
            float minimo,
            float maximo,
            float passo,
            float valorInicial,
            Action<float> aoMudar = null)
        {
            var objeto = new GameObject(nome, typeof(RectTransform));
            var rect = (RectTransform)objeto.transform;
            rect.SetParent(pai, false);
            rect.anchorMin = ancora;
            rect.anchorMax = ancora;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = posicao;
            rect.sizeDelta = new Vector2(largura, AlturaToque);

            // Área de toque invisível com 88 px de altura (trata ponteiro/arrasto no mesmo GameObject).
            var areaToque = objeto.AddComponent<Image>();
            areaToque.color = Color.clear;
            areaToque.raycastTarget = true;

            var controle = objeto.AddComponent<ControleDeslizanteUI>();
            controle.MontarVisual();
            controle.Configurar(minimo, maximo, passo, valorInicial, aoMudar);
            return controle;
        }

        /// <summary>Define limites, passo e valor inicial sem disparar o evento de mudança.</summary>
        public void Configurar(float minimo, float maximo, float passo, float valorInicial, Action<float> aoMudar = null)
        {
            if (maximo < minimo)
            {
                float troca = minimo;
                minimo = maximo;
                maximo = troca;
            }
            Minimo = minimo;
            Maximo = maximo;
            Passo = passo > 0f ? passo : 0f;
            if (aoMudar != null) Mudou += aoMudar;
            DefinirSemAvisar(valorInicial);
        }

        /// <summary>Atualiza o valor respeitando limites e passo, sem disparar <see cref="Mudou"/>.</summary>
        public void DefinirSemAvisar(float valor)
        {
            Valor = AjustarValor(valor, Minimo, Maximo, Passo);
            AtualizarVisual();
        }

        /// <summary>Atualiza o valor respeitando limites e passo, disparando <see cref="Mudou"/> se mudou.</summary>
        public void Definir(float valor)
        {
            float ajustado = AjustarValor(valor, Minimo, Maximo, Passo);
            bool mudou = !Mathf.Approximately(ajustado, Valor);
            Valor = ajustado;
            AtualizarVisual();
            if (mudou) Mudou?.Invoke(Valor);
        }

        // ---------- Matemática pura (testada em ConfiguracoesHudTestes) ----------

        /// <summary>Limita <paramref name="valor"/> entre mínimo e máximo e arredonda para o passo mais próximo.</summary>
        public static float AjustarValor(float valor, float minimo, float maximo, float passo)
        {
            if (maximo < minimo)
            {
                float troca = minimo;
                minimo = maximo;
                maximo = troca;
            }
            float limitado = Mathf.Clamp(valor, minimo, maximo);
            if (passo <= 0f) return limitado;
            float indice = Mathf.Round((limitado - minimo) / passo);
            float quantizado = minimo + indice * passo;
            return Mathf.Clamp(quantizado, minimo, maximo);
        }

        /// <summary>Converte um valor para fração 0..1 entre mínimo e máximo.</summary>
        public static float FracaoDeValor(float valor, float minimo, float maximo)
        {
            if (maximo <= minimo) return 0f;
            return Mathf.Clamp01((valor - minimo) / (maximo - minimo));
        }

        /// <summary>Converte uma fração 0..1 para valor ajustado ao passo e limites.</summary>
        public static float ValorDeFracao(float fracao, float minimo, float maximo, float passo)
        {
            float bruto = Mathf.Lerp(minimo, maximo, Mathf.Clamp01(fracao));
            return AjustarValor(bruto, minimo, maximo, passo);
        }

        /// <summary>Converte uma coordenada X local no trilho para valor ajustado ao passo e limites.</summary>
        public static float ValorDePosicaoLocal(float xLocal, float xMinimo, float xMaximo,
            float minimo, float maximo, float passo)
        {
            if (xMaximo <= xMinimo) return AjustarValor(minimo, minimo, maximo, passo);
            float fracao = Mathf.Clamp01((xLocal - xMinimo) / (xMaximo - xMinimo));
            return ValorDeFracao(fracao, minimo, maximo, passo);
        }

        /// <summary>Converte um valor para a coordenada X local correspondente no trilho.</summary>
        public static float PosicaoLocalDeValor(float valor, float minimo, float maximo, float xMinimo, float xMaximo)
        {
            return Mathf.Lerp(xMinimo, xMaximo, FracaoDeValor(valor, minimo, maximo));
        }

        // ---------- Montagem e atualização visual ----------

        private void MontarVisual()
        {
            var meio = new Vector2(0.5f, 0.5f);

            // Trilho com margens laterais para o pino sempre caber dentro dos limites do controle.
            var objTrilho = new GameObject("Trilho", typeof(RectTransform));
            areaTrilho = (RectTransform)objTrilho.transform;
            areaTrilho.SetParent(transform, false);
            areaTrilho.anchorMin = new Vector2(0f, 0.5f);
            areaTrilho.anchorMax = new Vector2(1f, 0.5f);
            areaTrilho.pivot = meio;
            areaTrilho.offsetMin = new Vector2(MargemTrilho, -AlturaTrilho * 0.5f);
            areaTrilho.offsetMax = new Vector2(-MargemTrilho, AlturaTrilho * 0.5f);
            var imgTrilho = objTrilho.AddComponent<Image>();
            EstiloUI.Aplicar(imgTrilho, Superficie.Trilho);
            imgTrilho.raycastTarget = false;

            // Preenchimento em latão acompanhando a fração por âncora (funciona em qualquer largura, sem alocação).
            var objPreenchimento = new GameObject("Preenchimento", typeof(RectTransform));
            preenchimento = (RectTransform)objPreenchimento.transform;
            preenchimento.SetParent(areaTrilho, false);
            preenchimento.anchorMin = new Vector2(0f, 0.5f);
            preenchimento.anchorMax = new Vector2(0f, 0.5f);
            preenchimento.pivot = new Vector2(0f, 0.5f);
            preenchimento.offsetMin = new Vector2(0f, -(AlturaTrilho * 0.5f - 2f));
            preenchimento.offsetMax = new Vector2(0f, AlturaTrilho * 0.5f - 2f);
            var imgPreenchimento = objPreenchimento.AddComponent<Image>();
            EstiloUI.Aplicar(imgPreenchimento, Superficie.Preenchimento);
            imgPreenchimento.color = TemaUI.Latao;
            imgPreenchimento.raycastTarget = false;

            // Pino redondo do tema (visual 64 px dentro da área de toque de 88 px).
            var objPino = new GameObject("Pino", typeof(RectTransform));
            pino = (RectTransform)objPino.transform;
            pino.SetParent(areaTrilho, false);
            pino.anchorMin = new Vector2(0f, 0.5f);
            pino.anchorMax = new Vector2(0f, 0.5f);
            pino.pivot = meio;
            pino.anchoredPosition = Vector2.zero;
            pino.sizeDelta = new Vector2(TamanhoPino, TamanhoPino);
            var imgPino = objPino.AddComponent<Image>();
            Sprite spritePino = EstiloUI.Sprite(Superficie.JoystickPino);
            imgPino.sprite = spritePino;
            imgPino.type = spritePino != null && spritePino.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            imgPino.preserveAspect = true;
            imgPino.color = Color.white;
            imgPino.raycastTarget = false;
        }

        private void AtualizarVisual()
        {
            float fracao = Fracao;
            if (preenchimento != null)
            {
                preenchimento.anchorMax = new Vector2(fracao, 0.5f);
                preenchimento.offsetMax = new Vector2(0f, AlturaTrilho * 0.5f - 2f);
                if (preenchimento.TryGetComponent(out Image img)) img.enabled = fracao > 0.002f;
            }
            if (pino != null)
            {
                pino.anchorMin = new Vector2(fracao, 0.5f);
                pino.anchorMax = new Vector2(fracao, 0.5f);
                pino.anchoredPosition = Vector2.zero;
            }
        }

        // ---------- Eventos de toque sem brigar com a rolagem vertical ----------

        public void OnInitializePotentialDrag(PointerEventData dados)
        {
            GarantirRolagemPai();
            dados.useDragThreshold = true;
            if (rolagemPai != null) rolagemPai.OnInitializePotentialDrag(dados);
        }

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo != int.MinValue) return;
            GarantirRolagemPai();
            dedo = dados.pointerId;
            inicioTela = dados.position;
            if (rolagemPai != null && rolagemPai.vertical)
            {
                // Espera o início do arrasto (ou soltar o toque) para não atrapalhar a rolagem do painel.
                modo = ModoArrasto.Indeciso;
            }
            else
            {
                modo = ModoArrasto.Deslizando;
                AplicarPosicaoTela(dados);
                ControlesToque.Vibrar();
            }
        }

        public void OnBeginDrag(PointerEventData dados)
        {
            if (dados.pointerId != dedo) return;
            if (modo == ModoArrasto.Indeciso)
            {
                Vector2 deslocamento = dados.position - inicioTela;
                if (rolagemPai != null && rolagemPai.vertical &&
                    Mathf.Abs(deslocamento.y) > Mathf.Abs(deslocamento.x) * FatorVerticalRolagem)
                {
                    modo = ModoArrasto.Rolagem;
                    rolagemPai.OnBeginDrag(dados);
                    return;
                }
                modo = ModoArrasto.Deslizando;
                ControlesToque.Vibrar();
            }
            if (modo == ModoArrasto.Deslizando) AplicarPosicaoTela(dados);
        }

        public void OnDrag(PointerEventData dados)
        {
            if (dados.pointerId != dedo) return;
            if (modo == ModoArrasto.Rolagem)
            {
                if (rolagemPai != null) rolagemPai.OnDrag(dados);
                return;
            }
            if (modo == ModoArrasto.Indeciso)
            {
                modo = ModoArrasto.Deslizando;
                ControlesToque.Vibrar();
            }
            if (modo == ModoArrasto.Deslizando) AplicarPosicaoTela(dados);
        }

        public void OnEndDrag(PointerEventData dados)
        {
            if (dados.pointerId != dedo) return;
            if (modo == ModoArrasto.Rolagem && rolagemPai != null)
                rolagemPai.OnEndDrag(dados);
            LimparDedo();
        }

        public void OnPointerUp(PointerEventData dados)
        {
            if (dados.pointerId != dedo) return;
            // Toque simples sem arrastar: pula direto para o ponto tocado no trilho.
            if (modo == ModoArrasto.Indeciso)
            {
                AplicarPosicaoTela(dados);
                ControlesToque.Vibrar();
            }
            LimparDedo();
        }

        private void AplicarPosicaoTela(PointerEventData dados)
        {
            if (areaTrilho == null) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(areaTrilho, dados.position, dados.pressEventCamera, out Vector2 local))
                return;
            Rect r = areaTrilho.rect;
            Definir(ValorDePosicaoLocal(local.x, r.xMin, r.xMax, Minimo, Maximo, Passo));
        }

        private void GarantirRolagemPai()
        {
            if (buscouRolagem) return;
            buscouRolagem = true;
            rolagemPai = GetComponentInParent<ScrollRect>();
        }

        private void LimparDedo()
        {
            dedo = int.MinValue;
            modo = ModoArrasto.Nenhum;
        }

        private void OnTransformParentChanged() => buscouRolagem = false;
        private void OnDisable() => LimparDedo();
        private void OnApplicationFocus(bool foco) { if (!foco) LimparDedo(); }
    }
}
