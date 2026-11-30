using System;
using System.Collections.Generic;

namespace Jogo.Core
{
    public enum PendenciaCampanha { Nenhuma, BussolaComoItem }
    public enum TipoNovidadeCampanha { Item, Bioma, Puzzle, Navio, Aviao, Resgate }

    [Serializable]
    public struct RequisitoCampanha
    {
        public string itemId;
        public int quantidade;
        public PendenciaCampanha pendencia;
        public RequisitoCampanha(string id, int quantidade = 1)
        { itemId = id; this.quantidade = quantidade; pendencia = PendenciaCampanha.Nenhuma; }
    }

    [Serializable]
    public struct AtoCampanha
    {
        public int ato;
        public string biomaId;
        public int nivelMinimo;
        public double duracaoMinimaMinutos, duracaoMaximaMinutos;
        public RequisitoCampanha[] requisitos;
        // Id de registro, não é id de item nem chave de texto.
        public string marcoEntradaId;
    }

    [Serializable]
    public struct NovidadeCampanha
    {
        public int ato;
        public double minutoPrevisto;
        public TipoNovidadeCampanha tipo;
        public string conteudoId;
        public int nivelMinimo, tier;
    }

    [Serializable]
    public struct MarcoGarantidoCampanha
    {
        public string id;
        public int ato, nivelMinimo, tier;
        public double prazoMinutos;
        public EventoTensao evento;
    }

    /// <summary>Dados simples entregues pelo asset. Não alterar os vetores durante uma partida.</summary>
    public struct RegrasCampanha
    {
        public AtoCampanha[] atos;
        public MarcoGarantidoCampanha[] marcos;
        public int nivelChefe;
    }

    public struct ResultadoPortaoCampanha
    {
        public int atoDestino, nivelNecessario;
        public bool nivelInsuficiente, configuracaoInvalida;
        public string itemFaltante;
        public int quantidadeFaltante;
        public PendenciaCampanha pendencia;
        public bool Aberto => !configuracaoInvalida && !nivelInsuficiente &&
            quantidadeFaltante == 0 && pendencia == PendenciaCampanha.Nenhuma;
    }

    /// <summary>
    /// V2-01: nenhuma dependência de cena ou ScriptableObject. Consultas e registros preparados não alocam.
    /// Construir uma vez ao carregar. As posses devem incluir equipamento, bolsa e estações instaladas,
    /// sem contar duas vezes o mesmo objeto. Portões não consomem itens e só são cobrados na primeira entrada.
    /// </summary>
    public sealed class LogicaCampanha
    {
        public const int TotalAtos = 5;
        public const int NivelMinimoChefeGDD = 16;
        private readonly RegrasCampanha regras;
        private readonly string[] idsItens;
        private readonly DadosCampanha dados;
        private readonly List<DadosIlhaTematica> ilhas;
        private int maiorAto;

        public LogicaCampanha(RegrasCampanha regras, DadosCampanha dados,
            List<DadosIlhaTematica> ilhas, int nivel, string[] idsItens)
        {
            this.regras = regras;
            this.dados = dados ?? new DadosCampanha();
            this.ilhas = ilhas;
            this.idsItens = idsItens;
            if (this.dados.marcos == null) this.dados.marcos = new List<MarcoCampanha>();
            // Reserva fora do Update, incluindo dados desconhecidos que vieram de um save mais novo.
            int capacidade = this.dados.marcos.Count + TotalAtos + (regras.marcos?.Length ?? 0);
            if (this.dados.marcos.Capacity < capacidade) this.dados.marcos.Capacity = capacidade;
            maiorAto = CalcularAtoInicial(this.dados.ato, nivel);
            this.dados.ato = maiorAto;
        }

        public DadosCampanha Dados => dados;
        public int AtoAtual => maiorAto;

        private int CalcularAtoInicial(int salvo, int nivel)
        {
            int ato = Math.Max(1, Math.Min(TotalAtos, salvo));
            if (regras.atos == null) return ato;
            for (int i = 0; i < regras.atos.Length; i++)
            {
                AtoCampanha a = regras.atos[i];
                if (!AtoValido(a.ato)) continue;
                // Só saves sem ato deduzem pelo nível. Saves novos não pulam o portão de itens.
                if ((salvo <= 0 && a.nivelMinimo > 0 && nivel >= a.nivelMinimo) || Visitou(a.biomaId))
                    ato = Math.Max(ato, a.ato);
            }
            return ato;
        }

