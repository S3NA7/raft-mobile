using System;

namespace Jogo.Core
{
    public enum EventoTensao { Nenhum, TempestadePesada, Navio, Aviao }

    public struct PedidoTensao
    {
        public EventoTensao evento;
        public bool liberado, garantido;
        public double agendado, prazo, duracaoPrevista;
    }

    /// <summary>
    /// Uma reserva compartilhada por tempestade, navio (inclusive saque) e avião.
    /// Segundos de jogo, intervalos [início, fim): terminar exatamente em 120 não ocupa o minuto 2.
    /// Não encerra por estimativa: o mundo precisa confirmar o fim REAL, inclusive a transição da tempestade.
    /// </summary>
    public sealed class OrcamentoTensao
    {
        private readonly double respiroMinimo;
        private EventoTensao ativo;
        private double inicio, ultimoFim;
        private bool temFim;

        public OrcamentoTensao(double respiroMinimo)
        {
            this.respiroMinimo = LogicaCampanha.TempoValido(respiroMinimo) ? respiroMinimo : double.PositiveInfinity;
        }

        public EventoTensao Ativo => ativo;
        public double InicioAtivo => ativo == EventoTensao.Nenhum ? -1d : inicio;
        public double UltimoFim => temFim ? ultimoFim : -1d;

        public double ProximoInicioPermitido
        {
            get
            {
                if (ativo != EventoTensao.Nenhum) return double.PositiveInfinity;
                return temFim ? Math.Max(ultimoFim + respiroMinimo, Math.Ceiling(ultimoFim / 60d) * 60d) : 0d;
            }
        }

        /// <summary>
        /// Escolhe sem mudar estado. Marcos vencidos primeiro; depois garantidos já agendados; depois normais.
        /// Uma estimativa não prova prazo: se um evento durar além dela, segurança vence e o atraso deve ir ao log.
        /// O chamador inclui TODOS os pedidos na mesma consulta, inclusive marcos futuros elegíveis.
        /// </summary>
        public int Escolher(PedidoTensao[] pedidos, double agora, double respiroRestante = 0d)
        {
            if (pedidos == null || !LogicaCampanha.TempoValido(agora) ||
                !LogicaCampanha.TempoValido(respiroRestante) || respiroRestante > 0d ||
                double.IsInfinity(respiroMinimo) || agora < ProximoInicioPermitido) return -1;
            int melhor = -1;
            for (int i = 0; i < pedidos.Length; i++)
            {
                PedidoTensao p = pedidos[i];
                if (!Valido(p) || !p.liberado || p.agendado > agora) continue;
                if (melhor < 0 || Prioridade(p, agora) < Prioridade(pedidos[melhor], agora) ||
                    (Prioridade(p, agora) == Prioridade(pedidos[melhor], agora) &&
                    Horario(p) < Horario(pedidos[melhor]))) melhor = i;
            }
            if (melhor < 0) return -1;
            PedidoTensao escolhido = pedidos[melhor];
            double fim = agora + escolhido.duracaoPrevista;
            double proximo = Math.Max(fim + respiroMinimo, Math.Ceiling(fim / 60d) * 60d);
            // Reserva o espaço antes do prazo; não adianta preferir o marco quando já for impossível atendê-lo.
            for (int i = 0; i < pedidos.Length; i++)
            {
                PedidoTensao futuro = pedidos[i];
                if (i == melhor || !Valido(futuro) || !futuro.liberado || !futuro.garantido || futuro.agendado <= agora) continue;
                if (proximo > futuro.prazo) return -1;
            }
            return melhor;
        }

        /// <summary>Confirmar imediatamente após criação bem-sucedida, antes de avaliar outro sistema.</summary>
        public bool ConfirmarInicio(EventoTensao evento, double agora)
        {
            if (!EventoValido(evento) || !LogicaCampanha.TempoValido(agora) ||
                double.IsInfinity(respiroMinimo) || agora < ProximoInicioPermitido) return false;
            ativo = evento;
            inicio = agora;
            return true;
        }

        public bool Encerrar(EventoTensao evento, double agora)
        {
            if (evento == EventoTensao.Nenhum || evento != ativo || !LogicaCampanha.TempoValido(agora) || agora < inicio) return false;
            ultimoFim = agora;
            temFim = true;
            ativo = EventoTensao.Nenhum;
            return true;
        }

        /// <summary>Na carga: restaurar o evento ativo antes de aceitar pedidos. Não limpa um evento em andamento.</summary>
        public bool Restaurar(EventoTensao evento, double tempoInicio, double fimAnterior = -1d)
        {
            if (ativo != EventoTensao.Nenhum || !LogicaCampanha.TempoValido(tempoInicio) ||
                (evento != EventoTensao.Nenhum && !EventoValido(evento)) ||
                (fimAnterior != -1d && (!LogicaCampanha.TempoValido(fimAnterior) || fimAnterior > tempoInicio))) return false;
            ativo = evento;
            inicio = tempoInicio;
            temFim = fimAnterior >= 0d;
            ultimoFim = temFim ? fimAnterior : 0d;
            return true;
        }

        private static bool EventoValido(EventoTensao e) => e >= EventoTensao.TempestadePesada && e <= EventoTensao.Aviao;
        private static bool Valido(PedidoTensao p) => EventoValido(p.evento) &&
            LogicaCampanha.TempoValido(p.agendado) && LogicaCampanha.TempoValido(p.duracaoPrevista) &&
            p.duracaoPrevista > 0d && (!p.garantido || (LogicaCampanha.TempoValido(p.prazo) && p.prazo >= p.agendado));
        private static int Prioridade(PedidoTensao p, double agora) => p.garantido ? (p.prazo <= agora ? 0 : 1) : 2;
        private static double Horario(PedidoTensao p) => p.garantido ? p.prazo : p.agendado;
    }
}
