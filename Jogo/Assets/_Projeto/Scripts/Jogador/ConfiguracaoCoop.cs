using Jogo.Core;
using UnityEngine;

namespace Jogo.Jogador
{
    [CreateAssetMenu(menuName = "Jogo/Configuração cooperativo")]
    public sealed class ConfiguracaoCoop : ScriptableObject
    {
        private static ConfiguracaoCoop atual;
        public static ConfiguracaoCoop Atual
        {
            get
            {
                if (atual != null) return atual;
                atual = Resources.Load<ConfiguracaoCoop>("ConfiguracaoCoop");
                if (atual == null)
                {
                    atual = CreateInstance<ConfiguracaoCoop>();
                    atual.name = "Configuração cooperativo (padrão)";
                    atual.hideFlags = HideFlags.HideAndDontSave;
                }
                return atual;
            }
        }

        [Header("Reviver um amigo")]
        [Tooltip("Alcance em metros. Padrão técnico ajustável; o GDD não determina esta distância.")]
        [Min(0f)] public float distanciaReviver = 2.5f;
        public int prioridadeReviver = 100;

        // O GDD não define escalas numéricas para o cooperativo: todas começam neutras.
        public EscalaCoop vidaTubaroes = new EscalaCoop();
        public EscalaCoop numeroEsqueletos = new EscalaCoop();
        public EscalaCoop vidaChefe = new EscalaCoop();
        public EscalaCoop saque = new EscalaCoop();
    }
}
