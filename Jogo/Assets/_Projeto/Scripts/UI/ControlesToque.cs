using UnityEngine;
using UnityEngine.EventSystems;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            Joystick = null;
            Olhar = null;
            Pular = Gancho = Interagir = Atacar = null;
        }
    }

    /// <summary>Joystick de tela: arrastar a partir do círculo dá a direção (-1 a 1).</summary>
    public class JoystickVirtual : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform fundo;
        private RectTransform pino;
        private float raio = 150f;

        public Vector2 Valor { get; private set; }

        public void Configurar(RectTransform pinoDoJoystick, float raioEmPixels)
        {
            fundo = (RectTransform)transform;
            pino = pinoDoJoystick;
            raio = raioEmPixels;
        }

        public void OnPointerDown(PointerEventData dados) => OnDrag(dados);

        public void OnDrag(PointerEventData dados)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fundo, dados.position, dados.pressEventCamera, out Vector2 local)) return;
            Valor = Vector2.ClampMagnitude(local / raio, 1f);
            pino.anchoredPosition = Valor * raio;
        }

        public void OnPointerUp(PointerEventData dados)
        {
            Valor = Vector2.zero;
            pino.anchoredPosition = Vector2.zero;
        }

        private void OnDisable()
        {
            Valor = Vector2.zero;
            if (pino != null) pino.anchoredPosition = Vector2.zero;
        }
    }

    /// <summary>Área de tela (lado direito) onde arrastar o dedo gira a câmera.</summary>
    public class AreaOlhar : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 acumulado;
        private int dedo = int.MinValue;

        public void OnPointerDown(PointerEventData dados)
        {
            if (dedo == int.MinValue) dedo = dados.pointerId;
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

        private void OnDisable()
        {
            acumulado = Vector2.zero;
            dedo = int.MinValue;
        }
    }

    /// <summary>Botão de tela que sabe se está sendo segurado e se acabou de ser tocado.</summary>
    public class BotaoToque : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private bool tocou;

        public bool Segurando { get; private set; }

        public void OnPointerDown(PointerEventData dados)
        {
            Segurando = true;
            tocou = true;
        }

        public void OnPointerUp(PointerEventData dados) => Segurando = false;

        /// <summary>true uma única vez a cada toque.</summary>
        public bool ConsumirToque()
        {
            bool valor = tocou;
            tocou = false;
            return valor;
        }

        private void OnDisable()
        {
            Segurando = false;
            tocou = false;
        }
    }
}
