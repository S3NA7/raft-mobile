using System;
using UnityEngine;

namespace Jogo.Progressao
{
    /// <summary>IDs fixos das fontes de XP (GDD seção 5). Usados na config e nas chamadas a GanharXP.</summary>
    public static class FontesXP
    {
        public const string Gancho = "gancho";
        public const string Pesca = "pesca";
        public const string Fabricar = "fabricar";
        public const string Construir = "construir";
        public const string TubaraoEspantar = "tubarao_espantar";
        public const string TubaraoMatar = "tubarao_matar";
        public const string Ilha = "ilha";
        public const string Puzzle = "puzzle";
        public const string Colecionavel = "colecionavel";
        public const string NavioTier1 = "navio_t1";
        public const string NavioTier2 = "navio_t2";
        public const string NavioTier3 = "navio_t3";
        public const string NavioSaquear = "navio_saquear";
        public const string AviaoTier1 = "aviao_t1";
        public const string AviaoTier2 = "aviao_t2";
        public const string AviaoTier3 = "aviao_t3";
    }

    /// <summary>IDs fixos dos marcos desbloqueados por nível (GDD seção 5).</summary>
    public static class DesbloqueiosProgressao
    {
        public const string IlhaSavana = "ilha_savana";
        public const string AviaoTier1 = "aviao_t1";
        public const string PiratasTier1 = "piratas_t1";
        public const string IlhaCaverna = "ilha_caverna";
        public const string AviaoTier2 = "aviao_t2";
        public const string PiratasTier2 = "piratas_t2";
        public const string IlhaPirata = "ilha_pirata";
        public const string AviaoTier3 = "aviao_t3";
        public const string PiratasTier3 = "piratas_t3";
        public const string IlhaVulcao = "ilha_vulcao";
        public const string FarolResgate = "farol_resgate";
    }

    /// <summary>Configuração de uma fonte de XP: valor padrão e teto por janela anti-grind.</summary>
    [Serializable]
    public struct FonteXP
    {
        public string id;
        [Min(0)] public int xpPadrao;
        [Tooltip("Máximo de XP desta fonte em uma janela de tempo (0 = sem teto).")]
        [Min(0)] public int tetoPorJanela;

        public FonteXP(string id, int xpPadrao, int tetoPorJanela)
        {
            this.id = id;
            this.xpPadrao = xpPadrao;
            this.tetoPorJanela = tetoPorJanela;
        }
    }

    /// <summary>Um marco desbloqueado ao alcançar um nível.</summary>
    [Serializable]
    public struct DesbloqueioNivel
    {
        [Min(1)] public int nivel;
        public string id;
        [Tooltip("Chave na tabela de textos (pt-BR.json) com o nome curto do que foi liberado.")]
        public string chaveTexto;

        public DesbloqueioNivel(int nivel, string id, string chaveTexto)
        {
            this.nivel = nivel;
            this.id = id;
            this.chaveTexto = chaveTexto;
        }
    }

    /// <summary>
    /// Configuração de progressão (E2, GDD seções 5 e 20): curva 80 + 40·n, nível máximo 20,
    /// fontes de XP com teto em janela de 10 minutos e tabela de desbloqueios por nível.
    /// Asset padrão em Resources/ConfigProgressao.asset (criado por Jogo > Montar progressão (E2)).
    /// </summary>
    [CreateAssetMenu(fileName = "ConfigProgressao", menuName = "Jogo/Configuração de progressão")]
    public class ConfigProgressao : ScriptableObject
    {
        [Header("Curva de nível (xpBase + xpPorNivel * nivel)")]
        [Tooltip("M6-01: 60 + 100·n (total até o 20: 20.140 XP) — jogador médio chega ao 20 em ~12 h (GDD: 12–18 h).")]
        [Min(1)] public int xpBase = 60;
        [Min(0)] public int xpPorNivel = 100;
        [Min(1)] public int nivelMaximo = 20;

        [Header("Janela anti-grind")]
        [Tooltip("Duração da janela de teto de XP em segundos de tempo de jogo (padrão: 600 s = 10 min).")]
        [Min(1f)] public double duracaoJanelaSegundos = 600d;

        [Header("Fontes de XP (GDD seção 5)")]
        public FonteXP[] fontes = new FonteXP[0];

        [Header("Desbloqueios por nível (GDD seção 5)")]
        public DesbloqueioNivel[] desbloqueios = new DesbloqueioNivel[0];

        private static ConfigProgressao atual;
        private static bool consultou;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Limpar()
        {
            atual = null;
            consultou = false;
        }

