using UnityEngine;

namespace Jogo.Mundo.Vulcao
{
    /// <summary>
    /// Animador leve e sem transparência para o vapor das saídas, a pluma de fumaça da cratera
    /// e as cinzas/brasas vulcânicas (E12, GDD 0.2 e 23: sem ParticleSystem pesado no celular).
    /// Move peças low-poly opacas já instanciadas em ciclo contínuo com zero alocação por quadro.
    /// </summary>
    public class AnimadorVaporCinzas : MonoBehaviour
    {
        [Tooltip("Peças low-poly filhas animadas em subida contínua.")]
        [SerializeField] private Transform[] pecas = new Transform[0];

        [Tooltip("Altura total de subida (m) antes de reiniciar na base.")]
        [Min(0.2f)] [SerializeField] private float alturaSubida = 3.0f;

        [Tooltip("Velocidade de subida em ciclos por segundo.")]
        [Min(0.02f)] [SerializeField] private float velocidadeCiclo = 0.45f;

        [Tooltip("Desvio lateral/espiral máximo durante a subida (m).")]
        [SerializeField] private float raioDeriva = 0.28f;

        [Tooltip("Escala inicial, de pico (meio da subida) e final de cada peça.")]
        [SerializeField] private float escalaMinima = 0.25f;
        [SerializeField] private float escalaMaxima = 1.05f;
        [SerializeField] private float velocidadeGiro = 28f;

        [Tooltip("Fase fixa inicial para variar o movimento entre emissores vizinhos.")]
        [SerializeField] private float deslocamentoFase;

        private float tempo;

        private void OnEnable()
        {
            AtualizarPecas(0f);
        }

        private void Update()
        {
            if (pecas == null || pecas.Length == 0) return;
            tempo += Time.deltaTime * velocidadeCiclo;
            AtualizarPecas(tempo);
        }

        private void AtualizarPecas(float tBase)
        {
            int n = pecas.Length;
            float passo = 1f / n;

            for (int i = 0; i < n; i++)
            {
                Transform peca = pecas[i];
                if (peca == null) continue;

                float ciclo = tBase + deslocamentoFase + i * passo;
                float u = ciclo - Mathf.Floor(ciclo); // 0..1

                // Sobe suavemente e deriva em pequena espiral conforme o índice.
                float ang = (u * 5.2f) + i * 2.1f;
                float deriva = raioDeriva * u;
                float x = Mathf.Cos(ang) * deriva;
                float z = Mathf.Sin(ang) * deriva;
                float y = u * alturaSubida;

                // Cresce rápido na saída e encolhe até sumir no topo (sem alfa/transparência!).
                float curvaEscala = Mathf.Sin(u * Mathf.PI);
                float escala = Mathf.Lerp(escalaMinima, escalaMaxima, curvaEscala);

                peca.localPosition = new Vector3(x, y, z);
                peca.localScale = new Vector3(escala, escala, escala);
                peca.localRotation = Quaternion.Euler(u * velocidadeGiro, i * 53f + u * velocidadeGiro * 1.4f, 0f);
            }
        }
    }
}
