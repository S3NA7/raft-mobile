using Jogo.Core;
using UnityEngine;

namespace Jogo.Construcao
{
    /// <summary>
    /// Parâmetros da navegação da jangada (V2-02), editáveis no Inspector em
    /// <c>Resources/ConfiguracaoNavegacao</c>. Valores que o Plano-evolucao.md e o GDD.md
    /// não fixam estão marcados como PROPOSTA.
    /// </summary>
    [CreateAssetMenu(fileName = "ConfiguracaoNavegacao", menuName = "Jogo/Configuração de navegação")]
    public sealed class ConfiguracaoNavegacao : ScriptableObject
    {
        [Header("Motor e marchas")]
        [Tooltip("PROPOSTA: velocidade do motor na marcha Rápido (m/s). A 4,5 m/s percorre 300 m em ~68 s (teto do plano: 3 min).")]
        [Min(0.1f)] public float velocidadeMotor = 4.5f;

        [Tooltip("PROPOSTA: fração da velocidade do motor na marcha Lento (0,5 = 2,25 m/s).")]
        [Range(0.1f, 1f)] public float fatorMarchaLento = 0.5f;

        [Tooltip("PROPOSTA: multiplicador da marcha Rápido.")]
        [Min(0.1f)] public float fatorMarchaRapido = 1f;

        [Header("Vela e correnteza (alinhados ao Balanceamento atual)")]
        [Tooltip("Velocidade base da vela a favor do vento (m/s). Mesmo padrão de Balanceamento.velocidadeVela.")]
        [Min(0f)] public float velocidadeVela = 2.2f;

        [Tooltip("Teto da velocidade de vela (1,5x base, mesmo critério de Jangada.CalcularImpulsoVelas).")]
        [Min(0f)] public float limiteVelocidadeVela = 3.3f;

        [Tooltip("Aproveitamento mínimo da vela com vento contra (mesmo 0,15 de Jangada.CalcularImpulsoVelas).")]
        [Range(0f, 1f)] public float aproveitamentoMinimoVela = 0.15f;

        [Tooltip("Velocidade da correnteza sem vela/motor (m/s). Mesmo padrão de Balanceamento.velocidadeDeriva.")]
        [Min(0f)] public float velocidadeDeriva = 0.8f;

        [Header("Combustível (óleo da refinaria)")]
        [Tooltip("PROPOSTA: id do item de óleo da refinaria usado para abastecer o motor.")]
        public string idCombustivelOleo = "oleo";

        [Tooltip("PROPOSTA: capacidade máxima do tanque do motor.")]
        [Min(1f)] public float capacidadeTanque = 100f;

        [Tooltip("PROPOSTA: quanto de combustível cada unidade de óleo da refinaria adiciona (4 óleos enchem o tanque).")]
        [Min(0.1f)] public float combustivelPorOleo = 25f;

        [Tooltip("PROPOSTA: consumo por segundo na marcha Rápido (~200 s com tanque cheio).")]
        [Min(0f)] public float consumoCombustivelPorSegundo = 0.5f;

        [Tooltip("PROPOSTA: fração de consumo na marcha Lento.")]
        [Range(0f, 1f)] public float fatorConsumoLento = 0.5f;

        [Header("Leme e suavização cinemática")]
        [Tooltip("PROPOSTA: velocidade com que o leme muda o rumo (graus/s). A jangada não gira; só o rumo muda.")]
        [Min(1f)] public float velocidadeGiroGrausPorSegundo = 35f;

        [Tooltip("PROPOSTA: taxa de aceleração exponencial (1/s) para subir a velocidade suavemente.")]
        [Min(0.1f)] public float suavizacaoAceleracao = 1.8f;

        [Tooltip("PROPOSTA: taxa de desaceleração exponencial (1/s) ao soltar marcha ou acabar o combustível (sem tranco).")]
        [Min(0.1f)] public float suavizacaoDesaceleracao = 1.2f;

        [Tooltip("PROPOSTA: taxa de frenagem exponencial (1/s) ao baixar a âncora.")]
        [Min(0.1f)] public float suavizacaoAncora = 2.5f;

        [Header("Ilha-alvo e rede de segurança")]
        [Tooltip("Distância mínima ao abrir o ato (Plano V2-02: 250–400 m).")]
        [Min(10f)] public float distanciaIlhaMinima = 250f;

        [Tooltip("Distância máxima ao abrir o ato (Plano V2-02: 250–400 m).")]
        [Min(10f)] public float distanciaIlhaMaxima = 400f;

