using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Envia para o shader Jogo/Toon a posição, o raio e a cor da única luz pontual global
    /// (tocha), com cintilação leve e sem gerar lixo de memória por quadro.
    /// Funciona igualmente nos perfis Baixo, Médio e Alto (sem usar Additional Lights do URP).
    /// </summary>
    [DefaultExecutionOrder(120)] // depois da OrigemFlutuante (100): posição já recentrada no mesmo quadro.
    [DisallowMultipleComponent]
    public class LuzTocha : MonoBehaviour
    {
        [Tooltip("Cor da luz da tocha (em sRGB; convertida para linear ao enviar para o shader).")]
        [SerializeField] private Color cor = new Color(1f, 0.68f, 0.32f, 1f);

        [Tooltip("Intensidade base da luz da tocha.")]
        [SerializeField, Min(0f)] private float intensidade = 1.7f;

        [Tooltip("Alcance máximo da luz, em metros (<= 0 desliga no shader).")]
        [SerializeField, Min(0f)] private float raio = 15f;

        [Tooltip("Deslocamento local em relação a este objeto (útil quando presa na câmera).")]
        [SerializeField] private Vector3 deslocamentoLocal = new Vector3(0.35f, -0.15f, 0.45f);

        [Header("Cintilação")]
        [SerializeField, Range(0f, 0.5f)] private float amplitudeCintilacao = 0.09f;
        [SerializeField, Min(0f)] private float velocidadeCintilacao = 7.5f;

        private static readonly int IdPosicaoRaio = Shader.PropertyToID("_TochaPosicaoRaio");
        private static readonly int IdCor = Shader.PropertyToID("_TochaCor");
        private static LuzTocha ativa;

        /// <summary>Instância atualmente controlando a luz global da tocha.</summary>
        public static LuzTocha Ativa => ativa;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            ativa = null;
            DesligarGlobal();
        }

        /// <summary>Ajusta cor, intensidade, raio e deslocamento local por código.</summary>
        public void Configurar(Color novaCor, float novaIntensidade, float novoRaio, Vector3 novoDeslocamento)
        {
            cor = novaCor;
            intensidade = Mathf.Max(0f, novaIntensidade);
            raio = Mathf.Max(0f, novoRaio);
            deslocamentoLocal = novoDeslocamento;
            if (isActiveAndEnabled && ativa == this) EnviarParaShader();
        }

        private void OnEnable()
        {
            ativa = this;
            EnviarParaShader();
        }

        private void LateUpdate()
        {
            if (ativa != this) return;
            EnviarParaShader();
        }

        private void OnDisable()
        {
            if (ativa != this) return;
            ativa = null;
            DesligarGlobal();
        }

        private void OnDestroy()
        {
            if (ativa != this) return;
            ativa = null;
            DesligarGlobal();
        }

        private void EnviarParaShader()
        {
            if (raio <= 0f || intensidade <= 0f)
            {
                DesligarGlobal();
                return;
            }

            float t = Time.time * velocidadeCintilacao;
            float onda = 0.60f * Mathf.Sin(t)
                       + 0.28f * Mathf.Sin(t * 2.17f + 1.3f)
                       + 0.12f * Mathf.Sin(t * 4.73f + 2.7f);

            float fatorIntensidade = Mathf.Max(0.1f, 1f + onda * amplitudeCintilacao);
            float fatorRaio = Mathf.Max(0.2f, 1f + onda * (amplitudeCintilacao * 0.35f));

            Vector3 pos = transform.TransformPoint(deslocamentoLocal);
            float raioAtual = raio * fatorRaio;

            // Shader.SetGlobal* não converte sRGB para linear automaticamente (CicloDia.cs).
            Color linear = QualitySettings.activeColorSpace == ColorSpace.Linear ? cor.linear : cor;
            float forca = intensidade * fatorIntensidade;

            Shader.SetGlobalVector(IdPosicaoRaio, new Vector4(pos.x, pos.y, pos.z, raioAtual));
            Shader.SetGlobalVector(IdCor, new Vector4(linear.r * forca, linear.g * forca, linear.b * forca, 1f));
        }

        /// <summary>Desliga a tocha global no shader (raio = 0).</summary>
        public static void DesligarGlobal()
        {
            Shader.SetGlobalVector(IdPosicaoRaio, Vector4.zero);
            Shader.SetGlobalVector(IdCor, Vector4.zero);
        }
    }
}
