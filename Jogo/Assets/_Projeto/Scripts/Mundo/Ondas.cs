using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Fonte única da altura do mar. O shader do oceano (Oceano.shader) e os objetos
    /// que boiam usam a MESMA conta, então a jangada fica sempre colada na água
    /// que aparece na tela. O nível do mar parado é Y = 0.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-100)] // roda antes de quem consulta a altura da água
    public class Ondas : MonoBehaviour
    {
        public static Ondas Instancia { get; private set; }

        /// <summary>Multiplica a altura de todas as ondas (a tempestade aumenta). Vale para o C# e o shader.</summary>
        public static float MultiplicadorAmplitude { get; set; } = 1f;

        [SerializeField] private ConfiguracaoOndas configuracao;

        // Nomes das variáveis globais lidas pelo shader do oceano.
        private static readonly int[] IdOndas =
        {
            Shader.PropertyToID("_Onda0"),
            Shader.PropertyToID("_Onda1"),
            Shader.PropertyToID("_Onda2"),
        };
        private static readonly int IdVelocidades = Shader.PropertyToID("_OndaVelocidades");
        private static readonly int IdTempo = Shader.PropertyToID("_OndaTempo");
        private static readonly int IdAmplitudeTotal = Shader.PropertyToID("_OndaAmplitudeTotal");

        private float tempo;

        /// <summary>Relógio das ondas, em segundos. Só anda com o jogo rodando.</summary>
        public float Tempo => tempo;

        /// <summary>Usado ao carregar o save, para o mar continuar de onde parou.</summary>
        public void DefinirTempo(float novoTempo)
        {
            tempo = novoTempo;
            EnviarParaShader();
        }

        /// <summary>Soma das alturas de todas as ondas (a crista mais alta possível).</summary>
        public float AmplitudeTotal { get; private set; }

        private void OnEnable()
        {
            Instancia = this;
            if (configuracao == null && Application.isPlaying)
            {
                Debug.LogWarning("Ondas: o campo 'Configuracao' está vazio, então o mar vai ficar parado. Arraste o asset ConfiguracaoOndas para ele.", this);
            }
            EnviarParaShader();
        }

        private void OnDisable()
        {
            if (Instancia == this) Instancia = null;
        }

        private void OnValidate()
        {
            // Atualiza o mar na hora quando um valor muda no Inspector.
            EnviarParaShader();
        }

        private void Update()
        {
            if (Application.isPlaying) tempo += Time.deltaTime;
            EnviarParaShader();
        }

        /// <summary>Altura da água (Y, em metros) no ponto X/Z informado. O Y do ponto é ignorado.</summary>
        public float AlturaEm(Vector3 posicao)
        {
            if (configuracao == null || configuracao.ondas == null) return 0f;

            float altura = 0f;
            OrigemFlutuante.Origem.ParaAbsoluta(posicao, out double x, out double z);
            int quantidade = Mathf.Min(configuracao.ondas.Length, ConfiguracaoOndas.MaximoDeOndas);
            for (int i = 0; i < quantidade; i++)
            {
                ConfiguracaoOndas.Onda onda = configuracao.ondas[i];
                Vector2 direcao = Direcao(onda);
                float k = 2f * Mathf.PI / Mathf.Max(onda.comprimento, 0.1f);
                // Mesma fórmula do shader: a onda anda no sentido da direção.
                // Double preserva a fase ao trocar a origem. O shader usa float: em 10 km a
                // resolução espacial é cerca de 1 mm; em distâncias extremas ele perde precisão.
                double fase = (direcao.x * x + direcao.y * z) * k - (double)tempo * onda.velocidade * k;
                altura += onda.amplitude * MultiplicadorAmplitude * (float)System.Math.Sin(fase);
            }
            return altura;
        }

        private void EnviarParaShader()
        {
            Vector4 velocidades = Vector4.zero;
            float soma = 0f;

            for (int i = 0; i < ConfiguracaoOndas.MaximoDeOndas; i++)
            {
                // Onda "vazia" (altura zero) quando não há configuração para ela.
                Vector4 dados = new Vector4(1f, 0f, 0f, 1f);

                if (configuracao != null && configuracao.ondas != null && i < configuracao.ondas.Length)
                {
                    ConfiguracaoOndas.Onda onda = configuracao.ondas[i];
                    Vector2 direcao = Direcao(onda);
                    dados = new Vector4(direcao.x, direcao.y, onda.amplitude * MultiplicadorAmplitude, Mathf.Max(onda.comprimento, 0.1f));
                    velocidades[i] = onda.velocidade;
                    soma += onda.amplitude * MultiplicadorAmplitude;
                }

                Shader.SetGlobalVector(IdOndas[i], dados);
            }

            Shader.SetGlobalVector(IdVelocidades, velocidades);
            Shader.SetGlobalFloat(IdTempo, tempo);
            Shader.SetGlobalFloat(IdAmplitudeTotal, soma);
            AmplitudeTotal = soma;
        }

        private static Vector2 Direcao(ConfiguracaoOndas.Onda onda)
        {
            return onda.direcao.sqrMagnitude > 0.0001f ? onda.direcao.normalized : Vector2.right;
        }
    }
}