        public bool TentarObterAto(int ato, out AtoCampanha definicao)
        {
            if (AtoValido(ato) && regras.atos != null)
                for (int i = 0; i < regras.atos.Length; i++)
                    if (regras.atos[i].ato == ato) { definicao = regras.atos[i]; return true; }
            definicao = default;
            return false;
        }

        public ResultadoPortaoCampanha ProximoPortao(int nivel, List<PilhaItem> posses)
            => AvaliarEntrada(maiorAto + 1, nivel, posses);

        /// <summary>Informa simultaneamente o nível e o primeiro requisito ausente. Não muda o save.</summary>
        public ResultadoPortaoCampanha AvaliarEntrada(int ato, int nivel, List<PilhaItem> posses)
        {
            var resultado = new ResultadoPortaoCampanha { atoDestino = ato };
            if (!TentarObterAto(ato, out AtoCampanha alvo) || alvo.nivelMinimo < 1)
            { resultado.configuracaoInvalida = true; return resultado; }
            if (ato <= maiorAto || Visitou(alvo.biomaId)) return resultado;
            resultado.nivelNecessario = alvo.nivelMinimo;
            resultado.nivelInsuficiente = nivel < alvo.nivelMinimo;
            if (alvo.requisitos == null)
            { resultado.configuracaoInvalida = true; return resultado; }
            for (int i = 0; i < alvo.requisitos.Length; i++)
            {
                RequisitoCampanha r = alvo.requisitos[i];
                if (r.pendencia != PendenciaCampanha.Nenhuma)
                { resultado.pendencia = r.pendencia; continue; }
                if (r.quantidade <= 0 || !ItemConhecido(r.itemId))
                { resultado.configuracaoInvalida = true; continue; }
                int falta = r.quantidade - Quantidade(posses, r.itemId);
                if (falta > 0 && resultado.quantidadeFaltante == 0)
                { resultado.itemFaltante = r.itemId; resultado.quantidadeFaltante = falta; }
            }
            return resultado;
        }

