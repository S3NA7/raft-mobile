using System;
using System.Collections.Generic;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Efeitos;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>Entrada serializável que liga um gatilho da cena ao valor alvo esperado.</summary>
    [Serializable]
    public struct EntradaGatilhoPuzzle
    {
        public Gatilho gatilho;
        public int valorAlvo;
    }

    /// <summary>
    /// Controlador de um puzzle na cena (GDD seção 8.2).
    /// Escuta os gatilhos, delega a avaliação à <see cref="LogicaPuzzle"/> (C# puro),
    /// salva e carrega o estado em <see cref="EstadoJogo.ilhas"/> e dispara as recompensas uma única vez.
    /// </summary>
    public class ControladorPuzzle : MonoBehaviour
    {
        [Tooltip("ID estável do puzzle salvo em EstadoJogo.ilhas (ex.: \"teste/alavancas\").")]
        [SerializeField] private string idPuzzle = "teste/puzzle";

        [Tooltip("ID da ilha em EstadoJogo.ilhas onde este puzzle fica salvo (ex.: \"teste\", \"savana\").")]
        [SerializeField] private string idIlha = "teste";

        [SerializeField] private TipoCondicaoPuzzle tipoCondicao = TipoCondicaoPuzzle.Todas;
        [SerializeField] private EntradaGatilhoPuzzle[] entradas = new EntradaGatilhoPuzzle[0];

        [Tooltip("Ao errar uma Sequência, volta os gatilhos não-físicos (alavancas, braseiros) para 0.")]
        [SerializeField] private bool reiniciarGatilhosAoErrarSequencia = true;

        [SerializeField] private bool avisarAoResolver = true;
        [SerializeField] private string eventoAudioResolvido = "puzzle_resolvido";
        [SerializeField] private RecompensaPuzzle[] recompensas = new RecompensaPuzzle[0];

        private readonly List<Gatilho> gatilhosInscritos = new List<Gatilho>(8);
        private LogicaPuzzle logica;
        private string chaveSequencia = "";
        private bool reentrando;

        public string IdPuzzle => idPuzzle;
        public string IdIlha => idIlha;
        public bool EstaResolvido => logica != null && logica.Resolvido;
        public int PassoSequencia => logica != null ? logica.PassoSequencia : 0;

        /// <summary>Disparado quando este puzzle é resolvido pela primeira vez na partida.</summary>
        public event Action<ControladorPuzzle> Resolvido;

        /// <summary>Evento global leve (idIlha, idPuzzle) para diário/HUD sem depender de referências diretas.</summary>
        public static event Action<string, string> QualquerPuzzleResolvido;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos() => QualquerPuzzleResolvido = null;

        private void Start()
        {
            Inicializar();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < gatilhosInscritos.Count; i++)
            {
                if (gatilhosInscritos[i] != null)
                    gatilhosInscritos[i].Mudou -= AoMudarGatilho;
            }
            gatilhosInscritos.Clear();
        }

        private void Inicializar()
        {
            int total = entradas != null ? entradas.Length : 0;
            var alvos = new AlvoGatilho[total];
            gatilhosInscritos.Clear();

            for (int i = 0; i < total; i++)
            {
                Gatilho g = entradas[i].gatilho;
                string idGatilho = g != null ? g.Id : "";
                alvos[i] = new AlvoGatilho(idGatilho, entradas[i].valorAlvo);
                if (g != null && !gatilhosInscritos.Contains(g))
                    gatilhosInscritos.Add(g);
            }

            logica = new LogicaPuzzle(tipoCondicao, alvos);
            chaveSequencia = tipoCondicao == TipoCondicaoPuzzle.Sequencia
                ? PersistirPuzzle.ChaveProgressoSequencia(idPuzzle)
                : "";
            CarregarDoSave();

            for (int i = 0; i < gatilhosInscritos.Count; i++)
                gatilhosInscritos[i].Mudou += AoMudarGatilho;
        }

        private void CarregarDoSave()
        {
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(estado, idIlha);

            // Restaura o estado salvo de cada gatilho (ou sincroniza o valor inicial na lógica).
            for (int i = 0; i < gatilhosInscritos.Count; i++)
            {
                Gatilho g = gatilhosInscritos[i];
                if (ilha != null && PersistirPuzzle.TentarObterValorGatilho(ilha, g.Id, out int valorSalvo))
                {
                    g.RestaurarValor(valorSalvo);
                    logica.CarregarEstado(g.Id, valorSalvo);
                }
                else
                {
                    logica.CarregarEstado(g.Id, g.Valor);
                }
            }

            if (ilha != null && PersistirPuzzle.PuzzleResolvido(ilha, idPuzzle))
            {
                logica.MarcarResolvido();
                AplicarEstadoResolvidoNasRecompensas();
            }
            else if (tipoCondicao == TipoCondicaoPuzzle.Sequencia)
            {
                PersistirPuzzle.RestaurarProgressoSequencia(logica, ilha, idPuzzle);
            }
        }

        private void AoMudarGatilho(Gatilho gatilho, int novoValor)
        {
            if (reentrando || logica == null || logica.Resolvido || gatilho == null) return;

            reentrando = true;
            try
            {
                DadosIlhaTematica ilha = ObterOuCriarIlhaSave();
                if (ilha != null)
                    PersistirPuzzle.DefinirValorGatilho(ilha, gatilho.Id, novoValor);

                ResultadoAvaliacaoPuzzle resultado = logica.RegistrarMudanca(gatilho.Id, novoValor);

                if (resultado.sequenciaReiniciada)
                {
                    EfeitosPuzzle.EmitirErroSequencia(gatilho.transform.position, principal: true);
                    SistemaAudio.Tocar("puzzle_erro", gatilho.transform.position);
                    if (reiniciarGatilhosAoErrarSequencia)
                        ReiniciarGatilhosNaoFisicos(ilha, emitirPulsoErro: true, gatilhoPrincipal: gatilho);
                    Partida.Instancia?.Avisar(Textos.T("puzzle.sequencia_reiniciada"));
                }
                else if (novoValor != 0 || resultado.resolvido)
                {
                    Vector3 origemFeixe = gatilho.transform.position + Vector3.up * 0.65f;
                    Vector3 destinoFeixe = ObterPosicaoDestinoVisual(origemFeixe);
                    EfeitosPuzzle.EmitirFeixeGatilho(origemFeixe, destinoFeixe, resultado.resolvido);
                }

                if (ilha != null && !string.IsNullOrEmpty(chaveSequencia))
                    PersistirPuzzle.DefinirValorGatilho(ilha, chaveSequencia, logica.PassoSequencia);

                if (resultado.resolvido)
                {
                    if (ilha != null)
                        PersistirPuzzle.MarcarPuzzleResolvido(ilha, idPuzzle);

                    ExecutarRecompensas();

                    if (!string.IsNullOrEmpty(eventoAudioResolvido))
                        SistemaAudio.Tocar(eventoAudioResolvido, transform.position);

                    if (avisarAoResolver)
                        Partida.Instancia?.Avisar(Textos.T("puzzle.resolvido"));

                    Resolvido?.Invoke(this);
                    QualquerPuzzleResolvido?.Invoke(idIlha, idPuzzle);
                }
            }
            finally
            {
                reentrando = false;
            }
        }

        private DadosIlhaTematica ObterOuCriarIlhaSave()
        {
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            return PersistirPuzzle.ObterOuCriarIlha(estado, idIlha);
        }

        private void ReiniciarGatilhosNaoFisicos(DadosIlhaTematica ilha, bool emitirPulsoErro = false, Gatilho gatilhoPrincipal = null)
        {
            for (int i = 0; i < gatilhosInscritos.Count; i++)
            {
                Gatilho g = gatilhosInscritos[i];
                if (g == null || g.EhFisico || g.Valor == 0) continue;
                g.RestaurarValor(0);
                logica.CarregarEstado(g.Id, 0);
                if (ilha != null)
                    PersistirPuzzle.DefinirValorGatilho(ilha, g.Id, 0);
                if (emitirPulsoErro && g != gatilhoPrincipal)
                    EfeitosPuzzle.EmitirErroSequencia(g.transform.position, principal: false);
            }
        }

        private Vector3 ObterPosicaoDestinoVisual(Vector3 origem)
        {
            Vector3 melhor = Vector3.zero;
            bool achou = false;

            if (recompensas != null)
            {
                for (int i = 0; i < recompensas.Length; i++)
                {
                    RecompensaPuzzle r = recompensas[i];
                    if (r == null) continue;
                    Vector3 p = r.transform.position + Vector3.up * 1.1f;
                    if (r is RecompensaAbrirPorta || r is RecompensaAbrirBau)
                        return p;
                    if (!achou && (p - origem).sqrMagnitude > 0.25f)
                    {
                        melhor = p;
                        achou = true;
                    }
                }
            }

            if (achou) return melhor;

            Vector3 proprio = transform.position + Vector3.up * 1.1f;
            if ((proprio - origem).sqrMagnitude > 0.25f) return proprio;
            return origem + Vector3.up * 1.6f;
        }

        private void ExecutarRecompensas()
        {
            if (recompensas == null) return;
            for (int i = 0; i < recompensas.Length; i++)
            {
                if (recompensas[i] != null)
                    recompensas[i].Executar(idPuzzle, transform.position);
            }
        }

        private void AplicarEstadoResolvidoNasRecompensas()
        {
            if (recompensas == null) return;
            for (int i = 0; i < recompensas.Length; i++)
            {
                if (recompensas[i] != null)
                    recompensas[i].AplicarEstadoResolvido();
            }
        }
    }
}
