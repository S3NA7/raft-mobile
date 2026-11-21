using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Valores das ondas do mar. Ficam num asset (arquivo de dados) para dar pra
    /// ajustar no Inspector sem mexer no código.
    /// </summary>
    [CreateAssetMenu(fileName = "ConfiguracaoOndas", menuName = "Jogo/Configuração de Ondas")]
    public class ConfiguracaoOndas : ScriptableObject
    {
        /// <summary>O shader do oceano soma no máximo 3 ondas. Ondas a mais são ignoradas.</summary>
        public const int MaximoDeOndas = 3;

        [System.Serializable]
        public struct Onda
        {
            [Tooltip("Para onde a onda anda, no plano X/Z do mundo.")]
            public Vector2 direcao;

            [Tooltip("Altura da onda, em metros.")]
            [Min(0f)] public float amplitude;

            [Tooltip("Distância entre duas cristas, em metros.")]
            [Min(0.1f)] public float comprimento;

            [Tooltip("Velocidade com que a onda anda, em metros por segundo.")]
            [Min(0f)] public float velocidade;
        }

        [Tooltip("Até 3 ondas. A primeira deve ser a maior (o 'balanço' principal do mar).")]
        public Onda[] ondas =
        {
            new Onda { direcao = new Vector2(1f, 0.3f),   amplitude = 0.35f, comprimento = 18f, velocidade = 3f },
            new Onda { direcao = new Vector2(-0.4f, 1f),  amplitude = 0.20f, comprimento = 9f,  velocidade = 2.2f },
            new Onda { direcao = new Vector2(0.7f, -0.7f), amplitude = 0.08f, comprimento = 4f,  velocidade = 1.5f },
        };
    }
}
