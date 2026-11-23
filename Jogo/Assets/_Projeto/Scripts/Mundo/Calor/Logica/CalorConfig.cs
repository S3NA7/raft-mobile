using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Números do calor (GDD seção 9), editáveis no asset Resources/CalorConfig.</summary>
    [CreateAssetMenu(fileName = "CalorConfig", menuName = "Jogo/Configuração do calor")]
    public class CalorConfig : ScriptableObject
    {
        [Tooltip("Multiplicador da sede em cada nível de calor (0 a 3), sem proteção.")]
        public float[] multiplicadorSede = { 1f, 1.3f, 1.6f, 2.5f };
        [Tooltip("Dano por segundo em cada nível, sem roupa térmica (só o nível 3 machuca).")]
        public float[] danoPorSegundo = { 0f, 0f, 0f, 2f };
        [Tooltip("Com roupa térmica no nível 3: sem dano e sede com este multiplicador.")]
        public float sedeComRoupaTermica = 1.5f;
        [Tooltip("Hora do dia (0 a 1) em que o sol do meio-dia esquenta mais um nível (zonas que pedem isso).")]
        public float inicioSolForte = 0.42f;
        public float fimSolForte = 0.62f;

        public static CalorConfig Padrao => padrao != null ? padrao : (padrao = CreateInstance<CalorConfig>());
        private static CalorConfig padrao;
    }
}
