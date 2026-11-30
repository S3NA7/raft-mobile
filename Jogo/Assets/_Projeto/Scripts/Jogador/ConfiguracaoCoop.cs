using Jogo.Core;
using UnityEngine;

namespace Jogo.Jogador
{
    [CreateAssetMenu(menuName = "Jogo/Configuração cooperativo")]
    public sealed class ConfiguracaoCoop : ScriptableObject
    {
        public EscalaCoop vidaTubaroes = new EscalaCoop();
        public EscalaCoop numeroEsqueletos = new EscalaCoop();
        public EscalaCoop vidaChefe = new EscalaCoop();
        public EscalaCoop saque = new EscalaCoop();
    }
}
