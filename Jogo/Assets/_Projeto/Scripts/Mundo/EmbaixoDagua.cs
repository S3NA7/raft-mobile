using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Embaixo d'água (P2-07): descobre se a câmera está abaixo da superfície (onda no ponto da câmera)
    /// e liga o modo submerso: o <see cref="CicloDia"/> troca a neblina por uma turquesa curta que
    /// escurece com a profundidade, o céu (Jogo/Ceu) vira a cor da água funda, o mar mostra a
    /// superfície vista de baixo e aparecem partículas em suspensão em volta da câmera.
    /// Sem lixo de memória por quadro.
    /// </summary>
    [DefaultExecutionOrder(80)] // depois do jogador mover a câmera (50) e antes do CicloDia (90)
    public class EmbaixoDagua : MonoBehaviour
    {
        /// <summary>A câmera está embaixo d'água neste quadro?</summary>
        public static bool Submerso { get; private set; }

        /// <summary>Quantos metros a câmera está abaixo da superfície (0 fora d'água).</summary>
        public static float Profundidade { get; private set; }

        [Tooltip("Partículas em suspensão (presas à câmera), ligadas só embaixo d'água.")]
        [SerializeField] private ParticleSystem particulas;
        [Tooltip("Raios de sol descendo da superfície (P2-07), ligados só embaixo d'água.")]
        [SerializeField] private GameObject raios;

        private static readonly int IdSubmerso = Shader.PropertyToID("_Submerso");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos()
        {
            Submerso = false;
            Profundidade = 0f;
        }

        private void OnDisable()
        {
            if (particulas != null) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (raios != null) raios.SetActive(false);
            Submerso = false;
            Profundidade = 0f;
            Shader.SetGlobalFloat(IdSubmerso, 0f);
        }

        private void Update()
        {
            Camera camera = Camera.main;
            Ondas ondas = Ondas.Instancia;
            bool submerso = false;
            float profundidade = 0f;
            if (camera != null && ondas != null)
            {
                Vector3 posicao = camera.transform.position;
                // Uma folga de 5 cm: rente à superfície ainda conta como fora (sem piscar).
                profundidade = ondas.AlturaEm(posicao) - posicao.y;
                submerso = profundidade > 0.05f;
            }
            Submerso = submerso;
            Profundidade = submerso ? profundidade : 0f;
            Shader.SetGlobalFloat(IdSubmerso, submerso ? 1f : 0f);

            if (raios != null)
            {
                if (raios.activeSelf != submerso) raios.SetActive(submerso);
                // Os raios descem da superfície logo acima da câmera.
                if (submerso && camera != null)
                {
                    Vector3 c = camera.transform.position;
                    raios.transform.position = new Vector3(c.x, c.y + profundidade, c.z);
                }
            }

            if (particulas == null) return;
            if (submerso && !particulas.isPlaying) particulas.Play();
            else if (!submerso && particulas.isPlaying) particulas.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
