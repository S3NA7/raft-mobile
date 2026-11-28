using UnityEngine;

namespace Jogo.Combate
{
    [System.Serializable]
    public struct RetornoArma
    {
        public Vector3 impulsoMao, giroMao;
        [Min(0f)] public float intensidadeCamera;
        [Min(0.01f)] public float duracaoCamera;
        [Min(1f)] public float frequenciaCamera;

        public RetornoArma(Vector3 impulso, Vector3 giro, float intensidade, float duracao, float frequencia)
        {
            impulsoMao = impulso; giroMao = giro;
            intensidadeCamera = intensidade; duracaoCamera = duracao; frequenciaCamera = frequencia;
        }
    }

    [CreateAssetMenu(menuName = "Jogo/Combate/Configuração")]
    public sealed class ConfiguracaoCombate : ScriptableObject
    {
        public ArmaDefinicao[] armas;
        public EfeitoImpacto prefabImpacto;
        public GameObject prefabAlvoTeste;
        public Jogo.Itens.ReceitaDefinicao receitaCanhaoTeste;
        // Boca do modelo autoral da E5; usada quando o prefab não tem marcador Cano.
        public Vector3 bocaSinalizadorLocal = new Vector3(0f, 0.107f, 0.246f);
        [Min(1)] public int impactosNoPool = 12;
        [Min(0f)] public float duracaoBarraAlvo = 3f;
        [Min(0.1f)] public float duracaoReviver = 1.5f;
        [Min(0.01f)] public float duracaoPiscada = 0.16f;
        public Color corPiscada = new Color(1f, 0.55f, 0.4f);
        [Header("Sensação do combate (M2-01)")]
        [Min(0.01f)] public float fatorDuracaoPiscada = 1.125f;
        [Range(0f, 1f)] public float clareamentoPiscada = 0.7f;
        [Range(1f, 2f)] public float intensidadePiscada = 1.4f;
        [Range(0f, 1f)] public float fracaoPicoPiscada = 0.45f;
        [Range(1, 16)] public int particulasImpacto = 6;
        [Range(1, 16)] public int particulasImpactoForte = 10;
        [Min(0.01f)] public float vidaParticulaImpacto = 0.24f;
        [Min(0.001f)] public float tamanhoParticulaImpacto = 0.055f;
        [Min(1)] public int vibracaoAcertoMs = 15;
        [Min(1)] public int vibracaoForteMs = 30;
        [Min(0f)] public float intervaloVibracao = 0.12f;
        [Range(0f, 1f)] public float fracaoConeCentral = 0.5f;
        [Min(1f)] public float velocidadeOlharReduzAssistencia = 180f;
        [Range(0f, 1f)] public float assistenciaMinimaArrasto = 0.35f;
        [Min(0.01f)] public float suavizacaoAssistencia = 16f;
        public RetornoArma retornoCorpoACorpo = new RetornoArma(
            new Vector3(0.08f, 0.04f, -1.2f), new Vector3(-20f, 12f, -8f), 0.34f, 0.13f, 32f);
        public RetornoArma retornoDistancia = new RetornoArma(
            new Vector3(0f, 0.06f, -1.1f), new Vector3(-28f, 5f, -4f), 0.16f, 0.10f, 38f);
        public RetornoArma retornoCanhao = new RetornoArma(
            new Vector3(0f, 0.1f, -2f), new Vector3(-45f, 8f, -10f), 0.52f, 0.21f, 24f);

        public RetornoArma Retorno(TipoArma tipo) => tipo == TipoArma.Canhao ? retornoCanhao
            : tipo == TipoArma.Distancia ? retornoDistancia : retornoCorpoACorpo;
        [Min(0.1f)] public float distanciaOperarCanhao = 3f;
        [Min(1f)] public float distanciaAlvoTeste = 40f;
        [Min(1f)] public float vidaAlvoTeste = 300f;
        private static ConfiguracaoCombate atual;
        public static ConfiguracaoCombate Atual => atual != null ? atual : atual = Resources.Load<ConfiguracaoCombate>("Combate/Configuracao");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => atual = null;
    }
}
