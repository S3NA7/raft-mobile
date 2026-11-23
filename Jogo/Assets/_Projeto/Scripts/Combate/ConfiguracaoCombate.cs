using UnityEngine;

namespace Jogo.Combate
{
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
        [Min(0.1f)] public float distanciaOperarCanhao = 3f;
        [Min(1f)] public float distanciaAlvoTeste = 40f;
        [Min(1f)] public float vidaAlvoTeste = 300f;
        private static ConfiguracaoCombate atual;
        public static ConfiguracaoCombate Atual => atual != null ? atual : atual = Resources.Load<ConfiguracaoCombate>("Combate/Configuracao");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => atual = null;
    }
}
