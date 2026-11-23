using System;
using Jogo.Audio;
using Jogo.Core;
using Jogo.Jogador;
using UnityEngine;

namespace Jogo.Puzzles
{
    /// <summary>
    /// Item escondido/colecionável numa ilha (GDD seção 8.3): pista, chave, artefato, blueprint ou recurso.
    /// Exibe um brilho emissivo sutil quando o jogador está a até ~6 m, salva em <see cref="EstadoJogo.ilhas"/>
    /// e concede XP pela API da E2.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(InteragivelPuzzle))] // E1b: Usar
    public class Colecionavel : MonoBehaviour, IAcionavelPuzzle
    {
        [Tooltip("ID estável do colecionável salvo em EstadoJogo.ilhas (ex.: \"teste/colecionavel_1\").")]
        [SerializeField] private string id = "teste/colecionavel_1";

        [Tooltip("ID da ilha dona deste colecionável.")]
        [SerializeField] private string idIlha = "teste";

        [SerializeField] private TipoColecionavel tipo = TipoColecionavel.Artefato;

        [Tooltip("Chave da tabela de textos para o nome exibido ao coletar.")]
        [SerializeField] private string chaveNome = "puzzle.colecionavel_padrao";

        [Tooltip("Para Chave/Recurso: id do item entregue. Para Blueprint: id da receita aprendida.")]
        [SerializeField] private string idItemOuReceita = "";

        [Min(1)]
        [SerializeField] private int quantidadeItem = 1;

        [Min(0)]
        [SerializeField] private int xpAoColetar = 30;

        [Tooltip("Distância máxima (m) em que o brilho sutil fica visível (GDD 8.3: ~6 m).")]
        [Min(0.5f)]
        [SerializeField] private float distanciaBrilho = 6f;

        [Tooltip("Renderer leve com material Jogo/Emissivo (ligado apenas dentro do raio de brilho).")]
        [SerializeField] private Renderer rendererBrilho;

        [Tooltip("Por enquanto coleta ao entrar no trigger; na E1b também entra pelo botão Usar.")]
        [SerializeField] private bool coletarPorProximidade = true;

        [SerializeField] private string eventoAudio = "colecionavel";

        private Transform observador;
        private float distanciaBrilhoQuad;
        private bool brilhoVisivel;
        private bool coletado;
        private string rotuloCache;
        private int versaoTextosCache = -1;

        public string Id => id;
        public string IdIlha => idIlha;
        public TipoColecionavel Tipo => tipo;
        public bool FoiColetado => coletado;

        public event Action<Colecionavel> Coletado;
        public static event Action<string, string, TipoColecionavel> QualquerColecionavelAchado;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void LimparEstaticos() => QualquerColecionavelAchado = null;

        private void Awake()
        {
            Collider colisor = GetComponent<Collider>();
            if (colisor != null && !colisor.isTrigger) colisor.isTrigger = true;
            distanciaBrilhoQuad = distanciaBrilho * distanciaBrilho;

            if (rendererBrilho != null)
            {
                rendererBrilho.enabled = false;
                brilhoVisivel = false;
            }
        }

        private void Start()
        {
            EstadoJogo estado = Partida.Instancia != null ? Partida.Instancia.Estado : null;
            DadosIlhaTematica ilha = PersistirPuzzle.ObterIlha(estado, idIlha);
            if (ilha != null && PersistirPuzzle.ColecionavelColetado(ilha, id))
            {
                coletado = true;
                gameObject.SetActive(false);
                return;
            }

            if (rendererBrilho != null)
            {
                AtualizarReferenciaObservador();
                AtualizarVisibilidadeBrilho();
            }
        }

        private void Update()
        {
            if (coletado || rendererBrilho == null) return;
            if (observador == null)
            {
                Partida partida = Partida.Instancia;
                if (partida != null && partida.Jogador != null)
                    observador = partida.Jogador.transform;
                else
                    return;
            }
            AtualizarVisibilidadeBrilho();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!coletarPorProximidade || coletado) return;
            if (!EhJogador(other)) return;
            Coletar();
        }

        /// <summary>Usar (E1b, via InteragivelPuzzle): pega o colecionável.</summary>
        public bool Acionar(string itemNaMao) => Coletar();

        public bool Coletar()
        {
            if (coletado) return false;
            coletado = true;

            Partida partida = Partida.Instancia;
            if (partida != null && partida.Estado != null)
            {
                DadosIlhaTematica ilha = PersistirPuzzle.ObterOuCriarIlha(partida.Estado, idIlha);
                PersistirPuzzle.RegistrarColecionavel(ilha, id);

                if (!string.IsNullOrEmpty(idItemOuReceita))
                {
                    if (tipo == TipoColecionavel.Blueprint)
                        PersistirPuzzle.AprenderReceita(partida.Estado, idItemOuReceita);
                    else if (tipo == TipoColecionavel.Chave || tipo == TipoColecionavel.Recurso)
                        partida.Dar(idItemOuReceita, Mathf.Max(1, quantidadeItem));
                }

                partida.Avisar(Textos.F("puzzle.colecionavel_achado", ObterNome()));
            }

            if (xpAoColetar > 0)
                Jogo.Progressao.SistemaProgressao.Instancia?.GanharXP("colecionavel", xpAoColetar, id);

            if (!string.IsNullOrEmpty(eventoAudio))
                SistemaAudio.Tocar(eventoAudio, transform.position);

            Coletado?.Invoke(this);
            QualquerColecionavelAchado?.Invoke(idIlha, id, tipo);

            gameObject.SetActive(false);
            return true;
        }

        /// <summary>Texto reutilizado para o botão Usar (E1b), sem alocação repetida.</summary>
        public string RotuloSugerido()
        {
            if (rotuloCache == null || versaoTextosCache != Textos.Versao)
            {
                versaoTextosCache = Textos.Versao;
                rotuloCache = Textos.F("puzzle.pegar_colecionavel", ObterNome());
            }
            return rotuloCache;
        }

        private string ObterNome()
        {
            if (!string.IsNullOrEmpty(chaveNome) && Textos.Tentar(chaveNome, out string texto))
                return texto;
            return Textos.T("puzzle.colecionavel_padrao");
        }

        private void AtualizarReferenciaObservador()
        {
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Jogador != null)
            {
                observador = partida.Jogador.transform;
                return;
            }
            Camera cam = Camera.main;
            if (cam != null) observador = cam.transform;
        }

        private void AtualizarVisibilidadeBrilho()
        {
            if (rendererBrilho == null || observador == null) return;
            Vector3 diferenca = transform.position - observador.position;
            bool dentro = diferenca.sqrMagnitude <= distanciaBrilhoQuad;
            if (dentro == brilhoVisivel) return;
            brilhoVisivel = dentro;
            rendererBrilho.enabled = dentro;
        }

        private static bool EhJogador(Collider colisor)
        {
            if (colisor == null) return false;
            Partida partida = Partida.Instancia;
            if (partida != null && partida.Jogador != null)
            {
                Transform raizJogador = partida.Jogador.transform;
                Transform t = colisor.transform;
                return t == raizJogador || t.IsChildOf(raizJogador);
            }
            return colisor.TryGetComponent<JogadorControle>(out _)
                || colisor.GetComponentInParent<JogadorControle>() != null;
        }
    }
}
