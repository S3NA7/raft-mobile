using UnityEngine;
using UnityEngine.Rendering.Universal;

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

        [Header("Qualidade automática (seção 3 do plano)")]
        [Tooltip("Troca o perfil sozinha conforme o celular aguenta. No editor fica sempre desligada.")]
        public bool automatica = true;

        [Tooltip("Tempo de trabalho do quadro (o maior entre CPU e GPU) acima disto, em ms, conta como lento.")]
        public float limiteMsBaixar = 17.5f;

        [Tooltip("Segundos seguidos lento até baixar a qualidade.")]
        public float segundosParaBaixar = 5f;

        [Tooltip("Tempo de trabalho abaixo disto, em ms, conta como folgado (o perfil de cima deve caber).")]
        public float limiteMsSubir = 12f;

        [Tooltip("Segundos seguidos folgado e frio até subir. Alto de propósito: sobe de volta devagar.")]
        public float segundosParaSubir = 30f;

        [Tooltip("Aquecimento do Android que baixa a qualidade na hora (2 = moderado).")]
        [Range(1, 6)] public int termicoParaBaixar = 2;

        [Tooltip("Aquecimento máximo para poder subir (0 = normal).")]
        [Range(0, 5)] public int termicoMaximoParaSubir = 0;

        [Tooltip("Segundos sem mexer depois de cada mudança, para não ficar oscilando.")]
        public float esperaDepoisDeMudar = 10f;

        [Tooltip("Degraus de resolução tentados antes de trocar de perfil.")]
        [Range(0, 6)] public int degrausResolucao = 3;

        [Tooltip("Quanto cada degrau tira da resolução do perfil (0,05 = 5%).")]
        [Range(0.01f, 0.2f)] public float tamanhoDegrau = 0.05f;

        [Tooltip("Se cair de novo até este tempo (s) depois de subir, a próxima subida para aquele nível exige o dobro de folga.")]
        public float janelaConfirmacao = 60f;

        [Tooltip("M5-03: trocar de PERFIL (asset do URP, que trava) exige este múltiplo do tempo de um degrau de resolução.")]
        [Range(1f, 4f)] public float multiplicadorTrocaPerfil = 2f;

        [Tooltip("Segundos ignorados ao abrir o jogo ou voltar do segundo plano (o carregamento não conta como lentidão).")]
        public float segundosAquecimento = 5f;

        [Header("Antisserrilhado da câmera por perfil (Baixo, Médio, Alto)")]
        [Tooltip("O Alto usa MSAA 2× (no asset do URP); o Médio usa FXAA na câmera; o Baixo, nenhum.")]
        public AntialiasingMode[] antisserrilhado =
        {
            AntialiasingMode.None,
            AntialiasingMode.FastApproximateAntialiasing,
            AntialiasingMode.None,
        };

        /// <summary>As regras no formato do <see cref="DecisorQualidade"/>.</summary>
        public RegrasQualidade Regras => new RegrasQualidade
        {
            limiteMsBaixar = limiteMsBaixar,
            segundosParaBaixar = segundosParaBaixar,
            limiteMsSubir = limiteMsSubir,
            segundosParaSubir = segundosParaSubir,
            termicoParaBaixar = termicoParaBaixar,
            termicoMaximoParaSubir = termicoMaximoParaSubir,
            esperaDepoisDeMudar = esperaDepoisDeMudar,
            degrausResolucao = degrausResolucao,
            tamanhoDegrau = tamanhoDegrau,
            janelaConfirmacao = janelaConfirmacao,
            multiplicadorTrocaPerfil = multiplicadorTrocaPerfil,
        };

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
