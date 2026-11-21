using UnityEngine;

namespace Jogo.Qualidade
{
    /// <summary>
    /// Números de desempenho e qualidade, ajustáveis sem mexer no código.
    /// O asset fica em Resources/ConfiguracaoQualidade (criado por Jogo > Configurar perfis de qualidade).
    /// </summary>
    [CreateAssetMenu(fileName = "ConfiguracaoQualidade", menuName = "Jogo/Configuração de qualidade")]
    public class ConfiguracaoQualidade : ScriptableObject
    {
        [Header("Taxa de quadros")]
        [Tooltip("Quadros por segundo que o jogo tenta manter. Meta do plano: 60.")]
        [Range(30, 120)] public int fpsAlvo = 60;

        private static ConfiguracaoQualidade atual;

        /// <summary>A configuração em uso. Se o asset não existir, usa os valores padrão.</summary>
        public static ConfiguracaoQualidade Atual
        {
            get
            {
                if (atual == null)
                {
                    atual = Resources.Load<ConfiguracaoQualidade>("ConfiguracaoQualidade");
                    if (atual == null) atual = CreateInstance<ConfiguracaoQualidade>();
                }
                return atual;
            }
        }
    }
}