        [Tooltip("PROPOSTA: ângulo máximo para esquerda/direita do rumo ao posicionar a ilha-alvo à frente (graus).")]
        [Range(0f, 89f)] public float anguloMaximoIlhaAFrente = 35f;

        [Tooltip("Distância limite da rede de segurança para reaparecer no rumo atual (mesmo padrão de SistemaIlhas).")]
        [Min(100f)] public float distanciaReposicionarIlha = 600f;

        [Tooltip("PROPOSTA: segundos seguidos se afastando além da distância máxima para acionar a rede de segurança.")]
        [Min(1f)] public float tempoAfastamentoParaReposicionar = 60f;

        [Header("Câmera e estabilidade na cena")]
        [Tooltip("PROPOSTA: campo de visão ao pilotar no leme (Plano V2-02: um pouco maior que os 73° padrão).")]
        [Range(60f, 95f)] public float campoVisaoPilotando = 78f;

        [Tooltip("PROPOSTA: limite máximo de dt passado por quadro na cena para evitar saltos após pausa.")]
        [Min(0.05f)] public float dtMaximoQuadro = 0.25f;

        private static ConfiguracaoNavegacao atual;

        /// <summary>Asset carregado de <c>Resources/ConfiguracaoNavegacao</c>, ou padrão em memória se não existir.</summary>
        public static ConfiguracaoNavegacao Atual
        {
            get
            {
                if (atual == null)
                {
                    atual = Resources.Load<ConfiguracaoNavegacao>("ConfiguracaoNavegacao");
                    if (atual == null) atual = CriarPadrao();
                }
                return atual;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparCache() => atual = null;

        public static ConfiguracaoNavegacao CriarPadrao()
        {
            var config = CreateInstance<ConfiguracaoNavegacao>();
            config.AplicarPadroes();
            return config;
        }

        public void AplicarPadroes()
        {
            velocidadeMotor = 4.5f;
            fatorMarchaLento = 0.5f;
            fatorMarchaRapido = 1f;
            velocidadeVela = 2.2f;
            limiteVelocidadeVela = 3.3f;
            aproveitamentoMinimoVela = 0.15f;
            velocidadeDeriva = 0.8f;
            idCombustivelOleo = "oleo";
            capacidadeTanque = 100f;
            combustivelPorOleo = 25f;
            consumoCombustivelPorSegundo = 0.5f;
            fatorConsumoLento = 0.5f;
            velocidadeGiroGrausPorSegundo = 35f;
            suavizacaoAceleracao = 1.8f;
            suavizacaoDesaceleracao = 1.2f;
            suavizacaoAncora = 2.5f;
            distanciaIlhaMinima = 250f;
            distanciaIlhaMaxima = 400f;
            anguloMaximoIlhaAFrente = 35f;
            distanciaReposicionarIlha = 600f;
            tempoAfastamentoParaReposicionar = 60f;
            campoVisaoPilotando = 78f;
            dtMaximoQuadro = 0.25f;
        }

        public RegrasNavegacao ParaRegras() => new RegrasNavegacao
        {
            velocidadeMotor = velocidadeMotor,
            fatorMarchaLento = fatorMarchaLento,
            fatorMarchaRapido = fatorMarchaRapido,
            velocidadeVela = velocidadeVela,
            limiteVelocidadeVela = limiteVelocidadeVela,
            aproveitamentoMinimoVela = aproveitamentoMinimoVela,
            velocidadeDeriva = velocidadeDeriva,
            capacidadeTanque = capacidadeTanque,
            combustivelPorOleo = combustivelPorOleo,
            consumoCombustivelPorSegundo = consumoCombustivelPorSegundo,
            fatorConsumoLento = fatorConsumoLento,
            velocidadeGiroGrausPorSegundo = velocidadeGiroGrausPorSegundo,
            suavizacaoAceleracao = suavizacaoAceleracao,
            suavizacaoDesaceleracao = suavizacaoDesaceleracao,
            suavizacaoAncora = suavizacaoAncora,
            distanciaIlhaMinima = distanciaIlhaMinima,
            distanciaIlhaMaxima = distanciaIlhaMaxima,
            anguloMaximoIlhaAFrente = anguloMaximoIlhaAFrente,
            distanciaReposicionarIlha = distanciaReposicionarIlha,
            tempoAfastamentoParaReposicionar = tempoAfastamentoParaReposicionar,
        };
    }
}
