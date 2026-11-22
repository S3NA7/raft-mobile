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

    /// <summary>Botão de tela que sabe se está sendo segurado e se acabou de ser tocado.</summary>
    public class BotaoToque : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private bool tocou;
        private int dedo = int.MinValue;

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
        private void OnDisable() => Cancelar();
        private void OnApplicationFocus(bool foco) { if (!foco) Cancelar(); }
    }
}
