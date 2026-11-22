using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Visual da tempestade (P1-06), só com o que já existe: céu pesado (paleta do <see cref="CicloDia"/>),
    /// ondas maiores (<see cref="Ondas.MultiplicadorAmplitude"/>), chuva fina e densa e relâmpagos que
    /// clareiam o céu de vez em quando. Quem decide QUANDO tem tempestade é o clima (C9, ainda não
    /// existe); por enquanto, o fotógrafo, a cena de estresse e o menu de depuração.
    /// Não cria lixo de memória por quadro.
    /// </summary>
    public class Tempestade : MonoBehaviour
    {
        public static Tempestade Instancia { get; private set; }

        [SerializeField] private ParticleSystem chuva;
        [Tooltip("Gotas por segundo com a tempestade no máximo.")]
        [SerializeField] private float chuvaMaxima = 2400f;
        [Tooltip("Quanto a intensidade muda por segundo (a tempestade chega e vai embora devagar).")]
        [SerializeField] private float velocidadeTransicao = 0.05f;
        [Tooltip("Ondas no máximo da tempestade: 1,5 = 50% maiores.")]
        [SerializeField] private float ondasNoMaximo = 1.5f;
        [SerializeField] private Vector2 intervaloRelampagos = new Vector2(6f, 15f);

        /// <summary>Relâmpagos ligados? (o fotógrafo desliga para os prints saírem sempre iguais)</summary>
        public bool Relampagos { get; set; } = true;

        public float Intensidade => atual;

        private float alvo;
        private float atual;
        private float proximoRelampago;
        private float tempoRelampago = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            // Sem recarga de domínio (editor), nada da partida anterior pode sobrar.
            Instancia = null;
            Ondas.MultiplicadorAmplitude = 1f;
        }

        private void Awake()
        {
            Instancia = this;
            proximoRelampago = Random.Range(intervaloRelampagos.x, intervaloRelampagos.y);
            Aplicar();
        }

        private void OnEnable()
        {
            Instancia = this;
            OrigemFlutuante.Recentrou += AoRecentrar;
        }

        private void OnDisable()
        {
            OrigemFlutuante.Recentrou -= AoRecentrar;
            if (Instancia != this) return;
            Instancia = null;
            CicloDia.IntensidadeTempestade = 0f;
            CicloDia.Relampago = 0f;
            Ondas.MultiplicadorAmplitude = 1f;
        }

        /// <summary>
        /// O mundo foi recentrado (origem flutuante): as gotas vivas, em espaço de mundo, ficariam 1 km
        /// para trás. Recomeça a chuva já cheia em volta do jogador (acontece uma vez por km).
        /// </summary>
        private void AoRecentrar(Vector3 deslocamento)
        {
            if (chuva == null || !chuva.isPlaying) return;
            chuva.Simulate(1f, true, true);
            chuva.Play();
        }

        /// <summary>Muda a tempestade (0 = tempo bom, 1 = tempestade forte). Imediato = sem transição.</summary>
        public void Definir(float intensidade, bool imediato = false)
        {
            alvo = Mathf.Clamp01(intensidade);
            if (!imediato) return;
            atual = alvo;
            tempoRelampago = -1f; // nenhum clarão pela metade
            CicloDia.Relampago = 0f;
            Aplicar();
            if (chuva == null) return;
            if (atual > 0f)
            {
                // Já começa chovendo (sem esperar as gotas caírem do alto).
                chuva.Simulate(1f, true, true);
                chuva.Play();
            }
            else chuva.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            atual = Mathf.MoveTowards(atual, alvo, velocidadeTransicao * dt);
            AtualizarRelampago(dt);
            Aplicar();
        }

        private void Aplicar()
        {
            CicloDia.IntensidadeTempestade = atual;
            Ondas.MultiplicadorAmplitude = Mathf.Lerp(1f, ondasNoMaximo, atual);
            if (chuva == null) return;

            ParticleSystem.EmissionModule emissao = chuva.emission;
            float gotas = chuvaMaxima * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1f, atual));
            emissao.rateOverTime = gotas;
            if (gotas > 0f && !chuva.isPlaying) chuva.Play();
            else if (gotas <= 0f && chuva.isPlaying && chuva.particleCount == 0) chuva.Stop();
        }

        /// <summary>Clarão duplo (sobe rápido, cai devagar), de tempos em tempos, só com tempestade forte.</summary>
        private void AtualizarRelampago(float dt)
        {
            float clarao = 0f;
            if (!Relampagos) tempoRelampago = -1f;
            if (tempoRelampago >= 0f)
            {
                tempoRelampago += dt;
                clarao = Pulso(tempoRelampago, 0f) + 0.7f * Pulso(tempoRelampago, 0.16f);
                if (tempoRelampago > 0.8f) tempoRelampago = -1f;
            }
            else if (Relampagos && atual > 0.6f)
            {
                proximoRelampago -= dt;
                if (proximoRelampago <= 0f)
                {
                    tempoRelampago = 0f;
                    proximoRelampago = Random.Range(intervaloRelampagos.x, intervaloRelampagos.y);
                }
            }
            CicloDia.Relampago = Mathf.Clamp01(clarao) * Mathf.InverseLerp(0.6f, 1f, atual);
        }

        private static float Pulso(float tempo, float inicio)
        {
            float t = tempo - inicio;
            if (t < 0f) return 0f;
            if (t < 0.05f) return t / 0.05f;
            return Mathf.Exp(-(t - 0.05f) * 9f);
        }
    }
}
