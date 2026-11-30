using System;
using Jogo.Core;
using UnityEngine;

namespace Jogo.Progressao
{
    /// <summary>
    /// V2-01. Asset optativo: CriarPadrao só cria dados em memória, não se registra na partida.
    /// Minutos são relativos à entrada no ato; não são esperas impostas ao jogador.
    /// Novidades são uma proposta de distribuição de conteúdo REAL, não recompensas automáticas.
    /// O simulador deve conferir as realizações, não contar o simples vencimento destas datas.
    /// </summary>
    [CreateAssetMenu(fileName = "CronogramaCampanha", menuName = "Jogo/Cronograma da campanha")]
    public sealed class CronogramaCampanha : ScriptableObject
    {
        public AtoCampanha[] atos = Array.Empty<AtoCampanha>();
        public NovidadeCampanha[] novidades = Array.Empty<NovidadeCampanha>();
        public MarcoGarantidoCampanha[] marcos = Array.Empty<MarcoGarantidoCampanha>();
        public int nivelChefe = 16;
        public double intervaloNovidadeMinimo = 30d, intervaloNovidadeMaximo = 45d;
        public double campanhaMinimaHoras = 12d, campanhaMaximaHoras = 18d;

        [Header("Hipóteses de comportamento do simulador, não alteram o jogo")]
        [Tooltip("Cadências herdadas do BalanceamentoSimulacaoTestes. Ganhos, custos e curva vêm dos assets reais.")]
        public double pescaCadaMinutos = 3d, construirCadaMinutos = 2d, receitaCadaMinutos = 15d;
        public double matarTubaraoCadaMinutos = 30d;
        [Tooltip("GDD §8.4: resolver um puzzle leva de 5 a 10 min; o perfil escala dentro dessa faixa.")]
        public double puzzleMinimoMinutos = 5d, puzzleMaximoMinutos = 10d;
        [Tooltip("Limite de execução, não é duração-alvo nem condição de vitória.")]
        public double limiteSimulacaoHoras = 40d;

        public RegrasCampanha ParaRegras() => new RegrasCampanha
        { atos = atos, marcos = marcos, nivelChefe = nivelChefe };

        public static CronogramaCampanha CriarPadrao()
        {
            var cronograma = CreateInstance<CronogramaCampanha>();
            cronograma.AplicarPadroes();
            return cronograma;
        }

