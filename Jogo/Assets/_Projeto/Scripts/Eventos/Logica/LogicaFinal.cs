using UnityEngine;

namespace Jogo.Core
{
    /// <summary>Etapas do final (GDD seção 14).</summary>
    public enum EtapaFinal { Inativo, FarolLigado, Passagem, Resgate, Concluido }

    /// <summary>O que o diretor do final precisa saber neste instante.</summary>
    public struct SituacaoFinal
    {
        public bool temFarol;        // estação Farol de Resgate na jangada
        public bool farolLigado;     // o jogador ligou
        public bool noite;           // hora da noite (o farol só chama de noite)
        public int sinaisVistos;     // sinalizadores que o avião viu nesta passagem
        public bool aviaoSaiu;       // a passagem especial terminou (o avião foi embora)
        public bool boteChegou;      // o bote de resgate encostou na jangada
    }

    public struct ConfigFinal
    {
        public int sinaisNecessarios;      // 3 (GDD 14.4)
        public float esperaAteAviao;       // s de farol ligado à noite até o avião aparecer
        public float duracaoResgateMaxima; // s de segurança para a cena final (o bote atrasou)

        public static ConfigFinal Padrao => new ConfigFinal
        {
            sinaisNecessarios = 3,
            esperaAteAviao = 20f,
            duracaoResgateMaxima = 60f,
        };
    }

    /// <summary>
    /// Máquina de estados pura do final (E12, GDD 14): farol ligado à noite → passagem especial do avião tier 3
    /// (3 sinalizadores enquanto um navio tier 2 ataca) → resgate (o avião circula e o bote vem) → concluído
    /// (modo livre). Errou a passagem: o farol continua ligado e o avião volta depois da espera.
    /// </summary>
    public static class LogicaFinal
    {
        public static EtapaFinal Proxima(EtapaFinal atual, in SituacaoFinal s, float tempoNaEtapa, in ConfigFinal c)
        {
            switch (atual)
            {
                case EtapaFinal.Inativo:
                    return s.temFarol && s.farolLigado ? EtapaFinal.FarolLigado : atual;

                case EtapaFinal.FarolLigado:
                    if (!s.temFarol || !s.farolLigado) return EtapaFinal.Inativo;
                    return s.noite && tempoNaEtapa >= c.esperaAteAviao ? EtapaFinal.Passagem : atual;

                case EtapaFinal.Passagem:
                    if (s.sinaisVistos >= c.sinaisNecessarios) return EtapaFinal.Resgate;
                    if (s.aviaoSaiu) return s.temFarol && s.farolLigado ? EtapaFinal.FarolLigado : EtapaFinal.Inativo;
                    return atual;

                case EtapaFinal.Resgate:
                    return s.boteChegou || tempoNaEtapa >= c.duracaoResgateMaxima ? EtapaFinal.Concluido : atual;

                default:
                    return EtapaFinal.Concluido; // modo livre: não volta
            }
        }

        /// <summary>Na passagem especial, o diretor lança o navio tier 2 (prova final) e segura outros eventos.</summary>
        public static bool QuerNavioDaProva(EtapaFinal etapa) => etapa == EtapaFinal.Passagem;

        /// <summary>Aviões e piratas comuns continuam no modo livre, mas não durante o final.</summary>
        public static bool BloqueiaEncontrosComuns(EtapaFinal etapa) =>
            etapa == EtapaFinal.Passagem || etapa == EtapaFinal.Resgate;

        /// <summary>Noite para o farol: depois do pôr do sol e antes do amanhecer (horaDoDia 0..1).</summary>
        public static bool EhNoite(float horaDoDia) => horaDoDia >= 0.80f || horaDoDia < 0.20f;
    }
}
