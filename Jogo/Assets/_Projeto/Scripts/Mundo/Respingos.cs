using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Respingos na água (P2-06): um único sistema de partículas reaproveitado para todo mundo
    /// (gancho e boia caindo, jogador entrando no mar, tubarão mordendo ou levando golpe).
    /// Quem chama usa <see cref="Em"/>; não cria objeto nem lixo de memória por respingo.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class Respingos : MonoBehaviour
    {
        private static Respingos instancia;

        [Tooltip("Gotas num respingo de força 1.")]
        [SerializeField] private int gotasPorForca = 14;

        private ParticleSystem particulas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos() => instancia = null;

        private void Awake()
        {
            instancia = this;
            particulas = GetComponent<ParticleSystem>();
        }

        private void OnDestroy()
        {
            if (instancia == this) instancia = null;
        }

        /// <summary>
        /// Um respingo no ponto (normalmente na superfície). Força 0,3 = boia caindo, 0,6 = gancho,
        /// 1 = jogador pulando na água, 1,5 = tubarão.
        /// </summary>
        public static void Em(Vector3 posicao, float forca)
        {
            if (instancia == null || forca <= 0f) return;
            instancia.Emitir(posicao, forca);
        }

        private void Emitir(Vector3 posicao, float forca)
        {
            var parametros = new ParticleSystem.EmitParams
            {
                position = posicao,
                applyShapeToPosition = true,
                startSize = Mathf.Lerp(0.08f, 0.2f, Mathf.Clamp01(forca / 1.5f)),
            };
            int gotas = Mathf.Clamp(Mathf.RoundToInt(gotasPorForca * forca), 3, 40);
            // A faixa de velocidade (0,7 a 1,2) é multiplicada pela força. O startSpeedMultiplier não
            // serve: com duas constantes ele só mexe no máximo.
            ParticleSystem.MainModule principal = particulas.main;
            float escala = Mathf.Lerp(2.2f, 5f, Mathf.Clamp01(forca / 1.5f));
            principal.startSpeed = new ParticleSystem.MinMaxCurve(0.7f * escala, 1.2f * escala);
            particulas.Emit(parametros, gotas);
        }
    }
}