        public void AplicarPadroes()
        {
            nivelChefe = 16;
            intervaloNovidadeMinimo = 30d;
            intervaloNovidadeMaximo = 45d;
            campanhaMinimaHoras = 12d;
            campanhaMaximaHoras = 18d;
            atos = new[]
            {
                Ato(1, "comum", 1, 90, 120, Array.Empty<RequisitoCampanha>()),
                // A faixa da bússola existe na HUD, mas ainda não existe um item adquirível correspondente.
                // Não substituir por "já viu um alvo": isso abriria o portão sem o upgrade pedido.
                Ato(2, "savana", 3, 150, 210, new[] { new RequisitoCampanha("vela"),
                    new RequisitoCampanha { pendencia = PendenciaCampanha.BussolaComoItem } }),
                Ato(3, "caverna", 8, 180, 240, new[] { new RequisitoCampanha("tocha") }),
                Ato(4, "pirata", 13, 180, 270, new[] { new RequisitoCampanha("tanque_oxigenio"), new RequisitoCampanha("nadadeiras") }),
                // O catálogo tem copo_agua, não garrafa_agua. São três unidades cheias; não consome ao entrar.
                Ato(5, "vulcao", 18, 120, 240, new[] { new RequisitoCampanha("roupa_termica"), new RequisitoCampanha("copo_agua", 3) }),
            };
            novidades = new[]
            {
                Item(1, 30, "purificador"), Item(1, 60, "grelha"), Item(1, 90, "rede"), Item(1, 120, "vela"),
                Bioma(2, "savana"), Item(2, 30, "pa"), Puzzle(2, 60, "savana/totens"),
                Item(2, 90, "tocha"), Item(2, 120, "arco"), Puzzle(2, 150, "savana/bau_enterrado"),
                Encontro(2, 180, TipoNovidadeCampanha.Aviao, 1, 5),
                Bioma(3, "caverna"), Encontro(3, 40, TipoNovidadeCampanha.Navio, 1, 8),
                Puzzle(3, 75, "caverna/braseiros"), Puzzle(3, 110, "caverna/engrenagens"),
                Item(3, 145, "tanque_oxigenio"), Item(3, 180, "nadadeiras"), Item(3, 215, "espada_sucata"),
                Bioma(4, "pirata"), Encontro(4, 30, TipoNovidadeCampanha.Navio, 2, 13),
                Puzzle(4, 65, "pirata/mapa_rasgado"), Puzzle(4, 100, "pirata/cofre_capitao"),
                Item(4, 135, "besta"), Encontro(4, 180, TipoNovidadeCampanha.Navio, 3, 16),
                Item(4, 215, "roupa_termica"), Encontro(4, 250, TipoNovidadeCampanha.Aviao, 3, 15),
                Bioma(5, "vulcao"), Puzzle(5, 35, "vulcao/valvulas"), Puzzle(5, 75, "vulcao/selos_antigos"),
                Item(5, 110, "nucleo_farol"), Item(5, 150, "farol"),
                // Não enche os 90 minutos restantes com repetições disfarçadas de novidade.
                // O teste de cobertura expõe a lacuna do ato 5 até existir conteúdo ou ritmo comprovado.
            };
            // Só o prazo do primeiro T1 (40 min) é explícito na V2-01. Os demais são propostas editáveis.
            // Nenhuma garantia dispensa nível, condições do mundo ou o orçamento de tensão.
            marcos = new[]
            {
                Marco("campanha.rede", 1, 1, 90, EventoTensao.Nenhum, 0),
                Marco("campanha.aviao_t1", 2, 5, 180, EventoTensao.Aviao, 1),
                Marco("campanha.navio_t1", 3, 8, 40, EventoTensao.Navio, 1),
                Marco("campanha.chefe_t3", 4, 16, 180, EventoTensao.Navio, 3),
                Marco("campanha.resgate", 5, 20, 240, EventoTensao.Aviao, 3),
            };
        }

        private static AtoCampanha Ato(int numero, string bioma, int nivel, double minimo, double maximo, RequisitoCampanha[] requisitos)
            => new AtoCampanha { ato = numero, biomaId = bioma, nivelMinimo = nivel,
                duracaoMinimaMinutos = minimo, duracaoMaximaMinutos = maximo, requisitos = requisitos,
                marcoEntradaId = "campanha.entrada." + numero };
        private static NovidadeCampanha Item(int ato, double minuto, string id)
            => new NovidadeCampanha { ato = ato, minutoPrevisto = minuto, tipo = TipoNovidadeCampanha.Item, conteudoId = id };
        private static NovidadeCampanha Bioma(int ato, string id)
            => new NovidadeCampanha { ato = ato, tipo = TipoNovidadeCampanha.Bioma, conteudoId = id };
        private static NovidadeCampanha Puzzle(int ato, double minuto, string id)
            => new NovidadeCampanha { ato = ato, minutoPrevisto = minuto, tipo = TipoNovidadeCampanha.Puzzle, conteudoId = id };
        private static NovidadeCampanha Encontro(int ato, double minuto, TipoNovidadeCampanha tipo, int tier, int nivel)
            => new NovidadeCampanha { ato = ato, minutoPrevisto = minuto, tipo = tipo, tier = tier, nivelMinimo = nivel };
        private static MarcoGarantidoCampanha Marco(string id, int ato, int nivel, double prazo, EventoTensao evento, int tier)
            => new MarcoGarantidoCampanha { id = id, ato = ato, nivelMinimo = nivel, prazoMinutos = prazo, evento = evento, tier = tier };
    }
}
