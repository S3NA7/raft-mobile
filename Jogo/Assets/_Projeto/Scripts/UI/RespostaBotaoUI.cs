using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Jogo.UI
{
    /// <summary>Mola curta de toque, sem corrotinas nem alocações por quadro.</summary>
    public sealed class RespostaBotaoUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerExitHandler, ICancelHandler
    {
        private Selectable botao;
        private float escala = 1f, velocidade;
        private bool pressionado;
        private bool animando;
        private int dedo = int.MinValue;
        private Vector3 escalaOriginal;

        private void Awake()
        {
            botao = GetComponent<Selectable>();
            escalaOriginal = transform.localScale;
            // Precisa continuar habilitado para receber os eventos de toque.
        }

        /// <summary>Tamanho do botão em repouso (V1-05). A mola do toque continua por cima dele.</summary>
        public void DefinirEscalaBase(Vector3 escalaBase)
        {
            escalaOriginal = escalaBase;
            transform.localScale = escalaBase * escala;
        }

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo != int.MinValue || (botao != null && !botao.IsInteractable())) return;
            dedo = dados.pointerId;
            pressionado = true;
            animando = true;
            ControlesToque.Vibrar();
        }

        public void OnPointerUp(PointerEventData dados)
        {
            if (dedo != dados.pointerId) return;
            Soltar();
        }

        public void OnPointerExit(PointerEventData dados)
        {
            if (dedo == dados.pointerId) Soltar();
        }

        public void OnCancel(BaseEventData dados) => Soltar();

        private void Soltar() { pressionado = false; dedo = int.MinValue; }

        private void Update()
        {
            if (!animando) return;
            float passo = Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float alvo = pressionado ? 0.92f : 1f;
            // Integração em dois passos mantém a mola estável mesmo se um quadro atrasar.
            for (int i = 0; i < 2; i++)
            {
                float dt = passo * 0.5f;
                velocidade += ((alvo - escala) * 650f - velocidade * 32f) * dt;
                escala += velocidade * dt;
            }
            transform.localScale = escalaOriginal * escala;
            if (!pressionado && Mathf.Abs(escala - 1f) < 0.0005f && Mathf.Abs(velocidade) < 0.005f)
                Restaurar();
        }

        private void OnDisable() => Restaurar();

        private void Restaurar()
        {
            animando = false;
            Soltar();
            escala = 1f;
            velocidade = 0f;
            transform.localScale = escalaOriginal;
        }
    }
}