        /// <summary>Configuração em uso. Se o asset não existir, usa uma instância em memória com os valores da seção 5.</summary>
        public static ConfigProgressao Atual
        {
            get
            {
                if (!consultou)
                {
                    consultou = true;
                    atual = Resources.Load<ConfigProgressao>("ConfigProgressao");
                    if (atual == null) atual = CriarPadrao();
                }
                else if (atual == null)
                {
                    atual = CriarPadrao();
                }
                return atual;
            }
        }

        /// <summary>Cria uma instância em memória preenchida com os números da seção 5 do GDD.</summary>
        public static ConfigProgressao CriarPadrao()
        {
            ConfigProgressao config = CreateInstance<ConfigProgressao>();
            config.AplicarPadroes();
            return config;
        }

        /// <summary>Preenche todos os campos com a tabela da seção 5 do GDD v1.1.</summary>
        public void AplicarPadroes()
        {
            xpBase = 60;     // M6-01 (antes 80 + 40·n: nível 20 em 3–5 h na simulação)
            xpPorNivel = 100;
            nivelMaximo = 20;
            duracaoJanelaSegundos = 600d;

            fontes = new[]
            {
                new FonteXP(FontesXP.Gancho, 1, 60),
                new FonteXP(FontesXP.Pesca, 3, 45),
                new FonteXP(FontesXP.Fabricar, 20, 0),
                new FonteXP(FontesXP.Construir, 2, 40),
                new FonteXP(FontesXP.TubaraoEspantar, 25, 50), // M6-01: o tubarão volta a cada ~2 min; sem teto virava a maior fonte de XP
                new FonteXP(FontesXP.TubaraoMatar, 60, 0),
                new FonteXP(FontesXP.Ilha, 100, 0),
                new FonteXP(FontesXP.Puzzle, 100, 0),
                new FonteXP(FontesXP.Colecionavel, 30, 0),
                new FonteXP(FontesXP.NavioTier1, 150, 0),
                new FonteXP(FontesXP.NavioTier2, 250, 0),
                new FonteXP(FontesXP.NavioTier3, 400, 0),
                new FonteXP(FontesXP.NavioSaquear, 50, 0),
                new FonteXP(FontesXP.AviaoTier1, 80, 0),
                new FonteXP(FontesXP.AviaoTier2, 120, 0),
                new FonteXP(FontesXP.AviaoTier3, 160, 0),
            };

            desbloqueios = new[]
            {
                new DesbloqueioNivel(3, DesbloqueiosProgressao.IlhaSavana, "progressao.desbloqueio.ilha_savana"),
                new DesbloqueioNivel(5, DesbloqueiosProgressao.AviaoTier1, "progressao.desbloqueio.aviao_t1"),
                new DesbloqueioNivel(6, DesbloqueiosProgressao.PiratasTier1, "progressao.desbloqueio.piratas_t1"),
                new DesbloqueioNivel(8, DesbloqueiosProgressao.IlhaCaverna, "progressao.desbloqueio.ilha_caverna"),
                new DesbloqueioNivel(10, DesbloqueiosProgressao.AviaoTier2, "progressao.desbloqueio.aviao_t2"),
                new DesbloqueioNivel(11, DesbloqueiosProgressao.PiratasTier2, "progressao.desbloqueio.piratas_t2"),
                new DesbloqueioNivel(13, DesbloqueiosProgressao.IlhaPirata, "progressao.desbloqueio.ilha_pirata"),
                new DesbloqueioNivel(15, DesbloqueiosProgressao.AviaoTier3, "progressao.desbloqueio.aviao_t3"),
                new DesbloqueioNivel(16, DesbloqueiosProgressao.PiratasTier3, "progressao.desbloqueio.piratas_t3"),
                new DesbloqueioNivel(18, DesbloqueiosProgressao.IlhaVulcao, "progressao.desbloqueio.ilha_vulcao"),
                new DesbloqueioNivel(20, DesbloqueiosProgressao.FarolResgate, "progressao.desbloqueio.farol_resgate"),
            };
        }

        /// <summary>Busca a configuração da fonte pelo id (sem alocar).</summary>
        public bool TentarObterFonte(string id, out FonteXP fonte)
        {
            if (fontes != null && !string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < fontes.Length; i++)
                {
                    if (string.Equals(fontes[i].id, id, StringComparison.Ordinal))
                    {
                        fonte = fontes[i];
                        return true;
                    }
                }
            }
            fonte = default;
            return false;
        }

        /// <summary>XP padrão configurado para a fonte (0 se desconhecida).</summary>
        public int XPPadrao(string id) => TentarObterFonte(id, out FonteXP fonte) ? fonte.xpPadrao : 0;

        /// <summary>Teto por janela configurado para a fonte (0 = sem teto).</summary>
        public int TetoPorJanela(string id) => TentarObterFonte(id, out FonteXP fonte) ? fonte.tetoPorJanela : 0;
    }
}