        public bool IlhaLiberada(string biomaId)
        {
            if (string.IsNullOrEmpty(biomaId)) return false;
            if (Visitou(biomaId)) return true; // inclusive bioma legado que saiu do cronograma
            if (regras.atos != null)
                for (int i = 0; i < regras.atos.Length; i++)
                    if (AtoValido(regras.atos[i].ato) && regras.atos[i].ato <= maiorAto &&
                        string.Equals(regras.atos[i].biomaId, biomaId, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Chamar ao criar/carregar a partida; não reinicia o prazo se o marcador já existe.</summary>
        public bool RegistrarEntradaAtual(double tempo)
        {
            if (!TempoValido(tempo) || !TentarObterAto(maiorAto, out AtoCampanha a)) return false;
            return Registrar(a.marcoEntradaId, tempo);
        }

        public bool TentarAvancar(int nivel, List<PilhaItem> posses, double tempo)
        {
            if (!TempoValido(tempo) || maiorAto >= TotalAtos || !ProximoPortao(nivel, posses).Aberto) return false;
            if (TentarTempoEntrada(maiorAto, out double entrada) && tempo < entrada) return false;
            maiorAto++;
            dados.ato = maiorAto;
            RegistrarEntradaAtual(tempo);
            return true;
        }

        public bool PodeChefe(int nivel) => maiorAto >= 4 && regras.nivelChefe > 0 &&
            nivel >= Math.Max(NivelMinimoChefeGDD, regras.nivelChefe);

        /// <summary>T3 só no ato 4+, nível 16 (valor recebido do cronograma). Antes disso, ato 4 usa T2.</summary>
        public int TierNavioPermitido(int nivel, int nivelTier1, int nivelTier2)
        {
            if (PodeChefe(nivel)) return 3;
            if (nivelTier2 > 0 && nivel >= nivelTier2) return 2;
            return nivelTier1 > 0 && nivel >= nivelTier1 ? 1 : 0;
        }

        public bool TentarTempoEntrada(int ato, out double tempo)
        {
            tempo = 0d;
            return TentarObterAto(ato, out AtoCampanha a) && TentarTempoRegistro(a.marcoEntradaId, out tempo);
        }

        public bool TentarPrazoMarco(int indice, int nivel, out double prazo)
        {
            prazo = 0d;
            if (regras.marcos == null || indice < 0 || indice >= regras.marcos.Length) return false;
            MarcoGarantidoCampanha m = regras.marcos[indice];
            if (!AtoValido(m.ato) || m.ato > maiorAto || string.IsNullOrEmpty(m.id) ||
                !TempoValido(m.prazoMinutos) || nivel < m.nivelMinimo ||
                (m.tier >= 3 && !PodeChefe(nivel)) || Registrado(m.id) ||
                !TentarTempoEntrada(m.ato, out double entrada)) return false;
            prazo = entrada + m.prazoMinutos * 60d;
            return TempoValido(prazo);
        }

        /// <summary>Mais antigo vencido, inclusive de ato anterior; -1 se nenhum é elegível.</summary>
        public int MarcoVencido(int nivel, double tempo)
        {
            if (!TempoValido(tempo) || regras.marcos == null) return -1;
            int escolhido = -1;
            double menorPrazo = double.PositiveInfinity;
            for (int i = 0; i < regras.marcos.Length; i++)
                if (TentarPrazoMarco(i, nivel, out double prazo) && prazo <= tempo && prazo < menorPrazo)
                { escolhido = i; menorPrazo = prazo; }
            return escolhido;
        }

        /// <summary>Somente depois de o mundo confirmar a aparição (nunca ao apenas pedir ou reservar).</summary>
        public bool RegistrarMarco(string id, int nivel, double tempo)
        {
            if (!TempoValido(tempo) || regras.marcos == null) return false;
            for (int i = 0; i < regras.marcos.Length; i++)
            {
                MarcoGarantidoCampanha m = regras.marcos[i];
                if (!string.Equals(m.id, id, StringComparison.Ordinal) ||
                    !TentarPrazoMarco(i, nivel, out _) || !TentarTempoEntrada(m.ato, out double entrada) || tempo < entrada) continue;
                return Registrar(id, tempo);
            }
            return false;
        }

        public bool Registrado(string id) => TentarTempoRegistro(id, out _);

        private bool TentarTempoRegistro(string id, out double tempo)
        {
            tempo = 0d;
            if (string.IsNullOrEmpty(id) || dados.marcos == null) return false;
            for (int i = 0; i < dados.marcos.Count; i++)
                if (string.Equals(dados.marcos[i].id, id, StringComparison.Ordinal) && TempoValido(dados.marcos[i].tempo))
                { tempo = dados.marcos[i].tempo; return true; }
            return false;
        }

        private bool Registrar(string id, double tempo)
        {
            if (string.IsNullOrEmpty(id) || dados.marcos == null || Registrado(id)) return false;
            // Substitui apenas um registro inválido do mesmo id; nunca duplica.
            for (int i = 0; i < dados.marcos.Count; i++)
                if (string.Equals(dados.marcos[i].id, id, StringComparison.Ordinal))
                { dados.marcos[i] = new MarcoCampanha { id = id, tempo = tempo }; return true; }
            // Se alguém substituiu a lista após o preparo, falha sem alocar no quadro.
            if (dados.marcos.Count == dados.marcos.Capacity) return false;
            dados.marcos.Add(new MarcoCampanha { id = id, tempo = tempo });
            return true;
        }

        private bool Visitou(string bioma)
        {
            if (ilhas == null || string.IsNullOrEmpty(bioma)) return false;
            for (int i = 0; i < ilhas.Count; i++)
            {
                DadosIlhaTematica ilha = ilhas[i];
                if (ilha != null && ilha.visitada && (string.Equals(ilha.bioma, bioma, StringComparison.Ordinal) ||
                    (string.IsNullOrEmpty(ilha.bioma) && string.Equals(ilha.id, bioma, StringComparison.Ordinal)))) return true;
            }
            return false;
        }

        private bool ItemConhecido(string id)
        {
            if (string.IsNullOrEmpty(id) || idsItens == null) return false;
            for (int i = 0; i < idsItens.Length; i++)
                if (string.Equals(idsItens[i], id, StringComparison.Ordinal)) return true;
            return false;
        }

        public static int Quantidade(List<PilhaItem> posses, string id)
        {
            if (posses == null || string.IsNullOrEmpty(id)) return 0;
            long total = 0;
            for (int i = 0; i < posses.Count; i++)
                if (posses[i].quantidade > 0 && string.Equals(posses[i].id, id, StringComparison.Ordinal))
                    total = Math.Min(int.MaxValue, total + posses[i].quantidade);
            return (int)total;
        }

        private static bool AtoValido(int ato) => ato >= 1 && ato <= TotalAtos;
        public static bool TempoValido(double tempo) => tempo >= 0d && !double.IsNaN(tempo) && !double.IsInfinity(tempo);
    }
}
