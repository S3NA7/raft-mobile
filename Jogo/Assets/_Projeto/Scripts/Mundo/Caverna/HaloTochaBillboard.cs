using UnityEngine;

namespace Jogo.Mundo.Caverna
{
    /// <summary>
    /// M1-07: billboard aditivo suave para o halo quente das tochas e braseiros da Ilha Caverna.
    /// Alinha o plano à câmera principal e aplica um pulso orgânico leve na escala, sem Point Light,
    /// sem depender de bloom (funciona igual nos perfis URP Alto e Baixo), sem guardar posição de
    /// mundo (imune à OrigemFlutuante) e com zero alocação de memória por quadro.
    /// </summary>
    [DisallowMultipleComponent]
    public class HaloTochaBillboard : MonoBehaviour
    {
        [Tooltip("Amplitude relativa do pulso na escala (ex.: 0.08 = ±8%).")]
        [SerializeField, Range(0f, 0.3f)] private float amplitudeEscala = 0.085f;

        [Tooltip("Velocidade angular base do pulso de chama (rad/s).")]
        [SerializeField, Min(0.1f)] private float velocidadePulso = 4.6f;

        [Tooltip("Deslocamento de fase (rad) para que cada tocha pulse de forma independente.")]
        [SerializeField] private float fase;

        private static Transform cameraCache;

        private Vector3 escalaBase;
        private bool escalaCapturada;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            cameraCache = null;
        }

        private void Awake()
        {
            CapturarEscalaBase();
            if (fase == 0f)
            {
                Vector3 p = transform.position;
                fase = p.x * 1.73f + p.y * 2.19f + p.z * 1.37f;
            }
        }

        /// <summary>Ajusta os parâmetros do pulso por código sem alocar memória.</summary>
        public void Configurar(float novaAmplitude, float novaVelocidade, float novaFase)
        {
            amplitudeEscala = Mathf.Clamp(novaAmplitude, 0f, 0.3f);
            velocidadePulso = Mathf.Max(0.1f, novaVelocidade);
            fase = novaFase;
        }

        private void OnEnable()
        {
            CapturarEscalaBase();
            AtualizarBillboard(Time.time);
        }

        private void LateUpdate()
        {
            AtualizarBillboard(Time.time);
        }

        private void CapturarEscalaBase()
        {
            if (escalaCapturada) return;
            escalaBase = transform.localScale;
            escalaCapturada = true;
        }

        private void AtualizarBillboard(float tempo)
        {
            Transform cam = ObterCamera();
            if (cam != null)
                transform.rotation = cam.rotation;

            float t = tempo * velocidadePulso + fase;
            float onda = 0.65f * Mathf.Sin(t) + 0.35f * Mathf.Sin(t * 2.31f + 1.1f);
            float fator = 1f + onda * amplitudeEscala;
            transform.localScale = escalaBase * fator;
        }

        private static Transform ObterCamera()
        {
            if (cameraCache == null || !cameraCache.gameObject.activeInHierarchy)
            {
                Camera cam = Camera.main;
                cameraCache = cam != null ? cam.transform : null;
            }
            return cameraCache;
        }
    }
}
