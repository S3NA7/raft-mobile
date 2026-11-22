using UnityEngine;

namespace Jogo.Mundo
{
    /// <summary>
    /// Catálogo dos recursos visuais de sensação e partículas (P7): sprite da vinheta de dano
    /// e prefabs de partículas das estações e coleta. Fica em Resources/CatalogoEfeitos.asset
    /// e é preenchido pelo editor (Jogo > Montar efeitos e partículas (P7)).
    /// </summary>
    [CreateAssetMenu(fileName = "CatalogoEfeitos", menuName = "Jogo/Catálogo de efeitos")]
    public class CatalogoEfeitos : ScriptableObject
    {
        [Header("Interface (P7-02)")]
        [Tooltip("Sprite de vinheta gerado em Assets/_Projeto/UI/Sprites/vinheta_dano.png.")]
        public Sprite vinhetaDano;

        [Header("Partículas das estações (P7-03)")]
        public GameObject fogoGrelha;
        public GameObject fumacaGrelha;
        public GameObject vaporPurificador;

        [Header("Partículas de coleta (P7-03)")]
        public GameObject folhasColeta;

        private static CatalogoEfeitos atual;
        private static bool consultou;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            atual = null;
            consultou = false;
        }

        /// <summary>Catálogo carregado uma única vez de Resources/CatalogoEfeitos (ou null se ainda não montado).</summary>
        public static CatalogoEfeitos Atual
        {
            get
            {
                if (!consultou)
                {
                    atual = Resources.Load<CatalogoEfeitos>("CatalogoEfeitos");
                    consultou = true;
                }
                return atual;
            }
        }
    }
}
