using Jogo.Core;
using Jogo.Progressao;
using UnityEngine;

namespace Jogo.Inimigos.Piratas
{
    /// <summary>
    /// Definição de um navio pirata em ScriptableObject (E9, GDD 11 e 20).
    /// Asset do tier 1 em Resources/Piratas/navio_tier1.asset (criado por MontarNavio).
    /// </summary>
    [CreateAssetMenu(fileName = "navio_tier1", menuName = "Jogo/Piratas/Definição de navio")]
    public sealed class NavioPirataDefinicao : ScriptableObject
    {
        [Header("Identidade")]
        [Range(1, 3)] public int tier = 1;
        [Min(1)] public int nivelMinimo = LogicaDiretorPiratas.NivelMinimoTier1;

        [Header("Pontos fracos (vida)")]
        [Min(1f)] public float vidaCanhao = 120f;
        [Min(1f)] public float vidaMastro = 160f;
        [Min(1f)] public float vidaLeme = 110f;

        [Header("Navegação (m/s e graus/s)")]
        [Min(0.5f)] public float velocidadeAproximacao = 6.5f;
        [Min(0.5f)] public float velocidadeCombate = 4.2f;
        [Min(0.5f)] public float velocidadeEncostar = 4.5f;
        [Min(0.5f)] public float velocidadeFuga = 7.5f;
        [Min(5f)] public float velocidadeGiro = 28f;
        [Min(5f)] public float velocidadeGiroLemeQuebrado = 32f;

        [Header("Distâncias e tempos (GDD 0.3 e 11)")]
        [Min(40f)] public float distanciaAvistar = 200f;
        [Min(15f)] public float distanciaCombate = 38f;
        [Min(80f)] public float distanciaDesistencia = 250f;
        [Min(1f)] public float folgaEncostar = 2.8f;
        [Min(1f)] public float tempoAvisoAvistado = 6f;
        [Min(30f)] public float tempoIgnorado = 300f;
        [Min(30f)] public float tempoRendidoMaximo = 240f;
        [Min(2f)] public float tempoAfundando = 12f;

        [Header("Canhões (GDD 11.2)")]
        [Min(1f)] public float intervaloTiro = 6.5f;
        [Min(0.5f)] public float tempoAvisoTiro = 2.0f;
        [Min(0.5f)] public float tempoVooBala = 2.2f;
        [Min(1f)] public float gravidadeBala = 9.81f;
        [Min(1f)] public float danoBalaJangada = 35f;
        [Min(1f)] public float danoBalaJogador = 24f;
        [Min(0.5f)] public float raioDanoBala = 2.4f;
        [Range(0f, 1f)] public float chanceErroProposital = 0.45f;
        [Min(0.5f)] public float raioErroProposital = 3.5f;

        [Header("Saque e XP (GDD 5 e 11.6)")]
        public EntradaLoot[] tabelaLoot = new EntradaLoot[0];
        public string idReceitaBlueprint = LogicaLootNavio.IdReceitaCanhao;
        [Range(0f, 1f)] public float chanceMapa = 0.35f;
        public string fonteXPRendicao = FontesXP.NavioTier1;
        public string fonteXPSaque = FontesXP.NavioSaquear;

        private static NavioPirataDefinicao padraoTier1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar() => padraoTier1 = null;

        /// <summary>Carrega Resources/Piratas/navio_tier1.asset ou usa um padrão em memória.</summary>
        public static NavioPirataDefinicao Tier1
        {
            get
            {
                if (padraoTier1 == null)
                {
                    padraoTier1 = Resources.Load<NavioPirataDefinicao>("Piratas/navio_tier1");
                    if (padraoTier1 == null) padraoTier1 = CriarPadraoTier1();
                }
                return padraoTier1;
            }
        }

        public static NavioPirataDefinicao CriarPadraoTier1()
        {
            var def = CreateInstance<NavioPirataDefinicao>();
            def.AplicarPadraoTier1();
            return def;
        }

        public void AplicarPadraoTier1()
        {
            tier = 1;
            nivelMinimo = LogicaDiretorPiratas.NivelMinimoTier1;
            vidaCanhao = 120f;
            vidaMastro = 160f;
            vidaLeme = 110f;
            velocidadeAproximacao = 6.5f;
            velocidadeCombate = 4.2f;
            velocidadeEncostar = 4.5f;
            velocidadeFuga = 7.5f;
            velocidadeGiro = 28f;
            velocidadeGiroLemeQuebrado = 32f;
            distanciaAvistar = 200f;
            distanciaCombate = 38f;
            distanciaDesistencia = 250f;
            folgaEncostar = 2.8f;
            tempoAvisoAvistado = 6f;
            tempoIgnorado = 300f;
            tempoRendidoMaximo = 240f;
            tempoAfundando = 12f;
            intervaloTiro = 6.5f;
            tempoAvisoTiro = 2.0f;
            tempoVooBala = 2.2f;
            gravidadeBala = 9.81f;
            danoBalaJangada = 35f;
            danoBalaJogador = 24f;
            raioDanoBala = 2.4f;
            chanceErroProposital = 0.45f;
            raioErroProposital = 3.5f;
            tabelaLoot = LogicaLootNavio.CriarTabelaPadraoTier1();
            idReceitaBlueprint = LogicaLootNavio.IdReceitaCanhao;
            chanceMapa = 0.35f;
            fonteXPRendicao = FontesXP.NavioTier1;
            fonteXPSaque = FontesXP.NavioSaquear;
        }

        public ConfigNavio ParaConfig()
        {
            return new ConfigNavio
            {
                distanciaAvistar = distanciaAvistar,
                distanciaCombate = distanciaCombate,
                distanciaDesistencia = distanciaDesistencia,
                tempoAvisoAvistado = tempoAvisoAvistado,
                tempoIgnorado = tempoIgnorado,
                tempoRendidoMaximo = tempoRendidoMaximo,
                tempoAfundando = tempoAfundando,
            };
        }
    }
}
